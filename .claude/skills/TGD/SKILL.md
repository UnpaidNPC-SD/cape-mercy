---
name: TGD
description: "Tested, Good, Document". The user tested the last deployed change in the game and it works. Records that in the docs (bugs list, topic doc, roadmap) and commits. Use only when the user types /TGD, or says in words that the tested change is good and should be documented.
argument-hint: [what was tested, optional; default = the last deployed change]
---
The user tested in the game and it is good. Tested: $ARGUMENTS (empty = the last deployed change: see `git log -5` and what was deployed in this conversation).

1. Work out which fixes / features were just confirmed. Use the conversation and `git log`. Do not mark anything the user did not confirm; if only a part was confirmed, document only that part.
2. docs/bugs.md (open bugs only): remove the confirmed bug entries. For entries marked "FIX BUILT / deployed, test in game" that were NOT confirmed, leave them.
3. Topic doc (docs/weather-report.md, seasons.md, terrain-ice.md, ... see the table in CLAUDE.md): update the current state in a few lines; move the item from "not yet verified" to "verified in game" if the doc has such a list. A pitfall line only if it is likely to come back. No progress log, no dates of history (git is the history).
4. docs/roadmap.md: tick or remove the finished item.
5. Commit only the doc files: `git add <files>`, short English message `Docs: <what> confirmed in game`. No deploy, no build (docs only).
6. Tell the user in Hungarian, in 1-3 lines: what was documented, commit id, and what is still waiting for a test.
