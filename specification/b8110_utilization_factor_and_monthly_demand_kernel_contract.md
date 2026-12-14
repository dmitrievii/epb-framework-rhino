# B 8110 utilization-factor and monthly-demand kernel contract

## Scope

This release implements ÖNORM B 8110-6-1:2025 equations (79) to (103):

- annual heating demand, equation (79);
- monthly heating demand under reference climate, equations (80) to (82);
- monthly heating demand under site climate, equations (83) to (85);
- annual cooling demand, equation (86);
- monthly cooling demand under reference climate, equations (87) to (89);
- monthly cooling demand under site climate, equations (90) to (92);
- heating utilization factor and gain/loss ratio, equations (93) to (98);
- cooling utilization factor and gain/loss ratio, equations (99) to (103).

Equations (105) to (108), specific indicators and exterior-induced cooling demand, are outside this release. Equation (104) remains owned by the transmission kernel.

## Upstream contract

`B8110MonthlyDemandCalculator` consumes only validated outputs from earlier kernels:

```text
PreparedEawProject
MonthlyHeatLossResult
TotalHeatGainResult
ThermalStorageResult
```

It does not recalculate climate, transmission, ventilation, gains or heat capacity.

For each project zone, all three upstream zone results are mandatory and unique. Optional strict closure checks verify that zone vectors reproduce the building-level upstream vectors and that zone heat capacities reproduce the building heat capacity.

## Output contract

The calculator returns:

- monthly `gamma_h`, `gamma_c`;
- monthly numerical parameters `a_h`, `a_c`;
- monthly utilization factors `eta_h`, `eta_c`;
- monthly cooling correction factor `f_corr`;
- monthly unrounded `Q_h` and `Q_c`;
- annual `Q_h,a` and `Q_c,a` as sums of unrounded monthly zone values;
- zone/month branch identifiers;
- calculation trace and structured diagnostics.

No specific values in kWh/(m²·a) or kWh/(m³·a) are calculated here.

## Numerical rules

- No intermediate rounding is permitted.
- Equality comparisons use the explicit relative tolerance from `MonthlyDemandCalculationOptions`.
- Equation (93) uses an algebraically equivalent inverse-power form for `gamma_h > 1` to avoid overflow.
- Zero denominators and non-finite values produce blocking diagnostics.
- Signed upstream heat-transfer and heat-gain values are preserved.
- Annual sums are calculated after zone and month calculations, never from rounded report values.

## Explicit unresolved branches

Two source-level inconsistencies remain visible:

1. equation (95) permits `gamma_h <= 0` but contains `1/gamma_h`, undefined at zero;
2. equations (88) and (91) print a term order that ordinarily produces negative cooling demand under the adjacent eligibility condition.

Both are handled by explicit enums. No hidden correction is permitted. The production branch will be frozen only by complete B 8110-6-2 validation.

## Runtime independence

The kernel is a stateless `.NET 8` service. It has no dependency on RhinoCommon, Grasshopper, Excel, PDF or UI code.
