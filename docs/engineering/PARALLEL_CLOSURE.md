# Parallel closure — 2026-12-15

Latest verified basis: 5fc59ec, CI 49517874443. 44 historical cases and 90 ordinary states PASS. M01 reaches all six independent ledgers; 17 source holds remain. Do not equate historical replay with native canonical admission.

## Root dependency matrix (one correction per operator, all applicable states)
| Owner | Root | Evidence / dependency | Acceptance |
|---|---|---|---|
| Heating | Reference HP rating and timebase (4) | Zul design 3.5176428065 kW; RK minimum 3.9361224024, SK 6.2655932429. Ref design 4.5482986391; RK minimum 5.3520825745, SK 8.4798572150. Inspect historical mixed reference fixed-rating accounting, class allocation, sink and sizing input equivalence, rather than automatically increase capacity. | One generalized qualified operator, four independent states, no hidden rating adjustment; physical capacity and normative accounting explicitly distinguished. |
| Heating | HP storage / auxiliaries (4) | Table12 indirect storage, Table13 volume, Table16 sink, Eq226–228, Eq243 and applicable Table58; reuse H5056DhwLossCalculator and H5056AuxiliaryEnergyCalculator. | Exact source parameter and monthly parity with retained reference methodology. |
| Ventilation / Cooling | Zul RK negative raw cooling characteristics (2 unsupported rows, 2 holds) and in-period shortfall 924.264904976 kWh/a (1 hold) | Determine valid historical signed Gh / Eq82–84 interpretation and recompute H5058 once. Outside-period residuals already distinguished. | Raw characteristic source and physical topology preserved, independently rerun all six states; do not zero unsupported values simply to pass. |
| Heating / Master | Zul RK September 0.071863421656 kWh Eq74 calendar residual (1) | Eq59 and Eq60–63 distinct; compare retained full active-month method and applicable qualified interpretation. | No fake operating days or discarded energy; explain and verify authority. |
| Master | Reference requirement and final state admission (5) | Blanket false comparison flags and missing requirement binding. Actual source components already independently verified. | Final per-state admission based on evidence, independent annual RK Eq84, no statutory claim from mere arithmetic. |
| Master / Model | Canonical 44-case migration, beyond M01 | 37 InstalledCatalog, 1 T59, 6 AirServices; native Rhino not run. | General authored model, one operator graph, frozen targets and all 44 complete; no case selectors. |

## Check protocol
Independent integration suite executables run concurrently against the same immutable build (bounded workers). Historical comparison scans every receipt and reports differences before the unchanged exact assertion. M01 records independent component groups per climate, preserves evidence, and performs final per-state checks even if normative admission fails. A failed prerequisite is BLOCKED, never PASS. No final gate removed. Fix all independently demonstrated root causes in a coordinated batch; merge only after full regression and ordinary production qualification. Keep local native Rhino verification as a separate user-run gate.
