---
name: bug
description: The user tested in the game and reports a bug (or says something looks/works wrong). Reads the logs as a short digest, finds the cause, fixes, checks, commits and redeploys. Use whenever the user describes a problem seen in the game, even without typing /bug.
argument-hint: <what went wrong, in the user's words>
---
Bug report: $ARGUMENTS

1. `powershell -NoProfile -File tools\log-digest.ps1` (add `-Grep <word>` for a specific thing, `-All` only if another mod may be involved).
   Never read LogOutput.log or the report whole. Check the INSTALLED commit: if it is not the current HEAD, the user tested old code; say so.
2. Find the cause: docs/code-map.md + Grep, then Read with offset/limit. Read only the topic file the bug belongs to.
3. If the description is not enough to act, ask ONE short question (in Hungarian), e.g. where on the island, which save, what you did.
4. Fix it. Run `powershell -NoProfile -File tools\build-check.ps1` (one line; must be BUILD OK and NO FAULTS).
5. Commit (`git add` the changed files, short English message `Fix: ...`). Add a pitfall line to the topic doc if it is likely to come back.
6. `powershell -NoProfile -File tools\deploy.ps1`. If it says GAME RUNNING, ask the user to close Sailwind and run it again.
7. Tell the user in Hungarian, in 2-4 lines: what was wrong, what changed, and exactly what to look at in the game (NEW save if saved data is involved).
