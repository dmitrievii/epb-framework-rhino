# Equation (62) anomaly execution policy — ANOM-001

## Source observation

Equation (62) is activated when `theta_i,h < theta_e` and adds:

`Q_T,h = L_T,h * (theta_i,h - theta_e) * t / 1000`.

Under that condition the printed term is negative, although the surrounding text describes transmission heat gains. Equation (48) and equation (62) therefore form a sign/applicability ambiguity that cannot be corrected by assumption before B 8110-6-2 validation.

## Implemented policies

1. `PrintedSignedEquationTerm`
   - reproduces the printed algebra exactly;
   - current default;
   - emits `EAW-TGAIN-012` when the branch is used.

2. `PositiveMagnitudeAuditOnly`
   - uses `max(0, -Q_T,h)`;
   - physically interprets inward transmission as a positive gain;
   - emits `EAW-TGAIN-013`.

3. `ExcludeTransmissionGainAuditOnly`
   - sets the additional term to zero;
   - exists only to isolate the influence of equation (62);
   - emits `EAW-TGAIN-013`.

## Freeze criterion

The production branch remains unfrozen until the complete B 8110-6-2 monthly cases identify the branch that reproduces the official reference results without compensating errors elsewhere.
