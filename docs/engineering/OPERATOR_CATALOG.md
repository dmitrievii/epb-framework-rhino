# Curated operator catalog — import baseline

Use this shortlist and `operator-index.tsv` to navigate. It records existing implementation locations, not certification or a complete equation-by-equation audit. Read definitions and tests for exact types, normative clauses, scope and closure before changing code. Test evidence is in `VALIDATION_CATALOG.md`.

| Class / file | Entry point | Boundary / caution |
|---|---|---|
| [B8110MonthlyDemandCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandCalculator.cs) | `Calculate` | Native monthly thermal demand; not hourly aggregation |
| [H5056HeatingPeriodCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingPeriodCalculator.cs) | `Calculate` | Heating periods; inspect typed result |
| [H5056H5057PeriodCoupling](../../src/IVANCALC.Eaw.Orchestration/National/H5056/H5056H5057PeriodCoupling.cs) | `BuildSchedules` | Period schedules by zone, existing openness |
| [H5057RltCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs) | `CalculatePreBalance / CompletePostBalance` | RLT pre/post-balance; inspect SourceSurfaceClosed |
| [H5057CommonFanSettlement](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057CommonFanSettlement.cs) | `Evaluate` | Shared physical fan candidate; allocations |
| [H5057CommonCavCalendar](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057CommonCavCalendar.cs) | `ResolveMonth / ValidateStructure` | Common CAV operation intervals |
| [H5057CommonAirTreatmentSettlement](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057CommonAirTreatmentSettlement.cs) | `Evaluate` | Shared CAV treatment candidate; no automatic statutory posting |
| [H5057OwnerMonthlyHandoff](../../src/IVANCALC.Eaw.Orchestration/National/H5057/H5057OwnerMonthlyHandoff.cs) | `Calculate` | Owner/branch typed vectors, nonposting boundary, shared guard |
| [H5057MixedNwgBoundary](../../src/IVANCALC.Eaw.Orchestration/National/H5057/H5057MixedNwgBoundary.cs) | `Build` | Grouped mixed NWG diagnostic; inspect scope |
| [H5057MixedVvsCoupling](../../src/IVANCALC.Eaw.Orchestration/National/H5057/H5057MixedVvsCoupling.cs) | `Run` | Scoped VAV coupling; limited reference climate and treatment |
| [H5057HistoricalValidationRecovery](../../src/IVANCALC.Eaw.Orchestration/National/H5057/H5057HistoricalValidationRecovery.cs) | `Recover` | Historical evidence recovery; not live statutory authority |
| [H5056AirHeatingCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AirHeatingCalculator.cs) | `Resolve / ResolveSharedNonPosting` | Eq.188 indirect heat; distinguish source closure |
| [H5056SharedHeatingUpstream](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056SharedHeatingUpstream.cs) | `Bind / Calculate / Materialize` | Heating upstream and circuit losses; scoped shared source |
| [H5056SharedHeatingGeneration](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056SharedHeatingGeneration.cs) | `Calculate` | Existing scoped physical gas boiler generator; not arbitrary roster |
| [H5056IndependentMonthlyPlantGroups](../../src/IVANCALC.Eaw.Orchestration/National/H5056/H5056IndependentMonthlyPlantGroups.cs) | `Prepare / Complete / CalculateActualPair` | Independent residential plant groups, restricted comparison |
| [H5056FullSystemCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs) | `Inspect existing methods` | Full heating/DHW chain for admitted input |
| [H5056HeatPumpGenerationCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpGenerationCalculator.cs) | `Inspect existing methods` | Heat-pump generation operator; rating/capacity evidence |
| [H5058CoolingCalculator](../../src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs) | `Calculate / CalculateSharedDiagnostic / CalculateSharedDxComparison / ToH5050Transfer` | Cooling system calculation; shared candidate vs admitted scope |
| [H5058SharedRltBinding](../../src/IVANCALC.Eaw.Orchestration/National/H5058/H5058SharedRltBinding.cs) | `Calculate` | Shared RLT binding with limited inputs |
| [H505xMonthlyGeneratorRequests](../../src/IVANCALC.Eaw.Orchestration/National/CrossStandard/H505xMonthlyGeneratorRequests.cs) | `ResolveGraphConnections / BindGraph / Bind` | Typed request grouping only; no generation; one source per path |
| [H5050ScenarioMaterializer](../../src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs) | `Inspect existing methods` | Independent scenario materialization |
| [H5050MonthlyServiceSettlement](../../src/IVANCALC.Eaw.Orchestration/National/H5050/H5050MonthlyServiceSettlement.cs) | `FromNative / Calculate / Post` | Energy carrier/service ledger |
| [H5050SharedProductionExecution](../../src/IVANCALC.Eaw.Orchestration/National/H5050/H5050SharedProductionExecution.cs) | `Calculate` | Existing scoped shared production route |
| [H5050SixStateProductionReceipt](../../src/IVANCALC.Eaw.Orchestration/National/H5050/H5050SixStateProductionReceipt.cs) | `Inspect existing methods` | Six-state receipt; verify admission and completeness |
| [AhuSourceRegistry](../../src/IVANCALC.Eaw.Grasshopper/Runtime/Ventilation/Ahu/AhuSourceRegistry.cs) | `ResolveTopology / Resolve / ValidateAuthoringResolved / RequireExecutionReady` | Authoring vs old paired execution guard |
| [CanonicalH505xNumericalAdapterRuntime](../../src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/CanonicalH505xNumericalAdapterRuntime.cs) | `Inspect existing methods` | Canonical graph adapter in ordinary request |
| [ZoneAssignmentRuntime](../../src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs) | `Inspect existing methods` | Materialization from user model |
| [TechnicalSystemTopologyResolver](../../src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemTopologyResolver.cs) | `Resolve` | Physical service paths |
| [BuildingEnergyCalculationCoordinator](../../src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs) | `ExecuteNativeMonthly` | Ordinary route gate |
| [EpbModelComponent](../../src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs) | `Inspect component solve` | Ordinary EPB Model gate |
| [AustrianEnergyAssessmentCoordinator](../../src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs) | `EnergyAssessmentWorker.Execute` | Native monthly worker and request preparation |
| [At2025EawCalculationOrchestrator](../../src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs) | `CalculateCore` | Master-owned full calculation coordination |
