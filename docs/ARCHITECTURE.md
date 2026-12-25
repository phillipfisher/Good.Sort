# C# implementation architecture (not yet implemented)

Prefer simple concrete types, pure deterministic state/commands, app services at boundary. Verify exact actual .NET/MAUI/Skia versions against upstream before scaffolding. The Python reference tools are CI/authoring only, not product code. Portable tests independent of MAUI workloads.

```
Good.Sort.slnx
global.json / Directory.Build.props / Directory.Packages.props / NuGet.config
src/Good.Sort.Core/       # net11.0; Puzzle, Container, Kind, Move, RuleEngine, Generator, Solver, Session
src/Good.Sort.Storage/    # strict DTO parsing, package loader, immutable catalog, state transactions
src/Good.Sort.Rendering/  # net11.0 Skia render primitives, geometry, board layout/hit testing
src/Good.Sort.App/        # MAUI pages, bindings, accessibility views, Good.Frame, platform lifecycle
tests/Good.Sort.Tests/    # portable xUnit v3 rules/generator/persistence/contracts/renderer tests
tests/fixtures/           # actual golden data, negative samples
eng/content.lock.json     # immutable Good.Sort.Content source revision and manifest hash lock
content/                  # instructions for build-time staging (not duplicate packs)
obj/good-sort-content/    # transient verified resources; embed at Resources/Raw/GoodSortContent
design/                   # app icon and references to Content artwork/previews
packages/                 # verified compatible local nupkgs if upstream unpublished
eng/                      # portable build/pack validation helpers as needed
```

Dependencies acyclic: Core independent; Storage -> Core; Rendering -> Core; App -> all plus Good.Frame; tests reference portable projects. No app dependency in core, no gameplay in Family. Use central version props and exact NuGet package versions. Don't build distributed packages from sibling local paths. For content parsing System.Text.Json strict DTOs with required members, reject duplicate fields & unknowns, numeric/string/array limits and semantic validation; optionally offline schema validator approved compatible. Never accept silent defaults in malformed player state. No external services or DB. Content repo is a developer/CI source only: exact commit lock, reproducible stage via tools/content_source.py, static assets in packaged app; no Git/Python/network at runtime.

UI owns active immutable board revision, session generation token, selection and commands, dispatches one pending committing transaction at a time. Core computes proposed next model or no-op; Storage writes snapshot safely; only after durable acknowledgement activate new model, history, receipt, frame eligibility and UI completion. Logic can render brief pending animation from immutable proposal but can't start next command until commit. Clear selection/cancel on pointer cancel, background, resize, blocked, new session, or obsolete revision. Model remains if save fails for retry. Hint worker and generator bounded and cancelable, immutable snapshots only; results discarded if same player/attempt/board revision no longer active. A generator's data only committed with new session and nextSeed. No long UI freezes; asynchronous Zip read, parsing and proof checking, state writer worker. Use bounded one-writer queue, no older revision replacing newer.

Use SkiaSharp for board primitives, shapes, icon/sprite rendering, arrows/highlights, liquid segments, clip/transform. MAUI semantic overlay / native controls for hit targets/accessibility, not a separate interactive game engine. One layout function yields geometry for drawing and pointer/semantics; never derive logical state from animation. Render logical board positions not sampled physics; frame animation is purely presentation. Animated movement runs after logical commit (or pending ghost), final visual matches model. Resize relays layout, not data; no resizing saved objects. Dispose managed/native bitmaps and paint, decode sprite resources once in capped cache (~8 MiB), no per-frame allocation or continuous loop when idle. Adaptive animation while performance limited, never discard committed inputs. No background rendering timers. Theme light/dark reload palette safely. Test rendering with deterministic reference screenshots but avoid pixel-perfect requirement across devices/fonts; verify actual visual identity, symbol clarity and hit regions.

Performance goals, not promises: cold menu usable <2 s on representative modern phone after shell, tap response immediate visual <50 ms p95, save durable <200 ms typical small board on actual phone (show pending/retry, no input drop), generator <350 ms typical (bounded retry and cancel), responsive 60 fps animations or adapt lower, <64 MiB game-specific active working memory excluding OS/runtime, no CPU animation on idle. Profile with real oldest supported target and expert boards, record device/version, disk latency and worst-case. No assumption that emulator performance means device readiness. Family access gate supersedes all game input.

Tests: pure rule command/property tests; goldens for all 25 generator vectors, proof verify 50 starters; cross-language strict JSON and malformed ZIP cases; corruption/atomic writer simulation with injected filesystem and process stops, history compaction, receipts; deterministic layouts/hit transforms; actual signed Good.Frame integration and screen reader/manual device QA. See ACCEPTANCE.md.
