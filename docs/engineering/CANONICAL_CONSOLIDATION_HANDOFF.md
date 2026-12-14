# One-stage canonical architecture consolidation handoff

This branch is **preparation only**. Master PR #10 is still open and its most recent completed run at preparation failed. No source on Master or integration/monthly is changed. Do not merge this handoff branch into production.

## Retained, pinned work

The adjacent handoff.json records exact commit pairs, source file allowlists, earlier qualification results, artifact IDs, remaining owner migration and acceptance conditions. The three audit branches retain their full histories (including failed attempts, semantic graph tooling and source-specific documentation). Existing CI artifact URLs may expire; the pinned source commits and reproducible workflows remain the authority. Compact results are recorded in the manifest; raw historical evidence is not duplicated here.

| Candidate | Verification |
|---|---|
| 7b0a9fd native dialog compiler correction | Managed and native semantic extraction passed, 989/989 source files |
| 31c06c0 physical/host contracts | Physical, public/frozen host and both semantic compilation contexts passed |
| 3c9800f canonical comparative receipt | 20 focused assertions and full 44-case historical managed regression passed; heating build and Master acceptance failed, so not production admitted |

Never merge whole divergent audit branches into the final baseline. Replay only the source diffs enumerated in handoff.json. An already-applied exact patch is skipped; a conflicting patch is held for review. The previous source owners' new changes always require inspection.

## One production review stage

1. Master: pass all five integrated suites, exact six-state M01 source closure and full historical managed suite, then merge PR #10 to integration/monthly. Fetch all remote refs. Use the actual final merged tip and actual final Master head (not the preparation SHA).
2. On the qualified merged tip, run the handoff script below in a fresh external worktree. It re-runs and freezes the exact baseline before replaying any source patches. No pushing or merging is automatic.
3. Review the staged patches together with the final Master changes. Complete every applicable remaining migration row in handoff.json on this same worktree. A row already resolved by Master is closed with source evidence, not reimplemented. Keep a per-row decision: retained, unified, relocated, retired or still held; list exact original-to-final symbols, file locations, normative applicability, tests and preserved diagnostic/source authority. No new REF/HF layers, no duplicate solver.
4. Commit the entire reviewed candidate on that one branch. Re-run the script's verify command. Historical validation, all five integrated suites and strict baseline-to-candidate M01/control JSON and CSV comparisons must pass. It compares all emitted M01-prefixed JSON/CSV outputs including input, native request, component traces, six-state receipts and exports; JSON object key order is irrelevant, array ordering, values and types are not. No implicit tolerance or omitted field. A changed output requires documented engineering review and explicit equivalence evidence, never automatic adjustment of expected results.
5. Native gate on the exact candidate: build native GHA with the existing build/native/build.ps1; execute ordinary Rhino/Zone Manager/Calculate, author all 44 configurations, verify six independent states, chart/export parity, multi-owner equipment, numerical regression and persistence. Managed/native semantic compilation alone does not execute Rhino. Rerun architecture audit in both configurations and retain class, member and dependency inventory. Confirm no duplicate active production path, no regression or source-closure promotion, and publish one compact cumulative package only after admission. Open one reviewed PR targeting integration/monthly through the Master-owned feature/monthly-master branch (after PR #10 is merged, advance that branch by fast-forward only, or recreate it if deleted). The local candidate branch is audit/consolidation-candidate so it cannot collide with the current Master ref. No automatic production merge.

## Commands

From any checkout of this handoff branch (the script stays in that checkout; repo may be a separate clone):

```bash
git -C /path/to/epb fetch origin
python tools/architecture/handoff/consolidate.py prepare \
  --repo /path/to/epb --baseline <final-integration-monthly-SHA> \
  --master-head <final-Master-head-SHA> \
  --worktree /path/to/epb-consolidated --evidence /path/to/consolidation-evidence
# Review staged changes; finish the mapped consolidation on that worktree.
# Commit reviewed candidate there, then:
python tools/architecture/handoff/consolidate.py verify \
  --worktree /path/to/epb-consolidated --evidence /path/to/consolidation-evidence
```

The source repo must have origin/integration/monthly fetched at the exact baseline and all pinned Git objects available. A squash merge that does not retain Master head ancestry needs an explicit reviewed mapping before running the gate. Evidence is intentionally stored outside either checkout. Baseline failure, M01 not run, missing state, patch conflict, changed protected inputs, changed receipt/output, or failed tests block admission. If final Master deliberately changes evidence filenames or approved source semantics, update the handoff gate only with a reviewed mapping and retain the original evidence; do not lower requirements to pass.

## Information preservation rules

- Physical identity and service/port/circuit/storage/plant assignments; one owner-keyed execution per applicable state, not per zone duplication.
- Actual/Reference/Zul × RK/SK independent model, climate and equipment authority; no copying a result across states, no false source closure or statutory claim.
- Normative edition, clause, applicability, units, validation provenance, calendar, selectors and independent reference sizing. Retain all mathematically distinct operators. Refactoring is not a new interpretation of ambiguous rules.
- Monthly energy vectors, source/carrier/use/export identities, all service flows, recoverable losses, auxiliary energy, conversion factors, PV/storage and once-only posting. Preserve current row ordering and source receipt identity when part of an owning contract.
- User-facing authoring, stored keys, stable IDs, component GUIDs, serialized data, charts and exports. Historical names may be migrated with explicit mapping; historical evidence is never erased. Existing validation/fixture and contract inputs are protected by default. A required migration of an existing test contract needs reviewed mapping, not a silent guard exception.
- Preserve frozen historical comparison and negative tests, existing 44 configurations, all integration suites, hourly regressions and diagnostic registry. Never replace a HOLD with a fabricated zero ledger, or remove a guard before its invariant is covered by the canonical transaction.

The automated handoff prepares and verifies the reviewed candidate; it does not pretend the unimplemented owner-level migration is an already generated patch. The final source migration depends on the final Master graph. The handoff self-test checks patch scope, exact comparison, idempotency and conflict rejection; it does not qualify production execution.
