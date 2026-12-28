# Independent AT2025 monthly building campaign

The campaign creates 32 new building models in memory. All inputs are declared in the recipe. No historical identifiers, frozen results, comparison input ports, or corpus files supply values. Each positive recipe declares exposed slabs, opaque walls and flat roofs, thermal layers, a B 8110-5 usage profile, a valid site, equipment selections, and any project-specific ratings needed by the probe. The multi-zone recipes model separately exposed pavilions with shared building services where the selected equipment authoring allows it.

The managed runner uses the same Zone Manager, EPB Model, and Calculate components as the ordinary monthly canvas. Pure equipment controls for CHP and bivalent generation run separately and cannot publish building energy. The compact evidence records actual state identities, holds, service paths, monthly energy and diagnostic equipment receipts. The quick and full validators run this campaign as its own gate.

## Independent checks

- The opaque envelope oracle uses layer resistances, directional surface resistances, and independently computed external areas. The temporary thermal-bridge allowance follows ÖNORM B 8110-6-1:2025-10, Eq. (12), PDF p. 24.
- Residential useful DHW is calculated separately from the gross floor area, the usage calendar and the residential intensity in ÖNORM B 8110-5:2025-10, Table 9, PDF p. 13. The monthly calculation follows ÖNORM H 5056-1:2025-10, Eq. (8), PDF p. 31.
- Carrier rows are recombined month by month using the H 5050-1:2025-10 aggregation boundary in §7.6, PDF pp. 24–25. The carrier factors are independently transcribed from OIB-Richtlinie 6, September 2025, §7, PDF p. 17. Annual specific indicators are checked against the sum of those monthly calculations.
- The heat-pump checks reconcile electrical and environmental input with the heating and DHW inlets and check reciprocal `f0` sensitivity at fixed duty. See H 5056-1:2025-10, Eqs. (123)–(136), PDF pp. 60–61, and Table 41, PDF p. 65. The overload control uses the production capacity guard and verifies that the independently executed RK states and Allowable SK survive.
- Paired cases test insulation, pipe length, circulation, cylinder size, heat recovery, installed cooling and elevation. The site-elevation pair checks the monthly vectors for all six state identities. The actual heat-pump quality-factor pair also reveals a dependency in the comparative Allowable plant route, described below.
- Equipment-only controls compare CHP heat, fuel, coproduct and auxiliary energy to independently declared operating hours and efficiencies. The two bivalent controls check above- and below-threshold dispatch and the per-device first law on declared constant performance.

## Observed production boundaries

| Scope | Managed result |
|---|---|
| 25 building models | 150 published comparative states across Actual, Reference Ventilation and Allowable in RK and SK. The campaign establishes no statutory admission. |
| Shared district with district cooling | The office reaches the shared-generator ownership guard. This combination needs a source-supported common settlement. |
| Two solar DHW systems | Collector geometry and product resolve through Solar Thermal. The new collector and service combinations are outside the current execution contract. EPB Model stops before Calculate. |
| Two bivalent systems | The editor materializes the explicit two-generator draft and EPB Model rejects the unqualified ordinary monthly route. Independent equipment controls execute both strategies. |
| Two CHP systems | The ordinary attempt yields no six-state result for the authored CHP installation. The nameplate contract lacks a production binding for the independent monthly dispatch and service allocation. Separate physical CHP controls use explicit efficiencies and a complete dispatch schedule. |

The symmetric district pavilions exercise the zero floor in H 5056-1:2025-10, Eq. (15), PDF p. 32. The prior check rejected Actual RK in July because the unfloored balance was approximately −128.842 kWh. Each pavilion has zero inlet in this month. The corrected calculation verifies zero heating energy, zero heating generation loss and zero heating pump electricity, with the DHW purchase retained. In Actual SK the same month has positive heating demand. The checks independently reconstruct both services and compare ordinary Calculate with the shared district operator's four installed-state receipts.

The comparative Allowable heat-pump outputs respond to the installed heat pump's declared quality factor. RK/SK and demand-state independence are exercised, but the campaign does not establish independent normative equipment selection for that route. Several district publications also return a zero generator-final metric while the carrier ledger contains positive district purchases. The campaign checks those purchases independently and records both quantities so the reporting gap stays visible.

The three separate negative controls exercise disconnected DHW circulation, an absent bivalence threshold, and an undersized heat pump. In the capacity case Actual SK and Reference Ventilation SK hold their own energy ledgers. The other four states publish comparative energy and the incomplete result carries no statutory requirement.

Run `python build/dev_validate.py --quick` in the selected build lane. Find `blind-generalization/blind-generalization.json` in the run's evidence archive. The campaign runs through managed Grasshopper stubs.
