# B 8110-6-1 monthly heat-loss kernel contract

## Scope

This kernel implements ÖNORM B 8110-6-1:2025-10 section 8, equations (47) through (60). It converts already validated transmission and ventilation conductances from W/K to unrounded monthly signed heat-transfer quantities in kWh/month.

## Inputs

- `PreparedEawProject`: validated and normalized project model.
- `ClimateResult`: twelve monthly outdoor temperatures and explicit climate basis.
- `TransmissionConductanceResult`: section 6 output with zone-level heating/cooling conductances.
- `VentilationConductanceResult`: section 7 output with zone-level natural, RLT and infiltration conductances.
- `MonthlyHeatLossCalculationOptions`: explicit equation (48) branch policy and upstream closure policy.

The kernel does not derive U-values, psi-values, chi-values, n50, climate or ventilation rates.

## Standard calendar

The monthly duration vector is fixed to a non-leap normative year:

`744, 672, 744, 720, 744, 720, 744, 744, 720, 744, 720, 744 h`

The annual sum is 8760 h. Values are not rounded before monthly or annual aggregation.

## Calculation structure

For every zone and month:

1. Resolve heating and cooling setpoints from the B 8110-5 usage profile.
2. Evaluate transmission heat transfer according to equations (48) and (49).
3. Evaluate residential ventilation according to equation (50), or non-residential natural/RLT/infiltration branches according to equations (51) through (56).
4. Aggregate non-residential branches according to equations (57) through (60), with an explicit combined decomposition for mixed ventilation.
5. Sum transmission and ventilation according to equation (47).
6. Aggregate zones from unrounded values.

## Sign convention

The public result uses signed equation values. A negative value indicates heat transfer opposite to the nominal loss direction. No absolute-value conversion is performed.

Equation (48) contains an editorially inconsistent applicability condition. The executable policy is therefore part of the public contract:

- `SignedEquationAllMonths`: default algebraic transfer term.
- `PositiveLossOnly`: transmission loss magnitude only.
- `LiteralPrintedCondition`: audit-only literal condition from the printed standard.

See `monthly_heat_loss_anomaly_policy.md` and `ANOM-001`.

## Multi-zone rule

Each zone uses its own profile setpoints and its own allocated transmission and ventilation conductances. Building totals are sums of zone monthly results. The kernel rejects missing, duplicate or non-closing upstream zone results.

## Cooling applicability

Cooling results are calculated only for zones marked `IsCooled`. A cooled zone must resolve a finite cooling setpoint. For residential zones, equation (50) defines only the heating ventilation term; the residential cooling ventilation vector remains zero at this milestone.

## Output

`MonthlyHeatLossResult` contains:

- transmission heat transfer, heating and cooling;
- ventilation heat transfer, heating and cooling;
- total heat transfer, heating and cooling;
- annual algebraic sums;
- complete zone decomposition;
- month durations;
- climate basis;
- selected equation (48) policy;
- calculation trace and structured diagnostics.

## Validation boundary

This milestone supplies equation-level and integration tests. Final selection/freeze of the equation (48) policy requires complete monthly validation against all ÖNORM B 8110-6-2 cases. The kernel is not yet the full HWB/KB solver.
