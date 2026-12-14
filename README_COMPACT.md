# REF18E CLEAN — compact cumulative package (HF4 RECOVERY + HF5 request module)

Extract to a **new short directory**. The package is standalone relative to previous EPB archives. Prerequisites: Windows Rhino 8 for native installation, .NET SDK 8 (existing global.json), and Python 3.10+ for portable validation. Native build may restore the pinned Rhino/Grasshopper NuGet packages; no earlier EPB package is required.

- `START.bat`: builds and installs the existing native candidate, using the new compact source lock. Close Rhino first.
- `VALIDATE.bat`: full managed qualification: AHU 58 tests, rebind 32 (12 additional), request module 35, native source syntax 5, ordinary MONTHLY 15 cases/90 states + 155 targeted checks, historical 44 configurations/88 complete receipts/528 states, 24 guards, three annual HOURLY runs and independent physical audits. A Windows run may differ in newlines; comparison normalizes only CRLF to LF and reports raw byte identity separately. Other differences fail.
- `VALIDATE.bat --quick`: managed build + AHU, rebind, request, syntax and 15 ordinary MONTHLY projects. No historical 44-case or HOURLY run in quick mode.
- Linux equivalent: `bash VALIDATE.sh [--quick]` (set `DOTNET` if needed). Results are in `runs/validation/<timestamp>/`; send the compact `EVIDENCE.zip` rather than the whole output directory. Original baseline files are read-only by convention and never regenerated in place.
- Native host acceptance is separate: `validation/REF18E_HF4_HF4_RECOVERY/NATIVE_AHU_ROUNDTRIP.py`, `native-checklist.csv`, and `COLLECT_REF18E_HF4_HF4_RECOVERY_EVIDENCE.bat`.
- `VERIFY_HISTORY.bat`: validates all original files including the packed history; to reconstruct the original full tree use `VERIFY_HISTORY.bat --restore C:\EPB\RecoveredOriginal` (new path outside this package). History is byte-deduplicated; original path inventory and SHA-256 are preserved. Restoration reproduces file contents, not original ZIP metadata/compression.

## Packaging rules

All src files are byte-identical to HF4 RECOVERY. Historical test sources and normative fixtures remain available in the active tree; legacy result directories, legacy source locks, historical launchers and reports at the root are kept in the internal deduplicated archive. Old test scripts may require restoration of legacy paths; the new unified runner does not. Current active reference data includes the 15 ordinary MONTHLY full receipts, 88 historical receipt files, 15 HOURLY reference digests, and compact last-run summaries. No historical validation result is silently relabelled as a new pass.

`PACKAGE_MANIFEST.json` locks distributed immutable files (excluding itself). The source lock used by native build contains the retained source/input tree, not historical outputs. New test runs never rewrite it. After authorized source changes a new release must create new manifests, but expected numerical references must not be silently updated. Keep this release ZIP immutable if history recovery is needed later. For future release packages, use current inputs + frozen baselines + new compact evidence, not accumulated raw outputs.

Status: HF5 request module is compiled but not wired into ordinary statutory Calculate. Multi-AHU MONTHLY remains open. Native compilation and Rhino runtime acceptance are separate gates, not implied by managed qualification.
