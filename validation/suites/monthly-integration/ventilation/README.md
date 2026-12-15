# V — synchronized CAV operator slice (M01-derived)

This executable suite uses the existing native H5057 pre/post-balance, actual OFFICE
profile and native reference/site climate services. It is not the ordinary M01-F01
model; no B8110 demand or H5056 period is calculated here. Typed test-only dHeiz,
explicit coincident intervals, fixed supply limits and physical SFP are declared.
F01's 200/150 m³/h per branch are tested as negative treatment controls:
50 × 0.8 × 2.6 × 2 = 208 m³/h process flow. For the separate positive operator
fixture only, rated capacities are 220/250 m³/h; no frozen input was modified.
The OFFICE humidity requirement is not adjudicated by the dry component test.

The synchronized owner fan uses Eq.36–41/52–56 and verifies each branch's original
supply/extract receipt. Common dry reference treatment evaluates the existing
§8.3.2 characteristic and time kernels at the combined reference volume,
independently reconciles branch vectors and Eq.104, and verifies Eq.188 using the
existing H5056 nonposting operator. Fan rated flow and normative process flow are
distinct. Tests include independent owner perturbation, permutation, original F01
capacity rejection, missing calendar/SFP/period, duplicate roster, corrupt fan
receipt, noncoincident calendar and site treatment HOLD. Evidence is written
by the executable with physical IDs, 12 monthly vectors and residuals.

No shared DTO, legacy numerical result, historical fixture, orchestrator,
Calculate guard, H5056 implementation or manifest is changed. The new strict
operator entry points return the existing nonposting Candidate types; complete
source closure, Eq.188 posting, site conversion, ordinary M01 and M03/M04 are
not claimed. Master must approve the F01 capacity/humidity revision and
coordinate the exact cross-standard source-closure contract before integration.
Run via `python build/dev_validate.py --quick` (registered integration suite).
