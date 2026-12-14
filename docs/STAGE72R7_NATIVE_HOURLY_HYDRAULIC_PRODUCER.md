# Stage 7.2R7 — Native Hourly Hydraulic Producer / Partial H5050 Closure

**Source release:** Stage 7.2R6 complete source.
**Date:** 2026-11-01.
**Classification:** implemented and numerically tested source-hour adapter, **production automatic H5050 closure = HOLD**.

## What has actually been implemented

`Stage72R7NativeHourlyHydraulicAdapter.Produce(...)` accepts an immutable Zone Manager `FrozenPump` roster; two **independent** native thermal circuit plans; and real hourly operating-point records from a native hydraulic solver. An operating point contains the physical pump ID, local year/hour, measured/computed `Δp` (Pa), `V̇` (m³/s), actual running fraction of the hour, an already resolved normative expenditure factor, explicitly resolved electrical energy destinations, the coefficient's normative method source, and native source-run provenance.

The adapter calls the single existing R3 operators `HydraulicPowerKwFromPaM3s` and `PumpElectricityKwh`; no new national coefficient law or second energy engine exists. It converts the admitted source into R6 hourly receipts (never an H5050 entry). The orchestrator offers one and only one ingress: either already-source-computed R6 hourly receipts or R7 native hydraulic points. Simultaneous provision is rejected.

R6 checks full calendar/site/reference, hour-circuit heat match and native device-specific monthly electricity. R4 audits the physical pump across shared services. R5 checks all H5050 imported electrical components, including non-pumps if independently identified. **No electrical amount is re-posted.** R7 also rejects records where hydraulic mechanical work does not enter the fluid, when heat gains do not equal electrical work, excessive pressure/flow/rating, unknown devices, unmatched years or method provenance, and repeated or absent hours.

For off-hours the native solver must provide an explicit point with zero pressure and flow, not synthesize it from absent data. If the source is genuinely unavailable, the result is a blocker, not a synthetic zero-load year. Separate climates have distinct native run evidence (R6).

## Integration contract

On a strongly typed `EawCalculationRequest`, supply these in one request:

- `NativeFrozenPumps`: Zone Manager physical `PumpId` roster.
- `NativeSharedThermalServicePlansByClimate`: two independently generated full-year thermal circuit plans (SITE, REFERENCE) with **no circuit-level pump electrical posting** and exact explicitly resolved pump-to-fluid/zone heat amounts.
- `NativeHourlyPumpOperatingPoints`: original source-level hourly operating points from the same native system (pressure, volume flow, run-time, already-resolved effective normative factor, thermal recipients, stable evidence) for **every** physical pump, each hour, each climate.
- Independent H5050 native-device components where available; full closure further needs original independent device identities for **all** electricity rows.

`At2025EawCalculationOrchestrator` runs R7 first and supplies its receipts to R6, whose native matched receipts flow to R4/R5. Raw source and precomputed `NativePumpHourlySources` are mutually exclusive.

## Explicit production limitations / blockers

- The normal `Phase44ComponentRuntime` / Grasshopper Calculate **does not produce pressure-flow-run-time-coefficient operating points** from `StageHHourlyHeatingCircuitRuntime` or the monthly H5056/H5058 calculators. They expose heating curves/thermal demand or monthly pump energy, not verified physical pump-hour hydraulic states. **Automatic one-year pump data creation remains missing**.
- The Zone Manager pump authoring surface remains the R6 text inventory (twelve fields); a schematic/native pump object editing UI and physical pump topology resolution for all systems are not done.
- The R7 coefficient source is **reported by the calling hydraulic solver**; R7 validates shape, numeric bounds and provenance but cannot independently prove the calling solver calculated H5056/H5058 national coefficients correctly. Such proof requires solver-level clause tests and physical source identifiers.
- H5050 native entries can be aggregated categories. They are not proof of a single pump. If the original item lacks independently proven `PhysicalDeviceId`, source component path and 12-month equality, R6/R4/R5 remains blocked.
- Synthetic fixture hours prove computational handling, not annual validation of a real EPB Rhino hydraulic plant. No real Windows/Rhino8 Grasshopper test performed.

**Therefore the next unresolved work is a real native hydraulic generator (physical flow/pressure and duty/control states) plus automatic source evidence extraction from the same frozen Calculate model, and explicit native H505x device IDs. Do NOT infer these from monthly energy.**

## Physical equations, units and audit precedence

- Hydraulic power, kW: `P_hydr = Δp [Pa] · V̇ [m³/s] / 1000`.
- Hydraulic energy, kWh: `E_hydr = P_hydr [kW] · t_active [h]`.
- Electricity, kWh: `W_el = E_hydr · f_effective`; `f_effective` is **input already resolved in the applicable native normative method**, not guessed or defaulted by R7.
- R7 source boundary additionally requires `Heat_to_fluid >= E_hydr` and `W_el = Heat_to_fluid + Heat_to_zone + Heat_to_ambient`, with unambiguous thermal sinks. Final physical heat allocation must match independently supplied circuit traces.
- General EN 15316-3 physical equations and the applicable H5056/H5058 national procedures complement one another as ONE executable operator, not separate methods.

## Executable tests

`dotnet run --project tests/IVANCALC.Eaw.Stage72R7.NativeHydraulicProducer.Tests/IVANCALC.Eaw.Stage72R7.NativeHydraulicProducer.Tests.csproj -c Release`

The fixture includes one pump shared by heating and DHW and a separate cooling pump, 8760/8784 hours per independent climate, R6/R4/R5 integration, plus strong negative cases. See the accompanying release audit and frozen monolithic type census for separate regression/cold-load status.
