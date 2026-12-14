# Extraction Notes - v1.0_final_audit_validated

## Source identity

- Standard: **BS EN 15316-4-10:2017** / EN 15316-4-10:2017.
- Topic: wind power generation systems, Module M11-8-7.
- Source file reviewed: `BS EN 15316-4-10-2017.pdf`.
- Printed EN page numbers are used in inventory page fields.
- The PDF is not redistributed; only short descriptions, identifiers, traceability metadata, and selected numerical validation values are stored.

## Implemented equation set

All eight numbered equations are implemented as small functions. Existing explicit resolutions remain unchanged:

1. Equation (2) is the continuous Weibull density as printed; finite class probabilities are obtained by explicit integration.
2. Equation (6) accepts a 0..1 fraction; percent conversion is never implicit.
3. Equation (8) explicitly performs the dimensional `W*h -> kWh` conversion.
4. Table 2 shows `WS` as dimensionless, whereas Equations (2)/(7) and their descriptions imply m/s; the API uses m/s and preserves the discrepancy in documentation.

## v0.4 product-power path

Clause 5.6 states that detailed WPS information may exist in the form of a product-power curve and otherwise points to additional/default parameter data. The supplied standard does **not** define interpolation or extrapolation of arbitrary manufacturer point data.

v0.4 therefore implements a conservative interface:

- each class has explicit lower and upper wind-speed bounds;
- each class has an explicit WPS capacity in W;
- classes are ordered and non-overlapping;
- no missing class is interpolated;
- no rated-power cap is inferred;
- class capacities are constrained to the standard's <=75 kW scope;
- rated capacity may be explicitly `None` when the source does not state it.

For this product-data path, the supplied class capacity is used as `P_WPS,WK`; Equations (3)–(5) are not reapplied. Equations (1), (2), (6), (7), and (8) remain part of the monthly calculation.

## Annex C validation-reference curve

Annex C displays class-power values for 4 through 16 m/s. These 13 values are stored in `data/annex_c_product_curve_validation_reference.json` as **validation-reference classes only**.

Important controls:

- They are stored as W because the associated class-energy arithmetic behaves as watt-scale values despite the printed `kW` header.
- `declared_wps_capacity_w` is explicitly `null`; the maximum printed class power 12936 W is **not** promoted to a rated-capacity claim.
- No interpolation/extrapolation beyond the 13 displayed classes is performed.
- No manufacturer identity or external product curve is invented.

## Annex C numerical findings

- Equation (1): displayed `v2 = 9.33 m/s` is reproduced at source precision.
- Equation (7): displayed `WS = 10.53 m/s` is reproduced at source precision.
- Integrated Equation (2) class probabilities reproduce all 25 displayed accumulated and incremental frequency rows.
- Equation (6) durations reproduce all 25 displayed duration rows at 0.1 h precision.
- Fallback Formula (3)/(4) chain with printed `rho = 1.225 kg/m3` and explicitly selected Annex B `f_mean-power = 0.2` yields about 3174.957047773 kWh, not 2984.262 kWh.
- The 4–13 m/s printed class powers imply an effective density near 1.2406 kg/m3 if `f_mean-power = 0.2` is held fixed. This is diagnostic evidence only; the printed density is not replaced.
- The source displays 12936 for 14, 15, and 16 m/s but does not state a rated capacity/product curve that explains the plateau.
- Replaying the displayed class powers directly with full-precision class durations yields about 2984.209889746 kWh. The remaining residual to 2984.262 kWh is about 0.052110254 kWh.
- If displayed class energies are divided by full-precision replayed durations, the implied hidden class powers differ from the displayed integer powers by less than 0.5 W. These reverse-implied values are stored only in diagnostics and are not used as calculation inputs.
- Displayed class energies sum to 2984.263 kWh, while the monthly cell is interpreted as 2984.262 kWh, leaving a 0.001 kWh source-rounding residual.

The exact end-to-end monthly validation remains terminal `FAIL / not_reproducible_from_standard_alone`. No normative tolerance is stated, and none is invented.

## External references

Clause 2 normatively references EN 15603 and EN 15316-1. They are not included in this package and remain external dependencies where relevant.


## v1.0 external product-curve evidence gate

- Clause 5.6 mentions detailed WPS product data in the form of a product-power curve, but the supplied PDF does not include an authoritative manufacturer curve for Annex C.
- `data/external_product_curve_evidence_register.json` records **0 supplied external evidence items**.
- The package now validates external source type, document reference, issuer, version, locator, exact curve-source linkage, contiguous explicit classes, and optional monthly reference/tolerance metadata.
- A numerical tolerance is accepted only when its source is explicitly identified. If no tolerance is supplied, exact comparison is attempted; no tolerance is invented.
- No manufacturer curve, corrigendum, National Annex, or original Annex C calculation source has been fabricated or reverse-engineered.

## v1.0 final-audit closure note

The project audit rule allows extracted items and validation blockers to be explicitly classified rather than silently repaired. v1.0 therefore treats numerical validation success and audit classification completeness as separate dimensions. The three existing FAIL records remain FAIL; their terminal classifications are recorded in `validation_inventory.csv`. No standard-derived value was changed in this release.
