# Product specification v1

**Good Sort** — Sort things. Feel good. A cozy little set of original sorting games. The goal is order, not competition. Target a parent handing a phone to a toddler and an adult solving a puzzle in the evening. No reading prerequisite for beginner Shape/Shelf, no demanding drag precision, no punitive feedback.

## Player loop

Launch through real Good.Frame shell, pick permitted profile or use remembered one. Menu shows Continue (most recently played unfinished puzzle, if any), Play (mode chooser), Settings, About and profile badge. Choose mode and difficulty, then choose any starter level or **New puzzle**. Each level begins in a verified solvable state. Manipulate objects until all groups satisfy the mode goal. Celebrate lightly, save completion, offer Next puzzle / Play again / Choose puzzle. Return at any time and resume exactly. A single session per mode means playing another puzzle in that same mode requires an explicit confirmation to replace its unfinished attempt; other modes persist.

Five modes share navigation, mechanics only where helpful:
- Color: recognize color-plus-symbol, one bead at a time from top.
- Shelf: recognizable little objects, any visible object may move to any shelf with space. Relaxed sorting rather than stack constraint.
- Shape: any piece to its matching outline in an open tray; optional Little Hands auto-marked valid destinations, no reading/colors needed. This is intentionally a simple developmental activity even at Expert.
- Liquid: transfer maximal matching top run into compatible vessels; deterministic liquid, no fluid simulation.
- Mixed: target-label logic — color OR shape on a particular target, overlapping eligibility, buffers and top-only movement. More strategic, all labels always visible.

## Content and progression
All 25 mode/difficulty combinations visible, unlocked from first launch. Fifty included authored puzzles (two per combination), each marked with a check after first completion; exact generated identity and seed permit replay. Difficulty is approximate complexity, never based on player age, identity, rating or performance. Beginner remains deliberately short. Choose any tier and change freely. No daily content requirement, unlock treadmill, scarcity, streak, calendar, ranking, leaderboard, timers, move scoring, stars, energy, lives, punishments or advertising. Display a moves count only in ordinary play as neutral feedback; hide in Little Hands. Undo/redo unlimited access, bounded history 100, optional hints always free. Never advertise a proof path as minimum moves. New puzzles are free, deterministic and generated on-device; no network, server or account.

Progress per profile: checkmarks for distinct authored IDs and optional best moves (only in puzzle detail, no score/ratings). Generated games tracked as completed attempts, not unique authored credit. No aggregate competitive score. Three purely cosmetic avatar frames after 1 authored completion, three authored modes and 10 authored completions. No tools or levels lock behind frames. Earned frame never expires; only explicit equip; do not nag if declined.

## Scope
v1: all five modes, five tiers, authored/generator, transparent local saves, optional haptics, light/dark/system, reduced motion, symbol-assisted boards, large input mode, English localized strings, profile-aware menu/settings/frames. No audio assets or music at launch; don't interrupt media. No user-facing import/export, remote catalog, accounts, online co-op, daily tasks, social, timed mode, cloud sync, custom editors, store links that pretend unreleased games are live. Good.Sort.Content is the authoritative separate content repository, with a reviewed immutable commit pinned by this app. All content is bundled at build time in v1; archive/catalog formats allow future expansion, not an automatic download or import UI. No runtime network service.

Success: game boots offline to eligible player, each starter puzzle and generated type plays/solves, both toddler and adult controls feel obvious, no progress loss or family bypass. Platform support is conditional on actual device validation. See ACCEPTANCE.md.
