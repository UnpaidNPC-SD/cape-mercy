---
name: merge-thread
description: Coordinator only. Merge a finished thread branch into main after checks, with a diff summary and the user's approval.
argument-hint: <area>
disable-model-invocation: true
allowed-tools: Bash(git status:*), Bash(git diff:*), Bash(git log:*), Bash(git branch:*), Read, Grep
---
Branch: thread/$ARGUMENTS. Coordinator only: stop if env CM_AREA is set (`$env:CM_AREA`) or the current branch is not `main`.
1. `git status` must be clean for the files involved; `git diff main...thread/$ARGUMENTS --stat` and check every file is owned by that area (.claude/ownership.json), no shared file touched.
2. Check the thread's worktree build result first (`tools\build-check.ps1` there, or ask the thread's session for its last result) and show it.
3. Show a short diff summary and ask the user to approve `git merge --no-ff thread/$ARGUMENTS`. Merge only after a clear yes.
4. Afterwards: tell the user that every other active thread must bring in main (its `/thread-start` offers `git merge main`);
   the merged thread's worktree is removed separately with `tools\worktree.ps1 remove $ARGUMENTS` (approval), then `git branch -d thread/$ARGUMENTS`.
