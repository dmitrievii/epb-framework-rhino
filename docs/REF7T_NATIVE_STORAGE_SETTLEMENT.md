# REF7T — guarded national generator settlement

Status: comparative/technical qualification only. Existing default and H5050 scenario materializer are unchanged. No strict admission.

1. Run the existing shared-storage physical solver for a complete year, without preliminary compressor/boiler carrier entries; keep actual accepted heat per device and the measured service boundary.
2. Provide independent monthly heating and DHW charging allocation, temperature/calendar inputs and exact device/storage identity. The runtime verifies the allocation against accepted heat. It does not derive the attribution from mixed tank withdrawals.
3. Reuse H5056 cross-class heat-pump conversion and combined boiler generation. Post monthly carrier receipts, not artificial hourly carrier histories.
4. For technical Stage6C9 posting, recalculate both receipts and compare with the evidence; retain the physically undivided plant rows. No production scenario entry point is enabled. Reject missing boundary evidence, nonzero unmet load, unreconciled recoverable storage loss, competing posting, and nonzero external generator auxiliary in this limited route.

Test fixture: two synthetic 8760-hour years, independent declared 60/40 charge allocations, synthetic constant monthly temperature classes, declared sink temperatures not reconstructed from the hourly tank. This is not a validated RK/SK weather or hydraulic model. Existing pump schedules remain separate. The combined service part-load policy remains comparative. No numerical fitting.

Normative open items: H5056-1 Eq. (19)-(21) recovery must be propagated back into the coupled building demand and rerun before admission; H5050 building/service demand boundary still needs independent reconciliation with tank outlet duties. OIB RL6 section 8 inheritance is not sufficient to establish the allowed solar topology. Zul solar remains blocked. No AP/GEQ/Rhino execution. No new diagnostic solver.

Build: Linux .NET 8 SDK 8.0.423, Grasshopper stubs. `bash scripts/VERIFY_REF7T.sh /absolute/path/to/output`. The supplementary CHP test requires `MonolithicGhaBuild=true` consistently throughout its build graph and must be run separately from modular builds. Expected nonzero exits of the 113/44 validation executables are asserted in the script because strict qualification is not complete.
