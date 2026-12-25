# Original artwork and references

- brand/: Good.Games upstream candidate icon (SVG background/foreground/composite + 1024 PNG), not approved to ship. Preserve exact sources and verify MAUI composition at release.
- sprites/: 10 transparent 128 px shelf items with manifest; authored geometric primitives reproducible via tools/build_art.py.
- frames/: 3 transparent 512 px avatar overlays with manifest and exact criteria. Transparent center, shared frame UI, local-only earned/equipped.
- toy-box-art-preview.png: actual assets contact sheet.
- puzzle-previews/: five headless proof contact sheets of every committed starter board; show physical ordering and goal, not final app layout or screenshots. Shelf rendered vertically for simple inspection; app must use horizontal cubbies. Liquid rendered as discrete units for proof inspection; app bands contiguous. Actual app visuals and readability must be verified when implemented.

Source provenance in ASSET-PROVENANCE.md. Keep visual theme original, calm paper/trays, clearly distinct shapes/symbols. No external IP or sound asset.
