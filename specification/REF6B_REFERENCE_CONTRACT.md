# REF6B — Reference equipment and fail-closed requirement boundary

Diagnostic candidate based on REF6A. The production REF5E archive is not modified.

## Implemented
Typed reference equipment plans and separate combined air/water reference benchmark for direct-electric services; actual nominal ratings and tank sizes are not copied into these plans. Unknown ownership, installation era, technology details and missing independent calculation remain open. The old allowable-state numerical projection is retained for comparison, not represented as a qualified statutory limit. Service-expenditure pair arithmetic and guarded result adapter are compiled, but the adapter cannot yet admit a plan: independent equipment materialization and its DHW pre-balance are missing. Statutory availability is deliberately false. Separate nullable normative limits and scenario-set compliance gate prevent provisional EEB/PEB from being asserted as compliant. This is not a full executable reference plant or an end-to-end UI/report audit.

## Evidence
291 new contract/operator checks and 76 previous REF6A checks pass. Four builds complete with zero errors/warnings. H5056 baseline: 113 registered, 98 executed, 1 monthly pass, 0 strict. H5050: 44 registered, 36 partial, 8 blocked, 216 scenarios, 0 strict. Compare all five emitted campaign CSVs against REF6A using tools/audit.py. Only identified diagnostic-text columns change. The 111/113 union of historic conditional matches is not a new run; late diagnostic replay not repeated in REF6B.

## Reproduction
Extract WP23_REF6B_DIAGNOSTIC_SOURCE.zip into source/ alongside this README; create evidence/ and runs/. Run tools/build_run.sh with DOTNET_ROOT pointing to .NET SDK 8.0.423. Exit 1 for H5050 and 2 for H5056 are expected unresolved campaign outcomes. The wrapper was run against the modified working tree extracted from REF6A, not against the new output archive. The comparison tool requires the REF6A campaign output directory. No Rhino or ArchiPHYSIK live execution.

## Authority and limitations
OIB-Richtlinie 6 September 2025 §§8.1–8.3 and OIB Leitfaden §2.1: separate reference service expenditure factors, source-specific reference equipment; H5050-1 §7.4.3 allowable state. The planner covers the three existing building category groups, not all OIB categories individually. Pipe era and unresolved source parameters are never invented. Single-zone receipt adapter is deliberately fail-closed; multi-zone allocation and proof of source/rating/thermal-state provenance are pending. No new normative acceptance.

Next: REF6C — Independent Reference Plant Materialization, DHW Pre-Balance Rebuild & Allowable-State Execution.
