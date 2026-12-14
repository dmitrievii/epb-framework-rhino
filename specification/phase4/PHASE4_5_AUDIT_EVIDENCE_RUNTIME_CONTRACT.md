# Phase 4.5 audit and evidence runtime contract

Release: `0.6.0-alpha.76-phase4.5-audit-evidence-runtime`

Phase 4.5 completes the canonical 52-component Grasshopper surface. It does not alter production equations. Its purpose is to expose the already-certified calculation state as explicit audit evidence while keeping validation/compatibility profiles isolated from production execution.

## Audit components

### EAW Interpretation Profile

Input: materialized `EawModel` or `EawResult`.

Outputs:
- active interpretation/profile identifiers;
- explicitly classified reconciliation/compatibility identifiers;
- diagnostics.

The component is descriptive: it cannot switch the production calculation into a Part-2 compatibility profile.

### EAW Source Closure

Input: materialized `EawModel` or `EawResult`.

Outputs typed source-closure state, status, open exceptions and diagnostics. Status resolution is explicit (`SourceExact`, `ReconciledProduction`, `ValidationOnly`, `SourceOpen`, `Blocked`).

### EAW Validation Case Replay

The audit replay is isolated from `EAW Complete Calculation`. It exposes certified validation evidence and the declared strict-acceptance boundary without target fitting.

Supported case families are B 8110, H 5059, H 5056, H 5057, H 5058 and H 5050 certification identifiers. Unsupported/unknown identifiers fail visibly. `Part2Compatibility` is audit-only and never becomes a production execution profile.

### EAW Identity Check

Independently checks each of six scenarios and each month for:
- H 5050 EEB versus carrier-ledger import reaggregation after PV/CHP allocation;
- `PEB = PEBnr + PEBr`;
- PV export allocation identity;
- six-scenario cardinality/uniqueness;
- finite 12-month metric and carrier vectors;
- consistency of the stored result completeness flag.

Default numerical tolerance: `1e-9 kWh`.

### EAW Evidence Export

Writes a machine-readable audit folder containing:
- `audit-result.json`;
- `source-closure.json`;
- `interpretation-profiles.json`;
- `identity-check.json`;
- `diagnostics.json`;
- `audit-certificate.json`;
- `scenario-summary.csv`;
- optional monthly-metric and carrier-ledger CSV files;
- `manifest.json`;
- `manifest.sha256`.

Every payload file is SHA-256 hashed in the manifest. The export contains no licensed normative PDF content.

## Frozen boundaries

- Production target values are not used to modify production results.
- H 5057 Part2Compatibility remains audit/validation-only.
- Known H 5058 and H 5050 strict Part-2 boundaries remain declared rather than fitted away.
- No legacy components, legacy GUID compatibility reservations, migration adapters or obsolete `.gh` support are retained.
- Windows/Rhino 8/Grasshopper load/save/reopen certification is a separate real-runtime gate and cannot be claimed from Linux/stub execution.
