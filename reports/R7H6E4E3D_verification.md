# WP-23 R7H6 E4E3D — Cold-climate and sourced surface coupling

**PARTIAL CANDIDATE — production HOLD.** Focused build of BuildingIntegration, Grasshopper with stubs, and topology harness completed with zero warnings/errors. Inherited 457/457 and E4E3C 8/8 direct checks pass. Frozen production source integrity verified before editing.

## Implemented physical contracts

ColdSteamPreheat is an explicit opt-in steam-control capability: ideal direct electric air preheater, verified source string, rated kW, target nonfreezing inlet temperature. R7H6 applies it only on cold mixed air in the one-hour exact steam chain. Required kWh = dry air mass * moist specific heat * (target - mixed temperature). Insufficient capacity rejects rather than supplying fictitious heat; no verified capability retains the prior guard. Evaporative humidification is excluded from this new contract. Stage G independently reconstructs preheat inlet and adds electricity to the enthalpy balance. The auxiliary carrier total includes the separate preheat purchase exactly once; dedicated auxiliary node is distinguished by /cold-steam-preheat suffix. Steam water and steam electricity remain separate. The fixture declares ideal 2 kW, target 2 C, per steam AHU. These are synthetic test assumptions, not universal equipment defaults. Verified frost bypass retained; no actual ice inventory or defrost implemented.

Stage J6 independently sourced signed water transfer is now used in both authored humidity previews and final confirmation. Convective and radiant heat portions from the existing bridge are included in both initial and treatment-updated thermal source. Existing film state is committed after accepted J2 calculation; accepted J2 receipt includes source impacts for traceability, omitted for legacy no-source runs. This integrates a prescribed verified flux, not a predicted surface mass transfer law. Native environmental materializer and native legacy-source guard remain unchanged; direct harness/API qualification only. The synthetic flux is an explicitly prescribed test input for Z1: -0.01 kg at hour 0, +0.01 kg at hour 1, 0.68 kWh/kg and 40% convective. Initial liquid film zero; receipt verifies 0.01 kg then zero, +0.0068 and -0.0068 kWh, respectively. AHU coil condensate remains separate.

## 168-hour integrated tests

| Case | Hours | Room heat kWh | Cooling kWh | Preheat kWh | Water kg | Maximum AHU enthalpy residual kWh | Thermal residual J | Ledger residual kWh |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| cold | 168 | 5622.361816056 | 383.626759558 | 167.085879616 | 205.294098447 | 1.26619781e-09 | 1.08000125e-06 | 5.85087534e-14 |
| colddisk | 168 | 5622.361816056 | 383.626759558 | 167.085879616 | 205.294098447 | 1.26619781e-09 | 1.08000125e-06 | 5.85087534e-14 |
| surface | 168 | 2713.215333433 | 497.708186095 | 0.000000000 | 205.781168483 | 1.26758145e-09 | 1.25468469e-06 | 3.13638004e-14 |
| surfacedisk | 168 | 2713.215333433 | 497.708186095 | 0.000000000 | 205.781168483 | 1.26758145e-09 | 1.25468469e-06 | 3.13638004e-14 |
| abrupt | 168 | 2713.215349804 | 497.708207333 | 0.000000000 | 205.781168483 | 1.26758508e-09 | 1.08666883e-06 | 3.16413562e-14 |

All five physical fingerprints match within each RAM/disk pair and for the positive-temperature abrupt case against the archived E4E3C reference. Cold fixture has 48 zones, 794 nodes, 24 AHUs, 84 verified bypass hours, steam remains active. Preheat carrier sum exactly equals the AHU preheat receipt sum. Negative tests reject undeclared and insufficient (0.0001 kW) preheater at hour 1. Normal disk disposal leaves scratch root empty. The surface fixture changes both thermal and humidity fingerprints relative to no-flux case, as expected. No independent predicted condensation rate or heat transfer coefficient was calibrated.

## Qualification limitations

No full-year E4E3D rerun, monolithic build, native Rhino/Windows qualification, UI authoring, native export of new nonzero receipts, full 22-case campaign, predictive local surface condensation/evaporation law, heat exchanger ice growth or defrost energy/water balance. The existing subzero recovery guard remains intact. Cold preheat insufficient capacity remains HOLD; unmet humidity service policy not implemented. Stage J6 existing film model is zone-indexed, not a multi-surface liquid inventory. No claim of general cold climate admission. Initial GH compile had nullable reference error and harness compile had a misplaced variable; both corrected. An overlapped test batch exceeded execution limit; scratch from interrupted archive manually removed; decisive tests rerun individually with normal cleanup. Negative tests use expected nonzero process exit. No tolerances relaxed. Production admission HOLD.
