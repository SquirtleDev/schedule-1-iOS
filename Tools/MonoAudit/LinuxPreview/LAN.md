# Private LAN proof

Use a trusted Wi-Fi network with direct IPv4 connectivity between peers. The
session code controls admission. Gameplay packets are unencrypted. No port
forwarding, matchmaking, relay or Steam login is required.

1. Choose **Host LAN** on the home screen and continue a Main save. Wait for
   gameplay. The host can see the address and temporary code again on pause.
2. On the other device choose **Join LAN**, enter the host's local IPv4 address
   and ten-digit code, then join. Allow local network access on iOS.
3. Only the host saves the world. The client ID is stored in PlayerPrefs on
   each installation. Clearing preferences changes the ID. Use separate
   preference stores, including when testing two players on one computer.
4. For offline play leave hosting off. Cancel hosting on the home screen
   before choosing a single-player save.

## Integration

Use the existing private staging pipeline on a closed project. Run
`patch-load.sh` against the offline game assembly before staging the overlay
with `stage-v8.py`. The bridge and patched assembly must be updated together.
Start from the pre-LAN assembly when revising the hooks. Keep all generated
assemblies, Unity projects, saves and test logs outside Git.

The host uses the original StartGame path and Multipass Tugboat on UDP 38465.
LoadAsClient uses only the validated private address of the active guest
session. The server binds player data requests to the authenticated owner.
The session challenge travels in an existing FishNet broadcast so the client
does not depend on a new set of generated serializers.

## Two-editor test

Use separate private Unity project copies, isolated TVGS directories and
network addresses. Each test directory needs a .isolated marker. Only the
host gets a .resume marker and a disposable Main save. Use the existing
batch startup patch only for headless tests. Launch NewGameTest.Run with
PRIVATE_NEW_GAME=1, PRIVATE_LAN_TEST=host or guest, PRIVATE_LAN_IP set to
the host's private IPv4 address on the guest, and PRIVATE_LAN_SYNC pointing
to the same empty private directory for both processes.

The shared directory exchanges the session code, expected IDs and completion
flags. Never reuse its contents. Movement and avatar state are observed in
the game on the other peer. Require LAN TEST PASS in both Session.log files.
The test calls the session actions directly. It does not validate touchscreen
input, rendered poses or the iOS network permission prompt.
