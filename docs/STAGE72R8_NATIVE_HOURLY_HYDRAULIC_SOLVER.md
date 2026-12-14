# EPB Rhino — Stage 7.2R8: Native Hourly Hydraulic Solver (constrained)

**Classification:** source-compiled, synthetic-model-tested, **production H5050 ownership HOLD**.

## Scope

R8 introduces a first-party hydraulic operating-point producer. The source of the hourly *thermal* demand remains a separately computed, physical `Stage72SharedThermalServiceLedger.Plan`. An explicitly frozen `PumpControl` and `CircuitControl` from Zone Manager specify the hydraulic model; R8 computes one pressure / volume-flow / duty state per physical `PumpId` per hour, then feeds the **existing** R7 → R3 operator → R6/R4/R5 checks. No separate EN vs H505x executable ledger or additional H5050 energy posting is created.

## Model and applicability

For one-hour timestep and explicit **constant design temperature difference** per circuit:

- `VolumeFlowM3s = (TerminalUsefulKwh + DistributionExchangeKwh) × 1000 / (DensityKgM3 × SpecificHeatJkgK × DesignDeltaTemperatureK)`.
- Multiple concurrently operating circuits served by the same physical pump: total flow is the **sum** of independently calculated circuit flows (explicit assumed parallel-source network model).
- Admitted equivalent quadratic hydronic resistance: `PressurePa = DesignPressurePa × (totalFlow / DesignVolumeFlowM3s)^2`.
- Control is strictly `VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED`: on/off is derived from the fully delivered source-hourly load; active hours have `OperatingHours = 1`, otherwise 0. This is a discretized full-hour control law, **not** measured part-hour switching.
- Hydraulic kWh per active hour = `PressurePa × VolumeFlowM3s / 1000`; electric kWh = hydraulic kWh × source-resolved normative expenditure factor. Both pass through the single R3 operator in R7.
- Mechanical shaft work enters the fluid. Other motor/drive losses enter FLUID, ZONE or AMBIENT according to an explicit frozen device boundary. Existing circuit thermal feedback must **already** match these exact source-computed quantities. R8 never silently rewrites a thermal source, storage, generator or ISO52016 history.

**Important:** Quadratic pressure law is a **calibrated equivalent-resistance engineering model**; it is not the general national H5056/H5058 pump-control algorithm. Physical applicability must be independently demonstrated for the actual network, regulator and pump envelope. The expenditure factor remains normative-source-defined; an evidence string is not independent numerical verification. No idealized zero-load circulation, constant minimum-flow, differential-pressure controller, intermittent duty, valve characteristic, complex parallel branches or pump curve extrapolation is guessed.

## Zone Manager source fields

Existing R6 physical pump row (12 fields) remains unchanged. New `Stage72R8HydraulicInventory` in **Systems → Devices & H505x** accepts semicolon-separated typed rows:

`PUMP|PumpId|Factor|H5058:<source>|HYDRAULIC_NETWORK:<trace>|FLUID|VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED|FrozenTopology`

`CIRCUIT|PumpId|CircuitId|DeltaT_K|Density_kgm3|Cp_JkgK|ZONE_MANAGER:<trace>`

Use one `PUMP` row per physical device and one `CIRCUIT` row per connected circuit. Replace symbolic placeholders by actual validated sources and design data. For mixed hydraulic + motor heat release outside the fluid, the frozen R6 motor heat location must be `SOURCE_EXPLICIT`; a wet motor with all heat in fluid may use `FLUID`. No default values are automatically filled, including water density or heat capacity. Configuration is persisted with the System Set in Grasshopper and is included in the model fingerprint.

## Source-to-Calculate handoff

`Phase44ComponentRuntime` carries the typed frozen configuration to `EawCalculationRequest`; `At2025EawCalculationOrchestrator` automatically invokes R8 when a configured network exists and the caller provides **complete native source-hourly thermal circuit plans for SITE and REFERENCE**. R8 output feeds R7→R6→R4→R5 with no duplicate energy entries. Competing explicitly supplied R7 operating points or R6 hourly receipts are rejected.

**Production limitation:** the standard GH `Phase44ComponentRuntime` does **not yet** populate `NativeSharedThermalServicePlansByClimate` from the real heating/cooling/DHW hourly network. Merely authoring an R8 pump therefore cannot certify annual operation: `NATIVE_TWO_CLIMATE_HOURLY_THERMAL_CIRCUITS_MISSING` remains an explicit HOLD. Even with a complete thermal plan, full H5050 closure requires independently identified original national components for **all** electric devices, not only pumps. Actual numerical matches with H5050 cannot be inferred from matched string labels.

## Tests

`dotnet run --project tests/IVANCALC.Eaw.Stage72R8.NativeHourlyHydraulicSolver.Tests/IVANCALC.Eaw.Stage72R8.NativeHourlyHydraulicSolver.Tests.csproj -c Release`

Synthetic fixtures: heating + DHW share a single pump, 8760-hour SITE+REFERENCE and leap-year 8784-hour calendars; part-load cubic electrical energy scaling; zero-duty hours; first-law thermal matching; R8→R7→R6 non-posting chain; missing source/invalid network/duplicate device/invalid factor/overpressure/motor allocation errors. **The fixtures validate implemented equations and data flow, not compliance with every EN15316-3 or H5058 method or field performance.**

## Remaining blockers to production completion

1. Construct real 8760/8784-hour `Stage72SharedThermalServiceLedger.Plan` from the first-party GH native distribution/emission/storage physical simulation, with one authoritative circuit per hour and no ISO52016 double booking.
2. Couple pump electric-to-fluid and motor-to-zone heat into the physical thermal solver **before** freezing the plan (iterate if coupled); R8 currently **verifies**, but cannot inject, feedback.
3. Qualify calibrated equivalent network and control assumptions against independent network/valve/pump performance and national coefficient procedures, including multiple pressure-control modes and intermittent operation.
4. Obtain source-proven individual-device H5056/H5058 electric components and independent identity for all H5050 auxiliary consumers; no aggregate-to-individual apportionment.
5. Independently compare field/reference hydraulic data, and validate on Windows/Rhino 8 with actual project save/reload and multi-zone calculation.

**R8 is a substantial compiled implementation, not a full production H5050 normative closure.**
