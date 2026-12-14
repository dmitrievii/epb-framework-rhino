# WP-23 R7H6 E5D5B7D — Cross-scenario DHW auxiliary area ownership and combined exchanger runtime

Exact parent: WP23_R7H6E5D5B7C_DEVELOPMENT_SOURCE.zip, SHA-256 9d788844a0ed638376c12a38fe4e2b3443f727fae6e3d468a177295574594ed3.

## Historical profile
B8110-5:2019-01-15, p.11 Tables 7 and 8: EFH 21 Wh/(m² d) on gross floor area, 365 usage days, 24 hours/day, internal gains 2.6875 W/m². MFH 28, office 9 Wh/(m² d). The uploaded January edition is marked withdrawn 2019-03-15; the November H5056-2 validation references B8110-5 without a date. Do not equate the January profile with the contemporaneous November source. 2024 B8110-5 remains unavailable. B7C's assumed 18 Wh/(m² d) is explicitly an unsupported sensitivity, not a historical input. The verified January-profile July replay gives 522.584880 kWh against 503.66 kWh; 2025 gives the same arithmetic against 521.79 kWh. This excludes a verified 2019 profile-rate change as the current explanation but not a change in a missing edition or other fixture boundary.

## Guarded runtime route
H5056-1:2025 §8.5.7 and Eq.108: combined secondary exchanger runtime candidate t_kom=(Q_H*+Q_TW*)/P_TW,WT, allocated proportionally by heating share. Eq.243 then uses the allocated heating runtime; Eq.44 defines P_TW,WT without storage. This allocation is a scoped candidate because Eq.243 itself refers to heating runtime and the reference examples remain unqualified. `H5056ExecutionContext.DiagnosticCombinedSecondaryExchangerRuntime` is off in production and rejects a true flag outside a validation-only context. The candidate requires a catalog-owned, storage-free secondary exchanger, no heating storage charging pump, matching unit counts, no heating power override, positive finite DHW rating. The auxiliary source-closed flag is false and a diagnostic source note is emitted. No area swap in C#; no changes to the hourly physical engine or default national calculation policy.

## Matched modes
1. default (existing production route)
2. b7d-runtime (runtime candidate only, actual cases of the three secondary exchanger presets)
3. b7d-pre2025-runtime (plus pre-2025 distribution/riser coefficients in EFH and NWG)
4. b7d-pre2025-full-runtime (plus full active-month fractional-balance hypothesis across the three presets)
5. b7d-cross-pre2025-full-runtime (pre-2025 distribution/riser coefficient extended to MFH; calendar-hours gains for NWG as in B3; full active month and rating candidate).
The 3/3 installation era is not declared, and full-month fractional balance conflicts with retained Eq.60–63. None of these modes is eligible for source-exact acceptance. Allowable reference states are outside the scoped runtime re-evaluation; no admission claimed for any sibling.

## Negative control
For 16 actual/reference-climate and site-climate vectors (8 tables x 2), 5 modes, 960 monthly compiled receipts, the independent audit reconstructs Eq.14, 38, 121, 243 and the shared runtime identities. The swapped-area negative control changes ONLY auxiliary electricity by (BF/BGF)^2; recomputes Q_TW* with its 50% credit, then 2% secondary exchanger loss; net HEB delta = 0.49 delta Q_WT,HE for these positive-demand secondary-exchanger cases. It is not recoupled with different thermal demands, not used as a model input and not a production route. The literal Eq.8/Eq.44/Eq.230 area ownership is retained. The hypothesis passes 16/58 DHW-only cells in the selected mode and 22/192 total cells; all 80 mode/vector combinations fail complete reference qualification. July implied multipliers (inverse outputs only) differ: EFH ~0.6391, MFH ~0.3064, NWG Table 43 ~0.4281, Table 44 ~0.7785. A universal 0.64 factor is rejected.

## Verification
Five fresh censuses (113 vectors each, 98 executed each); 13,644 independent arithmetic/ownership checks; 9 compiled context guard assertions; fresh B7C regression 2,304 compiled assertions with six canonical files byte-identical. Default monthly CSV byte-identical to B7B. Published site design temperature -13.4 C differs from resolved -13.438 C; the compiled site comparison deliberately uses unchanged production climate resolution, unlike independent B7C fixture NAT. No complete source-exact or negative-control annual vector PASS; 0/113 strict default. The initial Python audit encountered a local variable shadowing issue only after writing comparisons, corrected before final reproduction. No parameter fitting. Full H5050/native Rhino qualification outside scope.

## Reproduction
With .NET 8 and pdftotext: `bash scripts/RUN_WP23_R7H6_E5D5B7D_HEADLESS.sh EMPTY_OUTPUT PDF_DIRECTORY B7B_FROZEN_MONTHLY_CSV`. PDF directory requires the user-provided 2019 January B8110-5 document (other PDFs hashed if present). The expected baseline CSV is from B7B evidence `fresh-default/H5056_2_MONTHLY_1356.csv`. Exit 2 for each census is expected (strict HOLD); audit exit 0 is diagnostic success only. Standard PDFs are not included in the release.
