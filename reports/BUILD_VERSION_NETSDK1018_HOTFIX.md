# NETSDK1018 Build Hotfix — 2026-10-30

Observed: `Invalid NuGet version string: ' '`, during Core GetAssemblyVersion.
Cause: Windows Cmd `VERSION` variable is imported by MSBuild as `$(Version)`; when it is whitespace the SDK cannot derive assembly version. The generic variable is also used by launchers.

Fix: use `IVANCALC_RELEASE_VERSION` in all 3 launchers, clear inherited `VERSION`, explicitly set known valid Version in Directory.Build.props, and validate evaluated Core version in the native build launcher.

Reproduction: `VERSION=' ' dotnet build src/IVANCALC.Eaw.Core/IVANCALC.Eaw.Core.csproj -c Release --no-restore` fails with exactly NETSDK1018 on SDK 8.0.423.

Scope: packaging and build scripts only; all source code under `src/` unchanged. Linux .NET8 build can verify Core; Windows/Rhino native build must be executed on user's machine.
