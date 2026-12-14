# Ordinary normative MONTHLY pipeline

Current call path: Zone Manager authoring → `EpbModelComponent` → `BuildingEnergyCalculationCoordinator.ExecuteNativeMonthly` → `EnergyAssessmentWorker.Execute` → native request assembly → `At2025EawCalculationOrchestrator` → H5050 results. The actual orchestrator has multiple scoped historical paths; this document is the desired functional chain, not a claim all branches already execute it.

1. Materialize physical graph, operating calendars, zone geometry, construction, profile, climate and explicit equipment. Verify exact graph and supported source semantics. Separate monthly admission from hourly Stage-J-specific guard.
2. Construct state-specific thermal inputs for Actual/Reference/Allowable, RK/SK. Run B8110 transfer, gains, ventilation, thermal demands and H5056 DHW/period prebalance. Existing thermal operators authoritative.
3. H5057 pre-/post-balance and period coupling. Resolve one real shared fan/treatment energy per owner; branch allocations must conserve. Resolve CAV first; VAV must demonstrate converged period/flow/treatment and supported characteristic rows. Compute Eq.188 indirect heating once. Keep useful heating/cooling/steam separate from final energy and generator inlet.
4. H5056 / H5058 upstream system operators: thermal service demands, emission, circuit distribution, storage, recoverable losses, auxiliary energy. Bind actual typed inlet requests to resolved physical generator IDs. Run existing generation operators once per physical source with supported capacity and service mode. Integrate DHW and RLT-only or combined cooling, no invented static cooler.
5. Resolve recoverable loss and absorption feedback using existing orchestration where applicable; prove convergence and energy balances. Reject absent/mismatched receipts, not infer zero.
6. Run H5050 ledger for all services, independently materialized scenarios and climates. Publish only supported source-closed results; separate comparative/engineering output from statutory admission. Then Results, Charts and Export from same authoritative state.

Regression gates: new ordinary M01–M04 cases, prior 44 configured fixtures, 15 ordinary models, annual hourly regression if shared code changes, manual Rhino host acceptance. Existing diagnostic route is useful for targeted operator testing but not proof of production completion.
