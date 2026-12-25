# Asset provenance
| Asset | Source | Date / usage |
|--|--|--|
| brand/appicon.svg, appiconfg.svg, appicon-composite.svg, appicon-1024.png | phillipfisher/Good.Games commit 34ac672aa7b868c189bfe1b737b92af9850ba011, assets/icons/candidates/good-sort/ same names | observed/copied 2026-12-24; owner review required for shipping, existing portfolio candidate |
| sprites/*.png, frames/*.png | original hand-authored geometry in tools/build_art.py, rendered with Pillow | 2026-12-24; project-owned starter content, no third-party reference artwork |
| toy-box-art-preview.png, puzzle-previews/*.png | original generated contact sheets from actual project assets/puzzles via tools/build_art.py and tools/render_boards.py; system DejaVu font used only for preview labels (not bundled) | 2026-12-24; documentation, not store screenshot |
| Toy Box palette/theme | original theme data content/toy-box.theme.json, geometry/glyph rules from docs/RULES.md | 2026-12-24; light/dark use, persistent color signs |

Existing repository license applies to new project material; preserve upstream notices and review licenses at distribution. No soundtrack or effects; no copyrighted third-party games, logos or levels copied. Actual asset review: preview sheets examined, runtime rendering still untested. Rebuild manifests when legitimately authoring new art, don't mutate published version identifiers.
