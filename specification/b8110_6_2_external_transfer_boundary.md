# B 8110-6-2 external transfer boundary

## Cases 3 and 4

The standard defines the heating-demand cases with recoverable domestic-hot-water losses `QTW,beh` from equipment 1 of ÖNORM H 5056-2.

H 5056 is outside the implemented solver scope of v0.4.0. Therefore:
- the B 8110 core keeps `RecoverableDomesticHotWaterLosses` as an explicit monthly transfer;
- the B 8110 validation fixture records that cases 3 and 4 depend on that transfer;
- no inferred or calibrated `QTW,beh` vector is stored as if it were normative source data.

When H 5056 is implemented, the same transfer contract will be produced by the H 5056 module and the B 8110 validation cases will be rerun without changing B 8110 calculation code.

## Non-residential lighting

B 8110-6-2 variant 1 uses the H 5059-1 default lighting demand. Variant 2 uses H 5059-2 variant 2.

Until H 5059 is implemented, the B 8110 interface continues to accept an explicit monthly lighting-gain transfer. The validation gate must record whether this transfer came from:
- H 5059 implementation,
- approved reference fixture,
- or another auditable source.

## Consequence

A complete expected-results fixture can be frozen now. Full end-to-end conformance for transfer-dependent scenarios is promoted only after the supplying module is available or an approved transfer oracle is provided.
