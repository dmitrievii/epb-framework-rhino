# Internal-gain transfer and anomaly policy

## Lighting transfer semantics

`ZoneExternalBalanceTransfer.LightingHeatGains` is the prepared monthly cooling-case lighting term
of equation (65). The internal-gain kernel applies factor `0.5` for the heating branch. A future
H 5059 implementation must emit this same contract.

## ANOM-008 — room-load factor placement

Equations (64) and (65) print `mu_L` in the denominator. Table 11 gives values below one for exhaust
luminaires, which makes the printed equation increase the room heat gain as the room-load factor
decreases. This appears physically counter-intuitive, but no correction is made silently.

Two explicit policies exist:

- `PrintedDenominator` — production default pending complete B 8110-6-2/H 5059 validation;
- `MultiplierAuditOnly` — comparison branch only and never selected implicitly.

The selected policy and all inputs are retained in the calculation trace.
