---
name: deploy-test
description: Build this worktree and copy it into the game folder for an in-game test. Only one branch can be deployed at a time; needs the user's approval.
disable-model-invocation: true
allowed-tools: Bash(dotnet build:*), Bash(git branch:*), Read
---
Marker file: `G:\SteamLibrary\steamapps\common\Sailwind\BepInEx\plugins\LampOilIsland\DEPLOYED_BRANCH.txt` (branch name + time).
1. Read the marker. If it names ANOTHER branch, tell the user and stop unless they say to replace it.
2. Ask the user to confirm: "Deploy <branch> to the game folder (close the game first)?" Wait for a clear yes.
3. `dotnet build LampOilIsland.csproj -v q -nologo` (deploys, DeployToGame defaults to true). Then write the marker with the branch and time.
4. Remind: test with a NEW save, logs in BepInEx\LogOutput.log and LampOilIsland_report.txt.
