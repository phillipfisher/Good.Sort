# Good Sort

**Good games. No ads. No strings attached.**

A gentle, offline-first sorting puzzle collection for little hands and grown-up minds. Turn a jumble of colorful things into something satisfying. Pick a mode, play at your pace, stop whenever you like.

This repository is a **complete design and implementation handoff**, not a runnable mobile game. The owner delegated in-game design choices. Claude Code will implement the app against these contracts; the Python tooling is solely the authoring/validation oracle.

| Mode | What you're sorting |
|---|---|
| Color Sort | Move one colorful bead at a time into matching stacks |
| Shelf Sort | Organize cute everyday objects into matching cubbies |
| Shape Sort | Put any visible shape into its matching outline |
| Liquid Sort | Pour whole matching runs into jars |
| Mixed Sort | Find the right combination of color and shape goals |

All five modes and Beginner, Easy, Medium, Hard, Expert are available without unlocks. Fifty actual bundled starter puzzles, a reusable Toy Box theme, original shelf art, three frame rewards and reproducible generated puzzles are supplied. No ads, purchase, timers, streaks, lives, internet requirements, tracking or professional tools.

## Start here

1. [START-CLAUDE.md](START-CLAUDE.md) — initial implementation task
2. [AGENTS.md](AGENTS.md) and [CLAUDE.md](CLAUDE.md)
3. [Product](docs/PRODUCT.md), [rules](docs/RULES.md), [UX](docs/UX.md)
4. [Architecture](docs/ARCHITECTURE.md), [Family](docs/FAMILY.md), [formats](docs/FORMATS.md), [save/recovery](docs/SAVES.md), [generation/solver](docs/GENERATION.md)
5. [Implementation phases](docs/IMPLEMENTATION.md), [acceptance](docs/ACCEPTANCE.md), [references](docs/REFERENCES.md), [status](docs/STATUS.md), [decisions](docs/DECISIONS.md), [privacy and release](docs/RELEASE.md)

## Real content and tooling

- [content/](content/README.md): five `.goodsort` packages, one `.goodsorttheme`, catalog, editable theme source.
- [schemas/](schemas/README.md): normative JSON Schema 2020-12 for all serialized JSON contracts, plus semantic checks.
- [tests/fixtures/](tests/fixtures/README.md): 25 generator golden vectors, three synthetic state examples, five intentionally invalid data/archive samples.
- [design/](design/README.md): original sprites, frames, art preview, exact puzzle previews, upstream candidate icon.
- [appstore/LISTING.md](appstore/LISTING.md): candidate metadata only.

From repo root, Python 3.11+:
```sh
python -m pip install -r tools/requirements.txt
python tools/content.py
python -m unittest discover -s tests -v
```
Rebuild authoring outputs via content README. Do not use Python as a runtime dependency.

License: preserve the existing repository LICENSE. No store or package publication is authorized by this handoff.
