# AT2025 Reconciled Interpretation Profile — Phase 0

**Profile:** `AT2025-Reconciled-Interpretation-Profile`  
**Version:** `1.0-phase0`  
**Status:** `PRE_REPAIR_BASELINE`  

This is a pre-repair normative execution contract. It does not change production arithmetic. Resolved rules are requirements for later repair; genuinely unresolved standard contradictions remain explicit fail-visible branches.

## Classification summary

- **CrossStandardResolved:** 4
- **DigitalPolicy:** 7
- **ExplicitlyOpen:** 20
- **Part2Resolved:** 7
- **ScopeLimitation:** 1
- **SourceResolved:** 16

## Decisions

| ID | Classification | Topic | Production | Execution policy |
|---|---|---|---:|---|
| AT25-X-001 | SourceResolved | Monthly time basis | YES | Use t = monthly usage days × daily usage hours. Calendar-month hours are not a normative production option. |
| AT25-X-002 | CrossStandardResolved | Reference ventilation air change | YES | Resolve nL,Ref from the applicable residential B8110-5 usage profile; relevant 2025 profiles give 0.38 1/h. Use H5050 Eq.9 effective reference volume BGF×2.6×0.8. |
| AT25-X-003 | SourceResolved | Heating days vs heating fraction | YES | Keep dHeiz and fH as distinct typed quantities. In a heating month dHeiz equals calendar days; fH is calculated separately from the heat-balance ratio. |
| AT25-X-004 | CrossStandardResolved | Humidification energy level | YES | Treat QSt,RLT handed from H5057 as useful humidification energy; convert once in H5056 via the final-energy factor. |
| AT25-X-005 | Part2Resolved | Lighting Eq.2 dimensional interpretation | YES | Normalize Eq.1 connected power by BGF before Eq.2; this reproduces all H5059-2 variants and restores dimensional consistency. |
| AT25-X-006 | Part2Resolved | Fast-track Wpc behavior | YES | Use Wpc=1.5 kWh/(m2 a) in the fast-track validation behavior even for the manual-only Variant 1; retain the Part1 semantic conflict in trace metadata. |
| AT25-X-007 | SourceResolved | Monthly lighting allocation | YES | Allocate annual lighting energy to months in proportion to B8110-5 usage days; do not distribute by calendar days. |
| AT25-B5-001 | SourceResolved | Residential internal gains Table 9 | YES | Use qi,h = 2.6875 / 4.0625 / 4.0625 W/m2 for WG 1–2 / 3–9 / 10+ and qi,c=N/A for residential. |
| AT25-B5-002 | ExplicitlyOpen | High-altitude summer temperature Eq.7/8 vs Annex G | NO | No silent production choice. Fail visible when the contradictory >1500 m branch is reached unless an explicitly named audit/reconciliation policy is selected. |
| AT25-B5-003 | DigitalPolicy | Annex C daily reconstruction | YES | Reconstructed daily temperatures must preserve each prescribed monthly mean and cyclic continuity. A day-15 anchor that violates the discrete monthly mean is not accepted. |
| AT25-B6-001 | SourceResolved | Deep-ground correction caps | YES | Apply Table 6 caps: deep ground wall U*f <=0.70 W/(m2K), deep ground floor U*f <=0.50 W/(m2K). |
| AT25-B6-002 | SourceResolved | Detailed shading applicability | YES | Apply overhang/side-fin table routes only for the source-defined angle >30° applicability. |
| AT25-B6-003 | SourceResolved | Simplified permanent shading Fs | YES | Resolve Fs,h by building class/size: 0.65 / 0.50 / 0.40; Fs,c=1.00. |
| AT25-B6-004 | SourceResolved | H05 glazing | YES | H05 is a correction to H01-H04, not a standalone glazing construction. |
| AT25-B6-005 | SourceResolved | Table 21 internal shading | YES | Rows marked glare-only/N/A must remain N/A; do not fabricate a thermal gtot. |
| AT25-B6-006 | ExplicitlyOpen | Eq.34 denominator conflict | NO | Keep both source interpretations available only in audit mode; production route remains fail-visible until reconciled by a later explicit policy. |
| AT25-B6-007 | ExplicitlyOpen | Eq.48 sign/condition conflict | NO | Do not silently select a signed all-month branch as normative. Fail visible on discriminating states until policy resolution. |
| AT25-B6-008 | ExplicitlyOpen | Eq.62 reversed-flow sign | NO | Do not silently normalize the sign. Preserve source conflict as an explicit audit branch. |
| AT25-B6-009 | Part2Resolved | Cooling Eq.88/91 balance order | YES | Adopt gains-minus-utilized-losses as the reconciled production interpretation; retain literal printed order as an audit-only branch. Final qualification requires full B8110-6-2 closure. |
| AT25-B6-010 | SourceResolved | muL placement | YES | Use the printed denominator interpretation. Multiplier interpretation is audit-only. |
| AT25-B6-011 | DigitalPolicy | Eq.95 gamma=0 | NO | Do not divide by zero. Represent gamma=0 as an explicit undefined normative edge state; fail closed unless a later mathematically justified limit policy is selected. |
| AT25-B6-012 | ExplicitlyOpen | Wintergarden Eq.71 | NO | No source-closure claim until complete monthly/public geometry materialization is implemented and verified. |
| AT25-B6-013 | ExplicitlyOpen | Transparent insulation annual defaults to monthly balance | NO | Do not invent a monthly allocation of annual TI defaults. Require EN ISO 52016 monthly inputs or a future explicitly justified allocation policy. |
| AT25-B6-014 | SourceResolved | Eq.108 scope | YES | Do not impose a validation-specific NWG-only restriction in the core equation. |
| AT25-H50-001 | CrossStandardResolved | NWG reference HWB §7.2.7 | YES | For NWG reference-HWB use the specified residential analogue usage profile + shading selection, then apply 3/(V/BGF) to the computed HWBRef. Do not convert unrelated NWG subsystems to residential defaults. |
| AT25-H50-002 | Part2Resolved | NWG validation overlay | YES | For H5050-2 NWG validation apply its explicit +50% BelEB internal-gain rule and its distinct benchmark/allowable height transformations as a validation overlay, not as generic H5050-1 production logic. |
| AT25-H50-003 | ExplicitlyOpen | BGF exactly 1000 m2 boundary | NO | Expose the §7.1 vs §7.2.7 boundary inconsistency; do not hide it in <=/> comparisons without a named policy. |
| AT25-H50-004 | DigitalPolicy | LT,zul iteration | YES | Use one deterministic solver only, with explicit convergence tolerance, maximum iterations, monotone/bracket safeguards and fail-closed non-convergence. Numerical settings are implementation policy and must be reported. |
| AT25-H50-005 | ExplicitlyOpen | Reference gain state symbols | NO | Do not collapse Qg,real and Qg,Ref. Keep separate typed states and fail visible where source formulas mix them until later reconciliation. |
| AT25-H50-006 | ExplicitlyOpen | Allowable gain state symbols | NO | Do not collapse Qg,real and Qg,zul. Keep typed states and explicit source conflict. |
| AT25-H50-007 | Part2Resolved | eAWZ denominator zero | YES | Represent not-applicable ratios as N/A/null and render “--”; never substitute numeric zero for a zero denominator. |
| AT25-H50-008 | DigitalPolicy | gamma=0 / 1/gamma branches | NO | No silent eta=1 substitution. Preserve undefined branch and fail visible unless a separately justified limit policy is adopted. |
| AT25-H50-009 | SourceResolved | Cooling compliance | YES | Use the calculated cooling requirement/limit in the compliance verdict; never hard-code cooling compliance=true. |
| AT25-H56-001 | ExplicitlyOpen | theta_ed vs theta_gr collision | NO | Use separate typed variables OutdoorDailyMeanTemperature and HeatingLimitTemperature. Do not globally alias theta_ed; Eqs.5-6 remain a named source anomaly pending final reconciliation. |
| AT25-H56-002 | DigitalPolicy | Heating-period zero denominators/cyclic positive-month search | NO | Guard zero denominators and missing positive-month search explicitly; do not invent numeric gamma values. |
| AT25-H56-003 | ExplicitlyOpen | No-RLT additional ventilation loss | NO | The narrative requirement must not be ignored or converted into an undocumented formula. Keep route fail-visible until a traceable computational interpretation is defined. |
| AT25-H56-004 | ExplicitlyOpen | Solar QSol,H limiting demand | NO | Do not silently apply the text’s DHW limit to a space-heating solar allocation. Keep as source anomaly until resolved. |
| AT25-H56-005 | ExplicitlyOpen | PV xOpt allocation | NO | Do not infer xOpt silently. If derived as residual 1-xSolG-xKomp, mark it as an explicit reconciled policy and validate against H5056-2/H5050-2 PV cases. |
| AT25-H56-006 | ExplicitlyOpen | Humidifier airflow basis Eq.258 | NO | Do not feed a monthly-mean airflow that already includes time weighting into a formula that multiplies operating time again. Preserve separate operating-rate and monthly-mean types; final basis requires a dedicated cross-standard discriminator. |
| AT25-H56-007 | ScopeLimitation | Multiple systems | NO | Do not claim arbitrary multi-system topology as directly source-specified. Use only source-supported whole-system weighted methodology or mark extension as non-normative. |
| AT25-H57-001 | ExplicitlyOpen | 22°C characteristic basis vs 20°C 2025 setpoint | NO | Do not rewrite tabulated H5057 characteristics from 22°C to 20°C without a source-defined correction. Keep the basis conflict explicit. |
| AT25-H57-002 | ExplicitlyOpen | VVS time basis | NO | Preserve total-usage-day and heating/cooling-day quantities separately; do not merge until a validated interpretation is established. |
| AT25-H57-003 | ExplicitlyOpen | Cooling correction Eqs.82-84 sign | NO | Keep printed and physically monotone alternatives isolated in audit mode; no silent production choice before a controlled H5057-2 discriminator. |
| AT25-H57-004 | Part2Resolved | Moisture recovery | YES | Generic Part1 conflict remains open, but H5057-2 Variant 4 must use the explicit 73% heat / 50% moisture validation inputs. |
| AT25-H57-005 | CrossStandardResolved | Site climate heading | YES | Interpret -13.50°C headings as editorial typo; use -13.40°C. |
| AT25-H57-006 | DigitalPolicy | Open-ended PSFP >4500 | NO | No finite default can be inferred from an open-ended range. Require planner value or fail visible. |
| AT25-H58-001 | SourceResolved | RLT loss Eq.11-12 implicit relation | YES | Solve QC_RLT_total = QC_RLT_room/(1-fK); do not use one-pass loss=fK*room. |
| AT25-H58-002 | ExplicitlyOpen | Residual conventional cooling <=0 | NO | Source requires positive residual but does not print a max(0,.) operator. Keep clamp as named reconciliation policy only; not a silent source claim. |
| AT25-H58-003 | ExplicitlyOpen | Multiple-chiller allocation / Eq.21 index | NO | Do not reject multiple machines, but do not invent allocation silently. Keep machine-level allocation policy explicit and verify conservation. |
| AT25-H58-004 | ExplicitlyOpen | Monthly generator materialization | NO | Annual PLV/EER equations do not uniquely define monthly allocation. Require an explicit monthly policy validated against all 16 H5058-2 result tables. |
| AT25-H58-005 | DigitalPolicy | Pump zero-load | YES | Inactive cooling/pump state yields zero pump energy without evaluating singular beta^-1 terms; record this as a numerical edge policy. |
| AT25-H58-006 | Part2Resolved | Variant1 Multisplit / part-load class D conflict | YES | Generic equipment resolver follows H5058-1 classification; H5058-2 Variant1 uses explicit validation override class D. |
| AT25-VAL-001 | SourceResolved | Oracle ownership | YES | Every oracle cell is tagged as direct-module, upstream-integration or validation-specific overlay before acceptance is interpreted. |
| AT25-VAL-002 | SourceResolved | Oracle isolation | YES | Published targets are validation-only and must never be read by production kernels or materializers. |
| AT25-VAL-003 | SourceResolved | Closure claims | YES | Source closure, input closure, executable coverage, Part2 numerical acceptance and reconciled-policy coverage are separate statuses. No aggregate green claim may substitute for them. |

## Governance

- Published Part-2 targets remain under `validation/AT2025_IMMUTABLE_ORACLE` only.
- Production projects must not reference oracle JSON/CSV files.
- Every later code repair must cite one profile decision ID or a source-resolved rule.
- Any `ExplicitlyOpen` branch remains fail-visible until a later profile revision changes its status with evidence.
