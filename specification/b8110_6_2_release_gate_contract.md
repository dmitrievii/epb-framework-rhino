# B 8110-6-2 release gate contract

## Fail-closed rule

`B8110_6_2_RELEASE_GATE.cmd` may create a PASS evidence file only if all of the following succeed:

1. Release build with warnings as errors.
2. All existing executable test projects.
3. Validation-fixture executable tests.
4. Static fixture audit.
5. Candidate-result bundle is present.
6. Candidate bundle contains all eight case IDs.
7. All 456 monthly oracle comparisons pass.
8. All 38 annual specific indicator comparisons pass.
9. No extra, duplicate or unknown case/scenario keys are present.

Missing candidate evidence is a gate failure, not a skipped test.

## Candidate boundary

The validation runner intentionally consumes a neutral candidate-result JSON contract rather than directly calling one particular UI or host.

This permits the same B 8110 solver to be exercised by:
- a CLI pipeline;
- future Grasshopper components;
- independent test harnesses.

The candidate bundle must be generated from unrounded calculation results.

## Evidence

On success the gate writes:

`artifacts/b8110-6-2-release-gate.txt`

and the validation runner writes:

`artifacts/b8110-6-2-validation-report.json`

A valid report records:
- fixture hashes;
- candidate file hash;
- all case/scenario comparisons;
- maximum monthly deviation from displayed target;
- annual deviations;
- PASS/FAIL status.

## Prohibition

The release gate must never generate candidate values from the expected fixture itself. A fixture self-test is allowed only for testing the comparator and is explicitly excluded from release evidence.
