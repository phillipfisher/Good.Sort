# Status — 2026-12-25

The complete version 1 is implemented and runs on Windows, Android and iOS simulators. Build 1.0.0 (1.1) is on TestFlight. **It is not released, and not certified for release.** Nothing was submitted for review.

## Phases
| Phase | State |
|---|---|
| 1 Core, 2 storage and content | Done, tested |
| 3 Shell and UI, 4 all modes | Done, tested on Windows, an Android emulator and iOS simulators |
| 5 Devices and quality | Partly: see the open list. No physical device was used |
| 6 Release preparation | Apple actions work, see [APPLE-RELEASE.md](APPLE-RELEASE.md). What needs the owner is in [READINESS.md](../appstore/READINESS.md) |

## Automated evidence
Windows 11, .NET SDK 11.0.101, MAUI 11.0.20, SkiaSharp 4.159.0.
- `dotnet test`: 268 tests, 0 failed; 2 are opt-in (writing saves, drawing pictures) and were each also run and passed or inspected. They cover all 25 generator vectors, all 50 starter proofs, seeds for all 25 combinations, random legal play, hints, saves with injected faults, unsafe ZIP and JSON input, separate players, blocking, time running out during a move, and moving saves to Good Family.
- 14 saves written by the C# code pass the Python reference (`tools/check_states.py`). Python app tests, content validator (50 puzzles, 6 packs) and content tests pass.
- CI run 51737119067: tests on Ubuntu and Windows, and the Android, Windows and iOS simulator release builds are all green.
- TestFlight run 51722843698, source `b81ad98`: signed, checked and uploaded; Apple's processing state is VALID. App ID 6851857834, bundle ID `com.phillipfisher.goodsort`.
- Metadata preview 51713709118: found the app and its editable version 1.0. Nothing was applied.

## Seen in the running app
**Android 17 emulator image (Medium Phone, x86-64, headless), debug and release builds**
- Starter puzzles solved through the real UI in Shape, Shelf, Liquid and Mixed; Color, Shape and Mixed also opened at Expert or Medium.
- Drag with a refused target and its reason, tap, put back, hint, undo, redo, replace question, first help, next puzzle.
- First Sort frame offered once after the first puzzle, used and shown on the player badge. The next frame came with the third mode.
- Airplane mode: start, play and saved progress. The release manifest has no internet permission. It has only the Good Family permission and the biometric permissions of the shared library.
- Force stop during a puzzle: Continue shows the same board.
- Light and dark, 200 % text, landscape, a 1600×2560 tablet size, Little Hands, keyboard focus and keyboard selection.
**Windows**
- Color solved by UI Automation with the names that Narrator gets, including undo, redo, hint and the frame. Process killed during a puzzle, then continued. Generated Shelf puzzle, settings and About. The screen could not be captured, so the look on Windows was **not** seen.

**iOS 27.2 simulators, release build, driven by Screenshot Maker**
- iPhone 17 Pro Max and iPad Air 13-inch M4 (run 51737118839, both green): a puzzle opened and partly played in Color, Shelf, Shape, Liquid and Mixed, one Mixed puzzle solved, first help, replace question and frame offer. Portrait and light appearance only.
- On the iPad the boards and texts are small for the screen, with much empty space.

Pictures of the real app are in `docs/screenshots`.

## Measured
Release build, same emulator, software-hosted on a 20-core PC. These are not device results.
- Cold start to first drawn screen: 1.28 s, 1.03 s, 1.08 s.
- Playing Expert Color: median frame 21 ms, 95 % under 40 ms, 17 % janky, memory 136 MB PSS. This misses 60 frames per second and must be measured on a phone.
- Signed APK 35 MB. Not measured: time from touch to feedback, time to write a save.

## Found and fixed while running
- Haptics crashed on Android without the vibration permission. They now use the window's own feedback and need none. Whether they feel right needs a phone.
- iOS release builds rewrote the PNGs (a .NET 11 default). The hash check then refused them, so Shelf Sort had no objects and there were no frames. Switched off; CI and the release compare the packaged files with the reviewed ones.
- Mode tiles overlapped or had no size; sheets filled the screen; large text was cut off; keyboard focus was invisible on ordinary buttons.

## Open
- iPhone and iPad: a physical device, VoiceOver, rotation, dark appearance, large text, Little Hands. Better use of the iPad screen.
- Physical Android phone and Windows by eye; TalkBack and Narrator by ear.
- Signed test with the real Good Family app: PIN, time limits, blocking and background use across two apps. Only the client library was tested.
- Rotation or a second finger during a drag; other apps' music continuing.
- Good Family store restored on a real device; full disk on a real device.
- Owner: icon approval (the current icon is a striped development icon), Android and Windows IDs and signing, store texts and screenshots.

# History

### Initial verified authoring evidence (before the repository split)
- Python jsonschema 4.26.0, referencing 0.37.0, Pillow 13.0.0 available locally; `python tools/build_schemas.py`, `python tools/content.py --build`, `python tools/build_fixtures.py`, `python tools/build_art.py`, `python tools/render_boards.py` written and run.
- `python tools/content.py`: six packs, 50 authored puzzles (two per five difficulties per five modes) plus theme; catalog and inner hashes, structure/semantic checks, all 50 constructive witnesses replay successfully. Sprite/frame manifests and PNG dimensions/alpha/hash verified.
- `python -m unittest discover -s tests -v`: 14 tests passed (strict JSON, schemas, packs, art, mode edges, inventory, seed sweep, 25 exact generated vectors, state/invalid fixtures, invalid ZIP, malformed proof/move, wrong owner).
- Additional one-time stress via generate/verify_puzzle loop: 100 seeds (1..100) for each of 25 mode/tier combinations, **2,500 generated puzzle witnesses validated** with no exception. No claim these are minimum solutions or rigorously calibrated difficulty.
- Actual shelf sprite/frame contact sheet and five puzzle previews visually reviewed; previews are inspection aids, not runtime UI. Runtime contrast, hit targets, actual play feel, all signed physical-device cases remain unverified. Reference generator includes simple constructive scrambles rather than optimum difficulty search; hint runtime solver remains to implement.
- Upstream reference commits observed in REFERENCES.md; good-sort exists in Good.Frame roster; Good.Games icon candidate only, no adoption approval or verified shipping IDs/signing. No upstream edits, no app or NuGet package submission. Workflow added for future CI (no CI result claimed).

### Content repository migration
- Owner created Good.Sort.Content. All 50 puzzles, six package files, original artwork/frame PNGs, manifests, eight content schemas, generator vectors and authoring tools relocated to the dedicated authoritative repo without changing original puzzle/archive bytes. Exact Content commit is pinned in eng/content.lock.json; app no longer carries duplicate content.
- Content repository local validation and 12 content tests passed. App state suite (5 tests) passed against the byte-for-byte verified Content scratch snapshot, including embedded puzzle equality and resource staging. Strict Git HEAD/clean checkout verification is enforced by the build-time staging script and CI; the scratch test used the explicit unversioned development-only option and verified locked manifests/hashes. No actual GitHub Actions or runtime app result claimed.
- Existing game app icon, save schema and state examples remain here. Build-time pin locks Content manifest digests; installed gameplay remains offline with embedded content.
