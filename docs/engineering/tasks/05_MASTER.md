# Master — one ordinary production route, integration and H5050

**Branch:** `feature/monthly-master` from `integration/monthly`; integration branch owned by Master. Freeze cross-owner contract changes first; accept PRs V/H/C/M separately. Review results, not just diffs or historical green. Own `At2025EawCalculationOrchestrator`, `.MonthlyStates`, `H505xMonthlyGeneratorRequests`, H5050, ordinary Calculate/EPB Model admission, cross-module contracts, shared validator/build/CI and release version. Touch worker files only after merging or coordinating ownership. Master handles independent QA review; workers author their own tests.

**First action:** define reproducible M01 model parameters (positive heating/cooling loads, two common CAV AHUs each serving ≥2 zones, physical shared boiler and RLT-only chiller, explicit calendars/characteristics). Use ordinary user model path; no hidden diagnostic flags. Record input before calculation. V/H/C can work in parallel, M materializes model. Verify the actual source receipts and downstream boundaries before changing HOLD guards. No new solver; integrate same production mechanism.

| Acceptance case | Source configuration | Required progression |
|---|---|---|
| M01 | Two common CAV AHUs, one shared heat and cold generator | First complete positive ordinary MONTHLY case |
| M02 | Two common CAV AHUs with independent generators | Preserve M01, show independent group energy response |
| M03 | CAV + VAV with shared sources | Period/recovery convergence and owner energy balance |
| M04 | CAV + VAV independent/partially shared sources | Same operators, correct owner settlement |

These are target specifications, not pre-existing qualified fixtures. Choose exact sizes and calendars using qualified source evidence; record assumptions, units and provenance. Do not declare arbitrary unsupported combinations admitted. Include heating/cooling-only/passive variants as scope permits; use explicit fail-closed negatives.

**End-to-end gate:** ordinary EPB Model → Calculate (Run=true), native MONTHLY B8110/H505x (not hourly aggregate), no prohibited HOLD for supported domain, one receipt per physical owner, 12 monthly and annual service/carrier balances, independent state identity Actual/Reference/Zul × RK/SK, correct normative Reference/Allowable equipment, full applicable H5050 outputs and Results/Export consistency. Model source closure is not merely presence of a number. For M01 first provide calculated evidence and explicit state/result admission, then M02–M04. Do not silently downgrade expected production into diagnostic or omit required services. Verify unsupported configurations still fail. If an operator lacks normative authority, identify exact missing clause/data and preserve explicit limit, not invent it.

**Verification:** Master owns new `validation/suites/monthly-integration/master/` with positive and negative Calculate tests. Existing diagnostic fixtures must retain original semantics; add new positive fixtures instead of overwriting history. Test the actual published Calculate path with managed stubs and later Windows/Rhino. Keep 44 historical regression and 15 ordinary models, exact comparison where agreed, independent checks; native test checklist with user. New code cannot be admitted just because old 44 pass. Full release only when agreed functional scope demonstrated; keep status PARTIAL otherwise. One compact ZIP from CI; no ZIP per worker.

**Prompt:**
> Act as Master for EPB Rhino at the specified integration SHA. Read AGENTS and all task contracts, coordinate independent PRs, and own common orchestration/Calculate/H5050. Prioritize a fully calculated ordinary M01 over new adapters or repeated old tests. Integrate V/H/C/M results only with demonstrated source closure; run real positive and negative cases and publish exact evidence. Retain historical regression and explicit limits. Do not announce alpha.45 final until agreed scope passes.
