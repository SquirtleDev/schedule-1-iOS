"""Pin a public device release and checksum before triggering delivery."""
import json
from pathlib import Path
import re
import subprocess
import sys

if __name__ == "__main__":
    if len(sys.argv) != 2 or not re.fullmatch(r"ipa-[0-9]+-[0-9]+", sys.argv[1]):
        sys.exit("Expected ipa-RUN_ID-ATTEMPT")
    tag = sys.argv[1]
    endpoint = f"repos/heyskylo/schedule-1-ios-build/releases/tags/{tag}"
    release = json.loads(subprocess.check_output(["gh", "api", endpoint]))
    name = "Schedule-Offline-unsigned.ipa"
    asset, = [item for item in release["assets"] if item["name"] == name]
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", asset["digest"] or "") or not asset["size"]:
        sys.exit("Missing release checksum or empty file")
    Path(__file__).with_name("ipa.sha256").write_text(f"{asset['digest'][7:]}  {name}\n")
    Path(__file__).with_name("ipa.tag").write_text(tag + "\n")
