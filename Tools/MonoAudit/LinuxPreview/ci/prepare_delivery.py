"""Run locally with gh access to the private build and public delivery repositories."""
import argparse
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import urlsplit
from urllib.request import Request, build_opener
from urllib.error import HTTPError
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from download_drive import NoRedirect


def gh(*args):
    return subprocess.check_output(["gh", *args], text=True).strip()


def prepare(source, destination, tag):
    if not re.fullmatch(r"ipa-[0-9]+-[0-9]+", tag):
        sys.exit("Expected ipa-RUN_ID-ATTEMPT")
    if gh("repo", "view", source, "--json", "visibility", "--jq", ".visibility") != "PRIVATE":
        sys.exit("Expected private build repository")
    release = json.loads(gh("api", f"repos/{source}/releases/tags/{tag}"))
    name = "Schedule-Offline-unsigned.ipa"
    asset, = [item for item in release["assets"] if item["name"] == name]
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", asset["digest"] or "") or not asset["size"]:
        sys.exit("Missing release checksum or empty file")
    request = Request(f"https://api.github.com/repos/{source}/releases/assets/{int(asset['id'])}",
                      headers={"Authorization": "Bearer " + gh("auth", "token", "--hostname", "github.com"),
                               "Accept": "application/octet-stream"})
    try:
        with build_opener(NoRedirect()).open(request, timeout=30):
            sys.exit("Expected temporary GitHub release URL")
    except HTTPError as error:
        with error:
            if error.code != 302:
                sys.exit(f"Release API returned HTTP {error.code}")
            url = error.headers["Location"]
    parts = urlsplit(url)
    if parts.scheme != "https" or parts.netloc != "release-assets.githubusercontent.com":
        sys.exit("Invalid release host")
    subprocess.run(["gh", "secret", "set", "SCHEDULE_IPA_DOWNLOAD", "-R", destination],
                   input=url, text=True, check=True)
    Path(__file__).with_name("ipa.sha256").write_text(f"{asset['digest'][7:]}  {name}\n")
    print(name, asset["size"], asset["digest"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", help="Private owner/repo")
    parser.add_argument("destination", help="Delivery owner/repo")
    parser.add_argument("tag")
    prepare(**vars(parser.parse_args()))
