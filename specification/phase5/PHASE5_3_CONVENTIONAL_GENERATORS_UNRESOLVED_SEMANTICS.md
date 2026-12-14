# Phase 5.3 — Conventional generators and unresolved base semantics

Release: **0.6.0-alpha.81-phase5.3-h5056-conventional-generators-unresolved-semantics**

## Purpose

Phase 5.3 does not target-fit H 5056-2 result vectors. It hardens the conventional-generator production boundary after the Phase 5.2 base-chain repair and makes every known source conflict/gap in this wave machine-visible.

## Normative scope

- H 5056-1 §8.5.7, Eq. (101)–(118), especially Eq. (114): combined boilers;
- H 5056-1 §13.2.4 / §13.3.4, especially Eq. (235), Eq. (236), Eq. (252): biomass auxiliaries;
- H 5056-1 Table 27: current 2025 vs pre-2025 equal-diameter pipe rows;
- retained base semantics: Annex C vs H 5056-2 two-pipe route, Eq. (16)/(22)–(24)/(225) pump recovery, disputed partial-month states;
- H 5056-2 audited ten READY_REAL_RK cases are validation evidence only, never production inputs.

## Required production policy

1. **Printed/current source values govern production.** Table 27 equal-diameter insulation uses 0.20 W/(m·K) for the 2025 row. The 0.24 row remains typed only as pre-2025 validation evidence.
2. **Eq. (236) fails closed.** The undefined `P_TW,BE` is not rebound to `P_TW,KN` or another guessed power.
3. **Eq. (114) without DHW storage is not source-exact.** The existing Eq. (48)-analogy may execute only as a named reconciliation and must propagate `SourceClosed=false`.
4. **One physical biomass feed screw has no authoritative combined allocation rule.** Literal Eq. (235)+Eq. (252) may execute only as a named reconciliation and must propagate `SourceClosed=false`; alternative policies are evidence-only.
5. **Target-inverted generator states are forbidden.** Negative losses, target-derived temperatures/efficiencies and hidden seasonal states may exist only in forensic evidence profiles.
6. **Annex-C/recovery conflict is blocked in generic production.** It may be replayed only under an explicit validation-only execution context.
7. **Partial-month disagreement remains non-closed.** The visible Part-1 route may execute, but no target-derived shoulder-month correction is admitted.

## Acceptance gate

Phase 5.3 is accepted at source level only if:

- the canonical 2025 NWG/district production row is 0.20 and no production preset embeds 0.24;
- legacy 0.24 remains explicitly validation-only;
- the Eq. (236) `P_TW,KN` substitution is absent from production;
- Eq. (114) reconciliation and combined-biomass reconciliation propagate non-closure to the full-system result;
- generic production rejects the Annex-C/recovery-conflicted preset while explicit validation-only replay remains possible;
- H 5056-2 targets cannot select production equations/coefficients;
- Phase 5.2 Annex-D/distribution/storage repairs remain present;
- canonical Grasshopper registry remains intact;
- no normative PDF is redistributed in the package.

A fresh .NET build and runtime regression are separate compiled gates. They may not be inferred from source/static evidence when the SDK is unavailable.
