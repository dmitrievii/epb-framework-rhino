# Compiled policy sweep and freeze contract

The normative policy sweep is accepted only from the compiled production C# pipeline. Static or Python mirrors are diagnostic only and cannot freeze a policy.

## Required evidence
1. `dotnet restore` succeeds.
2. Release build succeeds with warnings as errors.
3. Complete test suite succeeds.
4. Recompiled NAT/T13 dataset is byte-identical to the committed 7847-row canonical dataset.
5. All 38 B 8110-6-2 scenarios execute for each of 54 policy candidates.
6. The independent validation runner evaluates all 494 normative comparisons.
7. The policy resolver reports a unique passing value for every exercised high-risk anomaly.
8. The selected n50 validation branch is reported separately from the representative n50 value.

No policy is frozen merely because it minimizes error. It must satisfy all applicable displayed-rounding intervals.

## n50 identifiability
For n50 > 1.50 1/h, the B 8110-6-1 infiltration rule collapses to nInf = 0.11 1/h. Therefore the validation suite may identify that branch but cannot identify the exact n50 used within it.
