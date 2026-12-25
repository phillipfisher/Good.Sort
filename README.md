# Good Sort

**Good games. No ads. No strings attached.**

A gentle, offline-first sorting puzzle collection for little hands and grown-up minds. Turn a jumble of colorful things into something satisfying. Pick a mode, play at your pace, stop whenever you like.

The game is implemented in C# with .NET MAUI and SkiaSharp and runs as a **development build**. It is not released: see [status](docs/STATUS.md) for what was tested and what is still open. The Python tooling only checks and stages content while building.

<img src="docs/screenshots/modes.png" height="420" alt="The five modes"> <img src="docs/screenshots/shelf.png" height="420" alt="Shelf Sort with a selected apple"> <img src="docs/screenshots/mixed.png" height="420" alt="Mixed Sort">

| Mode | What you're sorting |
|---|---|
| Color Sort | Move one colorful bead at a time into matching stacks |
| Shelf Sort | Organize cute everyday objects into matching cubbies |
| Shape Sort | Put any visible shape into its matching outline |
| Liquid Sort | Pour whole matching runs into jars |
| Mixed Sort | Find the right combination of color and shape goals |

All five modes and Beginner, Easy, Medium, Hard, Expert are available without unlocks. Fifty actual starter puzzles, a reusable Toy Box theme, original shelf art, three frame rewards and reproducible generated puzzles are supplied by the dedicated Good.Sort.Content repository and bundled at build time. No ads, purchase, timers, streaks, lives, internet requirements, tracking or professional tools.

## Start here

1. [START-CLAUDE.md](START-CLAUDE.md) — initial implementation task
2. [AGENTS.md](AGENTS.md) and [CLAUDE.md](CLAUDE.md)
3. [Product](docs/PRODUCT.md), [rules](docs/RULES.md), [UX](docs/UX.md)
4. [Architecture](docs/ARCHITECTURE.md), [Family](docs/FAMILY.md), [formats](docs/FORMATS.md), [save/recovery](docs/SAVES.md), [generation/solver](docs/GENERATION.md)
5. [Implementation phases](docs/IMPLEMENTATION.md), [acceptance](docs/ACCEPTANCE.md), [references](docs/REFERENCES.md), [status](docs/STATUS.md), [decisions](docs/DECISIONS.md), [privacy and release](docs/RELEASE.md)

## Code

| Project | Content |
|---|---|
| `src/Good.Sort.Core` | Rules, generator, hints, sessions, progress. No dependencies. |
| `src/Good.Sort.Storage` | Strict JSON and ZIP reading, content, crash-safe saves |
| `src/Good.Sort.Host` | Opening, closing and moving saves with Good Family |
| `src/Good.Sort.Rendering` | Board layout, input and drawing with SkiaSharp |
| `src/Good.Sort.App` | The MAUI app |

How to build and test: [docs/BUILD.md](docs/BUILD.md).

## Real content and tooling

- [Good.Sort.Content](https://github.com/phillipfisher/Good.Sort.Content): authoritative five `.goodsort` packages, one `.goodsorttheme`, catalog, schema/authoring tools, 25 generator vectors, original sprites/frames and proof previews.
- [content/](content/README.md): pinned build-time content acquisition and staging (no runtime download).
- [schemas/](schemas/README.md): app-owned player-state schema, references to pinned Content schemas.
- [tests/fixtures/](tests/fixtures/README.md): three valid synthetic save examples and three intentionally invalid state examples.
- [design/](design/README.md): upstream candidate app icon and routing to Content art.
- [appstore/LISTING.md](appstore/LISTING.md): candidate metadata only.

Follow [content/README.md](content/README.md) to acquire the locked Content commit, validate/stage its immutable data, and then run the app-state tests. Good.Sort.Content owns content generation. Do not use Python or Git as a runtime dependency.

License: preserve the existing repository LICENSE. No store or package publication is authorized by this handoff.
