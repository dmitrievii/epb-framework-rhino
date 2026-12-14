# EPB Rhino — Controlled Repository Cleanup & Build Infrastructure Audit

Date: 2026-10-30  
Baseline: `IVANCALC_Eaw_EPB_STAGE6B6_EPW_ROSE_COLDLOAD_CENSUS_HOTFIX_FULL_SOURCE.zip`  
Baseline SHA-256: `ca30cc9390674ebce7370113582ddb1de99081d31debbabf67c03dbf6e137a85`

## Decision and scope

**Layout-only cleanup**. All original source code (`src/`: 1332 files), automated tests (`tests/`: 379 files), `tools/`, `specification/`, `normative-data/`, `validation/`, `reference_packages/` and active Windows build/installation configurations are retained **byte for byte**. No numerical algorithms, standard data, component identities, test assertions, or build scripts were modified.

The release is split into a **standalone development ZIP** and a **history/evidence ZIP**. Extracting both into the same directory restores every original member at its original relative path, byte-for-byte (excluding newly supplied audit documentation).

## Actual package inventory

| Metric | Value |
|---|---:|
| Original files | 3,733 |
| Original uncompressed bytes | 133,308,260 (127.13 MiB) |
| Moved to archive | 1,058 |
| Archived `history/` | 964 |
| Archived `scripts/legacy-root/` | 94 |
| Removed from everyday development file count | 28.3% |
| Archived uncompressed bytes | 81,269,552 (77.50 MiB; 61.0%) |
| Original source files (`src/`) | 1,332 (unchanged) |
| Original test files (`tests/`) | 379 (unchanged) |
| Original scripts (`scripts/`) | 383 |

## Build pipeline and ownership

Production entry points remain exactly **two root BAT files**:

- `build.bat` → `scripts/BUILD_GHA.bat` → `dotnet` compilation and cold-load/integration gates.
- `install.bat` → `scripts/INSTALL_GHA.bat` → `%APPDATA%\Grasshopper\Libraries\IVANCALC.Eaw`.

Production helper dependencies: `scripts/GET_PACKAGE_VERSION.ps1`, `scripts/GET_RHINO_SDK_PACKAGE_VERSION.ps1`, `scripts/GET_DISTRIBUTION_GHA_NAME.ps1`. These remain intact.

Other script classifications are **not declarations of dead code**. Source discovery proves only the primary build launcher dependency, not all possible manually invoked or CI workflows. Classification inventory: `docs/BUILD_SCRIPT_CLASSIFICATION.csv`.

| Script category | Count | Treatment |
|---|---:|---|
| Production build/install and helpers | 5 | Retained |
| Historical root launchers | 94 | Archived without deletion |
| Phase 5 source gates depending on historical solutions | 9 | Retained; require archive overlay |
| Other development / phase scripts | 275 | Retained conservatively |

## Dependency observations and safeguards

1. Source and active build scripts have no direct references to `history/` or `scripts/legacy-root/` in the scanned text corpus. Nine historical Phase5 Python gates do reference historical `.sln` files; they are not part of the current `build.bat` path and need the separately retained historical archive to run.
2. `tests/stage5f1_source_audit_tests.py` refers to `artifacts/stage5f1-gate`: original `artifacts/` is **not** removed.
3. `tools/package_stage6a1.py` refers to `reports/phase6a1`: original `reports/` is **not** removed.
4. Do not delete `specification`, `validation`, resource JSON, or Python normative-reference packages because they can be used by the executable or regression workflows.
5. The archived `.sln` files retain their existing relative project paths for restoration at the original path; the archive is not a standalone source checkout.
6. The existing Stage6B.6 monolithic cold-load frozen type roster and GUID checks remain intact. Do **not** weaken them to bypass future failures.

## Restore the original project layout

Extract the **development ZIP** to a new project folder. Extract the **history ZIP** into that *same* folder, preserving directory names. Every original member is restored at the exact same original path. Extra documentation under `docs/` is intentionally new. Confirm source equality with `docs/BASELINE_FILE_SHA256.csv`.

## Verification protocol

- ZIP CRC for both packages; no duplicate or unsafe paths.
- All 3,733 original paths are present across the combined releases, with matching SHA-256 hashes.
- All 1,332 original source files and 379 tests preserved byte-for-byte.
- No project-file moves; no changed `.cs`, `.csproj`, `.sln`, `.props`, `.ps1`, `.bat` in the development release.
- Independent .NET 8 monolithic stub compilation and cold-load gate where the environment permits. Native Rhino 8 load/install requires Windows/Rhino.

## Independent verification performed on the clean development extraction

Tests were run from the **clean daily-development ZIP**, not from the large original archive, using Linux .NET SDK **8.0.423**:

| Verification | Result |
|---|---|
| Stage6B6 shared-topology regression | **30/30 PASS** |
| Stage H hourly-to-monthly bridge / EPW metadata regression | **102/102 PASS** |
| Monolithic GHA stub build (`net8.0`) | **PASS: 0 errors, 0 warnings** |
| Cold-load/GetTypes/strict census | **PASS: 3,614 CLR types; 2,167 source-defined** |
| Frozen source-type roster SHA-256 | `ffbfeb7cba8a005d9487198c725d60e49ab620b9c8ad9b441012c5742dbc572b` |
| Grasshopper component count | **133 PASS** |
| External IVANCALC assembly references | **0** |
| `PriorityLoad` | **Proceed** |
| Both release ZIP CRC checks | **PASS** |
| Every original member reassembled from both ZIPs | **3,733/3,733 SHA-256 PASS** |
| Production `net8.0-windows` GHA in native Windows/Rhino8 | **NOT TESTED** |

### Remaining build and governance risks

- `scripts/BUILD_GHA.bat` is a large, single production orchestration script (724 lines). Splitting it should be a separate tested infrastructure refactor, not a quick cleanup.
- `Directory.Build.props` provides an older default `0.7.22...` version while the Grasshopper project declares `0.7.23-alpha.40`. This may be deliberate per-assembly metadata; audit version ownership before consolidating.
- 275 non-production scripts were conservatively retained; they are **not verified dead**, and moving them in this stage could break manual normative validation.
- Some normative datasets are duplicated by design as source resources and authoring/reference data. No deduplication was attempted.
- The separate historical archive is required to replay old historical source-gate scripts. Do not discard that archive.

## Explicit non-goals

This is not a Stage6B.6 normative completion. Guarded multizone generator/DHW behavior and the EPW Construction Rose scope are unchanged. Large-scale refactoring of the monolithic GHA and deduplication of normative paths should be separate, test-first stages after native Windows validation.
