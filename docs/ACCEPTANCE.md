# Acceptance plan and evidence gates

Handoff-only authoring tests are in tests/; actual C# app acceptance below is not yet run. Record tool versions, commands, test results, device/platform and exact gaps in STATUS.md. A UI demo/mock is not a working game.

| Area | Mandatory test / pass criteria |
|--|--|
| Color | Top-only, cap/full, same color or empty, wrong-color rejected; complete stacks still movable; all nonempty full mono enables win; symbol/color distinction |
| Shelf | Any item selected, compact after removal, wrong group can move to any nonfull shelf, same shelf invalid, full uniform shelves goal; sprites readable from monochrome silhouettes |
| Shape | Any source index, matching actual silhouette despite color, wrong/full goal rejected, cannot remove except undo; varied colors in same group, goal exactly matches capacities |
| Liquid | Empty/same-top allowed, different top rejected, multiunit maximal transfer, room-limited split, no manual pick count, one undo/redo; every segment symbols readable |
| Mixed | Overlapping color/shape labels, any top move to space, wrong temporary target placement legal, all target slots correct AND buffers empty for win |
| Engine | Integer count/overflow, wrong ID, negative/stale/duplicate moves, invalid action doesn't mutate or discard redo; inventory invariant across random legal sequences; 50 starter proofs replay and verify; no ending before win |
| Generator | All 25 golden vectors exact semantic parity; at least 100 seeds per mode/tier across boundary values, bounded cancellation, nontrivial unsolved start, proof legal, no premature win; no duplicate authored board key within tier |
| Hint | Proof-state hint legal, shape direct hint, off-path solver returns solution-backed or honestly no hint; timeout/cancel/stale result no model mutation; free, no penalty |
| History | Undo/redo across every mode and partial liquid run; new branch clears redo; invalid action doesn't; 101+ moves compact with last 100 exact; cursor persisted, counter and inventory match; solved session locked, replay new attempt |
| ZIP & JSON | All declared files exact SHA and lengths; duplicate paths/keys, case collision, path traversal, symlink, encryption, unsupported method, corrupt CRC, oversized/deep/nested JSON/ZIP/entry, wrong schema/rev, invalid kind/goal/proof, extra file rejected gracefully; strict expected types and no silent blanks |
| Saves | Active/undo and solved fixtures load; state revision, owner, IDs/history/receipt/frame validation; state max bytes; bad backup/newer version/disk full, kill before/after tmp flush/replace, preserve prior valid file, documented rollback; no cross-profile writes |
| Completion | Same authored ID replay no new receipt, later bestMoves correct, generated replay new attempt count exactly once, relaunch not counted again; solve/receipt/earn single durable transaction; frame unlock 1, 3 modes, 10 distinct; decline/equip/No frame; crash notice at-most-once, no award from tutorial/generated |
| Navigation | Resume eligible profile, choose any unlocked mode/tier, Continue most recent unfinished, one active session/mode, replacing active confirms, other mode persists; back and interruption flush; no unexpected automatic new puzzle |
| Touch/UI | Tap select/cancel, drag touch-up or cancel, scroll vs drag, multi-touch, layout resize/rotation while gesture, rapid double input ignored or ordered; never duplicate move; no cropped goal or inaccessible controls, large targets |
| Accessibility | VoiceOver/TalkBack/Narrator, keyboard, focus, readable symbols/labels in monochrome (color not sole signal), low contrast check, text scaling, light/dark, reduced motion/disabled haptics, Little Hands large input with no rule changes |
| Family | Real shell only, actual good-sort ID; profile picker, PIN, blocked/exhausted/no active profile, extension via client, background/resume/lock, wrong account/failed store no fallback; expiry while move/solve/hint/generate/modal/save; failed save stays blocked and retries; migration with embedded ID rewritten safely, conflict preserves both, restore same GUID reconnects |
| Offline/media | Airplane mode fresh install and relaunch, all styles and generated play no network/account, no tracking, no unnecessary permissions, no audio interruption; App has no background audio or downloads |
| Platforms | iPhone small/large & iPad portrait/landscape; Android phone/tablet supported min version; Windows unpackaged resize/pointer/keyboard. Build and signed interop on actual devices before availability claims; upstream simulator not proof |
| Performance | measure cold menu, p95 touch feedback and durable write latency, generator bounded, expert board render fps/memory; record hardware, methodology, misses; no repeated disk decode or timer idle |
| Release | accurate version, metadata, privacy/support URLs, approved icon with actual build output, actual app IDs/signing/permissions, no package/store submission until explicit authorization; actual screenshots not design previews |

Test all mode+difficulty combinations, original and generated. Real device tests remain open until observed; record blockers and don't certify compliance/production readiness prematurely.
