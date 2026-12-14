# WP-23 R7H6 E2 — Annual interaction and unmet-service qualification

**8/8 selected annual configurations passed native execution, conservation and independent service audit. Research only; not production admission.**

## Scope
Native EPB Model → R7H6PHYSICAL Calculate → Result Export V3, ordinary Grasshopper API stubs, .NET 8.0.423 Debug. Each completed case uses 744 initialization + 8760 reporting hours. 76,032 accepted hours in audited passing cases (70,080 reporting, 5,952 initialization). Scenarios are separate synthetic buildings/conditions, not additive consumption or real-building validation. Building Creator geometry and native Rhino excluded. No national energy certificate or regulatory claim. The 706 production C# files are unchanged from E1; test fixtures, independent audit and runner changed. No physics or solver tolerances relaxed.

## Annual results (kWh, initialization excluded)
| Case | Result | Room heat | Room cooling | Coil heat | Coil cooling | DHW | Purchased electricity | Initialization electricity |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| e2-shortage | PASS | 1287.625 | 0.000 | 0.000 | 0.000 | 0.000 | 321.906 | 27.793 |
| e2-bivalent | PASS | 1961.967 | 0.000 | 0.000 | 0.000 | 0.000 | 490.492 | 114.222 |
| e2-mixed | PASS | 1955.920 | 3092.237 | 0.000 | 0.000 | 0.000 | 1262.039 | 110.641 |
| e2-shared-ahu | PASS | 2255.546 | 0.000 | 1752.000 | 0.000 | 0.000 | 1188.570 | 98.645 |
| e2-wet-reheat | PASS | 0.000 | 0.000 | 8324.265 | 22868.310 | 0.000 | 9890.520 | 839.523 |
| e2-steam | PASS | 3156.575 | 0.000 | 0.000 | 0.000 | 0.000 | 2727.827 | 229.102 |
| e2-evaporative | PASS | 4521.847 | 0.000 | 0.000 | 0.000 | 0.000 | 1317.145 | 109.647 |
| e2-dhw-shortage | PASS | 0.000 | 0.000 | 0.000 | 0.000 | 730.000 | 182.500 | 15.500 |

## Installed service adequacy
Pre-dispatch requests are on the actual curtailed thermal trajectory; their sum includes repeated recovery demands, not the annual ideal-load reference of a continuously conditioned building. Degree-hours use threshold >0.01 K; installed services only. No heating/cooling netting.

| Case | Zone | Service | Requested kWh | Delivered kWh | Unserved request kWh | Unmet hours | Degree-hours K h |
|---|---|---|---:|---:|---:|---:|---:|
| e2-shortage | Z1 | Heating | 71075.853 | 643.813 | 70432.041 | 8570 | 107254.722 |
| e2-shortage | Z2 | Heating | 71073.524 | 643.812 | 70429.711 | 8570 | 107254.730 |
| e2-bivalent | Z1 | Heating | 2973.480 | 980.984 | 1992.496 | 1230 | 2848.067 |
| e2-bivalent | Z2 | Heating | 2973.396 | 980.983 | 1992.413 | 1230 | 2848.072 |
| e2-mixed | Z1 | Heating | 8795.683 | 1955.920 | 6839.763 | 8760 | 10163.201 |
| e2-mixed | Z2 | Cooling | 3092.237 | 3092.237 | 0.000 | 0 | 0.000 |
| e2-shared-ahu | Z1 | Heating | 3890.984 | 2255.546 | 1635.438 | 2396 | 2248.333 |
| e2-steam | Z1 | Heating | 6614.143 | 3156.575 | 3457.568 | 4321 | 4754.249 |
| e2-evaporative | Z1 | Heating | 16178.063 | 4521.847 | 11656.216 | 8080 | 16028.898 |

## Independent interaction checks
| Case | Max generator transfer per hour kWh | Simultaneous room heating/cooling hours | Water added kg | Condensate kg | Supply humidity shortfall hours |
|---|---:|---:|---:|---:|---:|
| e2-shortage | 0.150000 | 0 | 0.000 | 0.000 | — |
| e2-bivalent | 1.081509 | 0 | 0.000 | 0.000 | — |
| e2-mixed | 1.662721 | 2558 | 0.000 | 0.000 | — |
| e2-shared-ahu | 0.716848 | 0 | 0.000 | 0.000 | — |
| e2-wet-reheat | 2.864666 | 0 | 0.000 | 12403.798 | 8760 |
| e2-steam | 0.562152 | 0 | 2384.448 | 0.000 | 8760 |
| e2-evaporative | 0.654337 | 0 | 4380.000 | 0.000 | 8760 |
| e2-dhw-shortage | 2.000000 | 0 | 0.000 | 0.000 | — |

The 150 W shared heat pump never exceeds its declared output. Bivalent threshold 5 °C: no simultaneous generators, no wrong-side operation. Shared room/AHU plant 0.8 kW: measured peak 0.716848 kW; coil 0.2 kW cap verified. Wet/reheat supply target 24 °C achieved within 0.01 K for all reporting hours, but 9 g/kg humidity target unmet for all reporting hours (0.01 g/kg threshold). Steam consumes 1752 kWh, adds 2384.448 kg; 7 g/kg target unmet. Ideal evaporation adds 4380 kg with no steam carrier, but 12 g/kg target unmet. Auxiliary evaporative equipment not represented. DHW 36,500 L requested, 17,933.915 L equivalent at 45 °C delivered; 18,566.085 L unserved, 49.134% coverage.

Maximum thermal matrix residual across passes 4.484318e-07 J; maximum equipment ledger residual 1.776357e-15 kWh. Whole-AHU max independent dry-air 7.742682e-08 kg, vapor 7.990801e-10 kg, enthalpy 1.265576e-09 kWh.

## Rejected attempts and test changes
- First build: test-local name collision and nullable installation flags, corrected; all successful builds zero warnings/errors.
- Mixed: unequal initial zone temperatures correctly rejected because shared-wall initial state not source-defined. Second fixture had equal initial temperature, but fixed 14 °C dew point exceeded the actual cooling-zone temperature under winter conditions. Third fixture explicitly uses 18 °C outdoor, equal 26 °C initial temperature, different synthetic appliance/occupant gains and separate heating/cooling plants. Failed attempts retained in evidence. No production guard removed.
- Wet/reheat: first high-humidity initial condition reached supersaturated previous zone air without a condensate model. Retried with 24 °C initial zone state and 10 g/kg initial humidity, 30 °C / 14 g/kg outdoor source. The original restriction remains.
- An initial audit compared the sum of small per-hour AHU balance roundoff against zero at one-hour tolerance. Final audit reconciles individual-hour coil transfers against AHU balance, then totals actual signed ledger postings. No solver changes.
- Mixed archive initially failed an overly strict audit equality: matrix accumulates maximum over every trial before convergence, while export contains accepted states only. The shared E1/E2 audit now explicitly checks accepted maximum ≤ trial maximum (within 1e-10 J) and both < 1e-3 J; this is not a changed physical tolerance. All eight archives were then re-audited against this final implementation.
- All completed tests execute inherited 421/421 checks before annual fixture. Cases ran across test-only rebuilds: later edits affect only the mixed and wet/reheat fixtures, not other cases or production C#. Final mixed test build has production project references disabled and uses the already compiled E1-identical assemblies. No monolithic or Windows/Rhino build or broad independent suite rerun in E2.
- The E2 runner was syntax checked; actual campaign was executed through isolated shell invocations of the same test executable and independent Python audit rather than a second complete runner invocation.

## Remaining holds
Annual adaptive envelope + lighting/comfort/HVAC, combined storage/DHW/coil competition, annual automatic dry/wet transition, dynamic zone relative-humidity control and adequacy, realistic weather/frost/supersaturation, more heterogeneous bivalent technologies, whole building moisture/energy closure, explicit common-wall initial state for differing zone temperatures, native UI parameter source coverage, prior HF1/hydraulic restrictions, and independent annual measured or normative qualification remain open. Passing these selected cases is not production admission. Recommend E2B for those advanced interactions before E3 reporting reconciliation.
