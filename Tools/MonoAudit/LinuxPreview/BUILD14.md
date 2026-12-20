# Schedule I offline iOS 0.4.7.8, build 14

## Why the loader stayed open

The iPhone14,7 log pasted into the conversation shows a **Tutorial** reload from SaveGame_4/TutorialProgress. The backup of the 0.4.7.5 slot succeeded. The offline network initialized, the local player spawned, the host requested its record before the player list was ready, and all 19 requests finished. The loader kept waiting from 23:07:45.494 through 23:09:51.887. During that interval the process footprint moved from about 2,083 to 2,097 MB. This run shows a stalled handoff. The separately reported 2,979 MB Main activation and low-memory warning need a separate device trace to establish why that run stopped.

In the private ScheduleOne.Game assembly the early branch of PlayerManager.TryGetPlayerData started an iterator. Its generated MoveNext yielded WaitUntil(_playersDataLoaded), cleared the iterator state and returned false. It never invoked the existing Ready function. Late requests called Ready directly. The host therefore sent neither a success nor a missing-player response to early requests, leaving Player.Local.PlayerLoaded false. The repair resumes the same Ready function exactly once. It leaves the player-ready condition, new-player fallback, save contents and load-complete events intact.

## Files changed for this pass

All paths are relative to Tools/MonoAudit/LinuxPreview. Private assembly and scene outputs are staged outside Git.

| File | Change |
| --- | --- |
| PatchRecovery.cs | Applies the missing continuation, guards registry ownership and delivery vehicle parking, selects the local save branch and iPhone platform, retries empty panel entry after population, keeps dust culling active across missing cameras, matches probe texture formats, checks texture lifetimes and guards repeat NPC relationship initialization. |
| patch-load.sh | Builds and applies the additional assembly pass after the earlier loading bridge. |
| LoadBridge.cs | Supplies the runtime reflection format to the game plugin. |
| WorldLoading.cs | Uses at most 35% URP scale and mip level 3 or coarser while loading. Logs player readiness, reclaims unused assets after data callbacks and before restoring textures, and uses an unscaled final delay. The existing pre-load sweep, five-millisecond request batches and snapshot/restore remain in place. |
| DeviceLifetime.cs | Tracks persistent component owners and rejects a matching duplicate group before normal Awake. Keeps groups with missing owners. |
| WorldScenePreparation.cs | Adds the guards to selected scene objects during iOS export, reparents the dedicated Curvy pool root, and corrects eligible collider-only leaves. |
| repair-generators.py | Checks the exported Tutorial YAML for redundant generator copies with matching IDs, component configurations, local transforms and equivalent parent transforms. Keeps one active instance per pair with its original save ID. |
| install-ios-overlay.sh, stage-world-ios.sh, stage-v8.py | Include the new scripts in private staging. |
| WorldIOSBuild.cs, package-world.py | Set and validate build 14 while retaining 0.4.7.8. |
| RecoveryCheck.cs | Runs the generated iterator with a simulated disk lookup in an in-memory copy. |
| BatchFrameWait.cs | Avoids an X11 native cursor crash in the batch test assembly only. |
| NewGameTest.cs | Adds a headless existing-save test with readiness and return-to-menu checks. |
| BUILD14.md | Records evidence, scope and limitations. |

## Validation and memory

The callback test failed on build 13 with zero responses. All four combinations of early/late and found/missing passed on the patched assembly. Unity's Linux batch editor ran under a null graphics device with isolated save folders. The preview substitutes frame waits and skips native cursor creation. These substitutions are excluded from the iOS player. It uses Tugboat locally whereas the release player selects Yak. No iPhone, simulator or original slot 4 files were available.

The new tutorial run reached an active objective, saved Player.json and Quests.json and returned to Menu. A separate Continue run loaded that slot. It reproduced the early request, sent the player data, completed 19 requests, restored the profile, reached game ready, found the active quest and returned to Menu. Four duplicate GUID warnings in the new tutorial run came from TrashGenerator.Start. After the scene fix the reload reported zero GUID warnings, empty-panel warnings, dust camera warnings or graphics restore mismatches.

| Linux editor measurement in MiB | Before transition | After menu sweep | Tutorial activation | After callbacks | After world sweep | Game ready |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| New tutorial, Unity allocated | 1205 | 1072 | 2777 | 2805 | 2773 | 2772 |
| Tutorial reload, Unity allocated | 1205 | 1071 | 2773 | 2800 | 2769 | 2768 |
| Tutorial reload, Unity reserved | 1783 | 1806 | 3526 | 3518 | 3518 | 3518 |

The reload's post-callback sweep recovered 31 MiB of Unity allocations. Reserved memory stayed flat. These samples do not measure an iPhone footprint reduction or compare identical device runs. Build 13's uncompressed asset report was 79.1% textures, 12.9% meshes and 3.0% sounds. At Tutorial activation the phone reported 457 of 463 MB of texture memory outside streaming. A streaming budget alone cannot cap that memory. The BC6H request was a 16-pixel reflection cubemap copied from a floating-point staging array. Both targets must agree for CopyTexture. Retaining HDR precision there costs little compared with scene assets.

The game loads one linked scene using LoadSceneAsync, activates network objects and spawns the player, then drains ordered save requests including property and NPC data. The load queue already yields between batches. Scene activation, registration and a single expensive request are still indivisible. No region splitting or NPC despawning was introduced. The original cross-region rule remains. Distinct live owners of the same GUID retain the game's explicit replacement behavior and warning. Device settings still apply after selecting the shared non-SteamDeck defaults. The game retains its offline lobby mock and original TempPlayer folder and version-based backup rule.

## Main and backup tests

* Main, new offline game with tutorial skipped. The server and network initialized, a local player spawned and 30 requests completed. The profile was restored at frame 909. The test completed character creation, exercised the phone, requested a save, returned to Menu and exited successfully. Unity allocated 1,204 MiB before transition, 1,072 after the first sweep, 5,111 at activation, 4,816 after data callbacks, 4,763 after the second sweep and 4,761 at game ready. Reserved memory remained 5,840 MiB through that second sweep. The editor reported 1,566 unused assets totaling 3.3 MB during that sweep. The full 53 MiB allocation decrease cannot be attributed solely to those assets.
* Backup test. An isolated copy of the test Tutorial save with version metadata set to 0.4.7.5 triggered an automatic ZIP backup. The archive passed unzip integrity testing. The loader completed 19 requests, reached readiness at frame 744 with the tutorial objective and returned to Menu. This exercises the version check but cannot establish compatibility with every historical save.
* The Linux runs had no observed null parking exit, empty selectable, missing dust camera or settings mismatch messages in the final Main and upgrade tests. This is limited evidence. These runs did not drive a vehicle, validate parking, walk the map, check collisions in motion, restore a backup over a live slot, test a physical controller, or check repeated full cycles in one process.

## Outstanding warnings and risks

* Main recorded seven GUID replacements at NPC.Start. Nonempty BakedGUID values in the staged Main scene were unique. The runtime identities of both parties are still unresolved. Changing NPC IDs without a save migration could orphan records. Fourteen NPC region warnings remain. The game still removes incompatible links from its runtime graph.
* Before the iOS build processing step the editor reported 20 Main and 118 Tutorial negative box warnings, duplicate persistent instances and one Tutorial root persistence warning. Scene processing only touches eligible objects and requires a device retest. No blanket transform changes were made.
* Other Main warnings included five invalid product affinities, four failed path searches, missing host data and generic saveables on a fresh slot, an animator without a controller and empty avatar IDs. Tutorial also reported unsupported terrain mesh colliders, a door missing from the building list and a repeated clothing assignment. Shared warnings include offline lobby fallback, rain audio without a clip or filter, a missing escape glyph and an editor fog asset name mismatch.
* The null graphics backend reported missing CSMain kernels and invalid kernel indices in compute-dependent effects. Main logged three missing kernel and 754 invalid index exceptions. Rendering, HDR format support, missing shaders, dust, touch navigation, GPU memory, frame pacing and visual quality need a Metal device run. The first headless test crashed in native cursor setup. Only the test adapter bypasses that call.
* Retest the original slot, a fresh Main slot and repeated transitions on iPhone. Check the device log for player data delivery, completion of load callbacks, world sweep, profile restoration, game ready and any surviving duplicate owners. Compare process footprint at these points and collect the iOS termination report if the process exits.

## Export findings

The iOS build processor installed 13 lifetime guards in each of Menu, Main and Tutorial. The processor corrected zero boxes. It retained 21 mirrored boxes in Main and 546 in Tutorial, including inactive objects. Those totals count mirrored transforms, not runtime warnings. No collider warning is claimed resolved.

Main produced 20 warning occurrences at 18 distinct hierarchy paths in the editor. The following counts are from that run, independently of the earlier 19-warning report.

| Location | Warning occurrences |
| --- | ---: |
| Hyland Medical locker Door_L | 1 |
| Pickup SideStep (1) on Mick's car, two decorative vehicles and dealership pickup | 4 |
| Billy parking, construction parking and Mick's house parking ExitPoint | 4 |
| Downtown boutique InnerFloor and InnerRoof | 3 |
| Westville basketball hoop Base and Board | 2 |
| Westville house Colliders/Cube and siblings 1 to 3 | 4 |
| Westville house Door_Outside_A4 and sibling 1 | 2 |

## Delivered package

Unity iOS export succeeded. Generated IL2CPP code includes both calls to the existing Ready function. GitHub Actions run 50426400344 compiled and linked ARM64, packaged and verified Schedule-I-Build-14-unsigned.ipa, then uploaded it to My Drive. The remote size and SHA-256 matched the package. Signing is still required for installation.

* Size in bytes — 1,722,346,905
* SHA-256 — c98a18202aa2d93b1daafa9e4adc2ceed7c4404fefe11f37717b38a781f98f10
