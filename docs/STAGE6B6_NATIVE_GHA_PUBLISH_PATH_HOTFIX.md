# Stage 6B.6 — Native GHA publish-path hotfix (2026-10-30)

## Reported Windows failure

The previous Windows build passed compilation and cold-load checks but failed at step 7/7:
`System.IO.DirectoryNotFoundException` during `File.Copy`, with destination showing `...\dist\` rather than an output `.gha` file. The following `--finalize` invocation failed too.

The supplied truncated log does not establish why the batch filename was lost, so this patch addresses the invalid destination at every boundary rather than pretending that an unobserved environment issue was reproduced.

## Changes

- `GET_DISTRIBUTION_GHA_NAME.ps1` reads the exact `.csproj` XML element `.InnerText`, rejects ambiguous, non-file, and invalid names.
- `BUILD_GHA.bat` validates a `.gha` filename before building and a `.gha` destination before publishing, checks `dist/` creation and the built GHA, prints the publish target, and checks publisher/finalizer exits for **exactly zero** (negative Windows .NET exit codes are failures).
- `INSTALL_GHA.bat` rejects invalid artifact names before an install attempt.
- MonolithicColdLoad `--publish` / `--finalize` reject directories explicitly and report I/O errors cleanly, preserving all previous cold-load census, GUID and component tests.

No calculations, Rhino interfaces, Grasshopper component identities, component GUIDs, normative resources or production project files have been changed.

## Windows validation still required

Run `build.bat` in a new extracted folder, confirm step 7 prints `Publishing to: "...\dist\IVANCALC.Eaw-...gha"` and that the `.gha` and `.gha.sha256` are present before running `install.bat`. This package has not been executed in native Windows/Rhino 8.
