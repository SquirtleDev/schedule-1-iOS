# Device build and delivery

1. In the build repository, create release `offline-v6` with `Schedule-Offline-Xcode.zip` containing the Xcode folder. Commit its shasum file named `Schedule-Offline-Xcode.zip.sha256` at the repository root and copy `private-ipa.yml` to `.github/workflows/ipa.yml`. Dispatch the workflow. It verifies the archive, compiles for a physical device, checks ARM64 and scene files and publishes the unsigned IPA to that repository.
2. Run `python3 prepare_delivery.py ipa-RUN_ID-ATTEMPT` locally to pin the release tag and checksum. Keep Google OAuth credentials in the delivery repository’s Actions secrets. Authorize https://www.googleapis.com/auth/drive.file in addition to the existing read scope and refresh the Actions secret GOOGLE_REFRESH_TOKEN after consent. Do not commit credentials, URLs or binaries.
3. Generate an RSA key pair locally and put only its public PEM in `receipt.pem`. Push `ipa.tag` with a new `ipa.sha256` (sha256sum format) on the configured branch. For the same IPA, push the new public key alone to trigger a fresh delivery. Review the actor and repository guard in the Drive workflow before reusing elsewhere.
4. The delivery job checks the bytes, creates a new file without changing sharing permissions and compares Drive size and SHA-256. Decode the base64 receipt and decrypt with the matching private key using RSA OAEP with SHA-256 to obtain the Drive file ID. A rerun creates another file.

The IPA requires Apple signing and provisioning before installation. Verify the app on hardware using the [offline checks](../OFFLINE_CHECKS.md).

For an independent check, run `python3 check_ipa.py Schedule-Offline-Xcode.zip Schedule-Offline-unsigned.ipa 9` with Python 3.11 or later. This checks the build number, IPA CRCs and the names and hashes of every Unity data file.

After the Mac job succeeds, the public release includes a version-only JSON file taken from the packaged app. The publisher on main checks successful Mac runs hourly and can also be dispatched immediately. The build repository has no token for writing the source repository. The publisher validates all four version components and never rolls back the manifest.
