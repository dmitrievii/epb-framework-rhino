# Stage 6B.6 — Build Metadata Fail-Fast Hotfix (2026-10-30)

## Observed Windows failure

The prior `build.bat` reported `Invalid DistributionGhaName: [" "]` and then proceeded to the strict-stub stage with an empty MSBuild file-logger path (`MSB4104`). The error occurred in build orchestration, not in an EPB calculation module. The original project XML contains a valid `.gha` name. The reason the former PowerShell-to-FOR/F handoff produced whitespace on the user's Windows machine was not independently reproduced.

## Changes

- `scripts/RESOLVE_BUILD_METADATA.cmd`: new shared resolver for package version, Rhino SDK version, and GHA filename, reading the three unique elements directly from the Grasshopper `.csproj` with `findstr` and `FOR /F`. Rejects missing, duplicate, whitespace, non-`.gha`, and path-valued artifact names.
- `build.bat`: calls the resolver before launching the production build; stops on failure.
- `scripts/BUILD_GHA.bat`: initializes text/binary log paths before metadata resolution and stops immediately if resolution fails. Adds explicit pre-stub guards against an empty log, missing project, or missing distribution path.
- `scripts/INSTALL_GHA.bat`: uses the same resolver; cannot install with invalid metadata.

## Verification limits

The patch changes only build/install scripts and adds the shared metadata resolver. Source code, tests, normative datasets and numerical algorithms are unchanged byte-for-byte versus the previous publishing hotfix. ZIP integrity and static metadata/path checks were performed. Native Windows `cmd.exe` execution of this revised BAT/CMD flow and a full seven-stage Windows build are NOT verified in this Linux environment. The attempted new Stage 6B.6 test run was blocked by restore; historical Stage 6B.6 test results are not claimed as fresh reruns.

## Expected Windows output

At startup three lines print the package version, Rhino SDK package version and complete GHA filename. If metadata is invalid, execution stops before `[1/7]` and will not run MSBuild with an empty `logfile` value. A complete successful build still requires all seven stages and the `.gha` plus `.gha.sha256` in `dist/` before running `install.bat`.
