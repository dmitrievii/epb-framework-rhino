# B 8110-6-2 external validation transfer implementation

This release materializes the two external dependencies without reverse engineering B 8110 oracle outputs.

## H 5056 -> QTW,beh
Validation-only reconstruction uses H 5056-1 equation (21), emission losses, default branch-line lengths/heat emission and conditioned DHW pipe losses for H 5056-2 Ausstattung 1. Storage recoverable losses are zero for the three cited validation systems because the store is outside the conditioned zone or absent. Exact monthly unrounded values are committed in `validation/B8110_6_2_2025/transfers/h5056-qtw-beh.json`.

## H 5059 -> lighting heat gains
NWG variant 1 uses the H 5059-1 office benchmark 25.76 kWh/(m²a). Variant 2 is independently reconstructed from the H 5059-2 luminaire/lamp/control specification and H 5059-1 equations. The resulting specific value is 12.48683101851852 kWh/(m²a); the monthly distribution reproduces the published H 5059-2 values to their displayed rounding precision.

No B 8110-6-2 expected monthly or annual demand value is used in either transfer materializer.
