# B 8110-6-1 energy-indicator kernel contract

## Scope

This contract covers ÖNORM B 8110-6-1:2025-10, section 11, equations (104) to (108). The kernel consumes immutable results of the already validated upstream calculation stages. It does not recalculate geometry, heat transfer, gains, storage or monthly demand.

## Inputs

- `PreparedEawProject`;
- `BuildingGeometryResult`;
- `TransmissionConductanceResult`;
- ordinary `MonthlyDemandResult`;
- special-scenario `ExternalCoolingDemandResult`.

All annual demand quantities are sums of unrounded monthly values. Report rounding is explicitly outside this kernel.

## Equations

| Equation | Result | Implemented expression | Applicability |
|---|---|---|---|
| (104) | `U_m` | `L_T,h / A` | all categories |
| (105) | `HWB_BGF` | `Q_h,a / BGF` | all categories |
| (106) | `HWB_BGF,NWG` | `Q_h,a / (V / 3.0 m)` | non-residential only |
| (107) | `KB_BGF` | `Q_c,a / BGF` | all categories represented by the input scenario |
| (108) | `KB*_V` | `Q*c,a / V` | special external-cooling scenario |

The equation (104) value is recalculated from the heating transmission conductance and resolved thermal-envelope area. It must close to the value produced by the transmission kernel within the configured relative tolerance.

## Preconditions

- all denominators are positive and finite;
- annual demands are finite;
- ordinary and external-cooling results use the same climate basis;
- building categories match the prepared project;
- negative annual heating or cooling demands are rejected by the default policy;
- the special equation (108) result contains its executed scenario definition.

## Outputs

`B8110EnergyIndicatorResult` preserves:

- source annual demands;
- source geometry and conductance;
- unrounded indicators;
- building category and climate basis;
- one trace entry per equation;
- non-applicability of equation (106) for residential buildings without storing `NaN`.

## Numerical policy

- no intermediate rounding;
- no hidden absolute value;
- no hidden zero-clamping;
- no use of report-format values as calculation inputs;
- all closure tolerances are explicit options.

## Module boundary

The indicator kernel does not know how `Q*c,a` was generated. The production implementation obtains it from `B8110ExternalCoolingDemandCalculator`, which reuses the same B 8110 kernels under the fixed special scenario defined for equation (108).
