# Stage 7.2R2 — Unified Effective Equation Resolution & Native H5056/H5058 Migration

## Release classification: PARTIAL executable migration, not whole-standard closure

This release is based on Stage 7.2R1. A single physical implementation in
`IVANCALC.Eaw.Core.TechnicalSystems.EffectiveEpbThermalEquations` is now invoked
from the **existing** H5056 and H5058 native calculations. The existing callers
retain exactly the national parameter and time boundary, with no parallel result,
no profile switch, and no second fuel, pump, or emission posting.

## Migrated executable equations

1. H5056-1:2025 Eq. (66): `Q_pipe = (P_conditioned + P_unconditioned) * d * hours_per_day / 1000`.
   Formula implementation now delegates to `HeatingPipeEnergyKwh`; national
   Eq. (67)-(70) still provide powers and temperatures. The old H5056 fallback
   pipe calculation also delegates the same physical identity.
2. H5058-1:2025 Eq. (13) / Eq. (16): `Q_source = Q_useful + Q_emission + Q_distribution + Q_storage`.
   Both paths delegate to `CoolingGeneratorRequirementKwh`.
3. H5058-1:2025 Eq. (15) / Eq. (18): `Q_dist = (1 - η_dist) * Q_declared_boundary`.
   Both paths delegate to `CoolingDistributionLossKwh`. The efficiency source is
   still the national catalog / authored system, not automatically substituted.

The core declares `FullNormativeEquivalenceEstablished=false` for all migrated
operations, because exact EN-vs-Austrian clause-level source mapping is NOT proven.
This is an explicit limitation, not a failure of the numerical regression.

## Controls

- One authoritative physical arithmetic implementation per migrated operation.
- Native H5056 and H5058 calculations execute it (not an alternate comparison mode).
- Strict finite, sign, and efficiency input checks; overflow failures.
- Stage 7.2R1 shared energy ledger remains the one physical owner; national
  H505x indicators are non-additive.
- No automatic service-carrier allocation for a shared heating/DHW tank.
- Unsupported or unverified normative operations remain in their existing
  validated national branches and appear in `audit_inventory/en15316_stage72r2/effective_equation_registry.csv`.

## Verification scope

The new native equation test is a deterministic scalar equivalence grid over
48 parameter sets for all five national entrypoints, including invalid inputs,
energy-conservation cases, and 8760-hour aggregation. Original H5056/H5058
reference formulas were preserved as test oracles in the tests (not second
production implementations). Passing these tests does not establish correctness
of unavailable national Annex A parameter choice or real Rhino execution.

## Unfinished for complete Stage 7.2R2

- Remaining H5056 Eq. (1)-(65), (67)-(...) and complete distribution/pump,
  generation and storage procedures need clause-by-clause resolution.
- H5058 Eq. (1)-(12), (14), (17), (19)-(64) still have national implementation
  logic requiring independent and physical source-level qualification.
- Original nationally applicable H505x source clauses, national data sheets,
  Annex A choices and full system tests are not fully resolved by this release.
- No automatic cross-service fuel split for shared hot-water storage; no
  rewriting of H5050 certification indicators.
- .NET 8 Linux Grasshopper API stubs are NOT equivalent to native Rhino 8 / Windows UI tests.
