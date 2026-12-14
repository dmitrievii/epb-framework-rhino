# REF18E HF4 HF4 RECOVERY + HF5 request module

Status: reconstructed from the verified HF3 archive; managed regression PASS, Windows/Rhino pending. Not the lost original HF4 archive or a fully integrated HF5. Parent SHA-256: `31e800776a57edb771e3c8f0e5b82b116b45a5351b12a330bb14c6c5b3120942`.

## Restored functionality
- Plant groups table groups declared physical generator IDs by heating/cooling service and connected AHUs. Presence in source choices is not a Calculate-admission certificate.
- RebindCommonPlant stages a single common source pair, validates the exact existing and resulting owner roster using the established validator, preserves other fields, and returns the original raw inventory on a no-op. Unknown/colliding/unsupported mixed pairs are rejected. The existing Apply inventory transaction remains the only commit path.
- Selected AHU source-link graph uses declared generator and circuit links, not inferred serial airflow order. Diagnostics identify unresolved IDs, multiple groups and method restrictions. Windows UI syntax verified; interactive execution not tested.
- Existing HF3 variable branch and section editors retained. No zone-menu changes, no solver equation/operator changes and no relaxation of the native MONTHLY or HOURLY source guards.
- Existing HF5 H505xMonthlyGeneratorRequests.cs copied unchanged into the real Orchestration project. Tests now link the production source against actual Eaw.Core and Normative.At2025 assemblies rather than copied primitive types. The module is not called by ordinary Calculate and performs no statutory settlement.

## Executed qualification
- Full managed build (final UI-only changes included): 0 warnings, 0 errors. First cold build exceeded time limit; incremental retry and final rebuild passed.
- 58/58 original AHU tests; rebind probe 32/32 including 12 added checks (other 20 are inherited fixture prerequisites).
- 35/35 HF5 routing tests with actual core/normative assemblies. Six scenario identities tested. No integrated normative calculation established.
- 15/15 ordinary MONTHLY projects, 90/90 exact states, 155/155 targeted checks. Historical replay 44 configurations, 88 exact full receipts, 528 exact states over both replay paths, 264 direct report states, 1,584 annual comparisons. 44 requirement exports and 38 managed equipment chunk roundtrips. No newly source-closed statutory states; historical Partial statuses preserved.
- HOURLY through the standard managed components: 92/92 baseline, 95/95 variable branches, 93/93 three AHUs = 280/280. 342,144 device receipt rows (including warm-up); 432 independently aggregated monthly vectors, maximum aggregation difference 0 kWh. All 15 comparison exports byte-identical to HF3. Current generator choices and RebindCommonPlant were used before the ordinary inventory transaction; no sensitivity to an alternative installed source established. Fixtures use common generators; no DHW or national posting.
- Five native branch source syntax checks passed after the final UI changes. No native build or interactive Windows/Rhino execution. Full historical HOURLY corpus not executed.

## Next
Integrate H5057 physical owner projections with validated H5056/H5058 generator-group operations, recoverable losses and independent H5050 Actual/Ref/Zul. The paired hourly dispatcher and native MONTHLY multi-AHU guards remain unchanged. This reconstruction does not claim independent group settlement or new normative admission.

## Installation
Apply the separately distributed recovery patch to the exact original HF3 ZIP, which creates a clean cumulative source directory. Run START_REF18E_HF4_HF4_RECOVERY.bat from that directory with Rhino closed. This builds and validates the native GHA before installation. If the build or source validation fails, do not use an older GHA as evidence. Run the native checklist and roundtrip script; use COLLECT_REF18E_HF4_HF4_RECOVERY_EVIDENCE.bat to collect evidence. Keep HF3 intact. The patch application is not itself an installation.
