# AT2025 Reconciled Interpretation Profile v1.2 — Phase 2

Status: **B8110_NUMERICAL_INTEGRATION_AND_H5050_FOUNDATIONAL_SCENARIOS**

Decisions: **56**. Classification counts: {'CrossStandardResolved': 4, 'DigitalPolicy': 6, 'ExplicitlyOpen': 21, 'Part2Resolved': 7, 'ScopeLimitation': 1, 'SourceResolved': 17}.

## Phase-2 changes

- H 5050 §7.2.7 NWG reference-demand calculation is materialized as a separate residential-analogue calculation view.
- Raw B 8110-6-2 Fall-2 results remain raw and un-height-corrected; H 5050 downstream reference HWB applies `3/(V/BGF)`.
- NWG allowable/benchmark HWB uses the distinct inverse `(V/BGF)/3` transform.
- Eq.(9) and §7.2.7 keep their different exact-1000 m² boundaries; the source inconsistency is explicit.
- H 5050 Eq.(10) has one fixed-point implementation with fail-visible convergence evidence.
- H 5050 specific indicators use conditioned **BGF**, not B 8110 reference floor area BF.
- Cooling compliance is calculated from the REAL_RK external-cooling state; it is no longer hard-coded true.
- B 8110-5 Annex C is reclassified **ExplicitlyOpen**; source-literal day-15 interpolation is retained and no impossible discrete-centroid solver is shipped.

## Acceptance

Static/source gates can be executed locally. Compiled B8110 numerical acceptance remains pending the Windows .NET gate and requires **456/456 monthly** plus **38/38 annual** official B 8110-6-2 checks.
