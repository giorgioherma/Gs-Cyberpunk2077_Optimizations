# Current task — CP2.5 CI repair

- Assignment: fix the next CI blocker from CP2.5 full integration run [#88](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52934388027); leave UI changes alone.
- Status: CI source fix made locally; remote validation pending.
- Run #88 passed the focused MO2 bridge dispatch and producer source identity checks.
- Run #88 then failed compiling `src/GTotalOptimizer.App/Program.cs`: `MainWindow.ConfirmExitOnLoad` does not exist.
- Removed the stale unsupported initializer from `Program.cs`; ordinary `MainWindow` startup remains.
- No UI implementation, assets, workflow, profiler or package behavior was changed.
- `git diff --check` passed.
- Local `dotnet build src/GTotalOptimizer.App/GTotalOptimizer.App.csproj -c Release --no-restore` stopped at pre-existing `NETSDK1150` (self-contained app references non-self-contained resolver), before validating this source change.
- CI run #88’s package preparation step had already built the owner apps and resolver before the GCO app compile error.
- Deliverable: one-line CI compile repair in `src/GTotalOptimizer.App/Program.cs`.
- Remaining: rerun the authorized CP2.5 checkpoint build to validate later stages and artifact output.
