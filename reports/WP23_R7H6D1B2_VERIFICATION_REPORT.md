# WP-23 R7H6 D1B2 — Water-side dry AHU coils and shared subhour capacity

Status: compiled, focused research candidate; production Calculate unchanged. Parent: R7H6 D1B, verified source fingerprint.

## Implementation and qualified boundary
- Optional `CoilControl.WaterSide = new R7H6VentilationWaterSide.Parameters(UaWPerK, WaterMassFlowKgPerHour, WaterSpecificHeatKwhPerKgK)` adds finite counterflow UA/effectiveness-NTU, two-end approach constraints, signed sensible transfer, return temperature and water mass. Constant declared flow while active; control represented by reduced effective conductance. No independent pump, pressure, coil metal thermal mass, or manufacturer wet-coil model.
- `Canon.Substep.EnabledCoilCircuitIds`: null means all controls enabled; empty set means all disabled; explicit subset permits scheduling. All canonical coil IDs retain a zero request when disabled. New subhour or storage/coil runs require explicit water-side parameters. Legacy direct-only single-hour D1B remains supported.
- Coil loads are appended to the existing direct, sequential tank or simultaneous four-port generation request list before the single dispatcher call. Same-mode linked positive requests must have compatible outlet temperature, including DHW; separate explicitly supplied substeps can change outlets. Existing storage/dispatcher interlocks and advanced fixed-flow restrictions remain. B3 simultaneous path still excludes DHW and non-four-port units. Directly generator-fed coils only; no storage-fed coil or mixed coil header. Different temperature requests sharing a generator in one substep are conservatively rejected, even when dispatch priority might have avoided overlap.
- Physical-coil active generator coincident-peak safeguard checks allocated direct emitter power against active duration and full substep coil/storage budget. Direct-series tank charging remains an ideal energy-transfer boundary; advanced fixed-flow charging retains its existing restrictions. Not a hydraulic network or automatic scheduler.
- Native Stage J2 pressure, airflow, humidity and passive AHU conditions remain causal/fixed within the hour. Actual signed coil energies are summed across substeps and converted to equivalent hourly sensible supply; no time-resolved zone thermal/humidity response or heating/cooling reversal on one AHU within an hour. Water-side receipts are accepted only after convergence and reconciled one-to-one against ledger coil postings using hour/substep/circuit identity. No additional purchased carrier posting for coil heat.

## Native verification (.NET 8.0.423, Linux GH API stubs)
| Suite | Result |
|---|---|
| Coupled topology | 244/244 (18 new assertions) |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 matrix | 63/63 |
| Stage J/J2 | 71/71 |
| Focused total | 621/621 |
| Inherited Stage J2 annual airflow/CO2/humidity/fan test | 8760/8760 hours |
| Ordinary stub compilation (final topology build) | 0 warnings, 0 errors |
| Monolithic stub / Windows Rhino | Not rerun / pending |

Final test output included in reports. Initially there was an argument-order compilation error, corrected; one concurrent regression launch was interrupted, then all four suites were rerun successfully. The combined D1B2 route was tested on short synthetic fixtures, not an annual run. Native C# headless scope excludes Building Creator.

## Actual synthetic numerical receipts
- Heating physical coil: 0.200000 kWh, water return 33.85353969618802 C at 35 C supply.
- Four-port + coil shared 3 kW budget: first hour coil 2.000 kWh, tank charge 1.000 kWh, positive simultaneous delivery in substeps.
- Explicit DHW/coil half-hour changeover: 1.500 kWh DHW charge at 65 C, 0.100 kWh coil heat at 35 C; 40 L delivered in first hour.
- Compatible 65 C DHW + coil: first hour 2.000 kWh coil heat and 2.000 kWh charging, shared 4 kW budget.
- Dry cooling: signed transfer -0.8838720000965997 kWh, water return 23.79996560660619 C at 20 C supply; no condensate.

## Remaining work
No production Calculate changes or automatic Zone Manager coil/flow authoring. Coil pumps, pipe heat exchange, combined header return mixing and pressure network, wet-coil latent treatment, humidification, complete moist-air enthalpy ledger, adaptive scheduling, variable airflow and humidity feedback, whole-building annual qualification remain pending. Legacy HF1 broader regression blockers and B3 charging control discrepancy remain. Explicit scheduling does not qualify compressor cycling/minimum runtime or transient equipment behavior. Existing full research path and unrelated normative reports must not be summed as a second energy ledger.
