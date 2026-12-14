# H — H5056 common and independent physical generator settlement

**Branch:** `feature/monthly-heating`. Base: exact Master-approved integration commit. M01 shared heat generator first, M02 independent sources next. Work in parallel with V using explicitly identified operator-level typed inputs until real V receipt is ready; never claim ordinary production from synthetic inputs.

**Own:** `src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/`, `src/IVANCALC.Eaw.Orchestration/National/H5056/` except `H5056H5057PeriodCoupling.cs` (V), `validation/suites/monthly-integration/heating/`. `H505xMonthlyGeneratorRequests` is a Master-owned shared contract, not yours to silently replace. No changes to H5050 publication, orchestrator, model or cooling.

Read contracts and `H5056AirHeatingCalculator`, `H5056SharedHeatingUpstream`, `H5056SharedHeatingGeneration`, `H5056IndependentMonthlyPlantGroups`, `H5056FullSystemCalculator`, `H5056NativeNwgUpstream`, `H5056CanonicalNwgNetwork`, `H5056HeatingGenerationCalculator`, `H5056HeatPumpGenerationCalculator`. Find actual upstream/dispatch API in source; existing grouped gas boiler scope is limited. Do not treat useful air heating or Eq.188 as a ready generator inlet; reconcile Eq.74 and recovery; no double counting.

**Deliver:** actual monthly H5056 energy settlement for one physical heat generator serving room branches and two AHUs, then two independent/partially shared generators. Explicit loss/auxiliary/recoverable/capacity accounting and typed receipt for H5050. Extend supported DHW connection based on real topology if needed; no fake emission path. Reuse existing operators, no alternative boiler formula or per-zone duplicated source.

**Acceptance:** positive room and air demand; separate service vectors and real monthly inlet; one physical fuel/aux receipt per generator; independently checked monthly conservation and capacity; perturb one group, missing/duplicate/unresolved input rejection; comparison of single-source existing scope; separate test for recoverable losses. State exactly supported equipment types and remaining source-open conditions. New executable tests in own suite, ordinary end-to-end handled by Master.

**Prompt:**
> Work only on H at the specified base SHA. Reuse existing H5056 qualified operators and the frozen energy contracts. Complete the numerical heating chain for M01/M02, supply real owner-specific carrier receipts and independent balance tests. Do not touch shared orchestration, V's period-coupling file, or H5050; request any contract change via Master. No cosmetic changes or baseline rewriting.
