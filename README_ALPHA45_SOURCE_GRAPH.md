# EPB Rhino 0.7.23-alpha.45 — source graph increment (PARTIAL)

Parent: alpha.45 OWNER_HANDOFF_PARTIAL, SHA256 d73ae1a8e93e4536f124226f27cad7ae8033a151ca4f47bca773ac5f3ca2d335.

## Changes
The ordinary Zone Manager authoring path now validates the declared independent source topology separately from the solver's existing execution admission. CanonicalGroupGraph binds room heating and AHU heat/cold paths to their declared physical sources; AhuNormativeProjection uses topology resolution during materialization. Explicit RLT-only cooling declarations no longer trigger a redundant preset fallback room cooler. AhuOnlyCoolingBinding shares the existing declaration validation. Existing single-pair execution guards remain in force. Six program source files changed; no new normative equation introduced.

## Reproduction
Run VALIDATE.bat (full managed regression) or VALIDATE.bat --quick. Both include the independent source graph probe. See validation/compact/qualification/alpha45-source-graph for the actual full-run summary, compact evidence, new probe log and the manifest used for the qualified run. Source and suite inputs were checked unchanged after the run. Only history retention, package metadata/catalogue and evidence were updated for final packaging. Historical files were reverified after retention.

New probe: 25 checks in three combinations (2 heating + 1 cooling, 1 heating + 2 cooling, 2 heating + 2 cooling). It starts with a three-zone managed Zone Manager fixture, supplies explicit typed physical generator rows and exercises the production authoring/materialization logic. It does NOT prove native mouse-driven authoring or ordinary normative Calculate. Tests cover ownership, exact paths, missing sources, duplicate or overlapping ownership and retained execution guards.

Managed full run: 25 libraries, 44 historical MONTHLY configurations, 88 exact full receipts, 528 exact records across both comparison paths (264 direct report states), 15 ordinary MONTHLY projects, 3 annual HOURLY scenarios / 280 checks, 432 monthly vectors and 15 byte-identical exports. Original history 20516 files; D2 7141; E 5325 verified. Earlier historical comparison results are not a new statutory admission.

## Admission remains OPEN
Independent graph authoring is not an end-to-end statutory solver. EpbModelComponent and BuildingEnergyCalculationCoordinator retain active AHU execution restrictions. H5057 common CAV/VAV source closure (including unequal heat/moisture recovery characteristics and periods), H5056/H5058 actual generation and cooling settlement with independent sources, and complete H5050 closure still require integration. No ordinary statutory calculation of a new independent Multi-AHU topology has been admitted. Native Rhino/Windows and saved GH document acceptance NOT_RUN. Do not treat this partial package as alpha.45 final or bypass the source admission checks.
