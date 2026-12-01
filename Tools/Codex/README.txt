Local Unity checks for Idle Build Master

Open the project in Unity, leave Play Mode stopped, and double-click
Run-EditModeTests.cmd. This uses unity.exe on PATH and runs the automatic EditMode
suite, including new tests as they are added. The launcher waits for the results
and prints the path to a text report in TestResults/ at the repository root.
Send that text file when reporting a failure. The JSON contains full stacks.
The script exits with code 1 for failed tests, empty results or runner errors.
Play Mode, manually selected tests and separate tools in this directory are
outside this run.

To run just one group or test from a terminal, pass its name as the argument:
Run-EditModeTests.cmd CE13ProgressTests

Unity permissions for Idle Build Master

1. Copy unity-idle-build-master.rules into C:\Users\Ya\.codex\rules\.
2. Keep default.rules; the new file is loaded alongside it.
3. Restart Codex. This repository copy does not activate permissions.

Covered: this project's Editor commands (including C# eval), Play Mode, UI/prefab
authoring, screenshots, Console, compilation, tests and builds.
C# eval runs with the Editor's file access; project selection is not a C# sandbox.
More restrictive managed rules can still require approval.

Command order matters. Put the project before the Editor command, for example:
unity command --project-path "W:\Projects Ya\Idle Build Master\Idle-Build-Master\Unity Project [Idle build master]\IdleRPGBuildMaster" eval "return 1;"
For status/recompile, put --project-path immediately after the subcommand.
For test/build, put the project immediately after the subcommand.
Invoke unity directly; a complex PowerShell wrapper can require separate approval.

Official documentation:
https://learn.chatgpt.com/docs/agent-configuration/rules
