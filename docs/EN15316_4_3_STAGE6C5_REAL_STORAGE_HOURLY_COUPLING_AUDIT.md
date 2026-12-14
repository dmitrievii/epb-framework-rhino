# Stage 6C.5 — EN 15316-4-3 Method 3 × EN 15316-5 Storage: physical coupling and blockers

## Source basis and provenance
- BS EN 15316-4-3:2017, §6.1.3.4, formulas (49)–(61), especially four iterative storage calls, final-call solar-to-storage request, and auxiliary ownership.
- BS EN 15316-5:2017, §6.2–6.4, formulas (19)–(37); §6.4.5 formula (30) for standby losses and normative Annex C: choice of homogeneous (Method B) versus stratified (Method A) storage.
- ÖNORM H 5056-1:2025, §10.1–10.4 and §13: Austrian renewable solar accounting; existing source-typed Stage 6C.4 posting is preserved.
- Audited Stage 6C.2 Python reference in `validation/en15316_4_3_2017_v08_reference/` retains source-literal EN Method 3 behavior.

## What is actually executable in this source release
`src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6C5SolarPart5HourlyCouplingRuntime.cs` is a pure, non-UI C# runtime:
1. Validates frozen collector/storage physical IDs and explicit authoring evidence.
2. Runs all four EN Method 3 collector iterations, evaluates the same initial storage state on each preview, and commits the **last** response exactly once. No energy can be created by performing four trial storage simulations.
3. Physically closes one **isolated solar-owned homogeneous** storage volume. Uses EN 15316-5 formula (30) for standby/connected-pipe losses with authored `Hsto,ls`, `fsto,bac,acc`, `fsto,dis,ls`, set and ambient temperatures. Uses explicit heat capacity, temperature constraints and power limits. Solar intake is capped by tank capacity, thermal quality and charge power; DHW/heating are resolved by **explicit** service priority and delivery temperatures.
4. Carries store temperature and the collector loop's previous-inlet/previous-hour accepted energy between hours, with full 8760/8784 hour calendar validation. For posting, accepted source heat, storage losses, initial/final store energy, DHW/heating deliveries and pump electricity are consolidated into 12 source-owned receipts and checked by the unchanged `H5056En15316Part43NativePosting.Prepare`.
5. Rejects duplicate physical owners, ambiguous initial-energy provenance, mixed backup in the same tank, indirect charging without heat exchanger, negative/non-finite energy, or discontinuous collector/tank history. Residual = initial storage energy + accepted solar input − useful heat outputs − thermal losses − final storage energy.
6. Leaves existing H5056/Calculate defaults and both explicit PV factors (0.82/1.0) unchanged.

## Compliance boundary — important
**This is NOT yet a fully conformant EN 15316-5 Method A or B calculation.** The present physically conserving one-volume transfer steps are an explicitly delimited **engineering adapter**: EN 15316-5's loss formula (30) is directly used, but storage charge and discharge are not claimed as a complete transcription of EN 15316-5 formulas (19)–(29), and Annex C Method A stratification is not implemented here. It must not be described as a certified EN 15316-5 storage engine.

The existing `StageHPhysicalStorageRuntime` and `StageHTankInTankRuntime` were already labelled research-only, with no EN 15316-5 conformity claim. The new bridge does not rename them as normative calculations.

### BLOCKER 6C5-01 — Method 3 h−1 final-request zero latch
EN 15316-4-3 §6.1.3.4.2 (the final request limitation) and the audited Python v0.8 implement `if Q_sol,loop,out,h > Q_sto,sol,in,h-1: Q_sto,sol,in,req = Q_sto,sol,in,h-1`. If yesterday/previous hour was at zero solar charge, any subsequent productive hour is capped to zero; a second zero accepted means the source remains latched off. The source's normative/physical meaning must be adjudicated. **No artificial positive seed or alternate executable formula has been introduced.** A positive solar opportunity following a zero predecessor therefore fails with `EN43-6C5-M3-ZERO-LATCH` rather than reporting an unrealistically zero annual solar yield.

Potential physical reconciliation: limit the final request by the immediately preceding **within-hour** storage-feedback call, not previous-clock-hour production. This requires explicit adjudication against the original standard and companion report; do not silently alter the audited source method or its 501 reference tests.

### BLOCKER 6C5-02 — National monthly storage-loss overlap
`H5056FullSystemCalculator` has heating/DHW storage-loss vectors, not fully separate frozen per-physical-tank loss provenance. Stage 6C.4 correctly rejects non-zero overlapping H5056 losses on an EN storage receipt. The new 6C.5 month receipts go through this same rejection. Do not subtract a guessed fraction of aggregate H5056 losses. Required next change: source-specific storage ownership and a verified identity-based exclusion of **only the same** tank loss from monthly heating/DHW vectors, with explicit proof that all other storage losses remain.

### BLOCKER 6C5-03 — Combined backup, indirect and stratified tanks
The initial coupling supports a physically isolated solar tank with direct charge and backup external to that tank. Backup carrier and source energy are not guessed or silently credited. Combined/stratified EN15316-5 Method A, finite heat exchanger performance, pump and hydraulic owner, and control priority require a separate normative implementation and tests. A general H5056/Zone Manager user-facing Method 3 selection is **not** released yet.

### BLOCKER 6C5-04 — Annual solar carryover provenance
If the initial store temperature exceeds the minimum, the definition requires `SOLAR_CARRYOVER:<external evidence>`. Unknown initial heat cannot be posted as solar; an explicitly empty store must start exactly at minimum temperature. The physical model is otherwise incapable of attributing initial stored energy to this solar device.

## Test coverage
New .NET 8 test project: `tests/IVANCALC.Eaw.EN15316Part43Stage6C5.Coupling.Tests`.
- Positive daytime 4-pass collector-to-store coupling and exactly one committed state.
- Independent physical first-law balance and EN 15316-5 formula (30) standby check.
- Separate heating/DHW availability and manually declared service priority.
- Charge capacity, source temperature and pump ownership.
- Full-year 8760-hour empty-solar physical receipts, 12-month posting and dynamically chained execution; deliberate history tampering rejected.
- Zero-latch rejection rather than a fabricated positive generation or fictitious seed.
- Invalid storage/zone/device ownership and tank topology blocked.

**Not tested**: Rhino 8 native runtime; nonzero annual solar after a night (blocked by 6C5-01); Method A stratification; indirect HX; any mixed-source storage posting into a H5056 branch with unresolved losses. The performance profiler remains unchanged.
