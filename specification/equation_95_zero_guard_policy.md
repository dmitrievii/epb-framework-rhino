# Equation (95): zero-division guard policy

## Source observation

Equation (95) defines the heating utilization factor as `1/gamma_h` for a branch whose condition includes `gamma_h <= 0`. The expression is undefined at exactly zero. This is registered as `ANOM-005`.

## Implemented policies

### `RejectUndefined`

Default behavior. A zero `gamma_h` in the equation (95) branch produces `EAW-DEMAND-012` and blocks the result. This prevents silent invention of a normative limit.

### `ZeroDemandLimitAuditOnly`

Audit-only behavior. The already prescribed zero monthly heating demand is retained and `eta_h = 0` is stored as a finite marker. The branch emits `EAW-DEMAND-017` and must not be used as a production default without validation evidence.

## Freeze criterion

The final rule will be selected through B 8110-6-2 monthly cases or a documented normative clarification. The choice is stored in the result and trace.
