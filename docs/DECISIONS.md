# Delegated product decisions

Phillip asked ChatGPT to design Good Sort and all needed formats, continuing the Claude handoff pattern. Decisions are reversible but now defined for initial implementation unless owner changes them.

- Five modes with distinct rules chosen rather than a clone of an existing water-sort game. Shelf any visible item; Shape deliberately simple, varied colors; Mixed overlapping labeled goals and reversible buffers; Liquid maximal pour. All initially free and unlocked.
- Choose 50 starter puzzles, 2 per combination, generated infinite-style on device; no paid boosts/rewards, timed course, daily challenge or forced campaign. Approximate difficulty by complexity, not minimum path. 50 puzzles are validated, not hand-playtested on runtime.
- Two ZIP formats named .goodsort/.goodsorttheme, plus catalog and strict JSON schemas. Theme supports palette+symbol/label, fixed original sprite IDs. Owner subsequently created Good.Sort.Content: all starter puzzle files, themes, schemas, original gameplay art and generator/validation tools now live there. App pins the exact reviewed commit at build time and embeds staged assets. No imported/downloaded content UI or network pipeline yet.
- One durable JSON state per eligible profile with embedded immutable puzzle and 100 move history; immediate save on each action, no game-wide destructive reset, no cloud/backup/export. Family owns profiles and time limits.
- Original geometric toy art with 10 sprites, 3 permanent frames; no soundtrack, music, sound binaries or unnecessary audio toggle, haptics optional. Candidate icon copied from Good.Games and remains approval-pending.
- C#/.NET MAUI+Skia, shared actual shell; planned three target platforms subject to real builds/signing/device checks. No guessed shipping IDs, no upstream repo change or store operation. The provided reference Python tools/fixtures are not a playable game.
