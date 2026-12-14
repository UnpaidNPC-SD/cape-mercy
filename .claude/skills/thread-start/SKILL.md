---
name: thread-start
description: Start a thread session in its worktree. Pre-checks, loads the area's rule, topic file and roadmap section, shows a plan for approval.
argument-hint: <buildings|terrain|effects|climate|wreck|economy>
disable-model-invocation: true
allowed-tools: Bash(git status:*), Bash(git branch:*), Bash(git worktree list:*), Read, Grep, Glob
---
Area: $ARGUMENTS
1. `git status --short`, `git branch --show-current` (must be `thread/$ARGUMENTS`), `git worktree list`. Check env CM_AREA equals the area; if not, stop and tell the user.
2. Read `.claude/rules/$ARGUMENTS.md`, the topic files it names (only those), and the matching section of docs/roadmap.md.
3. Show a short plan (steps, files you will touch, the check you will run). Edit NO source before the user approves.
4. Work in small steps; after each step use the build-check skill. Never edit shared files: propose in your reply.
