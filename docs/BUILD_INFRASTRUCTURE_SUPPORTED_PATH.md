# Build Infrastructure — Supported Path

**Target runtime:** Rhino 8 / Grasshopper / .NET 8 (`net8.0-windows` for production GHA).  
**User launchers:** `build.bat` followed, after success and closing Rhino, by `install.bat`.

## Production build chain

- `build.bat` resets inherited `VERSION` (prevents `NETSDK1018`) and invokes `scripts/BUILD_GHA.bat`.
- Version is read by `scripts/GET_PACKAGE_VERSION.ps1`; Rhino/Grasshopper SDK versions by the corresponding helper. Do not hard-code an unsupported SDK package value.
- `scripts/BUILD_GHA.bat` performs SDK resolution, project restores, independent assembly builds, cold-load gates, native GHA compilation and distribution copying.
- The final GHA is placed in `dist/`. Logs appear under `artifacts/`. Only install after the BAT reports a successful final stage.
- `install.bat` delegates to `scripts/INSTALL_GHA.bat` and targets the Grasshopper libraries directory.

## Developer notes

- `global.json` allows major SDK roll-forward and prerelease selection for a machine with only an SDK 11 RC; a stable **8.0.4xx .NET SDK** is preferred for reproducibility. .NET runtimes alone are insufficient to compile.
- The frozen Stage6B.6 cold-load source-type roster must remain consistent with the actual monolithic assembly. Do not replace with an arbitrary new count when a mismatch occurs.
- The Linux/headless stub build is not a substitute for compiling and loading the GHA using the real Rhino 8 / Grasshopper API on Windows.
- The 9 retained Phase 5 historical source-check scripts depend on `history/solutions/` and require overlaying the separate archive. They are not part of the supported user launcher flow.
- Historical launchers from `scripts/legacy-root/` are supplied separately in the archive. Overlapping them is not necessary for production builds.

## Required verification before a normative release

1. Source hashes and validation data integrity.
2. Clean restore, full native Windows GHA build and tests.
3. Monolithic cold-load/GetTypes/PriorityLoad/component GUID gates.
4. Load in Rhino 8, test on representative GH documents (AT + EPW, shared generation, DHW), uninstall/reinstall.
5. Energetic numerical/physical regression with independent reference data.
