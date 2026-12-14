# EPB Rhino 0.7.23-alpha.45 — partial topology integration candidate

Single source distribution; research release candidate, not native Rhino acceptance.

## Windows / Rhino 8 (.NET 8)

Extract into a new directory. Install the .NET 8 SDK (8.0.100 or later 8.0 feature band), Python 3 for validation, and Rhino 8 with Grasshopper. Native build restores the pinned Rhino/Grasshopper SDK packages from NuGet, so network or an existing package cache is needed. Close Rhino before installing. Run `START.bat` to build, validate native metadata, and install the single canonical GHA. `START.bat --build-only` builds without installing. Build receipts are in `artifacts/native/runs`; the GHA is in `dist`. Do not reuse a binary if START fails. The installer backs up replaced files and rolls back on reported failure.

## Development and validation

- `EPB.sln`: managed production projects, stub project and metadata gate. Native-only BuildingCreator.Rhino is built via the monolithic native GHA route instead.
- `python build/managed.py`: managed Grasshopper dependency closure and PE version checks (stubs; not installable).
- `python build/managed.py --solution`: all projects in managed solution, with PE metadata checks and three negative version checks.
- `VALIDATE.bat` / `bash VALIDATE.sh`: full defined managed suite; `--quick` for short suite; `--list` for scope. Evidence under `runs/validation`.
- `AUDIT.bat` / `bash AUDIT.sh`: architecture and contract checks.
- `VERIFY_HISTORY.bat`: verify original historical snapshot. `VALIDATE.bat --verify-legacy` verifies D2; `--restore-legacy <new-directory>` restores it. `python validation/compact/restore_legacy.py --snapshot E` verifies E; add `--restore <new-directory>` to reconstruct E exactly.
- `python build/package.py`: verify release package and native input manifests. Explicit developer-only `--refresh` updates locks after authorized edits; `--pack <new-external-zip>` creates a verified distribution. Generated outputs are excluded.
- `build/Version.props`: semantic product/file version authority. Existing CLR assembly identity versions are preserved separately for compatibility.
- Native host acceptance: open a populated test copy; use `validation/native/NATIVE_AHU_ROUNDTRIP.py` in Rhino ScriptEditor and complete `validation/native/native-checklist.csv`; collect with `COLLECT_NATIVE_EVIDENCE.bat`.

Historical build scripts and the old solution are retained in the E/D2 snapshots, not active release paths. Contract provenance, old diagnostic wire values, and physical identifiers remain unchanged. No new normative MONTHLY Multi-AHU admission is included. Native Windows compilation, installer/rollback execution and GH archive interaction require native verification.

Alpha.45 separates paired AHU authoring from calculation admission and adds canonical conditioned-path binding. See README_ALPHA45.md for exact scope and test evidence. New independent groups remain blocked from unqualified native calculations.

## Latest alpha.45 increment
See [source graph integration status and qualification](README_ALPHA45_SOURCE_GRAPH.md). This is a partial candidate, not statutory Multi-AHU admission.

## GitHub engineering workflow

This distribution is prepared for the initial private GitHub import. See [GITHUB_SETUP.md](GITHUB_SETUP.md) (Russian instructions), [AGENTS.md](AGENTS.md), and [engineering start page](docs/engineering/START_HERE.md). Use INIT_GIT.bat for GitHub Desktop or PUBLISH_GITHUB.bat for an existing empty private repository. Use DEV_VALIDATE.bat for edited checkouts, VALIDATE.bat for unchanged released packages. No new numerical functionality was introduced by the Git preparation. The native host and new ordinary Multi-AHU remain open.
