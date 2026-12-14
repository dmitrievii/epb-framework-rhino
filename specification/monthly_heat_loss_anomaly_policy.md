# Equation (48) anomaly policy

## Source observation

ÖNORM B 8110-6-1:2025-10 section 8.2 introduces equation (48) as a heating-case transmission heat loss under the printed condition `theta_i,h <= theta_e`, while the equation uses the signed difference `theta_i,h - theta_e`. Section 9.1 equation (62) reuses the same term when `theta_i,h < theta_e`.

The printed condition and the physical meaning of "heat loss" cannot both be satisfied without an additional interpretation. This is registered as `ANOM-001`.

## Implementation rule

The software does not silently change the source. `HeatingTransmissionBranchPolicy` is mandatory in the calculation options and is retained in the trace.

### SignedEquationAllMonths

Evaluates `L_T,h * (theta_i,h - theta_e) * t / 1000` for every month. This is the default in alpha.3 because it preserves the algebraic quantity needed by the later gains and demand balance.

### PositiveLossOnly

Evaluates the same equation with `max(0, theta_i,h - theta_e)`. This produces a loss magnitude and is available for validation comparison.

### LiteralPrintedCondition

Evaluates the signed equation only when `theta_i,h <= theta_e`, and otherwise returns zero. The kernel emits `EAW-HLOSS-012` because this branch can produce negative values while being labelled a loss.

## Freeze criterion

`ANOM-001` may be closed only after all affected monthly values in EFH, MFH and NWG cases of ÖNORM B 8110-6-2 have been reproduced. The selected production policy and any corresponding equation (62) sign handling must be frozen together.
