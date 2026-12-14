# WP-23 R7H6 E5D5B8B — guarded boiler auxiliaries and independent Annex D

Parent: exact B8A cumulative development archive (SHA256 2e17a23da108bc8ebe81798c31d5cba08be867c0ba43d76078e25cfe77c6e7ee). No release admission. Monthly normative diagnostics only; no hourly physical model changes.

## Implementation

`H5056ExecutionContext.DiagnosticCombinedBoilerAuxiliaryOwnership` is false in production; requires explicit validation-only reconstructed balance and excludes district-exchanger flags. FullSystemCalculator restricts the route to five catalog combined boiler families (modulating gas/pellet, finite positive fixed nominal rating, consistent unit ownership, no competing authored generator, oil, blower, heat exchanger, heating storage, override, renewable or Annex B routes). The pre-generation storage charging pump uses installed combined nominal power per unit in Eq.228; dedicated DHW default nominal power remains distinct. Post-generation Eq.243 hydronic pump and Eq.249 burner/252 screw use combined heat requirement / combined boiler rating (per-unit runtime for identical dwelling equipment); separate DHW generator auxiliary is absent, independent circulation and charging pumps retained. SourceClosed=false. No change to generator equations or pipe topology. Eq.38 credits circulation/distribution and exchanger electricity only; §6.2 Eq.19 explicitly neglects auxiliary gains. Eqs.22–24 and 225/240 recovery quantities are exposed as diagnostics, not introduced into Eq.74 or credited twice. Thus the thermal ledger remains unchanged while all auxiliary components are recomputed by the actual system calculator and the H5050 carrier factory/converter is executed on its result.

The Pkom substitution for PTW,KN in Eq.228, combined runtime ownership and full-active-month branch remain source-open. Neither historical nor national source admission is claimed. The 1.0 screw-runtime multiplier is a fixed-input negative control only: Eq.252 refers to tH,K,HE, which Eq.249 defines as 1.5 times the operating runtime for modulating boilers. No inferred correction coefficient is posted.

## Independent verification

Python audit independently computes Eq.38/74, Eq.227/228, Eq.243/249/252, auxiliary recovery and all service/carrier conservation identities at compiled input boundaries; source PDFs supply H5050 2025 and 2026 reference rows and B8A factors. H5050 edition values are identical, not independent calculations. Annex D separately reconstructs 36 mean units from B8110-6-2 Table 6–8 geometry, B8110-5 climate/usage defaults, B8110-6-1 Eq.20/23 (T35 fixture n50=.6, WRG=.5, duct correction=.8), H5056-2 Table 15 and H5056-1 Tables 4–11/22–28, Annex D, Eqs.6,17–21,38,64–68,74. Entire mean-unit required heat and thermal losses are calculated before multiplying by 36. Exact area derived from geometry, not rounded 81.79 m². Full-active-month candidate retained from B8A, not claimed literal fH. Independent local-main omissions are counterfactuals that contradict Table 15 and are not posted. Fuel constraints assume nonnegative generator losses. Passing arithmetic is not proof of normative source correctness.

## Reproduction

`PATH=/path/to/dotnet8:$PATH bash scripts/RUN_WP23_R7H6_E5D5B8B_HEADLESS.sh EMPTY_OUTPUT NORM_PDF_DIRECTORY B8A_CANONICAL_EVIDENCE_DIRECTORY`

Runs default, inherited B8A full, and new guarded B8B modes, 98 executable/113 per mode; each exits 2 (statutory HOLD). Parent default/full receipts checked byte-for-byte, excluding only volatile `generatedUtc` field in census JSON. The default/invalid context must reject B8B before output. 65 compiled context assertions; independent component and mean-unit checks. Requires licensed local PDFs; no standards text or PDF included in distribution.

Not performed: general production admission, new generator-loss correction, native Rhino testing, full allowable-reference repair, full national report generation, annual physical requalification. Do not install.
