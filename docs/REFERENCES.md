# References and compatibility snapshot

Observed 2026-12-24 while preparing the handoff; pin current main at each implementation assignment and record exact commit + VERSION, use immutable revision during assignment. No upstream writes.

| Repo | Exact observed commit | Role |
|--|--|--|
| [Good.Games](https://github.com/phillipfisher/Good.Games/tree/34ac672aa7b868c189bfe1b737b92af9850ba011) | 34ac672aa7b868c189bfe1b737b92af9850ba011 | VERSION 1.0.0, portfolio and candidate icon |
| [Good.Frame](https://github.com/phillipfisher/Good.Frame/tree/2f61f638e66a8e4bbbbdfe72276a991fe6fa406a) | 2f61f638e66a8e4bbbbdfe72276a991fe6fa406a | 0.1.0-preview.1, runtime catalog rev 1 |
| [Good.Family](https://github.com/phillipfisher/Good.Family/tree/3caf60a833ccf658af8ab3b4313c099dc76c3818) | 3caf60a833ccf658af8ab3b4313c099dc76c3818 | 0.1.0-preview.1 client, not published |
| [GoodPixel](https://github.com/phillipfisher/GoodPixel/tree/7bace635367d54c20324adad34fe34c5a1a96c86) | 7bace635367d54c20324adad34fe34c5a1a96c86 | compatible MAUI/Skia baseline |
| Good.Sort | 827fe9a690a23ef8a007faf7959da332c22e3925 | initial .gitignore + LICENSE preserved |
| [Good.Sort.Content](https://github.com/phillipfisher/Good.Sort.Content/tree/6021b00d368e636a8d35e92f3d41011f2d76952c) | 6021b00d368e636a8d35e92f3d41011f2d76952c | authoritative content snapshot, pinned by eng/content.lock.json |

**Implementation pins, 2026-12-24:** Good.Games, Good.Frame, GoodPixel and Good.Sort.Content as above; Good.Family main moved to `cbc075ab4d3e8adb4c1aeffd64f58f691829deeb`. The Apple actions use Good.Games `c2b3e1bd7c2ed67c39a999ec02b15be7582741e2`. The packages in use and their source commits are in [packages/README.md](../packages/README.md).

Read Good.Games AGENTS/CLAUDE, charter, DEVELOPMENT, UI-STANDARDS, BRAND, ACCESSIBILITY, CONTENT-STANDARDS, FEEDBACK, FAMILY-INTEGRATION, PRIVACY, PUBLISHING, RELEASE-CHECKLIST, CHANGE-MANAGEMENT, GAME-BRIEFS, ROADMAP, CATALOG and catalog/games.json. Good.Frame QUICKSTART, FRAMEWORK, FAMILY-INTEGRATION, CATALOG, STATUS, actual catalog, SDK/package props, sample hosts, IGoodGame, Services, Shell, PlayerFolders, PlayerBadge and Frames. Good.Family REQUIREMENTS, ARCHITECTURE, CLIENT-CONTRACT, PLAYTIME, STATUS, actual Session/Contracts.cs, FamilyClient, package props. GoodPixel global.json, central package props and app project. Existing source signatures beat design prose.

Observed SDK 11.0.101 with latestFeature roll-forward, MAUI Controls 11.0.20, Good.Frame [0.1.0-preview.1] transitively Good.Family.Client [0.1.0-preview.1], SkiaSharp/SkiaSharp.Views.Maui.Controls 4.159.0, xunit.v3 4.0.4 Microsoft.Testing.Platform per upstream. Verify restorable exact SDK/packages/workloads; do not float to newest or downgrade blindly. net11.0 portable core; net11.0-android/API26 minimum, net11.0-ios/iOS15 minimum (iPadOS), net11.0-windows10.0.19041.0/Windows 10 1809 min unpackaged; conditional target per available host. No Mac Catalyst/web mandate.

No public packages observed. Build matching Good.Family/Core/Storage/Client then Good.Frame using eng/pack.sh or approved CI good-packages artifact. Controlled local packages/ feed, pin versions and SHA256/license provenance, never local sibling project reference for distribution. Add only reviewed matching package artifacts if needed, don't publish. No shipping bundle ID or candidate icon approval established; do not guess. Runtime good-sort planned entry exists. Good.Games registered title is not live release evidence. No direct upstream changes.

Content ownership: only explicit owner-authorized content-repo maintenance may change Good.Sort.Content. The game reads the exact locked commit, never automatically follows main.
