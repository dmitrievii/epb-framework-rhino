# Independent AT2025 monthly building campaign

The campaign creates 32 new building models in memory. All inputs are declared in the recipe. No historical identifiers, frozen results, comparison input ports, or corpus files supply values. Each positive recipe declares exposed slabs, opaque walls and flat roofs, thermal layers, a B 8110-5 usage profile, a valid site, equipment selections, and any project-specific ratings needed by the probe. The multi-zone recipes model separately exposed pavilions with shared building services where the selected equipment authoring allows it.

The managed runner uses the same Zone Manager, EPB Model, and Calculate components as the ordinary monthly canvas. Pure equipment controls for CHP and bivalent generation run separately and cannot publish building energy. The compact evidence records actual state identities, holds, service paths, monthly energy and diagnostic equipment receipts. The quick and full validators run this campaign as its own gate.

## Independent checks

- The opaque envelope oracle uses layer resistances, directional surface resistances, and independently computed external areas. The temporary thermal-bridge allowance follows ÖNORM B 8110-6-1:2025-10, Eq. (12), PDF p. 24.
- Residential useful DHW is calculated separately from the gross floor area, the usage calendar and the residential intensity in ÖNORM B 8110-5:2025-10, Table 9, PDF p. 13. The monthly calculation follows ÖNORM H 5056-1:2025-10, Eq. (8), PDF p. 31.
- Carrier rows are recombined month by month using the H 5050-1:2025-10 aggregation boundary in §7.6, PDF pp. 24–25. The carrier factors are independently transcribed from OIB-Richtlinie 6, September 2025, §7, PDF p. 17. Annual specific indicators are checked against the sum of those monthly calculations.
- The heat-pump checks reconcile electrical and environmental input with the heating and DHW inlets and check reciprocal `f0` sensitivity at fixed duty. See H 5056-1:2025-10, Eqs. (123)–(136), PDF pp. 60–61, and Table 41, PDF p. 65. The overload control uses the production capacity guard and verifies that the independently executed RK states and Allowable SK survive.
- Paired cases test insulation, pipe length, circulation, cylinder size, heat recovery, installed cooling and elevation. The site-elevation pair checks monthly vectors for all six state identities. The air/water heat-pump pair checks that the installed quality factor affects Actual compressor energy while the Allowable heating and DHW compressor vectors remain identical.
- Equipment-only controls check CHP heat, fuel, coproduct, auxiliary energy and the independently transcribed H 5056-1:2025-10 Table 68 non-modulating Otto rating. The two bivalent controls check above- and below-threshold dispatch and the per-device first law on declared constant performance. The solar collector controls compare uncapped gross aperture potential for RK and SK against Eqs. (176)–(177) and Tables 50–51, PDF pp. 71–72. Storage and service delivery are outside that gross-potential calculation.

## Observed production boundaries

| Scope | Managed result |
|---|---|
| 25 building models | 150 published comparative states across Actual, Reference Ventilation and Allowable in RK and SK. The campaign establishes no statutory admission. |
| Shared district with district cooling | The shared heating generator has two zone owners, so exclusive-zone monthly settlement refuses it. This mixed topology needs common settlement and authorized district-cooling conversion factors for PEB and CO₂eq. OIB-Richtlinie 6, September 2025, §7, PDF p. 17, supplies no district-cooling factor. |
| Two solar DHW systems | Collector geometry and Table 50 product resolve. The declaration specifies a cylinder and total pipe length. Charging-register ownership, effective connected capacity and pipe-loss assignment still need a service binding for the gas-backed DHW topology. EPB Model holds. |
| Two bivalent systems | The draft backup boiler lacks the H 5056-1 §18 equipment selector for installed calculations. The declared room-heating changeover alone supplies no independent monthly heating/DHW settlement. EPB Model holds. |
| Two CHP systems | The nameplate declarations are outside the frozen Zone Manager service graph. EPB Model rejects that mismatch. The ordinary route still needs heating/DHW, storage and backup ownership plus a heat-led operating schedule. Separate equipment receipts have explicit efficiencies and runtime. |

The symmetric district pavilions exercise the zero floor in H 5056-1:2025-10, Eq. (15), PDF p. 32. The prior check rejected Actual RK in July because the unfloored balance was approximately −128.842 kWh. Each pavilion has zero inlet in this month. The corrected calculation verifies zero heating energy, zero heating generation loss and zero heating pump electricity, with the DHW purchase retained. In Actual SK the same month has positive heating demand. The checks independently reconstruct both services and compare ordinary Calculate with the shared district operator's four installed-state receipts.

For the air/water comparative Allowable route, OIB-Richtlinie 6, September 2025, §8 and §8.2.6, PDF pp. 17 and 19, supplies reference f0 = 0.36. The projection retains the existing rating and service topology and remains source-open. Other installed source families require independent air/water reference equipment before the same factor can apply. Several district results report zero generator-final energy alongside positive district purchases. The campaign verifies those purchases independently and records both quantities.

The three separate negative controls exercise disconnected DHW circulation, an absent bivalence threshold, and an undersized heat pump. In the capacity case Actual SK and Reference Ventilation SK hold their own energy ledgers. The other four states publish comparative energy and the incomplete result carries no statutory requirement.

Run `python build/dev_validate.py --quick` in the selected build lane. Find `blind-generalization/blind-generalization.json` in the run's evidence archive. The campaign runs through managed Grasshopper stubs.
