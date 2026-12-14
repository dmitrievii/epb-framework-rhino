# AT2025 Reconciled Interpretation Profile v1.4 — Phase 2.2

**Status:** `PHASE2_B8110_COMPILED_NUMERICAL_CLOSURE_AND_H5050_FOUNDATIONS`

The immutable Part-2 oracle is unchanged. `Part2Resolved` is used only where the official validation corpus discriminates a Part-1 conflict or omitted execution input. Expected cells never enter production arithmetic.

## Phase 2.2 compiled closure

- C# platform-independent core built with .NET SDK 8.0.423.
- B 8110-6-2 scenarios: **38/38**.
- Monthly cells: **456/456 PASS**.
- Annual indicators: **38/38 PASS**.
- Structural failures: **0**.
- Phase-0 oracle lock: **15 files PASS / unchanged**.

## New/changed Phase-2 decisions

### `AT25-X-001` — Monthly time basis

- Classification: **Part2Resolved**
- Production eligible: **yes**
- Rule: For the reconciled AT2025 executable B8110 monthly balance, use calendar-month duration as the common monthly t. Retain usage-days × daily-usage-hours as a source-literal audit discriminator because literal Part1 wording does not reproduce the complete official Part2 corpus.
- Evidence note: Explicit Part1/Part2 conflict. Complete independent replay and compiled execution close all 456 monthly display cells and all 38 annual indicators only with CalendarMonthHours. NWG usage schedules remain embedded in monthly ACH, so L_V×t preserves scheduled ventilation energy.

### `AT25-X-002` — Reference ventilation air change

- Classification: **CrossStandardResolved**
- Production eligible: **yes**
- Rule: H5050 Eq.(9): for residential buildings use the natural air-change rate of the corresponding B8110-5 residential usage profile (WG_1_2=0.28 1/h; WG_3_9 and WG_10_PLUS=0.38 1/h). Only NWG uses the H5050 §7.1 BGF mapping (≤1000 m² → WG_3_9; >1000 m² → WG_10_PLUS). In all cases use Eq.(9) reference effective volume BGF×2.6×0.8.
- Evidence note: Initial Phase 2 applied the NWG BGF resolver too broadly. EFH Fall-2 closure requires the corresponding WG_1_2 profile and nL,Ref=0.28 1/h; NWG retains the dedicated BGF mapping.

### `AT25-B62-VAL-N50-001` — Residential heat-recovery n50 missing from B8110-6-2 validation inputs

- Classification: **Part2Resolved**
- Production eligible: **no**
- Rule: For the affected official residential B8110-6-2 heat-recovery validation fixtures, materialize n50=0.60 1/h. B8110-6-1 Eq.(23) then gives nInf=0.042 1/h. This is validation-fixture materialization only and must not become a generic production default.
- Evidence note: B8110-6-2 omits n50 although the HR infiltration route requires it. Exactly nine executed real-HR validation project states use the named override; reference-ventilation Fall 2 does not depend on physical HR n50.

### `AT25-B6-009` — Cooling Eq.88/91 balance order

- Classification: **Part2Resolved**
- Production eligible: **yes**
- Rule: Adopt gains-minus-utilized-losses as the reconciled production interpretation; retain literal printed order as an audit-only branch. Final qualification requires full B8110-6-2 closure.
- Evidence note: The Part1 equation/prose conflict is discriminated by the complete official B8110-6-2 corpus: gains-minus-utilized-losses closes ordinary cooling and all four external-cooling vectors together with the rest of the 456/456 monthly + 38/38 annual compiled gate.

### `AT25-B6-015` — Equation (108) explicit infiltration in the external-cooling special state

- Classification: **SourceResolved**
- Production eligible: **yes**
- Rule: For Q*c under Eq.(108), set the ventilation air-change rate to zero but still add the separately prescribed infiltration nInf=0.15 1/h to ventilation heat transfer and to the L_T+L_V time-constant denominator. The original ventilation mode must not suppress this explicit Eq.(108) infiltration term.
- Evidence note: Compiled Phase 2.1 exposed a narrow integration defect: nInf=0.15 was present in the scenario conductance and τ but Natural mode omitted it from Q_V,c. Restoring that explicitly prescribed term simultaneously closes all four official KB* vectors.

### `AT25-H50-001` — NWG reference HWB §7.2.7

- Classification: **CrossStandardResolved**
- Production eligible: **yes**
- Rule: For NWG reference-HWB use the specified residential analogue usage profile + shading selection, then apply 3/(V/BGF) to the computed HWBRef. Do not convert unrelated NWG subsystems to residential defaults.
- Evidence note: Implemented as a separate immutable calculation view: NWG physical project remains unchanged; raw B8110 Fall-2 values stay un-normalized for B8110-6-2, while downstream H5050 HWBRef applies 3/(V/BGF).

### `AT25-H50-004` — LT,zul iteration

- Classification: **DigitalPolicy**
- Production eligible: **yes**
- Rule: Use the printed Eq.(10) fixed-point iteration through one implementation only. Digital policy: explicit demand residual tolerance, explicit maximum iterations, no silent clamping, and fail-visible non-convergence. A generic bracket/bisection replacement must not silently supersede printed Eq.(10).
- Evidence note: The prior duplicate bisection path was removed from H5050 scenario materialization; convergence evidence is returned by H5050TransmissionIterationResult.

### `AT25-H50-010` — Specific H5050 indicator normalization area

- Classification: **SourceResolved**
- Production eligible: **yes**
- Rule: Normalize HWB/HEB/EEB/PEB/CO2 specific quantities by conditioned Bruttogrundfläche BGF as printed in H5050 equations (e.g. HWBRK=Qh,real,RK,a/BGF). Do not use B8110 reference floor area BF=0.8*BGF as the H5050 denominator.
- Evidence note: Phase 2 corrects the scenario/materializer normalization boundary while retaining obsolete aliases for API compatibility.

## Complete decision registry

| ID | Topic | Class | Production | Implementation status |
|---|---|---|---:|---|
| `AT25-X-001` | Monthly time basis | Part2Resolved | yes | `PHASE2_2_COMPILED_AND_NUMERICALLY_RESOLVED` |
| `AT25-X-002` | Reference ventilation air change | CrossStandardResolved | yes | `PHASE2_2_COMPILED_AND_NUMERICALLY_RESOLVED` |
| `AT25-X-003` | Heating days vs heating fraction | SourceResolved | yes | `PHASE1_IMPLEMENTED` |
| `AT25-X-004` | Humidification energy level | CrossStandardResolved | yes | `PHASE1_PARTIAL_TYPED_LEVEL_ONLY` |
| `AT25-X-005` | Lighting Eq.2 dimensional interpretation | Part2Resolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-X-006` | Fast-track Wpc behavior | Part2Resolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-X-007` | Monthly lighting allocation | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B5-001` | Residential internal gains Table 9 | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B5-002` | High-altitude summer temperature Eq.7/8 vs Annex G | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B5-003` | Annex C daily reconstruction | ExplicitlyOpen | no | `PHASE2_RECLASSIFIED_OPEN_SOURCE_CONFLICT` |
| `AT25-B6-001` | Deep-ground correction caps | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-002` | Detailed shading applicability | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-003` | Simplified permanent shading Fs | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-004` | H05 glazing | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-005` | Table 21 internal shading | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-006` | Eq.34 denominator conflict | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-007` | Eq.48 sign/condition conflict | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-008` | Eq.62 reversed-flow sign | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-009` | Cooling Eq.88/91 balance order | Part2Resolved | yes | `PHASE2_2_COMPILED_FULL_CORPUS_RESOLVED` |
| `AT25-B6-010` | muL placement | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-011` | Eq.95 gamma=0 | DigitalPolicy | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-012` | Wintergarden Eq.71 | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-013` | Transparent insulation annual defaults to monthly balance | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-B6-014` | Eq.108 scope | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H50-001` | NWG reference HWB §7.2.7 | CrossStandardResolved | yes | `PHASE2_IMPLEMENTED_FOUNDATIONAL` |
| `AT25-H50-002` | NWG validation overlay | Part2Resolved | yes | `PHASE2_PARTIAL` |
| `AT25-H50-003` | BGF exactly 1000 m2 boundary | ExplicitlyOpen | no | `PHASE2_EXPLICIT_BOUNDARY_SPLIT` |
| `AT25-H50-004` | LT,zul iteration | DigitalPolicy | yes | `PHASE2_IMPLEMENTED_DIGITAL_POLICY` |
| `AT25-H50-005` | Reference gain state symbols | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H50-006` | Allowable gain state symbols | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H50-007` | eAWZ denominator zero | Part2Resolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H50-008` | gamma=0 / 1/gamma branches | DigitalPolicy | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H50-009` | Cooling compliance | SourceResolved | yes | `PHASE2_IMPLEMENTED_FOUNDATIONAL` |
| `AT25-H56-001` | theta_ed vs theta_gr collision | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H56-002` | Heating-period zero denominators/cyclic positive-month search | DigitalPolicy | no | `PHASE1_IMPLEMENTED` |
| `AT25-H56-003` | No-RLT additional ventilation loss | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H56-004` | Solar QSol,H limiting demand | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H56-005` | PV xOpt allocation | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H56-006` | Humidifier airflow basis Eq.258 | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H56-007` | Multiple systems | ScopeLimitation | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-001` | 22°C characteristic basis vs 20°C 2025 setpoint | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-002` | VVS time basis | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-003` | Cooling correction Eqs.82-84 sign | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-004` | Moisture recovery | Part2Resolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-005` | Site climate heading | CrossStandardResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H57-006` | Open-ended PSFP >4500 | DigitalPolicy | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-001` | RLT loss Eq.11-12 implicit relation | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-002` | Residual conventional cooling <=0 | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-003` | Multiple-chiller allocation / Eq.21 index | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-004` | Monthly generator materialization | ExplicitlyOpen | no | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-005` | Pump zero-load | DigitalPolicy | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-H58-006` | Variant1 Multisplit / part-load class D conflict | Part2Resolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-VAL-001` | Oracle ownership | SourceResolved | yes | `UNCHANGED_FROM_PHASE0` |
| `AT25-VAL-002` | Oracle isolation | SourceResolved | yes | `PHASE1_IMPLEMENTED` |
| `AT25-VAL-003` | Closure claims | SourceResolved | yes | `PHASE2_GOVERNANCE_EXTENDED` |
| `AT25-H50-010` | Specific H5050 indicator normalization area | SourceResolved | yes | `PHASE2_IMPLEMENTED_FOUNDATIONAL` |
| `AT25-B62-VAL-N50-001` | Residential heat-recovery n50 missing from B8110-6-2 validation inputs | Part2Resolved | no | `PHASE2_2_VALIDATION_FIXTURE_COMPILED_AND_RESOLVED` |
| `AT25-B6-015` | Equation (108) explicit infiltration in the external-cooling special state | SourceResolved | yes | `PHASE2_2_IMPLEMENTED_COMPILED_FULL_CORPUS_RESOLVED` |

## Claim boundary

Phase 2.2 closes the **building-demand compiled numerical gate** and H5050 foundational state routing. It does **not** claim full H5050-2 integrated numerical acceptance, nor source closure of H5056/H5057/H5058. Those technical-system routes remain Phase 3 work.
