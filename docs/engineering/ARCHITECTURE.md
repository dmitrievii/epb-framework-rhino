# Source map

The existing `EPB.sln` builds managed production and supporting projects. Native monolithic Grasshopper build is separate (`build/native`). Managed Grasshopper API stubs are not an installable GHA.

- `src/IVANCALC.Eaw.Core`: model, physical technical-system graph, typed primitives.
- `src/IVANCALC.Eaw.Grasshopper`: user components, Zone Manager, topology materialization, calculation dispatch, host adapters and Results. `Components/Building/EpbModelComponent.cs` and `Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs` are ordinary model/calculate gates. `Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs` contains `EnergyAssessmentWorker`.
- `src/IVANCALC.Eaw.Normative.At2025/Standards/AT`: Austrian B8110/H5050/56/57/58/59 numerical operators; keep normative source lineage.
- `src/IVANCALC.Eaw.Orchestration/National`: national assembly, coupling, shared equipment, scenario and energy settlement. `AT/At2025EawCalculationOrchestrator.cs` and `.MonthlyStates.cs` are Master-owned production coordination.
- `src/IVANCALC.Eaw.BuildingIntegration`, `src/EPB/Standards`, `src/IVANCALC.Eaw.Orchestration/Hourly`: thermal/physical hourly and cross-standard functions; regression only unless explicit contract necessity. Hourly is not a blocker for monthly production.
- `src/IVANCALC.Eaw.Serialization`, `.Grasshopper.Contracts`, `.BuildingCreator.*`: persistence, contracts, building creation.
- `validation/suites`: executable current test projects. `validation/fixtures`, `baselines`, `compact`: inputs, reference comparisons, runner. `history`: historical content-addressed snapshots; not active solver, no routine extraction.
- `docs/engineering`: navigation for focused parallel sessions. Use the operator catalog and source index, not broad repository scanning.
