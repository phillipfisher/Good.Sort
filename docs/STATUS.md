# Status — 2026-12-24, design handoff

Good Sort is not implemented or released. This commit supplies the agreed product decisions, complete version-1 data contracts, concrete original bundled content and authoring toolchain, implementation prompt and acceptance plan. No actual MAUI project or signed builds in this handoff.

## Initial verified authoring evidence (before the repository split)
- Python jsonschema 4.26.0, referencing 0.37.0, Pillow 13.0.0 available locally; `python tools/build_schemas.py`, `python tools/content.py --build`, `python tools/build_fixtures.py`, `python tools/build_art.py`, `python tools/render_boards.py` written and run.
- `python tools/content.py`: six packs, 50 authored puzzles (two per five difficulties per five modes) plus theme; catalog and inner hashes, structure/semantic checks, all 50 constructive witnesses replay successfully. Sprite/frame manifests and PNG dimensions/alpha/hash verified.
- `python -m unittest discover -s tests -v`: 14 tests passed (strict JSON, schemas, packs, art, mode edges, inventory, seed sweep, 25 exact generated vectors, state/invalid fixtures, invalid ZIP, malformed proof/move, wrong owner).
- Additional one-time stress via generate/verify_puzzle loop: 100 seeds (1..100) for each of 25 mode/tier combinations, **2,500 generated puzzle witnesses validated** with no exception. No claim these are minimum solutions or rigorously calibrated difficulty.
- Actual shelf sprite/frame contact sheet and five puzzle previews visually reviewed; previews are inspection aids, not runtime UI. Runtime contrast, hit targets, actual play feel, all signed physical-device cases remain unverified. Reference generator includes simple constructive scrambles rather than optimum difficulty search; hint runtime solver remains to implement.
- Upstream reference commits observed in REFERENCES.md; good-sort exists in Good.Frame roster; Good.Games icon candidate only, no adoption approval or verified shipping IDs/signing. No upstream edits, no app or NuGet package submission. Workflow added for future CI (no CI result claimed).

## Content repository migration
- Owner created Good.Sort.Content. All 50 puzzles, six package files, original artwork/frame PNGs, manifests, eight content schemas, generator vectors and authoring tools relocated to the dedicated authoritative repo without changing original puzzle/archive bytes. Exact Content commit is pinned in eng/content.lock.json; app no longer carries duplicate content.
- Content repository local validation and 12 content tests passed. App state suite (5 tests) passed against the byte-for-byte verified Content scratch snapshot, including embedded puzzle equality and resource staging. Strict Git HEAD/clean checkout verification is enforced by the build-time staging script and CI; the scratch test used the explicit unversioned development-only option and verified locked manifests/hashes. No actual GitHub Actions or runtime app result claimed.
- Existing game app icon, save schema and state examples remain here. Build-time pin locks Content manifest digests; installed gameplay remains offline with embedded content.

## Implementation stage
Phase 1-6 in IMPLEMENTATION.md: open. App rule engine, solver, rendering, persistence/atomic recovery, profile lifecycle and UI are to be implemented by Claude using supplied contracts and tests. Format and state examples are real, but Python oracle is not the mobile runtime or a substitute for all strict untrusted-input/runtime fault tests. Physical-device interoperability, accessibility, performance, release privacy/support and signing gates remain open.
