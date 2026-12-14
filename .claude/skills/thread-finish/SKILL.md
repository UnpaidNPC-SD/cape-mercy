---
name: thread-finish
description: Close a thread step: build-check, code review, docs note, roadmap proposal, commit proposal. Never commits by itself.
disable-model-invocation: true
allowed-tools: Bash(git status:*), Bash(git diff:*), Bash(git log:*), Read, Grep, Glob, Agent
---
1. Run the build-check skill. Stop if it fails.
2. Run the code-reviewer agent; fix real findings first.
3. Have the doc-assistant agent write a few lines (current state, pitfalls) in the area's topic file.
4. Put a roadmap proposal in your reply (the roadmap is a shared file; you do not edit it).
5. Show the files to add (own files only, never `git add -A`) and a short English commit message `<Area> thread: ...`. The USER approves; commit is on the ask list.
