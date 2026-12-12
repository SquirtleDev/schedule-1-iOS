"""Upload a verified IPA to the OAuth user's My Drive without granting access."""
import base64
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from urllib.error import HTTPError
from urllib.parse import urlsplit
from urllib.request import Request

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from download_drive import DownloadError, open_request, refresh_token

ENDPOINT = ("https://www.googleapis.com/upload/drive/v3/files"
            "?uploadType=resumable&fields=id,size,sha256Checksum")
CHUNK = 16 * 1024 * 1024


def upload(path):
    size = path.stat().st_size
    headers = {"Authorization": "Bearer " + refresh_token(),
               "Content-Type": "application/json",
               "X-Upload-Content-Type": "application/octet-stream",
               "X-Upload-Content-Length": str(size)}
    with open_request(Request(ENDPOINT, json.dumps({"name": path.name}).encode(), headers)) as response:
        url = response.headers["Location"]
    if urlsplit(url).scheme != "https" or urlsplit(url).hostname != "www.googleapis.com":
        raise ValueError("Invalid session")
    digest = hashlib.sha256()
    with path.open("rb") as source:
        offset = 0
        while data := source.read(CHUNK):
            digest.update(data)
            end = offset + len(data) - 1
            request = Request(url, data, {"Content-Type": "application/octet-stream",
                              "Content-Range": f"bytes {offset}-{end}/{size}"}, method="PUT")
            try:
                with open_request(request) as response:
                    result = json.load(response)
            except HTTPError as error:
                if error.code != 308 or error.headers.get("Range") != f"bytes=0-{end}":
                    raise
                error.close()
                offset = end + 1
                continue
            if end + 1 != size or int(result["size"]) != size or result["sha256Checksum"] != digest.hexdigest():
                raise DownloadError("Drive checksum or size mismatch")
            print("Drive size and SHA-256 verified", size, digest.hexdigest())
            return result["id"]
    raise DownloadError("Incomplete Drive upload")


if __name__ == "__main__":
    try:
        file_id = upload(Path(sys.argv[1]))
        encrypted = subprocess.check_output([
            "openssl", "pkeyutl", "-encrypt", "-pubin", "-inkey", sys.argv[2],
            "-pkeyopt", "rsa_padding_mode:oaep", "-pkeyopt", "rsa_oaep_md:sha256"
        ], input=file_id.encode())
        print("DRIVE_RECEIPT=" + base64.b64encode(encrypted).decode())
    except DownloadError as error:
        sys.exit(str(error))
    except HTTPError as error:
        body = error.read()
        reason = next((name for name in ("ACCESS_TOKEN_SCOPE_INSUFFICIENT", "insufficientPermissions",
                       "storageQuotaExceeded", "rateLimitExceeded", "authError", "accessNotConfigured")
                       if name.encode() in body), "unspecified")
        sys.exit(f"Drive HTTP {error.code} ({reason})")
    except Exception as error:
        sys.exit("Drive transfer failed: " + type(error).__name__)
