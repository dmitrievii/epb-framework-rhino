# Stage 6G.1 — EN 15316-4-10:2017 — normative audit and frozen wind contract

## Scope and evidence

- Source standard: `BS EN 15316-4-10:2017`, 20-page original in user Library (not redistributed).
- Independent Python audit package: `reference_packages/EN15316_4_10_standard_package_v1.0_final_audit_validated.zip`, SHA-256 `813977b69b7da9505419a5c64ba2559190756fa6ccd7dd7b18fd6d1edc6ed7ca`, 66 ZIP members, CRC PASS.
- Python's own tests: 83/83 PASS. Its published release gate is `PASS_WITH_CLASSIFIED_LIMITATIONS` — **not** full end-to-end numerical validation.
- Source baseline: Stage 6F.4R3, SHA-256 `b4589b7a1fd620660441e82bd901844b9de3eeaadd34a5f081f9de12699d9fd3`, 2,991 ZIP members, CRC PASS.

## Clauses, equations and implementation policy

| Item | Source | Meaning | Status in C# Stage 6G.1 |
|---|---|---|---|
| Equation (1) | 5.5 | Mean wind speed extrapolated to hub height | Identified in Python; **not executed in C#** |
| Equation (2) | 5.5 | Weibull density and explicit class frequencies | Identified; not executed |
| Equation (3) | 5.5 | Wind kinetic power per class, W | Identified; not executed |
| Equation (4) | 5.6 | Turbine electric power using mean power factor | Identified; not executed |
| Equation (5) | 5.6 | Product of relevant component power efficiencies | Identified; not executed |
| Equation (6) | 5.7 | Class operating time from fraction and calendar hours | Identified; not executed |
| Equation (7) | 5.7 | Weibull scale factor from mean hub wind velocity | Identified; not executed |
| Equation (8) | 5.8 | Sum of monthly class electricity, W·h → kWh | Identified; not executed |

The original's Tables 1–6 and Annex A/B/C produce 9 inventoried tables. Original Clause 5.4 Table 6 uses S, XS, and Micro **indicative** categories. Clause 5.1 Table 4 provides device geometry and dimension ranges. Annex A Table A.1 has parameter names without numeric values. **Annex B Table B.1 is informative**, with α=0.14, Weibull k=2.00 and mean-power coefficient=0.2. Values must be selected explicitly, never injected during frozen-state creation.

## Frozen contract in EPB Core

`src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part410FrozenWindGenerationContract.cs`

- Static authoring identity: system-set ID, turbine ID, electrical bus ID, electricity owner and linked weather-station ID; authoring tagged as `ZONE_MANAGER:`.
- Source-tagged geometry and aerodynamic settings: rotor area/diameter, hub height, cut-in and cut-out speeds, Weibull shape, height exponent; explicit, optional rated electrical power. Enforces the declared input domain and ≤75-kW scope, not Table 6 rough-category sizing.
- Explicit route: (1) simplified equation chain with a user-selected mean coefficient or (2) manufacturer-class electrical power. The latter uses explicit, continuous speed classes, without invented interpolation or a second application of the fallback coefficient.
- Static product evidence distinguishes declared data, measurements, national choices and explicitly selected informative Annex B parameters.
- Freeze copies mutable lists into read-only snapshots; `Validate` rejects forged boundaries or non-frozen collection types. There are **no equations executed** and no generation results in this contract.
- Monthly climate receipt is a **separate dynamic data type**, with `yyyy-MM`, calendar days, source, wind station, climate scenario, reference height, reference wind speed and measured/estimated air density.
- Electrical output owner must match a documented bus binding; PV/CHP/wind devices must not duplicate a physical producer or auxiliary owner. A shared inverter/fan is not automatically turbine auxiliary load.

This Stage does **not** add a Zone Manager control, change existing Zone Manager serialized schemas, or post quantities to Calculate/H5050. `FrozenContract` is a native C# source API, ready for the next integration stage, **not** a user-editable feature.

## Known normative / validation blockers preserved (do not patch physics to fit)

1. **Annex C full replay fails** from the source's printed quantities: Python fallback computes **3174.95704777 kWh** vs printed **2984.262 kWh** (difference **190.69504777 kWh**). This is not a small rounding discrepancy.
2. **Annex C product-class replay also fails strict equality**: **2984.20988975 kWh** vs **2984.262 kWh**, difference **0.05211025 kWh**, because printed class powers are rounded and hidden precision is unavailable.
3. The printed class powers for 4–13 m/s appear inconsistent with the printed air density **1.225 kg/m³** and explicit mean-power factor **0.2**; inferred mean density would be about **1.24064 kg/m³**. No correction is silently adopted.
4. The source's 14–16 m/s power plateau has no disclosed rated capacity or authoritative product curve. No unlisted rated-power clipping is inserted.
5. The Annex C power-column header says kW but class power magnitudes used in yield arithmetic behave as W. Formula (8) must preserve explicit W·h → kWh conversion.
6. The Weibull density in Formula (2) is **not** itself a dimensionless class fraction; integration over explicit 1-m/s bins is necessary. Formula (6) expects a fraction, not a displayed percentage number.
7. National Annex replacements and authoritative measured site wind/product data are not bundled. Python's external-product validation gate explicitly FAILS (`external_reference_required`).
8. Interaction with a building electric bus (PV, CHP, wind), storage, on-site use, import/export, national accounting and Rhino-native UI is future work. Contract IDs and ownership guards do not prove electrical conservation by themselves.
9. Linux .NET 8 API-stub monolithic build is **not** native Windows Rhino 8 validation.

## Cross-system ownership frozen for Stage 6G.2/6G.3

At Stage 6G.1 there is exactly one electrical owner for each wind device and its physical output. The wind result is not boiler fuel, heat, PV, CHP, or negative H5050 final energy. Future numerical stages must output a **signed electrical generation receipt** per hour/month and reconcile it with the existing electrical bus before computing own-use, export and import. A later integration must never credit the same kWh once as wind and again as PV/CHP or as a fuel reduction. Ownership evidence is required for auxiliary devices separately.

## Validated testing scope

- Python: `cd standard_package && python -m pytest -q tests` (83 tests; Python package uses local imports)
- Stage 6G.1 C# standalone executable project: new static contract and invalid-input tests
- Monolithic Grasshopper `UseGrasshopperStubs=true`, `MonolithicGhaBuild=true`
- Grasshopper cold-load validates exact component inventory and source-defined type-name SHA-256
- Native Windows/Rhino 8: **NOT TESTED**

## Next stage

Stage 6G.2 — implement wind physics (1)–(8) with direct Python parity using both fallback and manufacturer product-class paths, plus numerical tests for unit conversion, 1-m/s bin integration, leap-month hours, and Annex C's classified nonclosure. Do not claim end-to-end Annex C validation until the source issue is adjudicated from independent evidence.
