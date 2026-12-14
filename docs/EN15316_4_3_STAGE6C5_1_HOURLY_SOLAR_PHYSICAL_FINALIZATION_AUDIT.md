# Stage 6C.5.1 — Physical finalization of EN 15316-4-3 Method 3 ↔ EN 15316-5 and H5056 storage ownership

Date: 2026-10-30. Source baseline: Stage 6C.5 full source ZIP. Native Rhino 8 execution remains **untested**.

## Explicit normative adjudication (user-approved)
EN 15316-4-3:2017 §6.1.3.4.2 final storage request references `Qsto;sol;in,h−1` in the source text; read literally as previous **calendar hour**, it prevents any restarted collector from delivering heat after a zero-input night. The user explicitly approved a **physical correction**: on the fourth and final Method-3 pass, bound the collector heat request by `min(Qloop,out, accepted storage heat on pass 3 of the same hour)`. This is an explicitly documented engineering departure from the problematic source wording, not a claim that EN wording says something else.

Implementation: `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part43HourlySolar.cs`. All four passes use same pre-hour tank state; passes 0–2 are previews; pass 3 alone commits. Previous-calendar-hour accepted energy remains in `Input` as a history/provenance field, **not** the limiter. Old arbitrary positive initialization or next-hour seeding is neither used nor needed.

## Hourly first-law closure and recoverable storage losses
`Stage6C5SolarPart5HourlyCouplingRuntime` performs a 8760/8784 hour annual climate, collector and isolated one-volume storage sweep. At every hour:

`E_begin + Q_solar_accepted = Q_heating_delivered + Q_DHW_delivered + Q_storage_loss + E_end`.

The collector's potential rejected due to lack of charge capacity is **not** counted as accepted input. One physical tank state is committed each hour. The annual ledger is grouped into 12 complete months, and initial/final tank states are matched across month boundaries.

New: `StorageDefinition.StorageLossRecoverableFraction` and `StorageLossRecoveryEvidence` are **required** if standby loss coefficient is nonzero. Each step records physical storage heat loss recoverable by the heated space; the monthly source settlement transmits that quantity separately and the H5056 result includes it **once** in the recoverable solar heat ledger. No assumption of fully conditioned or fully unconditioned storage location is inserted.

## Legacy H5056 storage-loss ownership
A former blanket rejection of **all** nonzero H5056 heating/DHW storage losses has been replaced by a strict typed owner reconciliation. A new `H5056SolarStorageLossOwnership` requires a Zone Manager-authoritative declaration of the physical owner of each **entire** legacy monthly storage-loss vector. Each such vector must correspond to **one actual storage**, not a mix of multiple tanks. The authoritative physical ID is distinct from equipment type and `SourceId` metadata:

* `H5056HeatingStorageAuthoringDefinition.PhysicalStorageId`
* `H5056StorageTopologyDescriptor.PhysicalStorageId`

For a verified *different* tank, the H5056 national loss stays in its current service vector. For a verified *same* tank, only that already-settled H5056 loss is replaced by the source-owned EN15316-5 physical storage receipt, preventing double charging. If heating storage is replaced, old recoverable heating loss is removed with its loss vector; if DHW storage is replaced, its conditioned recovered portion is removed from the DHW recovery ledger. New physically established solar store recovery then contributes to solar recoverable heat.

Fail-closed checks cover missing owner, multiple physical owners within an aggregate, unit multiplication, nonmatching authored topology, negative/nonfinite values, and mismatched source posting. DHW storage pump electricity must have a separately proved **independent physical pump identity** when an excluded same tank also has national pump auxiliary; otherwise the route blocks to prevent duplicate electricity. This is a frozen native C# authoring contract, **not** an automatic inference from existing presets or a new Grasshopper UI parameter.

The existing Solar Thermal/EN Method2/Method3 source selection and PV coefficients 0.82/1.00 remain unchanged. A single physical storage cannot be independently closed by two solar devices in the same month. No second H5056 solar generator is run when a native posting is supplied.

## Source-level verification
* EN 15316-4-3 Stage 6C.2: **66** checks PASS, including first productive hour with zero previous-calendar-hour acceptance.
* Stage 6C.3: **58** checks PASS.
* Stage 6C.4 original posting: **35** checks PASS; Stage 6C.5.1 ownership and recoverability extension: **49** combined posting checks PASS.
* Stage 6C.5 physical hourly: **50** checks PASS, including 8,760-hour positive solar year, 365 sunrise transitions, hourly first-law conservation, monthly aggregation, source continuity and storage loss recovery.
* Stage-H: **114/114** PASS; Stage 6B.6: **30/30** PASS.
* .NET 8 monolithic strict-stub compilation: **0 errors, 0 warnings**.
* Cold-load: **133 Grasshopper components** / **2,217 source-defined types** / **3,675 total types**, independent source census frozen.
* Final source ZIP: CRC, SHA-256 and release extraction checked separately.

## Compliance and deployment boundaries (not claimed resolved)
1. Current isolated homogeneous store uses a physically conservative one-volume model with EN 15316-5 (30) standby loss. **It is not claimed as full transcription of EN 15316-5 Method B (19–29), nor as stratified Method A.** Mixed-source and indirect-heat-exchanger topologies remain blocked without their own physical handlers.
2. The native H5056 posting works when **explicit complete physical storage and pump ownership** is supplied. Existing Zone Manager UI does **not yet** automatically author all required new physical-owner fields, so the workflow is not general-user plug-and-play. C# can supply source-exact frozen contracts.
3. No Rhino 8 native build / UI execution or 60-storey benchmark has been performed here. These should be tested later without changing normative algorithms.
4. Storage backup external to the solar-owned tank remains under the separately modelled H5056 generator; combined tank-in-tank/stratification and hydraulic collector heat exchanger require further dedicated tests and cannot be silently enabled.
5. End-to-end native H5056 matched-storage positive posting has not been revalidated on a real building definition; the strict owner resolution, Stage-H existing route, and physical collector/storage system have independent regression coverage.

**Release claim:** correction of Method 3 zero-latch and physical annual solar closure is finished; safe, conditional, source-exact H5056 loss-ownership reconciliation is implemented. General automated solar-storage integration and complete EN15316-5 Method A/B normative conformity are not yet certified.
