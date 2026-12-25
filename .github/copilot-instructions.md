# Claude Code — Good Sort

Read [AGENTS.md](../AGENTS.md), [README.md](../README.md), [START-CLAUDE.md](../START-CLAUDE.md) and every linked document. The product and contracts are ready for implementation, with delegated reversible engineering decisions.

Start at the real repository's current main; pin Good.Games, Good.Frame and Good.Family references using [REFERENCES.md](../docs/REFERENCES.md). Acquire the exact Good.Sort.Content commit in eng/content.lock.json and validate/stage per content/README.md. Preserve starter ZIP bytes and manifests. Run the pinned Content tests plus app state tests, then use those same golden fixtures to test the C# implementation. Do not ship the authoring scripts or Python runtime. If a genuine contract conflict arises, record the exact source and compatible fix or obtain approval before an incompatible change.

Implement all five modes, generated play, accessible Little Hands input, profile-isolated recovery, frames and the full UI; no placeholder modes, no temporary standalone shipping path. The app is a game, not a tool. Follow the phase order and evidence gates. Keep release/signing/publishing out of scope. Report progress, failures and remaining external work honestly.
