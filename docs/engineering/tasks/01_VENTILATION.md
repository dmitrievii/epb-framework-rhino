# V — H5057 owner-aware normative MONTHLY ventilation

**Branch:** `feature/monthly-ventilation`. Base: exact Master-approved integration commit. Start with two common CAV AHUs (M01); then independent groups and mixed CAV/VAV (M03/M04). Deliver real calculation, not another diagnostic adapter.

**Own:** `src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/`, `src/IVANCALC.Eaw.Orchestration/National/H5057/`, `.../National/H5056/H5056H5057PeriodCoupling.cs` (only period handoff; coordinate with H), `validation/suites/monthly-integration/ventilation/`. Shared cross-standard or graph contracts and orchestrator changes go to Master. Do not edit the existing archived handoff fixture or H5056/H5058 generation.

Read `../ENERGY_CONTRACTS.md`, `../CURRENT_BLOCKERS.md`, `../OPERATOR_CATALOG.md`; then `H5057OwnerMonthlyHandoff`, `H5057RltCalculator`, `H5057CommonFanSettlement`, `H5057CommonAirTreatmentSettlement`, `H5057CommonCavCalendar`, `H5057MixedVvsCoupling`, `H5057HistoricalValidationRecovery`. Existing executable test: `validation/suites/ahu-monthly-handoff/Replay.csproj`; diagnostic receipt `validation/compact/qualification/alpha45/archived-mixed-h5057-receipt.json` is frozen. Use validated existing interpretations, not a new comparison with AP absent an error.

**Deliver:** authoritative owner and branch monthly fan/air treatment vectors with operating calendar and distinct sensible/moisture recovery; actual supported closure for CAV shared fan and treatment; source-based mixed VAV coupling with explicit blockers for unsupported rows. Supply H with typed indirect heating/air correction inputs and C with typed useful cooling, not generator energy. Define how Eq.188 is applied once with H (source closure matters). No arbitrary flag promotion.

**Acceptance:** 2 common CAV owners with different branches/calendar, positive fan/heating/cooling, 12 monthly balances, branch sum equals owner, independent parameters affect only connected owner, permutation stability, missing data rejected; then real mixed VAV convergence and supported unequal recovery, RK/SK distinguished. Provide executed new tests in own suite plus exact provenance and blockers. Master runs ordinary M01–M04, not V.

**Prompt for the new ChatGPT dialogue:**
> Work only on V from the specified repository commit. Read AGENTS.md, this task, linked contracts and exact files. Use existing H5057 operators, qualify actual source-closed owner receipts on new executable cases, and provide PR to integration/monthly. Do not expand authoring or modify the orchestrator or frozen receipts. Stop at a concrete unresolved normative input if genuinely unavailable and identify exact file, field and evidence needed. Do not count old PASS as new functionality.
