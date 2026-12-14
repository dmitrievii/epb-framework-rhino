# B 8110-6-1 internal heat-gain kernel contract

## Scope

This release implements section 9.2, equations (63)–(65), without intermediate rounding.
Equations (61) and (62) remain deferred until the solar-gain result exists.

## Residential buildings

Equation (63) uses `0.8 × conditioned gross floor area` and the heating internal-gain density
from the B 8110-5 usage profile. The term already includes appliances, artificial lighting and
occupants. A separate lighting transfer is therefore rejected to prevent double counting.

## Non-residential buildings

The first term of equations (64) and (65) is calculated from the B 8110-5 heating/cooling gain
density. The lighting term can be supplied in either of two mutually exclusive forms:

1. annual specific `BelEB`, room-load factor `mu_L` and source identity; or
2. a prepared monthly cooling-case lighting-gain vector from H 5059 or a validation fixture.

The heating lighting term is always one half of the cooling-case term, as printed in equation (64).

## Recoverable DHW losses

Recoverable DHW-system losses are not merged into the normative equation result. The result exposes
both `NormativeInternalGainsHeating` and the scenario-dependent `AdjustedInternalGainsHeating`.
This preserves the H 5056/H 5050 transfer boundary and allows validation cases with and without
recoverable losses to share the same kernel.

## Units and rounding

- input gain densities: W/m²;
- `BelEB`: kWh/(m²·a);
- monthly outputs: kWh/month;
- no intermediate rounding;
- annual values are sums of unrounded monthly values.
