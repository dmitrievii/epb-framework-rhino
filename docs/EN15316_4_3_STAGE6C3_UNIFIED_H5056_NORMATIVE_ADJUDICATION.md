# Stage 6C.3 — Unified AT H 5056-1:2025 and EN 15316-4-3:2017 Renewables

**Status:** Normative cross-standard adjudication and **native shared numerical equation source** implemented. This is a source-level *partial* integration, not finished H5056/H5050 posting of detailed EN solar methods, and not a claimed Rhino8 native installation pass. The previous EN Method 1–6 source kernels and the H 5056 algorithms remain available, with PV algebra and the H 5056 simplified collector delegated to a common executable physical kernel.

## 1. The direct national normative permission

Original ÖNORM H 5056-1:2025-10 §10.1 (printed page 68, PDF page 68) **expressly admits three routes** to the monthly net solar thermal yield: (a) detailed calculation per ÖNORM EN 15316-4-3, (b) recognized time-step programs resolving local weather, hydraulics and system components, and (c) its national simplified calculation, subject to the specific storage capacity, solar fraction and building category eligibility requirements. This resolves the former project-level false binary "H5056 *or* EN15316": EN is an admitted technical calculation route within an Austrian H5056 report. **It does NOT imply the results of simplified H5056 and detailed EN Method 2 are numerically equal.**

## 2. Exact physical crosswalk

| Quantity / role | H5056-1:2025 | EN15316-4-3:2017 | Adjudication |
|---|---|---|---|
| PV generation | §12.2 Eq.(200), `E_plane * Ppk * fPVA / Iref` with horizon factor H applied where applicable | §6.2 Eqs.(62),(65),(68), `E_plane * Ppk * fperf / Iref` | **Same equation**; one C# function `En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh`, delegated from both source implementations. Different performance factors can still give different results. |
| PV mounting performance | H5056 Table 53: 0.76 integrated, 0.80 moderately ventilated roof-mounted, 0.82 strongly ventilated/free-standing | §6.2.4.7.2 explicitly stipulates `fperf=1.0` for *not-integrated, rear free* modules in Method 6 | **Conflict of prescribed assumptions, not conflicting physics.** National vs explicitly EN Method6 coefficient MUST carry provenance; do not silently force 0.82=1.0. Product testing may override only where methodology permits. |
| Collector optical efficiency | H5056 Table 50 η0,Ap: 0.80 simple, 0.80 high-selective, 0.77 vacuum | EN Method2 η0 (with incidence angle modifier) | Same intended peak-efficiency class, subject to **aperture/reference area basis** and product validity. Table50 can seed EN collector η0 with provenance, not replace complete Method2 coefficients. |
| Collector linear loss | H5056 Table50 a1,Ap: 4.1/3.5/1.9 W/(m² K) | EN Method2 Eq.(34) uses a1 + 40a2 + Hpipe/A | H5056 Table50 `a1` may seed EN Method2. The absent `a2`, pipe heat-loss and heat-exchanger terms CANNOT be assumed zero or inferred from a1. |
| Simplified solar efficiency | H5056 Eq.(177) `η0−a1*x`, Table51 monthly fixed x | EN Method2 F-chart Eqs.(33)–(39): X,Y and empirical coefficients a–f, storage correction/loss | Not mathematically identical. H5056 `x` is **not** EN Method2 `X`; do not transplant x nor equate the two algorithms. |
| Simplified solar heat at storage | H5056 Eq.(160): gross*ηR−pipe loss with fixed ηR=0.95 | EN Method2 Eq.(39): useful output after solar storage loss; Method3 coupled loop-to-storage request | Different **energy boundary**. H5056 simplified energy is inlet to storage, EN Method2 solar use is after internal solar storage heat loss. Re-posting storage loss is physically incorrect. |
| Monthly horizon/shading | H5056 Tables49/54 month-by-month horizon H | EN requires collector/PV plane irradiance accounting for shading | If EPW/ISO52010 input is already shaded, NEVER multiply the Austrian H again. For H5056 simplified with source-defined unshaded surface data, H may be applied **once**. |
| Solar availability caps | H5056 §10.1(c) storage minimum Table46 and simplified method building-/store-type eligibility; 20% / 5% mixing tanks or qualified 50% / 30% stratified | EN Method2 models collector/storage/service interaction explicitly | The **simplified-only** caps cannot be automatically applied to a physically detailed EN calculation. If detailed solar exceeds physical heat use, actual storage/use limits and dispatch enforce closure. |
| Solar auxiliaries | H5056 §13 includes collector pump and control electricity | EN Method2 (44)-(46), Method3 (59)-(60) | One owner per pump/controller identity; do not count EN and H5056 pump energy simultaneously. |
| PV accounting boundary | H5056 §12.1–12.7: PV legal SolG/Komp/Opt partition (197)–(203), usable energy (205)–(220), national export (221)–(222) | EN PV gross electricity at generator boundary, zero heat and internal PV auxiliary losses | EN supplies physical gross. **H5056 remains sole national owner** for legal PV partitions, self-use, EEB offset and export; no duplicate PV posting. |

### National solar detail

H5056 §10.1(c) says simplified collector output must respect storage capacity (Table46) and the eligibility class, including stricter multi-family limits. Existing `H5056FullSystemCalculator` handles one EFH simplification case with proportional monthly cap reconciliation. That distribution is noted in `H5056SolarThermalSourceSemantics` as a known source gap; the present stage does not elevate it to a normative rule. Do not use a blanket `20%` cap for every detailed solar collector.

## 3. Implemented unification (C#)

- `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part43UnifiedRenewablePhysics.cs`: one executable PV formula for all periods and both standards; one physical H5056 Table51-simplified collector gross, the existing H5056 engineering collector gross, and collector-to-storage net equation.
- `.../En15316Part43Numerical.cs`: EN PV Methods 4–6 now delegate to that same equation.
- `src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs`: H5056 PV gross delegates to that same equation. Numerical outputs for identical inputs are unchanged.
- `.../H5056RenewableSpecialRoutes.cs`: H5056 special solar gross/net and PV gross delegate to common physics, preserving Table49/51 and the national ηR=0.95.
- `.../H5056En15316Part43UnifiedRenewables.cs`: typed Austrian equipment data (Table50 collector and Table53 PV), Method2 `a1 + 40 a2 + Hpipe/A` binder requiring explicit a2/pipe data, storage boundary type, service ownership, exclusive one device/month posting checks, 8760/8784 hourly PV to twelve months, and hourly Method3 storage-inlet-only summation.

**Numerical invariant:** With identical plane irradiation, Ppk and f, H5056 §12.2 and EN PV Eq.62/65/68 produce exactly the same numeric result. Sum of hourly PV output equals monthly/annual output if and only if coefficient and irradiation basis remain the same.

**Provenance invariant:** H5056 default η0 and a1 are allowed to seed EN Method2 when the user explicitly selects the generic Table50 class; no a2, incidence-angle modifier, exchanger efficiency, storage heat-loss coefficient, F-chart polynomial, solar service request, or climate series is fabricated.

**Ownership invariant:** One solar/PV device/month may have ONE producing method. `CollectorToStorageInlet` is not interchangeable with `UsefulSolarHeatAfterStorage`. Method2 requires HEATING or DHW service attribution; a combined unallocated source result is rejected. A real EN 15316-5 storage owner is mandatory for posting. PV goes to electricity accounting, never to thermal storage.

## 4. What is NOT yet implemented

1. Native Zone Manager configuration that fully freezes one selected technology/method per physical source, including product η0/a1/a2, hydraulic/electrical identities, controls, storage geometry and service ownership.
2. Actual EN Method2 useful-after-storage heat posting into `H5056FullSystemCalculator` without duplicating existing heat-storage losses and ensuring H5056 heat balance Eq.(38)/(74); the source-level guards exist but the live H5056/H5050 integration remains open.
3. EN Method3 real hourly EN15316-5 storage callback and persistent hourly state, final heat-to-DHW/heating dispatch, and downstream H5056 annual reconciliation; the aggregation helper only sums **accepted storage inlet energy**, not useful heat delivered.
4. Full PV Method6 electrical bus with hourly self-use, dispatch and battery storage; gross hourly PV is aggregated safely but H5056 §12 monthly legal energy credit remains the national owner.
5. Physical comparisons on full Rhino examples and 60-zone model; no laptop/native tests claimed.

## 5. Decision for the next integration stage

**Recommended policy:** For Austrian Energieausweis use one physical EN 15316-4-3 PV generation kernel and feed the result through H5056 §12 national reporting. Use the H5056 product defaults where expressly permitted; treat strict EN Method6 `fperf=1.0` for free-rear mounting as a distinct documented requirement from H5056 Table53 `fPVA=0.82`. If the user requires one numerically invariant result under both distinct prescriptions for free-standing PV, product-specific manufacturer/measurement evidence or an explicit method-priority decision is needed; the standards alone do not make 0.82 equal 1.0.

For Solar Thermal, prefer EN Method2 for well-characterized monthly systems; keep H5056 §10.1(c) simplified computation only when its national eligibility and required storage are explicitly confirmed. For hourly, use EN Method3 with the actual EN15316-5 stateful storage and auxiliary owner, then aggregate actual delivered useful heat for national reporting. Never treat hourly energy accepted at storage as energy already delivered to the heating/DHW load.

## 6. Tests performed

- Stage6C3 shared-equation/bridge/hourly aggregation and guards: 58 checks PASS.
- Existing EN15316-4-3 Stage6C2 numerical: 64 PASS.
- H5056 Phase55 / Phase58 regressions: execute successfully, Phase58 27/27.
- .NET 8 monolithic strict stub compile: 0 errors/0 warnings.
- Frozen cold-load: 133 GH component identities unchanged, no external IVANCALC DLL dependencies; updated type census retained separately (historical Stage6C2 census unchanged).
- Stage-H bridge regressions: 114/114 PASS under non-monolithic API-stub configuration.
- Stage6B6 shared generator topology: 30/30 PASS under non-monolithic API-stub configuration.
- A preliminary Stage-H invocation without `UseGrasshopperStubs=true` failed at project compatibility/restore (`NU1201`); the corrected invocation passed all numerical checks.

Original licensed standards are not redistributed inside the ZIP; they were examined from the user's Library. The user-supplied EN v0.8 Python reference remains under validation/.
