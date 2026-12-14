# WP-23 R7H2 HF1 — Linux .NET 8.0.423 native source qualification

Date: 2026-11-24. Parent artifact: `WP23_R7H2_BUILDING_SYSTEMS_FULL_SOURCE(1).zip`.

## Scope and evidence

The supplied .NET 8.0.423 Linux SDK compiled the R7H2 C# source. This is **not** Rhino 8 on Windows qualification and it is not a production runtime certification. No Rhino executable was run.

### Corrected source issues

1. R7C generation test syntax (`Program.cs`, incomplete closing parentheses) prevented native C# test compilation. 80/80 generation tests now pass.
2. The canonical topology resolver threw while building ownership dictionaries if circuit and generator reused the same physical ID. Duplicate IDs now produce `EAW-TSR-001` error diagnostics and block admission, without crashing.
3. TechnicalSystemValidator dereferenced duplicate emitter IDs through a throwing `ToDictionary`. It now leaves duplicates unresolvable and returns validation findings; tests cover duplicate emitters and circuits.
4. Grasshopper `StageGZoneAssignmentComponents` declared an unused local `Row` function in Distribution. The build uses TreatWarningsAsErrors; removing it permits stub compilation without changing editor behavior.
5. Added two fail-closed regression assertions to the ownership test.

### Confirmed passing native checks

- Standalone R7H1 ownership test: **17/17 PASS**.
- Standalone R7C/R7D/R7H2 generation test: **80/80 PASS**.
- R7E storage test: **113/113 PASS**.
- Phase 7.23.1 technical-system contracts: **138/138 PASS**.
- Phase 7.23.2 topology resolver: **37/37 PASS**.
- Grasshopper source stub build (UseGrasshopperStubs=true): **0 errors, 0 warnings**.
- Grasshopper monolithic source stub build (UseGrasshopperStubs=true, MonolithicGhaBuild=true): **0 errors, 0 warnings**.
- Phase 7.22 results/viewer test: **PASS**.

### Existing failed regression gates — NOT waived

These failures reproduce on the original R7H2 archive after only removing its source-blocking unused local function; hence they are not introduced by the HF1 changes.

- Phase 7.23.3 system authoring: **10/37 failed**, including NOT_INSTALLED service authoring, direct electric topology and numerical applicability checks.
- Phase 7.22 hourly pipeline: throws `ANNEXD_TRANSMISSION_BOUNDARY=PREVIOUS_HOUR_ADJACENT_SURFACE_NODE` at `Iso52016HourlyMaterializer`.
- Repair11 Zone Manager UI test: fails to compile because tests directly access `internal` UI predicate methods; additional CS8602.
- Performance P3 monthly test: fails to compile due to missing `BoundaryConditionKind` and `ThermalBoundaryTreatment` symbols.

Additional upstream regressions require separate scope and fixes before an all-green production release. No full numerical or Rhino UI parity qualification is claimed.

### Release discipline

- Historical R7H2 source lock is retained unchanged.
- New HF1 source lock fingerprints all 685 production `.cs` files, the original 137 GH component type names, three production code modifications and two modified test files.
- `scripts/BUILD_PERF.ps1` is directed to the HF1 source lock for new Windows builds.
- This package does **not** contain or ship a Windows `.gha`. The runtime binaries built under Linux with API stubs must not be installed in Rhino.
- Do not run install.bat from the Linux stub output. On Windows run `build_fast.bat`, `build.bat`, then install only if the required regression gates pass.
- Accepted hourly physical dispatch is unchanged. R7H3 generator–circuit connection authoring and R7H4–H6 numerical coupling are not implemented here.
