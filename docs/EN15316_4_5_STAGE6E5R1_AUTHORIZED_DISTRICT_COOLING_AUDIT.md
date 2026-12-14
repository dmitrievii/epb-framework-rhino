# Stage 6E.5R1 — EN 15316-4-5 × ÖNORM H 5058-1/H 5050-1 — qualified national district-cooling conversion

Date: 2026-10-31. Source: Stage 6E.5 ZIP, **not a completed native-Rhino certification release**.

## Normative sources

- Licensed `OENORM_H_5058-1_2025_10_15_de.pdf`, SHA-256 `53bde9c941e0b40c1021dd4700e2f8ee2c89e0ad6dfd55242bcbab60e828ebcf` (read and visually checked, not copied into distribution).
- Licensed `OENORM_H_5050-1_2025_10_15_de.pdf`, SHA-256 `9576f9c34d59df1486f0b4dd19945ce576c39015616cf774b9ca0c842c3353f6` (read and visually checked, not copied into distribution).
- OIB-Richtlinie 6:2025 §7: https://www.oib.or.at/richtlinien/oib-richtlinien-2025/oib-richtlinie-6/ (annual carrier factors; no universal purchased Fernkälte category).
- Historical *network-specific* city-of-Vienna publication (2015 decision, 2020 memo): https://www.wien.gv.at/pdf/ma37/merkblatt-waermschutz-2020.pdf (Fernkälte Wien example: PE total .42, non-renewable .13, renewable .29, CO₂eq 42 g/kWh). **Historical data only, not automatically applicable to 2025/2026**.

## Source-to-executable crosswalk

| Normative source | Functionality | Implementation |
|---|---|---|
| H5058-1 §9.6 Eq.(25) | Q_C,FK,a = 1.04 × Q*_C,Ber,a | `H5058CoolingCalculator`, `H5058EquationKernel.Eq25DistrictCoolingAnnualFinalEnergy` |
| H5058-1 §11 Eq.(61) | Purchased chilling is separate from on-site compressor/absorption energy and electric auxiliaries | `H5058CoolingCalculator.ToH5050Transfer` |
| H5050-1 §9.1 Eqs.(93), (106) | Annual/monthly primary energy for KEB with separate cooling auxiliaries | `H5050ScenarioCalculator` + typed regulatory approval |
| H5050-1 §9.2 Eqs.(119), (132) | CO2eq for KEB and cooling auxiliaries | same |
| H5050-1 §9.3 Eqs.(140)–(142) | Monthly distribution of annual KEB and electrical auxiliaries | legacy H5050 monthly materializer; preserved |
| EN15316-4-5 §6/7 | Source-specific network indicators | kept as **non-additive supplier evidence**, not automatically national factors |

## Changes made

1. **Removed the blanket H5050 rejection:** `H5050ScenarioCalculator.Calculate` accepts physically imported `DistrictCoolingUnrated` through `H5050DistrictCoolingConversionApproval`; an arbitrary factor resolver cannot bypass the approval requirement.
2. **Strict documented approval:** captures competent authority, authority-decision ID, 2025 applicability, network/supplier/meter identity, effective period, document SHA-256, explicit external-review confirmation and 12 month-specific numerical factors. This metadata is **not an automated authentication of the legal act**.
3. **Factor consistency:** requires non-negative finite factors; total PE = renewable + non-renewable PE; CO₂eq in g/kWh; consistent source citation for every month. No default Fernkälte coefficient is invented.
4. **Multizone closure:** a single external network can have several approved, individually metered building zones. Duplicate meters and disagreement between summed physical meters and the H5050 imported-chilled series fail explicitly. Differing conversion-factor profiles for separate networks remain unsupported in the *single aggregated carrier* API; there is no invented weighted average.
5. **H5058 Eq.(25):** the legacy `UseDistrictCoolingSupplyFactor=false` path now throws for district cooling instead of silently using 1.00. Normative calculation always multiplies by 1.04.
6. **Separate modeled/metered series:** `H5058NativeDistrictCoolingBoundary.Reconcile(..., requireModeledAndMeterAgreement:false)` stores physical meter minus normative modeled difference; strict default remains available for equal-basis parity checks.
7. **EawCalculationRequest:** explicit typed `DistrictCoolingConversionApproval` is passed through `H5050ScenarioMaterializer` to each H5050 scenario. Existing Zone Manager district networks, no-double-counting and separate electric auxiliaries are preserved. Existing UI does **not yet independently collect/verify legal approval documents**.

## Mathematical replay (illustrative, NOT an actual 2025 approval)

With physically supplied chilled energy 5 kWh each month and cooling auxiliaries 0.2 kWh/month, a **TEST-ONLY** explicit authorization with historical Vienna-like illustrative factors (PEtotal 0.42, PEnren 0.13, PEren 0.29, CO₂eq 42 g/kWh) gives annual:

- Final energy: 60 + 2.4 = 62.4 kWh.
- PEtotal: 60 × 0.42 + 2.4 × 1.43 = 28.632 kWh.
- PEnren: 60 × 0.13 + 2.4 × 0.43 = 8.832 kWh.
- PEren: 60 × 0.29 + 2.4 × 1.00 = 19.8 kWh.
- CO₂eq: 60 × 0.042 + 2.4 × 0.074 = 2.6976 kg.

These are regression fixtures, **not** permission to use the historical Vienna value in a current Energieausweis.

## Verification matrix

- R1 specific tests: **59/59 PASS** (including historical Stage6E5 tests and approval tests).
- Stage6E3: **87/87 PASS**; Stage6E4 and embedded Stage6E3: **134/134 PASS**.
- Stage6E2R1 Python parity regression: **276/276 PASS**.
- Stage6E1 Frozen Contract: **46/46 PASS**.
- Stage6C9 Shared Plant: **31/31 PASS**.
- .NET8 monolithic Grasshopper API-stub: **0 errors, 0 warnings**.
- Strict stub cold-load: **135 GH components**, **2306 source-defined types**, no external IVANCALC DLL references; inventory SHA-256 `eab076d8b3886ba0f68e041cbf4272ff8d1424e0b4c126af504b5ea891db2c1d`.

## Completion criteria and remaining limits

**Complete as implementation:** physical Fernkälte and conditional authorized factor-based PEB/CO₂eq calculation. No default factor or automatic unauthorized relabeling. Real-world certification remains conditional on independently verifying that the referenced regulatory decision actually covers the network, submission region and period; programmatic `AuthorityDecisionExternallyConfirmed` cannot prove legal validity. Monthly factor sourcing must be equally documented.

**Not validated:** real Windows Rhino8/Grasshopper UI and round-trip document persistence. Preexisting full `.sln` CS0433 conflicting legacy test projects not fixed. The Grasshopper Zone Manager has not gained a dedicated regulatory-approval GUI; the typed field can be bound by host integration. Multiple dissimilar cooling-network factors in one aggregated H5050 row are not supported.

No licensed ÖNORM PDF is distributed. Existing Windows `build.bat` and `install.bat` remain unchanged.
