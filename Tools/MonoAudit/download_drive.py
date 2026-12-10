"""Download a private Drive binary using OAuth refresh credentials from the environment."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys
import tempfile
from urllib.error import HTTPError, URLError
from urllib.parse import quote, urlencode
from urllib.request import HTTPRedirectHandler, Request, build_opener

TOKEN_URL = "https://oauth2.googleapis.com/token"
DRIVE_URL = "https://www.googleapis.com/drive/v3/files/"
OAUTH_FIELDS = {
    "client_id": "GOOGLE_CLIENT_ID",
    "client_secret": "GOOGLE_CLIENT_SECRET",
    "refresh_token": "GOOGLE_REFRESH_TOKEN",
}
OAUTH_ERRORS = {
    "invalid_client", "invalid_grant", "invalid_request", "invalid_scope",
    "unauthorized_client", "unsupported_grant_type",
}


class DownloadError(Exception):
    pass


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, request, fp, code, msg, headers, newurl):
        return None


def open_request(request):
    return build_opener(NoRedirect()).open(request, timeout=60)


def refresh_token():
    missing = [name for name in OAUTH_FIELDS.values() if not os.environ.get(name)]
    if missing:
        raise DownloadError("Missing OAuth bindings: " + ", ".join(missing))
    form = {"grant_type": "refresh_token"}
    form.update({field: os.environ[name] for field, name in OAUTH_FIELDS.items()})
    try:
        with open_request(Request(TOKEN_URL, data=urlencode(form).encode("ascii"))) as response:
            access_token = json.load(response).get("access_token")
    except HTTPError as error:
        with error:
            try:
                code = json.load(error).get("error")
            except (ValueError, OSError):
                code = None
        label = code if code in OAUTH_ERRORS else "unclassified_error"
        raise DownloadError(f"Google OAuth token exchange returned HTTP {error.code} {label}.") from None
    if not isinstance(access_token, str) or not access_token:
        raise DownloadError("Google OAuth response did not include an access token.")
    return access_token


def download(file_id, destination):
    destination = destination.absolute()
    if destination.exists() or destination.is_symlink():
        raise DownloadError("The download destination must be new.")
    token = refresh_token()
    url = DRIVE_URL + quote(file_id, safe="")
    headers = {"Authorization": "Bearer " + token}
    with open_request(Request(url + "?fields=size,md5Checksum", headers=headers)) as response:
        metadata = json.load(response)
    size = int(metadata["size"])
    expected_md5 = metadata["md5Checksum"].lower()
    if shutil.disk_usage(destination.parent).free < size:
        raise DownloadError("Insufficient free space for the Drive download.")
    md5 = hashlib.md5(usedforsecurity=False)
    sha256 = hashlib.sha256()
    count = 0
    with tempfile.TemporaryDirectory(prefix=".drive-mono-", dir=destination.parent) as directory:
        partial = Path(directory) / "partial"
        with open_request(Request(url + "?alt=media", headers=headers)) as response, partial.open("xb") as output:
            while chunk := response.read(1024 * 1024):
                count += len(chunk)
                if count > size:
                    raise DownloadError("Drive transfer exceeded its declared size.")
                md5.update(chunk)
                sha256.update(chunk)
                output.write(chunk)
        if count != size or md5.hexdigest() != expected_md5:
            raise DownloadError("Drive transfer failed the size or MD5 check.")
        # Hard-link publication will fail if another process already published the destination.
        partial.chmod(0o600)
        os.link(partial, destination)
    return {"bytes": count, "sha256": sha256.hexdigest(), "driveMd5Verified": True}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("file_id")
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(download(args.file_id, args.destination)))
    except HTTPError as error:
        print(f"Google Drive request returned HTTP {error.code}.", file=sys.stderr)
        return 1
    except DownloadError as error:
        print(error, file=sys.stderr)
        return 1
    except (URLError, OSError, ValueError, KeyError, TypeError):
        print("Download failed while connecting, reading metadata or writing the destination.",
              file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
