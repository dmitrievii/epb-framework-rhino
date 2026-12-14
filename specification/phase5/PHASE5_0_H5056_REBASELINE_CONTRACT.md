# Phase 5.0 H 5056 Rebaseline Contract

## Contract ID

`AT2025-H5056-Phase5-Rebaseline-Contract-v1`

## Source editions

- ÖNORM H 5056-1:2025-10
- ÖNORM H 5056-2:2025-10

## Contract purpose

This contract separates four concepts that previous release language did not separate rigorously enough:

1. **equation/source presence**;
2. **production-route reachability/integration**;
3. **source closure / interpretation status**;
4. **independent numerical validation against Part 2**.

A positive state in one layer must never imply a positive state in another layer.

## Mandatory status model

For Phase 5 work, H 5056 items must ultimately resolve into one of the following categories:

- `SOURCE_EXACT_REPAIRED_AND_RECERTIFIED`
- `RECONCILED_PRODUCTION`
- `VALIDATION_ONLY`
- `BLOCKED_SOURCE_CONFLICT`
- `BLOCKED_MISSING_NORMATIVE_INPUT`
- `REPAIR_PENDING`

Until the relevant Phase 5 repair wave and its independent tests pass, the default is `REPAIR_PENDING` or a more specific blocked status.

## Prohibited closure in Phase 5.0

Phase 5.0 prohibits all of the following claims:

- full H 5056-1 normative implementation;
- full H 5056-2 numerical validation;
- 113/113 Part-2 acceptance;
- source-exact status for the historical ten-case H 5056 release profile;
- source-exact status solely because a helper method exists or a test suite is green;
- target fitting to H 5056-2 where H 5056-1 and H 5056-2 conflict.

## Equation-census interpretation

All printed numbered equations `(1)`–`(334)` are inventoried. A direct C# reference is only a reachability clue. It is not evidence of:

- correct symbol binding;
- correct applicability condition;
- correct units;
- correct monthly/interval time basis;
- correct energy-carrier allocation;
- exactly-once accounting;
- correct downstream propagation;
- Part-2 acceptance.

Those properties are re-certified in Phases 5.1–5.10.

## H 5056-2 oracle boundary

The official Part-2 surface contains 113 vectors. Phase 5.0 inventories 113/113 but intentionally performs no post-repair acceptance because repairs have not started. The prior numerical-closure corpus of 35 vectors is historical evidence only and cannot constitute a complete gate.

## External audit disposition policy

External audit findings are not automatically treated as normative truth. Each finding is dispositioned source-first:

- accepted code/integration/claim defect;
- source conflict/gap/ambiguity;
- test/gate defect;
- source defect with named reconciliation;
- editorial defect;
- rejected on normative basis.

`AUD-H5056-020` is the current rejected example.

## Independent review policy

Phase 5 does not limit itself to supplied findings. Any missing equation family, orphaned equation, wrong time basis, wrong carrier transfer, unreachable branch, compensating error, or missing cross-standard feedback found independently receives a `PH50-H5056-*` or later Phase-5 finding ID.
