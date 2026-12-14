# IVANCALC EPB Rhino — Repair8a–d: H5056 actual-system routing and numerical transparency

**Baseline:** Phase 7.23.12 Stage E RC1 Repair7. **Status:** source candidate; limited, incomplete Repair8a–d integration, **NOT** complete normative or Rhino acceptance.
**Standards reviewed:** user-supplied ÖNORM H 5056-1:2025-10 (§§7–9, 13, 18; Tables 4–45), H 5056-2:2025-10 (§§4–11 validation scenarios), OIB RL6:2025 §§8.1–8.3. Standard PDFs are not redistributed in this ZIP.

## Implemented changes and precise scope

### Repair8a — production dispatch / scoped blockers (PARTIAL)
1. Legacy H5056-2 source-semantic gates PH53/PH54 and CHP gate run on **legacy preset generator** only. When `IndependentProductionGenerator=true`, source closure must come from the actual independently executed generator, not a source finding on the borrowed service topology. The new guard does NOT claim generic generator numerics are validated.
2. Historical room-heater Eq94 emission bypass cannot bleed into an independently selected generator.
3. Unknown actual generic boiler construction year can no longer silently become 2025 during §18 selection. It produces targeted `EAW-H5056-YEAR-001`.
4. Independent generic gas heat pump no longer silently maps every gas motor / adsorption / absorption machine to the gas-absorption validation fixture. It produces `EAW-H5056-HP-GAS-TECH-001` until subtype and production algorithm are explicitly supported. The **literal H5056-2 gas-absorption validation case remains intact**.
5. Standard generic authoring still assumes new construction year 2025 unless a detailed generator is authored: now emits `EAW-GH-PRESET-112` warning describing this as an *assumption* rather than unknown equipment age; generic auto-sized nominal power also labelled an *engineering assumption*.

### Repair8b — equipment authoring (PARTIAL)
6. An explicit installed `HeatingStorageAuthoring` is no longer thrown away because H5056-2 historical service fixture omitted heating storage. If the required storage row cannot be source-resolved, calculation fails explicitly rather than dropping losses.
7. Full independent DHW E–D–G–S authoring, zone/service equipment-id routing and override persistence are **not implemented** in this increment. UI retains previous supported editability and read-only unavailable parameters. Do not mistake the enhanced text readouts for new DHW editing functionality.

### Repair8c — heat pump numeric paths (PARTIAL)
8. Existing **actual-system** Table41 source/period-specific factors are preserved; new readout explicitly states source family, period, effective f0 and distinguishes it from OIB reference f0=0.36.
9. Gas motor/adsorption/zeolite routes remain numerically unsupported, accurately reported as `NUMERICAL_ROUTE_NOT_IMPLEMENTED`, not normatively prohibited.
10. Combined RH+DHW runtime under H5056 §9.3 is **not yet implemented**. Existing fail-closed policy remains: the printed standard supports the combination but the current solver lacks a shared interval operating-state model. Unvalidated deblocking would produce untrustworthy COP/EEB.
11. Table43/45 non-air/non-groundwater source families and measured-COP paths remain pending.

### Repair8d — derived numerical effect and UI readout (PARTIAL)
12. New source-backed `H5056ZoneHeatingDhwSystemResult.AnnualEdsGLedgerKilowattHours()` exposes the *actually computed* annual emission/distribution/storage/generation losses for Heating and DHW plus HP environmental energy, electrical/gas generator use and service auxiliary consumption. **No parallel heuristic UI calculator** is introduced.
13. Zone Manager grey readouts now explain the consequence of emitter/control choice (qH,WA), distribution/length/insulation/temperature (QH,WV), generator year/period and Table41 f0, thermal storage losses (QH,WS), and generator COP, environmental yield, final energy. They show selected actual numerical **inputs** and formulas, not fabricated post-solver annual results.
14. Integration of calculated monthly/annual H5056-ledger back **into Zone Manager UI** is pending a proper result handoff from `Calculate`; the new result-side API makes it possible without recomputation.

## Explicit blockers: remove unjustified vs keep justified

| Guard | Repair8 decision | Rationale |
|---|---|---|
| PH53/PH54 tied to historical fixture | **Narrowed** to generator genuinely executed via fixture | A service topology is not an equipment-technology ban |
| Generic GasHeatPump auto gas absorption | **Replaced** by typed technology requirement | OIB §§8.2.11 recognizes multiple mechanisms; only one existing numeric gas route |
| Existing generator with unknown construction year | **Explicit input required** in detailed authoring | H5056 §18 and Table41 depend on age; '2025' cannot silently mean 'unknown' |
| Combined HP RH+DHW | **Retained, scoped numeric blocker** | §9.3 allows it, but this implementation cannot yet demonstrate shared interval runtime and partload |
| Brine/DX/wastewater/compact DHW heat pumps | **Retained, relabel as unimplemented** | Table41 alone does not close Table43/45 generator execution |
| Explicitly authored heating buffer ignored by legacy service fixture | **Fixed or source-blocked** | Installed storage must not vanish from EEB |
| Independent detailed DHW E–D–G–S controls | **Not advertised** | No finished numerical binding and persistent UI yet |

## Numeric selection → consequences map

| User selection | Actual normative inputs | Effect to trace after Calculate |
|---|---|---|
| Room control | Table22 + Eq65 | qH,WA and monthly Heating/EmissionLoss |
| Emitter | Table23; Table26 branch lengths; heating flow temperature | qH,WA, QH,WV and HP COP |
| Cost accounting | Table24 | qH,WA |
| Distribution pipe length and number of system units | Tables25/26 | QH,WV / recovery |
| Pipe insulation, location, fittings | Tables27/28 | Specific losses, recoverable fraction, QH,WV |
| Heating buffer (present), volume/year/location/connections | Tables29–34, Eq71–72 | Heating/StorageLoss; generation thermal input |
| Generator tech, age, power, operation | §8.5/§18 or §9, Tables35–45 | GenerationLoss, f0/COP, env yield, carrier, Qaux |
| DHW tap/control/billing | Tables4–5 | DHW/EmissionLoss |
| DHW pipe/circulation, position/insulation | Tables6–11 | DHW/DistributionLoss and pump electricity |
| DHW storage type/volume/year | Tables12–17 | DHW/StorageLoss, recoverable losses |
| DHW generator shared/separate | §§7.5, 9.3 | Generator identity, runtime, service allocation; NOT YET authorable for all configurations |

## Validation evidence

- 21/21 deterministic source-structure assertions PASS. These verify patterns and preserved contracts only, **not** C# compilation or numerical accuracy.
- `tools/IVANCALC.Eaw.H5056.Repair8Regression`: new standalone .NET8 numerical-source assertions for Table41 (per source family, periods) and technology registry consistency. **Created, not executed here** because this environment lacks dotnet SDK and has no network to acquire one.
- `scripts/RUN_H5056_REPAIR8_GATE.ps1`: Windows gate for Stub build, H5056 Repair8 focused tests, StageA source regessions; **not executed**.
- Strict cold-load census and native Rhino UI acceptance **not run**; no source identity changes to GH components intended.
- H5056-2 monthly/annual reference vector tests and all end-to-end sensitivity scenarios **not run**. Consequently none of the 16 user templates is newly certified by this patch.

## Next required steps to close entire Repair8a–d

1. Typed `DHW generator ownership` explicit from final System Set, separate electric/HP/shared, with storage and circulation. No silent H5056-2 Table45 direct-electric fallback in production.
2. H5056 §9.3 joint runtime + one interval capacity and PLF model for shared HP RH+DHW, verified on independent demand combinations before releasing blocker.
3. Gas motor / gas absorption / adsorption typed generator dispatch and technology-specific equations; Brine/DX/wastewater/compact DHW Table43/45 and source-temperature dispatch.
4. Project-owned full Heating/DHW E–D–G–S authoring, persisted in GH and assigned to canonical equipment IDs: insulation, circuits, controls, actual year, installed nominal power, pipe length, heating/DHW stores, circulation, auxiliary equipment.
5. Production `Calculate` → Zone Manager numerical result handshake (monthly + annual trace) and UI native sensitivity tests for *every* editable control; compare all applicable Part2 cases, preserve source provenance and controlled error classification.
6. Windows C# build, strict MonolithicColdLoad, native Rhino 8 smoke and legacy GH document migration. This archive is **not a ready-to-install GHA**.
