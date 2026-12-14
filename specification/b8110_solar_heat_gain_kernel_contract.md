# B 8110-6-1 solar heat-gain kernel contract

## Scope

The kernel implements equations (66) to (76) of ÖNORM B 8110-6-1:2025-10. It consumes a validated `PreparedEawProject` and an already resolved B 8110-5 `ClimateResult`. No irradiation, geometry extraction, U-value calculation or product-data inference is repeated in this module.

## Calculation boundary

- transparent collector areas and gains: equations (66), (69), (70), (72)-(75);
- permanent shading: prepared factors, detailed Tables 12-14, or simplified section 9.3.1.2.2;
- movable shading activation: Table 18 or an explicit 12-month schedule;
- opaque cooling gains: equation (76) from explicit prepared `ZON` and `fop` inputs;
- glazed porch combined g-value: equation (71) pure utility;
- transparent insulation and other separately modelled solar gains: explicit zone transfers.

## Fixed constants and units

`F_g = 0.9 * 0.98 = 0.882`. Irradiation is kWh/m2 per month, collector area is m2 and output is kWh/month. Equation (76) uses `fop` in kKh/month. All vectors are retained unrounded.

## Permanent shading

Detailed Tables 12-14 use linear interpolation in obstruction angle, surface tilt and the N/O-W/S orientation groups. Overhang and side-fin angles are applied only when greater than 30 degrees, exactly as stated in section 9.3.1.2.1. The simplified heating factors are 0.65, 0.50 or 0.40; the simplified cooling factor is 1.00.

## Opaque gains

Table 16 does not state an interpolation rule. Therefore the catalog exposes exact nodes only. Production callers may supply a separately documented prepared `ZON` value. Table 17 is exposed as an exact category/colour lookup; the caller remains responsible for classifying the construction.

## Exclusions

The module does not infer a glazed-porch model, transparent-insulation physics, façade obstruction geometry, or arbitrary Table 16 interpolation. These values enter through explicit typed inputs and remain traceable.

## Low g_tot justification

Values below 0.10 are permitted only with an explicit project justification, as required by section 9.4.2. The validator reports an error when the justification is absent and a traceable warning when it is supplied.
