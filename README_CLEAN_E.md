# EPB CLEAN E — compact reproducible validation

This package consolidates the defined D2 managed qualification; the production source tree is byte-identical to D2. Historical validation directories and older reports/audit inventories are no longer in the active validation tree. They remain losslessly recoverable from the history included in this same ZIP. The complete D2 file tree can be restored to an external directory, including old tests and paths. Old standalone test scripts outside the current validation entry point may require that restored tree; their independent executability has not been requalified.

## Commands

- `START.bat`: Windows native build/install candidate (Rhino 8/.NET 8 required; native acceptance separate).
- `VALIDATE.bat`: full defined managed suite; `VALIDATE.bat --quick`: managed contracts and ordinary MONTHLY subset; `VALIDATE.bat --list`: scope and suite roster. Linux equivalent: `bash VALIDATE.sh`.
- `VALIDATE.bat --verify-legacy`: verify all D2 file bytes, without restoring.
- `VALIDATE.bat --restore-legacy C:\\EPB_D2_RESTORED`: restore the D2 tree to a new directory outside the package. Run old campaigns from there, not the current active tree. Restoration is lossless at file-content level (not original ZIP metadata).
- `AUDIT.bat` / `bash AUDIT.sh`: active architecture and contract checks; `VERIFY_HISTORY.bat`: original 20,516 file verification.

The active tests are under `validation/suites`, the frozen ordinary and historical MONTHLY receipts under `validation/baselines/monthly`, and the authoring fixture inputs under `validation/fixtures/monthly/inputs`. All numerical receipts and inputs were copied byte-for-byte, not rebaselined. `validation/compact/suite-catalog.json` freezes the input roster; normative reference directories are retained. The four monthly replay harnesses are now persistent projects with shared code and common references; no textual source injection is needed at runtime. Active and historical test scopes are distinct. Full means the defined D2 compact managed regression (44 monthly configurations and 3 annual hourly scenarios), not all historical hourly campaigns or statutory approval. Native Rhino `.gh` execution and new normative Multi-AHU admission remain open.

New outputs go to `runs/validation/<run-id>/`, with a compact `EVIDENCE.zip` and machine-readable `SUMMARY.json`. Never put raw runs or build caches into releases. Historic original and D2 snapshot manifests reference retained content by hash; when modifying a referenced active file in a future release, preserve its former bytes in the corresponding content store and migrate its index before editing. The restore tool checks the complete D2 file roster. The old script/project names are preserved only where compatibility or retained historical tools require them; CLEAN F handles packaging/build consolidation.
