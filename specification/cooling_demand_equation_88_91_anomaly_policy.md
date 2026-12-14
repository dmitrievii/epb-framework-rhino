# Cooling-demand equations (88) and (91): execution policy

## Source observation

The printed monthly cooling expression is represented as:

```text
f_corr * (Q_l,c - eta_c * Q_g,c)
```

The adjacent text restricts cooling-demand months to those in which heat gains exceed heat losses. With ordinary positive magnitudes, the printed term order can therefore produce a negative result.

This issue is registered as `ANOM-009`.

## Implemented policies

### `PrintedLossMinusUtilizedGains`

Literal transcription of equations (88) and (91). It is the default until validation evidence resolves the issue. Negative values are retained and accompanied by diagnostics.

### `Iso52016Reconciled`

Validation candidate:

```text
f_corr * (Q_g,c - eta_c * Q_l,c)
```

This branch is physically and methodologically plausible but is not treated as an implicit correction.

### `AbsolutePrintedMagnitudeAuditOnly`

Returns the magnitude of the printed expression. This exists only to identify whether official rounded validation values correspond to a sign-only discrepancy. It is not a production interpretation.

## Freeze criterion

A production policy may be frozen only after all affected monthly values in ÖNORM B 8110-6-2 pass, including reference and site climate scenarios. Annual agreement alone is insufficient.
