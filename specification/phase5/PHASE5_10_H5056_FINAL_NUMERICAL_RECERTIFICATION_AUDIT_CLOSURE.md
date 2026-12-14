# Phase 5.10 — H 5056 Final Numerical Recertification & Audit Closure

Release: `0.6.0-alpha.88-phase5.10-h5056-final-numerical-recertification-audit-closure`

## Mandatory certification rule
The official H 5056-2:2025 validation surface is 113 vectors. Phase 5.10 classifies all 113 on every release run. Numerical certification is no longer an opt-in branch of the historical H5056 validation test executable.

Allowed public classifications are exactly:
- `SOURCE_EXACT_PASS`
- `SOURCE_CONFLICT`
- `SOURCE_GAP`
- `VALIDATION_CONFLICT`

Precedence is normative: source conflict > source gap > validation conflict > source-exact acceptance. Validation residuals never select a production formula, legacy row, hidden state or reconciliation.

## Execution policy
`REAL_REFERENCE` and `REAL_SITE` vectors are executed where generic production is permitted. Site fixtures resolve the cadastral-community number deterministically from municipality/elevation; no production project file is mutated. `MAX_REFERENCE` is not substituted with B 8110 heating case 2: where the required H5050/OIB maximum/reference scenario chain is unavailable, this remains validation-surface evidence.

## Acceptance
A vector may be `SOURCE_EXACT_PASS` only if source semantics are closed, generic production execution succeeds without validation-only bypass, and the published annual HTEB is reproduced within 0.00501 kWh/(m²a). A monthly oracle, when machine-readable, remains an additional independent compatibility requirement; annual agreement alone never authorizes target fitting.

## Final claim boundary
Phase 5.10 closes the software audit/repair program, not the normative-author questions. Phase 5.2-5.9 software defects are regression-protected and compiled. Remaining source conflicts/gaps and H5056-1/H5056-2 validation conflicts remain open evidence and are intentionally fail-visible. Native Rhino 8/GHA loading is a separate platform gate.
