# B 8110-6-1 total heat-gain kernel contract

## Normative scope

This kernel implements ÖNORM B 8110-6-1:2025-10 section 9.1:

- equation (61): `Q_g = Q_i + Q_s`;
- equation (62): `Q_g = Q_i + Q_s + Q_T,h` when `theta_i,h < theta_e`.

No heating-demand, cooling-demand or utilization-factor calculation is performed in this release.

## Inputs

The public service accepts immutable upstream results:

- `PreparedEawProject`;
- `ClimateResult`;
- `TransmissionConductanceResult`;
- `InternalHeatGainResult`;
- `SolarHeatGainResult`;
- explicit `TotalHeatGainCalculationOptions`.

The service does not recalculate climate, transmission, internal gains or solar gains.

## Zone-first calculation

The branch is selected independently for every month and temperature zone. Building totals are sums of unrounded zone vectors.

Heating:

- if `theta_i,h >= theta_e`, equation (61) is used;
- if `theta_i,h < theta_e`, equation (62) is used.

Cooling:

- cooling-case internal gains and cooling-case solar gains are assembled explicitly;
- equation (62) is not reused as a cooling transmission term because its applicability condition and symbol are heating-specific.

## Internal-gain scenario basis

The caller must select one of:

- `NormativeOnly`;
- `ScenarioAdjusted`.

`ScenarioAdjusted` allows recoverable DHW system losses already introduced by the upstream internal-gain module to remain in the selected scenario. The total-gain kernel does not create or redistribute such system losses.

## ANOM-001 execution policy

The printed equation (62) adds a signed term that is negative when the outdoor temperature exceeds the heating setpoint. No silent correction is permitted.

The caller must use one explicit policy:

- `PrintedSignedEquationTerm` — production default pending B 8110-6-2 validation;
- `PositiveMagnitudeAuditOnly` — adds the positive magnitude of inward transmission;
- `ExcludeTransmissionGainAuditOnly` — omits the term for comparison.

Every selected policy is retained in `CalculationTrace`. Audit-only policies emit information diagnostics. The printed branch emits a warning whenever equation (62) is active.

## Units and rounding

- energy: `kWh/month`;
- conductance: `W/K`;
- temperature: `°C`;
- time: `h/month`.

No intermediate rounding is applied. Annual totals are sums of unrounded monthly values.

## Closure requirements

Strict mode verifies:

- project/upstream building-category consistency;
- climate-basis consistency;
- unique and complete zone coverage;
- transmission conductance closure;
- internal-gain vector closure;
- solar-gain vector closure.
