# B 8110-6-1 external-cooling-demand scenario contract

## Purpose

Equation (108) requires an annual cooling demand `Q*c,a` calculated under a special external-load-only scenario. This service constructs that scenario without mutating the submitted `EawProject` and without duplicating any monthly-demand formula.

## Fixed normative conditions

The executed default scenario is:

```text
internal heat gains                 = 0 kWh
ventilation air-change rate         = 0 1/h
infiltration air-change rate n_Inf  = 0.15 1/h
volumetric heat capacity of air     = 0.34 Wh/(m³·K)
```

The scenario definition is embedded in `ExternalCoolingDemandResult` and recorded in `CalculationTrace`.

## Derived immutable scenario model

The service creates a calculation-only project copy in which:

- all use zones are cooling-active;
- original geometry, envelope, climate and solar inputs are retained;
- normal ventilation definitions are not used for the scenario balance;
- internal-gain vectors are replaced by zero vectors;
- the effective air volume remains `BF_zone × 2.6 m`;
- natural and mechanical ventilation conductances are zero;
- infiltration conductance is `0.34 × V_V × 0.15` W/K.

The original project object and its canonical hash remain unchanged.

## Reused production kernels

The scenario executes:

```text
special ventilation result
+ zero internal gains
+ ordinary transmission result
+ ordinary solar-gain result
→ monthly heat-loss kernel
→ total heat-gain kernel
→ thermal-storage kernel
→ monthly-demand kernel
→ Q*c[12] and Q*c,a
```

No equation from the B 8110 monthly balance is copied into the scenario service.

## Cooling-balance policy

The default scenario uses:

```text
Iso52016Reconciled
```

This is explicit because the literal printed order in equations (88) and (91) can produce negative cooling demand, while the B 8110-6-2 validation results are positive. The selected policy is retained in the result. Complete B 8110-6-2 validation remains the release gate before final production freeze.

## Current production scope

The orchestrated `KB*` service is restricted to `NonResidentialBuilding` in this release. This matches the available B 8110-6-2 `KB*` validation scope and avoids silently applying residential ventilation assumptions to the special infiltration-only cooling scenario.

## Failure conditions

The calculation is blocked when:

- the project is not calculation-ready;
- the project is not non-residential;
- scenario constants differ from the registered equation (108) values;
- required zone results are missing or duplicated;
- a monthly or annual external cooling result is non-finite or negative;
- upstream closure fails.
