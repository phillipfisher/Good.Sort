# Normative gameplay rules

Pure rules independent of rendering. A board is a stable ordered list of containers. Capacity = number of discrete units. `items` are kind IDs in **bottom-to-top** order, or left-to-right compact order for Shelf and Shape source. Duplicate kind IDs are identical units, not objects with hidden IDs. Containers have permanent local IDs, never array indices on disk. Each kind carries color, shape and object attributes; only active mode attributes affect rules. No random physics, gravity deadlines, refill, spawn, destroy, scoring or hidden information. A move is atomic, conserves inventory, counts as one move irrespective of units. No-op or invalid action changes nothing (including history).

## Allowed action matrix

| Mode | Source selection | Destination | Transfer | Win |
|---|---|---|---|---|
| color | top item of any stack | different stack with space, empty or same top color | exactly 1 | every nonempty stack full and monochromatic |
| shelf | any visible item in any shelf | any different shelf with space | exactly 1; source compacts, append to destination | every nonempty shelf full and same object kind |
| shape | any item in the open source tray | different target matching item's shape, with space | exactly 1; source compacts, append | source empty and each target full/matching |
| liquid | top of any jar | different jar with space, empty or same top color | **maximal** contiguous top run of same color bounded by free slots | every nonempty jar full and monochromatic |
| mixed | top item of any target/buffer | any different target/buffer with space (even if currently wrong match) | exactly 1 | all labeled targets full and all items match their own criterion; buffers empty |

For color/liquid, compare *color*, not kind ID or shape. A destination partially filled with mixed colors is legal if its top matches. Completed stacks remain movable until the whole board is solved. For shelf compare object ID; do not require same adjacent color/object during transfers. For shape compare actual shape silhouette, not color; target does not accept wrong shape; target pieces cannot be taken back except undo. For Mixed, color labels have colored swatch and color's unique symbol; shape labels have neutral shape and text/readable accessibility names. A target is **either** a color criterion or a shape criterion, not both. Multiple goals may match one piece; wrong items are permitted temporarily for buffering, and highlight only final correctness, never reject a legal move for not matching. Each target/buffer is also a source. No within-container rearrange.

### Examples (bottom → top)

- Color: [rose, sky] to [sky] with room: moves one sky. Sky to rose-only stack invalid.
- Liquid: [rose, sky, sky, sky] to [sky, sky] cap 4: exactly two sky transfer; one remains. User cannot choose one unit, even with a drag.
- Shelf: [apple, book, pear], select item index 1; move book to [apple], result [apple, pear] and [apple, book]. Source order shifts.
- Shape: blue circle and red circle both accepted by circle outline, yellow square not accepted. A full circle bin rejects even circles.
- Mixed: a rose square may go to rose goal, square goal or a buffer with space; the goal only counts if every item matches its criterion when full.

## Move application and history

A move record is {from, to, index, count}. `index` is the selected source element before application, top index for stack modes. Validate count equals rules-derived count, index/ranges, role, space and compatible top/shape. Remove elements `index-count+1..index` inclusive and append in existing order. Reject a move after solved state, cross-board/stale actions, from=to, unknown IDs, full target, no source. Preview selection does not mutate. Invalid taps stay neutral, no vibration spam; tap same source cancels, outside cancels. A tap on another occupied legal container commits, on an illegal destination show reason and keep selection; explicit Cancel or re-tap clears (do not silently transfer or retarget). Drag target is computed from touch-up in current layout; cancel on out-of-bounds/resize/expiry.

Undo/redo each atomic successful move, including liquid partial-run as one. Exact inverse is history replay/snapshot restoration, not a legal inverse move because ordinary rules may forbid undo. Move count = baseMoves + cursor; hints count does not affect it. Undo can return to initial state while history available; after compaction preserve 100 most recent. New successful move after undo discards redo. Invalid moves don't discard redo. Restart same puzzle after confirmation resets history and hints, allocates new attempt ID, keeps progress. Solve freezes the board, commits receipt before showing completion; no undo past completed state, replay creates new attempt.

## Hint and stuck behavior

Hint highlights source and destination for a legal move on a solution path when available; never auto-play or reveal whole proof; repeated hints free, no credit penalty. Use exact proof suffix if state matches, otherwise bounded solver per GENERATION.md. On inability to prove next move, honest text “No hint found. Try undo or restart.” Never promise impossibility from timeout. If no legal move and unsolved, indicate “No moves left. Undo or start over.” No loss screen or forced resets. Shape/Little Hands can highlight all valid destinations with shape labels, not just color. No timer, speed bonus, move cap or paid assist.

## Difficulty
Beginner/Easy/Medium/Hard/Expert refer to number of groups, capacity, mixed labels and scramble depth. Shape remains relaxed: more visible shapes/varied colors, not trick questions. Shelf remains accessible because every object visible. Adults seeking deeper constraints choose Liquid, Color or Mixed. Difficulty is a recommendation, not measured optimal solution length; never lock it to another mode's completion.
