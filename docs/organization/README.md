# EAW source package organization — BUILD-PERF R1 HF2 (organized)

Layout-only candidate based on `WP23_BUILD_PERF_R1_HF2_FULL_SOURCE.zip`.
No change to the 682 production C# files, build launchers, SDK selection, physics, or frozen HF3 source lock.

## Start here

From the package root run `build_fast.bat`, then `install.bat` after successful publication. `build.bat`, `build_qualification.bat` and `benchmark_build.bat` retain their existing roles. Use a new directory when extracting this reorganized full package; overlaying it onto an older folder will leave historical files behind.

## Navigation

- `reports/archive/wp23/build-perf/` — build acceleration R1, HF1 and HF2 reports.
- `reports/archive/wp23/r7/` — standard Zone Manager and geometry/boundary hotfix reports, including native acceptance checklist.
- `reports/archive/wp23/r0-r5/` — earlier architecture, audit evidence, source manifests and WP23 R1/R2 output directories.
- `reports/archive/wp01/`, `wp05/`, `wp21/`, `wp22/` — earlier work packages (under `reports/archive/`).
- `reports/archive/en16798-5-1/`, `en16798-7/`, `performance/`, `export-v3/`, `stage72/`, `baseline/` — earlier stage records and manifests.
- `docs/archive/README.md` — original cumulative root README, retained as historical evidence.
- `scripts/replay/` — relocated two historical shell launchers, with working directory corrected to repository root.
- `docs/organization/relocation-map.csv` — every moved file, exact old/new path and both hashes.
- `docs/organization/modified-operational-files.csv` — exact files whose contents changed (path/output handling only).

The original archive documents and manifests intentionally retain their original path strings and hashes: these are historical release records, not newly generated evidence. For historical paths consult the relocation map. Old release-specific rebuild/patch/audit tools that target prior version trees retain their historical contracts; they have not been requalified on HF2. The two audit readers with explicit current-package inputs now locate the archived data, with fallback for historical trees. The WP22 annual-fixture JSON output defaults to `artifacts/wp22/` instead of the root; its numerical assertions are unchanged.

The remaining source, tests, tools, scripts, specification, reference and normative-data directories retain their original locations to avoid breaking existing source-relative contracts. `global.json` and `Directory.Build.props` must remain beside the solution. All runtime build evidence continues to go under `artifacts/`.

## Verification of this layout

- File-by-file comparison against HF2: 4,116 original files retained, 392 relocated; 390 relocated without changing bytes. Five operational files changed only for path handling.
- Root files: 219 to 9. Root Markdown reports: 114 to 0. Root JSON: 44 to 1 (`global.json`). Nine historical top-level directories moved.
- Frozen HF3 source lock: PASS (682 C# files). BUILD-PERF static contract gate: PASS (41/41). Python syntax and relocated shell script syntax: PASS.
- Historical scripts embedded inside archived evidence retain the original environment/path assumptions; they are historical records, not supported current build entry points. No attempt was made to rerun all historical release-specific audits.
- Windows PowerShell, actual native GHA publication and Rhino runtime not executed for this layout. As in HF2, native acceptance remains required. The first fast build in a new folder will be cold; incremental reuse starts on later builds in that folder.
