# EPB Rhino — EN 16798-5-1 Stage F: AHU State-Chain Native Integration

**Status: PARTIAL VALIDATED; H5057/H5050 NATIVE OWNERSHIP HOLD.**

Baseline: Stage E `EPB_Rhino_EN16798_5_1_STAGE_E_NATIVE_AHU_ENERGY_PARTIAL_FULL_SOURCE.zip`.
Source: user-provided `standard_package_v0.30_authoritative_validation_and_release_readiness.zip` and `Demo_EN_16798-5-1_2026-05-12.xlsm` (unmodified copies included). The prior v0.31 workbook audit found several unresolved normative–workbook conflicts. Neither workbook macros nor control alternatives are silently treated as authoritative.

## Changed production behavior

- Added `En16798Part51StageFStateChain.cs` in **existing** BuildingIntegration assembly: 19 newly tested independent state/physics operators plus a source-driven one-zone AHU sequence.
- Selected EN 16798-5-1 operations include HR temperature branches (39a–d), moisture recovery, moisture-efficiency factor pathways, min outdoor fractions (35a/b), recirculation temperature/humidity mixing, current outdoor fraction (38), cooling targets, post-humidifier humidity, non-steam humidifier temperature effect, fan temperature rise, heating output temperature and variable flow operation.
- Active `Resolve` supports one physical AHU in one zone, **uncontrolled HR temperature pathway only** (39a), explicit source-dependent humidity recovery, cooling/dehumidification, humidifier, heating coil and fan heat. It audits independently supplied actual coil energy/water source receipts and rejects mismatches with the already executed EN 16798-7 physical airflow and ISO 52016 mechanical-supply temperature.
- Active recirculation **is blocked (HOLD)** until a plant-level full AHU fan/coil supply rate is independently sourced. The EN 16798-7 outdoor mechanical flow alone does not determine circulation through a recirculating AHU. The isolated equations are available with separate Python parity tests, but are **not** admitted for automatic production energy calculation.
- The standard `EawModel`/`StageCCalculateRuntime` now accepts optional `NativeEn16798Part51AhuStageFStateByZoneId` for read-only checking against *executed* physical airflow and ISO 52016. The optional Stage E raw-energy source and Stage F state-energy source **cannot be present simultaneously**.
- No new H5050 postings and no competing EN/H505x methods. All national electricity/coil ownership remains with the existing ledger.

## Independent numerical evidence

- **456/456** deterministic C#–Python comparisons, 24 vectors for each of **19** newly selected operations. Source-linked oracle generator and unmodified v0.30 Python ZIP included.
- **479/479** Stage F assertions, including the 456 parity comparisons, coupled AHU sensible/latent energy and water balance, independent source mismatch/negative tests, ordinary-year 8,760 SITE hours and leap-year 8,784 REFERENCE hours, source provenance and monthly ledger no-double-posting constraints.
- Stage E prior nine energy relations **243/243 PASS**.
- EN 16798-7 Stage C true ISO 52016 annual coupling **24/24 PASS**.
- EN 16798-7 Stage D full declared Python–C# parity **1,520/1,520 PASS**, with 28 negative cases.
- EN 15316 shared storage Stage R15 **14/14 PASS**.
- .NET 8 monolithic strict Grasshopper-stub build **0 errors / 0 warnings**; stub cold-load **135 GH components**, **2,508 source-defined types**, **0 external IVANCALC assembly references**.
- All above are numerical or Linux stub checks, **not** an execution in Windows/Rhino 8. The Stage F snapshot is newly versioned, and historic GH census JSON files and component GUIDs are unchanged.

## Physical conservation and national scope

1. Mechanically sourced EN16798-7 actual airflow drives the AHU source chain. Infiltration and free window air remain outside AHU energy.
2. Stage F verifies sensible supply temperature against the **actual executed** ISO 52016 source boundary. No extra thermal inputs are inserted into ISO 52016, because this would count supply energy twice.
3. Humidifier water is checked by mass conservation and coil cooling by sensible+latent removal; independently supplied measurements/calculations must match. This is not a dynamic zone moisture-storage solver.
4. Source AHU energy is **audited only**. Native per-device H5057/H5050 receipts must be independently identified before final electricity can be posted or full compliance claimed.
5. No national coefficients, additional heat sources, capacity/capability curves, and unrelated EN 15316 energy postings are inferred.

## OPEN / HOLD

- Full AHU variable pressure/fan controls, temperature-limited heat recovery, frost protection, rotary-wheel controls, economizer/recirculation supply fan topology, complex multizone AHUs, full Annex C/D, coupled zone humidity state, condensate/moisture storage and real Zone Manager AHU authoring.
- Python source vs normative/workbook conflicts require clause-level adjudication: Table 27 (288 vs 293), (23d)/(24d) airflow constraints, (29c) temperature cap and (77) latent-heat constant; damaged inactive workbook `Method_input!E136` remains an Excel-file defect.
- No automatic national H5057/H5050 final-energy postings; no real Windows/Rhino verification.
- Complete workbook branch activation/evidence is **not** inferred from these 456 Python parity checks.

## Reproduction

`scripts/RUN_EN16798_5_1_STAGE_F_OFFLINE.sh` requires .NET 8 on PATH. Independent oracle regeneration is documented in `validation/en16798_5_1_stage_f/README.md`; no Excel/VBA executable is required to reproduce the provided Python C# vectors.

## Clean-release verification boundary

The packed Stage F sources were extracted into an independent clean directory, where the new Stage F suite completed **479/479 PASS**. The full sequential clean-ZIP script exceeded the runtime gate and its subsequent isolated Stage E retry terminated without a test result. Consequently the Stage E, Stage C/D, R15 and monolithic build/cold-load PASS results listed above are **working-tree validation** and are **not claimed** to have been repeated successfully from that clean release archive. The clean ZIP CRC and C# source inventories are independently verified.

The 19-operation source correspondence is documented in `reports/en16798_5_1_stage_f/STAGE_F_PYTHON_CSHARP_CROSSWALK.csv`; the 456 source-matched vectors cover selected numerical inputs, not a complete operative range or external workbook branch activation.
