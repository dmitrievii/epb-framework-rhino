using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Runtime.Coupling;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Core.Performance;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage-C canonical M2 execution behind the production Calculate component.</summary>
public static class BuildingEnergyCalculationCoordinator
{
    public const string CalculationProfileId = "M2-ISO52016-HOURLY-STAGE-C-v1";
    public const string AdaptiveCalculationProfileId = "M2-ISO52016-HOURLY-STAGE-E-E2-v1";
    public const string AvfAdaptiveCalculationProfileId = "M2-ISO52016-HOURLY-STAGE-E-E4-AVF-v1";
    public const string CombinedAdaptiveCalculationProfileId = "M2-ISO52016-HOURLY-STAGE-E-E4-COMBINED-v1";
    public const string HourlyTraceRelease = "0.7.23-alpha.40-phase7.23.12-stageE-rc1-repair2+AT2025+SIA2024";

    public static EnergyAssessmentModelValidation Validate(EawModel model)
    {
        var resolved = model.ResolvedEpbModel;
        var entries = new List<EawDiagnosticEntry>();
        entries.AddRange(model.AuthoringDiagnostics);
        if (model.IsPlaceholder) entries.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ModelValidationPlaceholder, "EPB Model is a placeholder."));
        if (resolved is null) entries.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ModelValidationPayloadMissing, "EPB Model contains no resolved Stage-C payload."));
        else
        {
            entries.AddRange(resolved.Diagnostics.Select(ToDiagnostic));
            if (!resolved.IsResolved) entries.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ModelValidationOwnershipUnresolved, "EPB Model is registered but the generic M2 ownership/materialization contract is not resolved.", resolved.ModelId));
            else entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ModelValidationReady, "Generic M2 EPB Model ownership is resolved and ready for Calculate.", resolved.ModelId));
        }
        var diagnostics = EawDiagnosticsFactory.Build("Validate Model · Stage C M2", entries);
        var valid = resolved is not null && resolved.IsResolved && !diagnostics.HasErrors;
        var closure = new EawSourceClosureData(
            false,
            valid ? "M2ModelResolved" : "M2ModelNotResolved",
            new[]
            {
                new EawModuleClosureData("M2Model", valid ? "Resolved" : "Open", valid, "Building/use/construction/climate/system/ground/Annex-D ownership for generic ISO 52016."),
                new EawModuleClosureData("DownstreamSystems", "OutsideStageC", false, "Downstream system modules are outside the Stage-C M2 certification boundary."),
            },
            Array.Empty<string>(),
            "Stage-C validation does not claim whole-EAW source closure.");
        return new EnergyAssessmentModelValidation(valid, diagnostics, closure);
    }

    public static EnergyAssessmentExecution NotRunExecution(EawModel model)
    {
        var resolved = model.ResolvedEpbModel;
        var entries = new List<EawDiagnosticEntry>
        {
            EawDiagnosticsFactory.Info(DiagnosticCodes.CalculationDisabled, "Run is false; the M2 calculation was not executed."),
        };
        if (resolved is null)
            entries.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.CalculationModelPayloadMissing, "EPB Model contains no Stage-C resolved payload."));
        else if (!resolved.IsResolved)
            entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.CalculationModelUnresolved, "EPB Model is registered but not resolved; Calculate remains fail-closed until resolution diagnostics are cleared.", resolved.ModelId));
        var diagnostics = EawDiagnosticsFactory.Build("Calculate · Stage C M2", entries);
        var data = CreateData(model, "NotRun", false, diagnostics, null);
        return Wrap(data, Gh.CalculationStatus.NotRun, diagnostics);
    }

    // One ordinary-route decision, shared by Run=false and execution. Availability,
    // research/comparison admission and typed port validation remain at the host boundary.
    internal enum OrdinaryRoute { AustrianMonthly, AustrianMonthlyFromEpw, SiaMonthly, Iso13790, Iso52016 }

    internal static bool HasNonAustrianHourlyUse(EawResolvedEpbModel resolved) =>
        resolved.BuildingModel.Zones.Any(z => resolved.UseByZoneId.TryGetValue(z.ZoneId, out var use) &&
            use.Profile is null && use.OperatingProfile is not null);

    internal static OrdinaryRoute ResolveOrdinaryRoute(EawModel model, string requested)
    {
        if (requested == "MONTHLY")
        {
            if (model.CoreProject is not null) return OrdinaryRoute.AustrianMonthly;
            if (model.SiaAtNormativeMonthly is not null ||
                (model.ResolvedEpbModel is { } resolved && HasNonAustrianHourlyUse(resolved)))
                return OrdinaryRoute.SiaMonthly;
            return OrdinaryRoute.AustrianMonthlyFromEpw;
        }
        return requested == "ISO13790" ? OrdinaryRoute.Iso13790 : OrdinaryRoute.Iso52016;
    }

    internal static EnergyAssessmentExecution NotRunOrdinary(EawModel model, OrdinaryRoute route) =>
        route is OrdinaryRoute.AustrianMonthly or OrdinaryRoute.AustrianMonthlyFromEpw
            ? AustrianEnergyAssessmentCoordinator.NotRunExecution(model)
            : NotRunExecution(model);

    internal static EnergyAssessmentExecution ExecuteOrdinary(EawModel model, OrdinaryRoute route,
        IReadOnlyList<EawAdaptiveControlDefinition> adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition> avfControls,
        EawIncidentSolarField? incidentSolarField, EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken)
    {
        var executionModel = model;
        if (route == OrdinaryRoute.AustrianMonthlyFromEpw)
        {
            using var preprocessing = EpbExecutionProfiler.Measure("EPW.MonthlyClimateBridge");
            var bridge = HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(model, incidentSolarField);
            if (!bridge.IsReady || bridge.AtSystemsModel is null)
                return AustrianEnergyAssessmentCoordinator.UnsupportedMonthlyExecution(model,
                    "MONTHLY + EPW AT climate materialization failed: " + string.Join("; ", bridge.Diagnostics.Select(x => x.Message)));
            executionModel = bridge.AtSystemsModel;
        }
        var calculated = route switch
        {
            OrdinaryRoute.SiaMonthly => ExecuteSiaCanonicalMonthly(model, incidentSolarField, traceSettings, cancellationToken),
            OrdinaryRoute.AustrianMonthly or OrdinaryRoute.AustrianMonthlyFromEpw => ExecuteNativeMonthly(executionModel, traceSettings, cancellationToken),
            OrdinaryRoute.Iso13790 => ExecuteLegacyIso13790(model, incidentSolarField, traceSettings, cancellationToken),
            OrdinaryRoute.Iso52016 => Execute(model, adaptiveControls, avfControls, incidentSolarField, traceSettings, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(route))
        };
        // Preserve the authoring graph identity separately from a derived execution model.
        if (calculated.Result.Data is { } data)
            calculated = calculated with { Result = calculated.Result with
                { Data = data with { SourceModelFingerprint = model.ValueFingerprint } } };
        return calculated;
    }

    internal static void RejectNativeAirNetworkOutsideHourly(EawModel model,string route)
    {
        AhuSourceRegistry.RequireExecutionReady(model.Systems?.PhysicalProfileSources);
        FanCoilAuthoring.RequireExecutionReady(model.Systems);
        if(model.Systems?.PassiveAhuCoupling==true || model.Systems?.HeatingCoil is not null || model.Systems?.CoolingCoil is not null || model.Systems?.Rlt.Any(x=>x.Data?.CanonicalSharedProcessProjection==true)==true)
            throw new InvalidOperationException(AhuMonthlySources.Explain(model.Systems!)+"; route="+route);
        if(model.NativeIso7730Coupling is not null)
            throw new InvalidOperationException("WP013-R4-HOLD: dynamic people heat/moisture is only qualified on ISO52016 hourly with native Stage J2; route="+route);
        if(model.NativeEn15193Lighting is not null)
            throw new InvalidOperationException("WP014-HOLD: native EN15193 requires the ISO52016 hourly Calculate route; route="+route);
        if(model.Systems?.NativeAirNetworks.Count>0)
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: " + route +
                " does not execute the native shared pressure network; select ISO52016 hourly Calculate");
    }

    private static IReadOnlyList<EawDNativeDeviceBinding> NativeDeviceBindingsFromInventory(EawBuildingSystems? systems)
    {
        if(systems is null)return Array.Empty<EawDNativeDeviceBinding>();
        if(systems.PhysicalDeviceNodes.Count==0)return systems.NativeDeviceBindings;
        if(systems.NativeDeviceBindings.Count>0)
            throw new InvalidOperationException("EN3-5E-122: ambiguous double-authored native device identities");
        CanonicalEquipmentProvenanceRuntime.RequireNativeBindingsGraphAnchored(systems);
        return FrozenTopologyHeatBasisRuntime.NativeBindings(systems.PhysicalDeviceNodes);
    }

    public static EnergyAssessmentExecution Execute(EawModel model, CancellationToken cancellationToken = default) =>
        Execute(model, null, null, cancellationToken);

    public static EnergyAssessmentExecution Execute(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        CancellationToken cancellationToken = default) =>
        Execute(model, adaptiveControls, null, cancellationToken);

    public static EnergyAssessmentExecution Execute(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        CancellationToken cancellationToken = default) =>
        Execute(model, adaptiveControls, avfControls, null, cancellationToken);

    public static EnergyAssessmentExecution Execute(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawIncidentSolarField? incidentSolarField,
        CancellationToken cancellationToken = default) =>
        Execute(model,adaptiveControls,avfControls,incidentSolarField,null,cancellationToken);

    public static EnergyAssessmentExecution Execute(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var group = AhuSourceRegistry.Present(model.Systems?.PhysicalProfileSources);
            if(group)
            {
                if(!model.CanonicalHeating || !AhuProfileSources.IsGroupAirOnly(model.Systems) || model.PhysicalResearchOnly || model.PhysicalEquipmentSnapshot is not null || model.ResolvedEpbModel is not {IsResolved:true} || model.Systems!.NativeAirNetworks.Count==0)
                    AhuSourceRegistry.RequireExecutionReady(model.Systems?.PhysicalProfileSources);
                _=AhuSourceRegistry.ValidateResolved(model.Systems!,model.ResolvedEpbModel!.BuildingModel.Zones.Select(z=>z.ZoneId).ToArray());
            }
            FanCoilAuthoring.RequireHourlyReady(model);
            var resolved = model.ResolvedEpbModel ?? throw new InvalidOperationException("EPB Model contains no Stage-C resolved payload.");
            if (!resolved.IsResolved)
                throw new InvalidOperationException("EPB Model is accepted but not resolved: " + string.Join("; ", resolved.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal))));
            CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
            // WP-05 R7 production admission: when Annex-D actually couples
            // physical interzone walls, the former zone-by-zone calculation
            // double-counts shared storage. A requested ordinary Stage-C run
            // may no longer silently select that unsafe legacy implementation.
            // Source-backed orientation and ALL PairIds must be frozen upstream.
            // The unified mapper subsequently verifies area/R/C and face ownership.
            if(resolved.AnnexDInterfaces.Count>0 &&
               model.NativeSharedWallLayersByPairId.Count==0 && !PhysicalPlantMaterializer.NeedsAutomaticBinding(model) &&
               !(model.CanonicalHeating && AhuProfileSources.IsOrdinaryAirOnly(model.Systems) && model.Systems!.NativeAirNetworks.Count>0))
                throw new InvalidOperationException(
                    "WP05-R7-INTERZONE-ADMISSION-HOLD: coupled Annex-D surfaces require frozen oriented physical layers for every PairId; the old per-zone thermal mass route is not an admissible production fallback.");

            // Stage J replaces the EN16798-7 mechanical source inside the SAME
            // ISO hourly time loop. It is deliberately a thermal needs preview:
            // AHU conditioning/CO2 and final-energy ownership are not passed to
            // the legacy H5057/H5050 orchestration as if they were settled.
            var jNetworks=model.Systems?.NativeAirNetworks ??
                Array.Empty<En16798Part51AirNetwork.FrozenNetwork>();
            if(jNetworks.Count==0 &&
                (model.Systems?.AhuConditioningClaims.Count>0 ||
                 model.NativeJ6ConditioningSourceHours.Count>0 ||
                 model.NativeJ6ExistingCarrierMonths.Count>0 ||
                 model.NativeJ6ZoneSurfacePhaseChangeByZoneId.Count>0 ||
                 model.NativeJ6InitialSurfaceLiquidFilmKgByZoneId.Count>0))
                throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: Stage J.6 requested without a frozen Stage J AHU network");
            if(model.NativeIso7730Coupling is not null && jNetworks.Count==0)
                throw new InvalidOperationException("WP013-R4-HOLD: coupled human physics requires the frozen Stage J shared-AHU pressure/humidity network");
            if(model.Systems?.CoolingCoil is not null && model.Systems.PassiveAhuCoupling!=true)throw CoolingCoil.Hold("missing HF2 source opt-in");
            if(model.Systems?.HeatingCoil is not null && model.Systems.PassiveAhuCoupling!=true)throw HeatingCoil.Hold("missing HF2 source opt-in");
            if(model.Systems?.PassiveAhuCoupling==true && jNetworks.Count==0)
                throw new InvalidOperationException("REF15B4-HF2-HOLD: missing frozen Stage J network");
            if(jNetworks.Count>0)
                return ExecuteNativeAirNetworkThermalPreview(model,resolved,jNetworks,
                    adaptiveControls,avfControls,incidentSolarField,traceSettings,cancellationToken);
            var perfStart=Stopwatch.GetTimestamp();
            using var preparationScope=EpbExecutionProfiler.Measure("Hourly.Materialization");
            var materialization = EawIso52016HourlyMaterializer.Materialize(resolved, incidentSolarField);
            preparationScope.Dispose();
            var perfPrepared=Stopwatch.GetTimestamp();
            cancellationToken.ThrowIfCancellationRequested();
            if (!materialization.IsReady)
                throw new InvalidOperationException("ISO 52016 hourly materialization is not ready: " + string.Join("; ", materialization.Diagnostics));
            var controls = adaptiveControls?.Where(x => x is not null).ToArray() ?? Array.Empty<EawAdaptiveControlDefinition>();
            var avf = avfControls?.Where(x => x is not null).ToArray() ?? Array.Empty<EawAvfControlDefinition>();
            foreach (var control in controls) control.Validate();
            foreach (var control in avf) control.Validate();
            var preparedTrace=PrepareTraceSettings(
                model,resolved,traceSettings,
                EawValidationTraceTemporalBasis.Hourly,
                "ISO52016_HOURLY",
                "EN ISO 52016-1 hourly thermal-balance solver",
                CalculationProfileId);
            using var solveScope=EpbExecutionProfiler.Measure("Hourly.ThermalExecution");
            var nativeAirflow=model.NativeEn16798Part7PhysicalAirflowByZoneId.Count>0
                ? model.NativeEn16798Part7PhysicalAirflowByZoneId : null;
            if(model.NativeEn15193Lighting is not null && model.TerminalCapacitySchedules.Count>0)
                throw new InvalidOperationException("WP014-HOLD: lighting electricity and emitter feedback not yet jointly qualified");
            if(model.NativeSharedWallLayersByPairId.Count>0 &&
               model.TerminalCapacitySchedules.Count>0)
                throw new NotSupportedException("WP05-R4-HOLD: emitter/capacity feedback not yet reconciled with the common multizone load vector");
            var automaticPlant=PhysicalPlantMaterializer.NeedsAutomaticBinding(model);
            if(model.CanonicalHeating && !automaticPlant)throw new InvalidOperationException("REF15B2-HEATING-HOLD: common heating contract has competing or missing automatic binding");
            if(automaticPlant)
            {
                if(model.RequiresHourlyTerminals)
                    throw new InvalidOperationException("REF14C7-MATERIALIZATION-HOLD: competing local terminal or airflow owner");
                var frozen=model.CanonicalHeating ? CanonicalHeating.Bind(model.Systems!,materialization) :
                    PhysicalPlantMaterializer.Bind(model.Systems!,materialization);
                var walls=model.NativeSharedWallLayersByPairId.Count>0 ? model.NativeSharedWallLayersByPairId :
                    EawIso52016SharedInterzoneMapper.ResolveConstructionOwners(materialization);
                model=model with {Systems=frozen,NativeSharedWallLayersByPairId=walls};
            }
            if(automaticPlant || CoupledPlantHourCoordinator.RequiresSameHourPlant(model))
            {
                // Non-J admission requires source-exact EN7 and exclusive frozen plant owners.
                if((nativeAirflow is null && !model.CanonicalHeating) || (model.NativeSharedWallLayersByPairId.Count==0 && (!model.CanonicalHeating || resolved.AnnexDInterfaces.Count>0)) ||
                   model.RequiresHourlyTerminals || model.TerminalCapacitySchedules.Count>0 ||
                   model.Systems!.HourlyC4HydronicBoundaries.Count>0 ||
                   model.Systems.NativeAhus.Count>0 || model.Systems.FrozenEn48Heaters.Count>0 ||
                   model.NativeEn16798Part51AhuHourlyByZoneId.Count>0 || model.NativeEn16798Part51AhuStateByZoneId.Count>0 ||
                   model.NativeEn16798Part51SharedAhuPlantsByAhuId.Count>0 || model.NativeEn16798Part51SharedAhuHoursByAhuId.Count>0 ||
                   model.NativeEn16798Part51SharedZoneHoursByZoneId.Count>0 || model.NativeEn16798Part51ControlHoursByAhuId.Count>0 ||
                   model.NativeEn16798Part51Co2BoundaryByAhuId.Count>0 || model.NativeJ3AhuElectricalPostings.Count>0 || model.NativeJ4UnifiedVentilationPostings.Count>0 ||
                   model.HvacGraph is not null || model.NativeBoilerCandidates.Count>0 || model.NativeHeatPumpCandidates.Count>0)
                    throw new InvalidOperationException("REF14C6-PLANT-HOLD: non-J same-hour plant requires exact EN7, shared-wall layers, and exclusive non-C4 frozen terminal/plant owners.");
                var coordinator=CoupledPlantHourCoordinator.CreateCanonicalHeatingAware(model.Systems,materialization,model.CanonicalHeating);
                var coupled=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,"ISO52016",controls,avf,preparedTrace,null,nativeAirflow,
                    nativeEn15193Lighting:model.NativeEn15193Lighting,approvedSharedWallLayers:model.NativeSharedWallLayersByPairId,
                    authoritativePlantDecorator:coordinator.Decorator,allowOrdinaryFrozenAirflow:model.CanonicalHeating);
                var first=materialization.InputsByZoneId.Values.First();
                coordinator.VerifyAcceptedCalendar(first.InitializationHours,first.AnnualHours);
                var plant=coordinator.Plant??throw new InvalidOperationException("REF14C6-PLANT-HOLD: missing accepted generator owner");
                var audit=AcceptedHourPlantAudit.Verify(plant.AcceptedHours,coupled.ThermalBalance,materialization,model.ValueFingerprint);
                var carrierMonths=PhysicalDeviceEnergyMonthlyProjector.ProjectSharedGenerators(materialization,plant.AcceptedHours,audit,model.Systems!);
                if(nativeAirflow is not null && (coupled.PhysicalAirflowByZoneId is null||coupled.PhysicalAirflowByZoneId.Count!=materialization.InputsByZoneId.Count||
                   coupled.PhysicalAirflowByZoneId.Any(x=>x.Value.Count!=first.Boundary.Count ||
                       x.Value.Where((r,h)=>r.Airflow.ZoneId!=x.Key || r.Airflow.Hour!=(h-first.InitializationHours+first.AnnualHours)%first.AnnualHours).Any())))
                    throw new InvalidOperationException("REF14C6-PLANT-HOLD: incomplete accepted airflow calendar");
                cancellationToken.ThrowIfCancellationRequested();
                var coupledDiagnostics=EawDiagnosticsFactory.Build("Calculate · REF14C6 physical same-hour heating",resolved.Diagnostics.Concat(materialization.Diagnostics).Concat(coupled.ThermalBalance.Diagnostics).Select(ToDiagnostic).Concat(new[]{
                    EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalPlantHoursAccepted,$"Existing WP21 generator and zone heat source accepted {audit.PhysicalHourReceipts} plant-hour receipts; one committed airflow calendar."),
                    EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalGeneratorMonthProjection,$"{carrierMonths.Devices.Count} distinct generator monthly carrier projections; initialization excluded; automatic plant binding={automaticPlant}."),
                    EawDiagnosticsFactory.Info(DiagnosticCodes.HeatingAirflowBoundary,nativeAirflow is null ? "Ordinary frozen natural-airflow thermal boundary; not EN16798-7 or fan energy qualification." : "Native source-exact airflow calendar verified."),
                    EawDiagnosticsFactory.Warning(DiagnosticCodes.PhysicalHeatingCoolingNationalHold,plant.AcceptedCooling.Count>0 ? "Heating and sensible cooling receipts are physical only; constant compressor EER, explicitly declared DX fan or dry hydronic circuit (external or scoped internal signed heat exchange); latent, other auxiliaries, whole-unit energy and H505x remain unqualified. No duplicate dispatch." : "Heating generator heat/carrier receipts are physical only; H505x settlement and cooling generator conversion remain unqualified. No post-solve duplicate dispatch.")}).ToArray());
                if(plant.AcceptedSharedCooling.Count>0)coupledDiagnostics=EawDiagnosticsFactory.Build("Calculate · REF14C6 physical same-hour heating",coupledDiagnostics.Entries.Append(EawDiagnosticsFactory.Info(DiagnosticCodes.SharedChillerPurchaseAllocation,$"{plant.AcceptedSharedCooling.Count} accepted shared chiller purchases. Branch electricity entries are allocations, not additional carrier purchases. Fixed capacity reservations; independently pumped decoupled branches.")),coupledDiagnostics.Provenance);
                var coupledData=CreateData(model,"Completed",true,coupledDiagnostics,coupled.ThermalBalance,controls,avf,"ISO52016-REF14C6-PLANT") with {
                    IsComplete=false,SameHourGeneratorSourceEvidence=plant.AcceptedHours,SameHourGeneratorSourceAudit=audit,
                    PhysicalGeneratorMonths=carrierMonths};
                if(plant.AcceptedCooling.Count>0)
                {
                    DirectCooling.Verify(plant.AcceptedCooling,coupled.ThermalBalance,materialization,DirectCooling.Resolve(model.Systems!));
                    coupledData=coupledData with {PhysicalCoolingHours=plant.AcceptedCooling,SharedPhysicalCoolingHours=plant.AcceptedSharedCooling.Count==0?null:plant.AcceptedSharedCooling};
                }
                if(model.PhysicalDhwService is {} service)
                    coupledData=coupledData with {PhysicalDhwServiceReceipt=service.Mode=="NOT_INSTALLED"?DhwOwnership.HourlyAbsent(service):DhwOwnership.HourlyShared(service,plant.AcceptedHours,first.InitializationHours)};
                return WrapWithTrace(coupledData,Gh.CalculationStatus.Completed,coupledDiagnostics,coupled.TraceHandle);
            }
            var hourlyExecution = model.TerminalCapacitySchedules.Count>0
                ? ThermalFeedbackRuntime.Execute(model,materialization,controls,avf,preparedTrace,nativeAirflow)
                : EawIso52016HourlyExecutor.ExecuteWithTrace(materialization, "ISO52016", controls, avf, preparedTrace,null,nativeAirflow,
                    nativeEn15193Lighting:model.NativeEn15193Lighting,
                    approvedSharedWallLayers:model.NativeSharedWallLayersByPairId.Count>0
                        ? model.NativeSharedWallLayersByPairId:null);
            solveScope.Dispose();
            En16798Part51NativeHourlyAhuEnergy.YearAudit? nativeAhuAudit=null;
            var authoredAhus=model.Systems?.NativeAhus ??
                Array.Empty<En16798Part51NativeAhuAuthoring.FrozenAhu>();
            En16798Part51NativeAhuAuthoring.ValidateFrozen(authoredAhus);
            var stageICo2Configured=model.NativeEn16798Part51Co2BoundaryByAhuId.Count>0;
            var frozenCo2Zones=model.Systems?.NativeCo2Zones ??
                Array.Empty<En16798Part51Co2Transport.ZonePassport>();
            if(frozenCo2Zones.Count>0 && !stageICo2Configured)
                throw new InvalidOperationException("EN16798-5-1-StageI HOLD: frozen CO2 zones lack physical hourly source");
            if(stageICo2Configured && (authoredAhus.Count==0 ||
                model.NativeEn16798Part51ControlHoursByAhuId.Count>0))
                throw new InvalidOperationException("EN16798-5-1-StageI HOLD: frozen AHU required, external sensor receipts and native CO2 loop cannot compete");
            var stageICo2YearDiagnostics=new List<string>();
            var stageGPlants=model.NativeEn16798Part51SharedAhuPlantsByAhuId;
            if(authoredAhus.Count>0)
            {
                if(stageGPlants.Count>0)
                    throw new InvalidOperationException("EN16798-5-1-StageH HOLD: duplicate Zone Manager AHU and transient plant owners");
                stageGPlants=authoredAhus.ToDictionary(a=>a.Plant.AhuId,a=>a.Plant,StringComparer.Ordinal);
                if(stageGPlants.Keys.Any(id=>!model.NativeEn16798Part51SharedAhuHoursByAhuId.ContainsKey(id)))
                    throw new InvalidOperationException("EN16798-5-1-StageH HOLD: frozen AHU lacks independent actual hourly source");
                if(model.NativeEn16798Part51SharedAhuHoursByAhuId.Keys.Any(id=>!stageGPlants.ContainsKey(id)))
                    throw new InvalidOperationException("EN16798-5-1-StageH HOLD: unowned external AHU operating source");
                foreach(var f in authoredAhus)
                {
                    model.NativeEn16798Part51ControlHoursByAhuId.TryGetValue(f.Plant.AhuId,out var controlsYear);
                    if(!stageICo2Configured)
                        En16798Part51NativeAhuAuthoring.VerifyYear(f,
                            model.NativeEn16798Part51SharedAhuHoursByAhuId[f.Plant.AhuId],controlsYear);
                }
            }
            else if(model.NativeEn16798Part51ControlHoursByAhuId.Count>0)
                throw new InvalidOperationException("EN16798-5-1-StageH HOLD: orphan controller data without Zone Manager AHU");
            var stageGConfigured=stageGPlants.Count>0 ||
                model.NativeEn16798Part51SharedAhuHoursByAhuId.Count>0 ||
                model.NativeEn16798Part51SharedZoneHoursByZoneId.Count>0;
            if(stageGConfigured &&
                (model.NativeEn16798Part51AhuStateByZoneId.Count>0 ||
                 model.NativeEn16798Part51AhuHourlyByZoneId.Count>0))
                throw new InvalidOperationException("EN16798-5-1-StageG HOLD: duplicate AHU plant vs legacy per-zone fan energy owner.");
            if(stageGConfigured)
            {
                var executed=hourlyExecution.PhysicalAirflowByZoneId;
                if(executed is null)
                    throw new InvalidOperationException("EN16798-5-1-StageG HOLD: executed EN16798-7 and ISO52016 receipts required.");
                var states=En16798Part51CalculateBinding.BindToExecuted(
                    model.NativeEn16798Part51SharedZoneHoursByZoneId,executed);
                var g=En16798Part51SharedAhu.AuditYear(
                    stageGPlants,
                    model.NativeEn16798Part51SharedAhuHoursByAhuId,states,
                    materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds.Select(x=>x/3600d).ToArray());
                nativeAhuAudit=new En16798Part51NativeHourlyAhuEnergy.YearAudit(
                    g.Hours,g.Plants,g.FanKwh,g.HeatingCoilKwh,g.CoolingCoilKwh,
                    g.AuxiliaryElectricKwh,g.FanByAhuKwh,g.Status);
                if(stageICo2Configured)
                {
                    if(model.NativeEn16798Part51Co2BoundaryByAhuId.Count!=authoredAhus.Count||
                       frozenCo2Zones.Count!=authoredAhus.Sum(x=>x.Plant.ZoneIds.Count))
                        throw new InvalidOperationException("EN16798-5-1-StageI HOLD: incomplete frozen AHU CO2 topology");
                    foreach(var f in authoredAhus)
                    {
                        var ahu=f.Plant.AhuId;
                        var zonePassports=frozenCo2Zones.Where(z=>f.Plant.ZoneIds.Contains(z.ZoneId)).ToArray();
                        if(zonePassports.Length!=f.Plant.ZoneIds.Count||
                           !model.NativeEn16798Part51Co2BoundaryByAhuId.TryGetValue(ahu,out var co2Boundary)||
                           co2Boundary.Count!=model.NativeEn16798Part51SharedAhuHoursByAhuId[ahu].Count)
                            throw new InvalidOperationException("EN16798-5-1-StageI HOLD: missing complete sourced CO2 year");
                        var frames=new En16798Part51Co2Transport.HourInput[co2Boundary.Count];
                        for(var hour=0;hour<frames.Length;hour++)
                        {
                            var b=co2Boundary[hour];
                            if(b.Hour!=hour||b.Scenario!=model.NativeEn16798Part51SharedAhuHoursByAhuId[ahu][hour].Scenario)
                                throw new InvalidOperationException("EN16798-5-1-StageI HOLD: CO2 calendar/scenario mismatch");
                            frames[hour]=new En16798Part51Co2Transport.HourInput(
                                model.NativeEn16798Part51SharedAhuHoursByAhuId[ahu][hour],
                                f.Plant.ZoneIds.Select(z=>states[z][hour]).ToArray(),
                                b.Co2Generation,b.InterzoneAir,b.OutdoorCo2Ppm,
                                materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[hour]/3600d,
                                b.IndependentSource);
                        }
                        var year=En16798Part51Co2Transport.RunYear(f,zonePassports,frames);
                        stageICo2YearDiagnostics.Add($"{ahu}: {year.Hours}h, CO2 generated={year.TotalCo2GeneratedKg:0.###}kg, " +
                            $"max mass residual={year.MaximumCo2ConservationResidualKg:G4}kg, fan={year.PhysicalFanElectricKwh:0.###}kWh (read-only)");
                    }
                }
            }
            if(model.NativeEn16798Part51AhuStateByZoneId.Count>0 &&
               model.NativeEn16798Part51AhuHourlyByZoneId.Count>0)
                throw new InvalidOperationException("EN16798-5-1-StageF HOLD: duplicate Stage E/Stage F AHU energy owner.");
            if(model.NativeEn16798Part51AhuStateByZoneId.Count>0)
            {
                var actual=hourlyExecution.PhysicalAirflowByZoneId;
                if(actual is null)
                    throw new InvalidOperationException("EN16798-5-1-StageF HOLD: EN16798-7 actual airflow and executed ISO52016 required.");
                nativeAhuAudit=En16798Part51StateChain.AuditYear(
                    model.NativeEn16798Part51AhuStateByZoneId,actual,
                    materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds.Select(x=>x/3600d).ToArray());
            }
            if (model.NativeEn16798Part51AhuHourlyByZoneId.Count>0)
            {
                var actual=hourlyExecution.PhysicalAirflowByZoneId;
                if(actual is null)
                    throw new InvalidOperationException("EN16798-5-1-StageE HOLD: actual EN16798-7 physical hourly airflow not executed.");
                nativeAhuAudit=En16798Part51NativeHourlyAhuEnergy.AuditYear(
                    model.NativeEn16798Part51AhuHourlyByZoneId, actual,
                    materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds.Select(x=>x/3600d).ToArray());
            }
            var perfSolved=Stopwatch.GetTimestamp();
            var thermal = hourlyExecution.ThermalBalance;
            // Stage6F3: direct source-linked ISO52016 room heat into one EN15316-4-8
            // numerical generation route. No second independent ISO solve, no extra H505x posting.
            var en48Hourly=global::IVANCALC.Eaw.Grasshopper.Runtime.Coupling.En15316Part48HourlyGenerationAdapter.FromCalculate(model,thermal);
            if(model.TerminalCapacitySchedules.Count>0)
                ThermalFeedbackRuntime.ValidateDeliveredHeat(thermal,en48Hourly);
            var en2Hourly=En15316Part2HourlyRuntime.TryFromCalculate(model,materialization,thermal,controls.Length>0||avf.Length>0);
            var emissionPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(model,materialization,controls,avf,hourlyExecution);
            var canonicalEquipmentProvenance=CanonicalEquipmentProvenanceRuntime.Audit(model.Systems);
            // Read-only validation of Zone Manager frozen EN4 input. Numerical boiler
            // calculations are reserved for Stage6A.2 and are never fabricated here.
            var boilerContractAudit=En15316Part4BoilerContractRuntime.Audit(model.Systems);
            var heatPumpContractAudit=En15316Part42HeatPumpContractRuntime.Audit(model.Systems);
            var frozenHeatBasisAndTopology=FrozenTopologyHeatBasisRuntime.Reconcile(
                materialization,thermal,emissionPhysical,model.Systems);
            var traceHandle = hourlyExecution.TraceHandle;
            cancellationToken.ThrowIfCancellationRequested();

            var projection = HourlyGenerationProductionRuntime.Execute(model.Systems, thermal,
                materialization.PreparedWeatherSamples.Select((w,i) =>
                    new HourlyGenerationProductionRuntime.WeatherStep(
                        materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[i]/3600.0,
                        w.DryBulbTemperatureC)).ToArray(),materialization);
            var hpInitializationHours=thermal.Zones.Where(z=>z.Hourly is not null)
                .Select(z=>z.Hourly!.InitializationHours).Distinct().ToArray();
            var en4HeatPumpNumerical=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.FromCalculate(
                model.Systems,projection,materialization.PreparedWeatherSamples.Select((w,i)=>
                    new HourlyGenerationProductionRuntime.WeatherStep(
                        materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[i]/3600.0,
                        w.DryBulbTemperatureC)).ToArray(),
                hpInitializationHours.Length==1 ? hpInitializationHours[0] : null);
            var en4Bivalent=En15316Part42BivalentHourlyRuntime.FromCalculate(
                model.Systems,projection,en4HeatPumpNumerical);
            var en4Physical=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.Audit(model.Systems,projection,
                materialization.PreparedWeatherSamples.Select((w,i)=>
                    new HourlyGenerationProductionRuntime.WeatherStep(
                        materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[i]/3600.0,
                        w.DryBulbTemperatureC)).ToArray(),
                materialization.InputsByZoneId.Values.First().InitializationHours);
            var en4Monthly=En15316Part4BoilerMonthlyRuntime.FromCalculate(materialization,en4Physical);
            var entries = new List<EawDiagnosticEntry>();
            if(en48Hourly.Count>0)
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-8-6F3-100",
                    $"Native EN15316-4-8 ISO52016 hourly ledgers={en48Hourly.Count}; " +
                    $"fuel={en48Hourly.Sum(x=>x.AnnualFuelKwh):0.###} kWh; " +
                    $"direct room heat={en48Hourly.Sum(x=>x.AnnualRoomHeatKwh):0.###} kWh; " +
                    $"unmet room heat={en48Hourly.Sum(x=>x.AnnualUnmetRoomHeatKwh):0.###} kWh; " +
                    "water heat is non-additive, H505x posting is conditional on exact source lineage."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-PERF-52016", $"Monthly/EPW performance: materialize={Stopwatch.GetElapsedTime(perfStart,perfPrepared).TotalMilliseconds:0.##} ms; thermal-solver={Stopwatch.GetElapsedTime(perfPrepared,perfSolved).TotalMilliseconds:0.##} ms; downstream-to-diagnostics={Stopwatch.GetElapsedTime(perfSolved).TotalMilliseconds:0.##} ms; total-to-diagnostics={Stopwatch.GetElapsedTime(perfStart).TotalMilliseconds:0.##} ms."));
            entries.AddRange(resolved.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(materialization.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(thermal.Diagnostics.Select(ToDiagnostic));
            foreach(var diagnostic in stageICo2YearDiagnostics)
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AirQualityOwnershipHold,
                    "Native causal zone CO2/AHU physical verification: " + diagnostic +
                    "; HOLD: no additional H5057/H5050 energy posting; national other-device ownership and automatic pressure-network actuation unresolved."));
            if(nativeAhuAudit is not null)
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AirflowH5057SettlementHold,
                    $"Native EN16798-5-1 actual-source audit: AHU devices={nativeAhuAudit.PhysicalDevices}, " +
                    $"fan={nativeAhuAudit.FanKwh:0.###} kWh, auxiliary={nativeAhuAudit.AuxiliaryKwh:0.###} kWh, " +
                    $"heating coil={nativeAhuAudit.CoilHeatKwh:0.###} kWh, cooling coil={nativeAhuAudit.CoilCoolKwh:0.###} kWh. " +
                    "H5057/H5050 national component identity and monthly electrical ownership not verified: NO SECOND POSTING."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A3-100",
                $"Monthly boiler source ledger={en4Monthly.Status}; generators={en4Monthly.Generators.Count}; " +
                "no second fuel/electricity posting."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A2-100",
                $"EN15316-4-1 read-only physical boiler ledger={en4Physical.Status}; " +
                $"calculated={en4Physical.CalculatedHours}; held={en4Physical.HeldHours}; " +
                "no replacement of existing H5056/H5050 fuel or electricity posting."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-2-6B2-100",
                $"Heat-pump numeric performance={en4HeatPumpNumerical.Status}; calculated={en4HeatPumpNumerical.CalculatedPoints}; " +
                $"held={en4HeatPumpNumerical.HeldPoints}; no extra H505x electricity posting."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-2-6B1-100",
                $"Frozen heat-pump source contract={heatPumpContractAudit.Status}; selected={heatPumpContractAudit.FrozenHeatPumpContracts}; " +
                $"unconfigured={heatPumpContractAudit.UnconfiguredHeatPumps}; no new driving-energy posting."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A1-100",
                $"EN 15316-4-1 frozen boiler contract={boilerContractAudit.Status}; " +
                $"configured={boilerContractAudit.BoilerContracts}; unconfigured={boilerContractAudit.UnconfiguredBoilers}; " +
                "no new boiler, fuel, heat or auxiliary energy postings."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5F-100",
                $"Stage5F canonical frozen graph={canonicalEquipmentProvenance.Status}; graph nodes={canonicalEquipmentProvenance.SourceGraph.Count}; " +
                $"source-anchored native bindings={canonicalEquipmentProvenance.VerifiedNativeBindings}; " +
                $"unanchored native bindings={canonicalEquipmentProvenance.UnverifiedNativeBindings}. " +
                "No additional H505x electrical or thermal postings."));
            entries.Add(emissionPhysical is null
                ? EawDiagnosticsFactory.Info("EAW-EN15316-2-4C1-010", "Full hourly terminal delivery not executed: no frozen source-backed terminal capacities or C.4 hydronic inlet/flow/ON-power boundary. No assumed zero auxiliary or comfort deficit.")
                : EawDiagnosticsFactory.Info("EAW-EN15316-2-4C1-100",
                    $"Source-bounded terminal ISO52016 second pass: rooms={emissionPhysical.Zones.Count}; " +
                    $"heating delivered={emissionPhysical.Building.HeatingDeliveredKwh.Sum():0.###} kWh; " +
                    $"heating unmet={emissionPhysical.Building.HeatingUnmetKwh.Sum():0.###} kWh; " +
                    $"cooling delivered={emissionPhysical.Building.CoolingDeliveredKwh.Sum():0.###} kWh; " +
                    $"cooling unmet={emissionPhysical.Building.CoolingUnmetKwh.Sum():0.###} kWh; " +
                    $"auxiliary devices={emissionPhysical.Building.Devices.Count}; no H505x final-energy posting."));
            if(emissionPhysical?.HydronicIterations is { } c4Iterations)
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-2-4C1-HYD-100",
                    $"C.4 water-to-room fixed point in hourly ISO52016: iterations={c4Iterations}; " +
                    $"temperature residual={emissionPhysical.HydronicTemperatureResidualC:0.######} C; " +
                    $"zones={emissionPhysical.HydronicZones.Count}; " +
                    $"annual water heat={emissionPhysical.HydronicZones.Sum(z=>z.AnnualWaterHeatKwh):0.###} kWh; " +
                    "terminal-inlet source bounds required; no inferred plant output or double posting to H505x/Stage3C."));
            if(emissionPhysical?.SourceChain is { } sourceChain)
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-2-4C2-100",
                    $"Source→Distribution→Storage→C4→ISO52016: plants={sourceChain.Plants.Count}; " +
                    $"outer passes={sourceChain.Iterations}; maximum unallocated source heat={sourceChain.MaximumUnusedKwh:0.######} kWh; " +
                    $"annual generator heat={sourceChain.Plants.Sum(p=>p.AnnualGeneratorKwh(materialization.InputsByZoneId.Values.First().InitializationHours)):0.###} kWh; " +
                    $"annual room heat={sourceChain.Plants.Sum(p=>p.AnnualRoomKwh(materialization.InputsByZoneId.Values.First().InitializationHours)):0.###} kWh; " +
                    "research-only ledger, no extra H505x/Stage3C energy posting; previous StageH projection remains an independent baseline."));
            if(emissionPhysical?.DistributionThermalFeedback is { } feedback5B)
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5B-100",
                    $"Stage5B source-owned ISO52016 thermal feedback: pipe recovered={feedback5B.PipeHeatToConditionedKwh:0.######} kWh; " +
                    $"pipe external={feedback5B.PipeHeatToExternalKwh:0.######} kWh; " +
                    $"pump water={feedback5B.PumpHeatToWaterKwh:0.######} kWh; " +
                    $"pump conditioned={feedback5B.PumpHeatToConditionedKwh:0.######} kWh; " +
                    $"pump external={feedback5B.PumpHeatToExternalKwh:0.######} kWh; " +
                    $"SAME electrical pump input={feedback5B.PumpElectricityKwh:0.######} kWh; " +
                    $"distribution/pump first law residual={feedback5B.PipeAndPumpEnergyResidualKwh:0.##########} kWh. " +
                    "All totals include initialization hours; report annual hours separately. " +
                    "Thermal gains are separated into sourced convection and radiation; no H505x/Stage3C posting."));
            var storageProjection=HourlyStorageProductionRuntime.FromGenerationProjection(projection);
            var en48Hydronic=HydronicCalculateRuntime.FromCalculate(model,en48Hourly,projection);
            var en48SharedHydronic=HydronicCalculateRuntime.FromCalculateShared(model,en48Hourly,projection);
            if(projection.PhysicalC4HourCount>0)
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-1-3B-100",
                    $"Stage 3B C.4 research: hours={projection.PhysicalC4HourCount}; " +
                    $"verified room heat={projection.VerifiedC4RoomHeatKilowattHours:0.###} kWh; " +
                    $"verified unmet emitter load={projection.VerifiedC4UnmetRoomHeatKilowattHours:0.###} kWh; " +
                    $"unresolved source hours={projection.UnresolvedPhysicalC4HourCount}; " +
                    "frozen source setpoint is not a measured water temperature; no zone thermal feedback; AT monthly unchanged."));
            if(projection.PhysicalC4ConservationAudit is { } c4Audit)
            {
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-1-3C-100",
                    $"Stage 3C independent committed-energy audit PASS: verified hours={c4Audit.VerifiedHours}; " +
                    $"unresolved hours={c4Audit.UnresolvedHours}; generator={c4Audit.GeneratorHeatKwh:0.###} kWh; " +
                    $"carrier={c4Audit.CarrierInputKwh:0.###} kWh; " +
                    $"unattributed thermal output={c4Audit.UnknownThermalOutputKwh:0.########} kWh; " +
                    "no duplicated source dispatch; monthly H5056/H5050 unchanged."));
                if(c4Audit.UnresolvedHours>0)
                    entries.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-1-3C-UNRESOLVED",
                        "Stage 3C: some room-delivery hours are physically unresolved. " +
                        "The displayed verified heat is a known subtotal, NOT total room delivery; " +
                        "unverified room heat and emitter unmet demand remain unknown (null)."));
            }
            foreach(var note in projection.Diagnostics.Where(x=>x.Contains("EN15316-1-3B-0",StringComparison.Ordinal)))
                entries.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-1-3B-BLOCKED",note));
            // An incomplete research/system ledger must never invalidate the authoritative
            // ISO52016 + monthly AT calculation. The selected-scope audit is fail-closed,
            // and its failure is visible, not converted to an assumed zero loss.
            En15316Part1Runtime.Projection? part1 = null;
            try
            {
                part1=En15316Part1Runtime.FromExistingHourly(projection);
                if(part1.Hours.Count>0)
                    entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-1-100",
                        $"EN15316-1 selected-scope hourly system audit: steps={part1.Hours.Count}; " +
                        $"generator={part1.TotalGeneratorThermalOutputKwh:0.###} kWh; " +
                        $"carrier input={part1.TotalCarrierInputKwh:0.###} kWh; " +
                        $"max residual={part1.MaxAbsoluteResidualKwh:0.########} kWh; " +
                        $"unresolved deliveries={part1.UnresolvedDeliveryHours}; " +
                        $"missing distribution boundary={part1.MissingDistributionHours}; " +
                        "post-solve only; Stage 3B C.4 present only on explicitly frozen and verified circuits; not H5056 normative."));
            }
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException)
            {
                entries.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-1-901",
                    "EN15316-1 selected-scope research ledger is unavailable; the independent building/AT results are preserved: " + ex.Message));
            }
            if(projection.CombinedPlants.Count>0)
                entries.Add(EawDiagnosticsFactory.Info("EAW-REPAIR95-DHW-100",
                    $"Tank-in-tank hourly research: plants={projection.CombinedPlants.Count}; " +
                    $"DHW required={projection.CombinedPlants.Sum(x=>x.RequiredDhwEnergyKilowattHours):0.###} kWh; " +
                    $"generator={projection.CombinedPlants.Sum(x=>x.Series.GeneratedHeatKwh):0.###} kWh; " +
                    "source precedence authored profile > B8110-5 occupancy fallback; NOT H5056 monthly."));
            if(storageProjection.Plants.Count>0)
                entries.Add(EawDiagnosticsFactory.Info("EAW-REPAIR92-STORAGE-100",
                    $"Hourly Storage physical ledger: source heat={storageProjection.GeneratorHeatKilowattHours:0.###} kWh; " +
                    $"useful circuit={storageProjection.UsefulCircuitKilowattHours:0.###} kWh; " +
                    $"ambient exchange={storageProjection.AmbientExchangeKilowattHours:0.###} kWh; " +
                    $"delta storage={storageProjection.StorageDeltaKilowattHours:0.###} kWh; " +
                    $"unmet circuit={storageProjection.UnmetCircuitKilowattHours:0.###} kWh; " +
                    "NOT a coupled ISO52016 room/comfort or normative H5050 result."));
            if(projection.Plants.Count>0)
                entries.Add(EawDiagnosticsFactory.Info("EAW-REPAIR6-HOURLY-100",
                    $"Hourly post-solve physical projection: mode={projection.Status}; plants={projection.Plants.Count}; generator heat={projection.GeneratorHeatingKilowattHours:0.###} kWh; declared non-recoverable distribution loss={projection.ExplicitDistributionLossKilowattHours:0.###} kWh; unmet GENERATOR REQUEST (not independently established zone comfort deficit)={projection.UnmetGeneratorRequestKilowattHours:0.###} kWh. Not included in AT H5050 monthly final energy and not thermally coupled."));
            foreach(var note in projection.Diagnostics)
                entries.Add(note.StartsWith("REPAIR6-PROD-01",StringComparison.Ordinal)
                    ? EawDiagnosticsFactory.Warning("EAW-REPAIR6-HOURLY-UNSUPPORTED",note)
                    : EawDiagnosticsFactory.Info("EAW-REPAIR6-HOURLY-SCOPE",note));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.CalculationThermalBalanceComplete, $"M2 thermal balance calculated for {thermal.Zones.Count} zone(s); profile={thermal.ProfileId}; method={thermal.Method}."));
            if (controls.Length > 0)
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AdaptiveEnvelopeControlExecuted, $"Stage-E automatic adaptive control executed for {controls.Length} element(s). DAY/OCC/HC/RAD/GLARE/DAYL were materialized inside the hourly runtime; TINT/HFLOW remained same-hour solver-coupled."));
            if (avf.Length > 0)
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AdaptiveVentilatedFacadeControlExecuted, $"Stage-E automatic AVF Table-34 control executed for {avf.Length} element(s). DAY/HC were materialized from runtime climate/completed ISO 52016-1 history, RAD from incident-plane irradiation plus declared situation thresholds, HFLOW from the same-hour solver observation, and Table-34 alternatives from the declared Part1 cavity air path."));

            if (model.Systems is not null && HasAtMonthlyUseOwnership(model) && !model.RequiresHourlyTerminals)
            {
                var bridge = HourlyAtMonthlyBridgeRuntime.Materialize(
                    model,frozenHeatBasisAndTopology.SelectedThermalBasis);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5E-100",
                    $"Frozen real-device topology={frozenHeatBasisAndTopology.TopologyStatus}; heat-basis={frozenHeatBasisAndTopology.Status}; " +
                    $"rebase applied={frozenHeatBasisAndTopology.AppliedToH505x}; zones={frozenHeatBasisAndTopology.Zones.Count}. " +
                    "The temporary AT Stage-H bridge is NOT a certified native Austrian building-demand method."));
                entries.AddRange(bridge.Diagnostics);
                if (!bridge.IsReady || bridge.AtSystemsModel is null)
                    throw new InvalidOperationException("Stage-H hourly -> AT monthly systems bridge is not ready: " + string.Join("; ", bridge.Diagnostics.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)).Select(x => x.Message)));
                cancellationToken.ThrowIfCancellationRequested();
                var nativeBoilerCandidates=En15316Part4NativePostingRuntime.Propose(
                    model.Systems,en4Monthly,frozenHeatBasisAndTopology.AppliedToH505x);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A4-100",
                    $"Native boiler proposals={nativeBoilerCandidates.Candidates.Count}; held={nativeBoilerCandidates.Holds.Count}; " +
                    "only same-source, one-zone, single-generator physical months are eligible."));
                var nativeHeatPumpCandidates=En15316Part42NativePostingRuntime.FromCalculate(
                    model.Systems,en4Bivalent,en4Monthly,materialization,frozenHeatBasisAndTopology.AppliedToH505x);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-2-6B4-100",
                    $"Native HP source candidates={nativeHeatPumpCandidates.Candidates.Count}; held={nativeHeatPumpCandidates.Holds.Count}; " +
                    "no second dispatch; only physically source-backed real-site heating generation eligible."));
                // Stage6B6 currently cannot infer generator-exact per-zone thermal
                // and electrical allocations from StageH's aggregate plant output.
                // Report that explicitly rather than awarding source-closed status.
                foreach(var plant in en4Bivalent.Plants)
                {
                    var systemIndexParts=plant.SystemId.Split('-',StringSplitOptions.RemoveEmptyEntries);
                    if(systemIndexParts.Length==2 && systemIndexParts[0]=="HeatingSystem" &&
                        int.TryParse(systemIndexParts[1],out var systemIndex) &&
                        systemIndex>=1 && systemIndex<=model.Systems.Heating.Count &&
                        model.Systems.Heating[systemIndex-1].Data?.ZoneIds.Count>1)
                        entries.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-4-2-6B6-HOLD",
                            $"Shared plant {plant.SystemId}: Stage6B6 cross-ledger engine is implemented, " +
                            "but the current StageH producer lacks verified hourly generator-to-zone assignments. " +
                            "Area/load ratios cannot be substituted; H5056/H5050 native physical posting withheld."));
                }
                if(projection.CombinedPlants.Count>0)
                    entries.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-4-2-6B6-DHW-HOLD",
                        "Combined heating and DHW exists, but B3 heat-pump performance does not " +
                        "certify independent DHW sink-temperature, COP and generator service allocation. " +
                        "Do not post an estimated compressor split to H5056/H5050."));
                var downstreamModel=bridge.AtSystemsModel with {
                    NativeBoilerCandidates=nativeBoilerCandidates.Candidates,
                    NativeHeatPumpCandidates=nativeHeatPumpCandidates.Candidates,
                    ValueFingerprint=EawFingerprint.Of(new {
                        bridge.AtSystemsModel.ValueFingerprint,
                        FingerprintNativeBoilerCandidates=nativeBoilerCandidates.Candidates,
                        FingerprintNativeHeatPumpCandidates=nativeHeatPumpCandidates.Candidates
                    })
                };
                var downstream = AustrianEnergyAssessmentCoordinator.ExecuteComplete(downstreamModel, cancellationToken);
                if (downstream.Result.Data is null)
                    throw new InvalidOperationException("Stage-H downstream AT systems calculation returned no result data.");
                entries.AddRange(downstream.Diagnostics.Entries.Select(x => x with { Code = "STAGEH/" + x.Code }));
                var nativeHeatPumpPostings=En15316Part42NativePostingRuntime.ReadBack(downstream.Result.Data.Scenarios);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-2-6B4-200",
                    $"Native H5050 HP compressor rows actually replaced={nativeHeatPumpPostings.Count}; " +
                    "EEB/PEB/CO2 recomputed inside H5050; held candidates are not counted as postings."));
                var nativeBoilerPostings=En15316Part4NativePostingRuntime.ReadBack(downstream.Result.Data.Scenarios);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A4-200",
                    $"Native H5050 boiler fuel rows successfully replaced={nativeBoilerPostings.Count}; " +
                    "all primary energy and CO2 are recomputed by the normative H5050 scenario calculator."));
                // WP21 R1 Stage B: independently re-aggregate the ACTUAL committed
                // 8760/8784 producer hours against ORIGINAL H5050 result rows.
                // No new H5050/AC posting and no silent zero for held devices.
                var generationReadback=NationalReadback.VerifyPostCommit(
                    materialization,en4Bivalent,en4Physical,nativeHeatPumpCandidates.Candidates,
                    nativeBoilerCandidates.Candidates,downstream.Result.Data.Scenarios);
                var nationalSourceProof=NationalReadback.VerifyAuxiliariesAndLighting(
                    generationReadback,materialization,model.Systems,emissionPhysical,
                    hourlyExecution.GlobalLightingAcceptedByHour,
                    downstream.Result.Data.Scenarios);
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.GenerationReadback,
                    $"Physical-to-H5050 generation carrier receipts={nationalSourceProof.VerifiedReceipts.Count}; " +
                    $"source-exact HP/generator kWh={nationalSourceProof.CertifiedGenerationElectricityKwh:0.###} electric, " +
                    $"{nationalSourceProof.CertifiedGeneratorFuelKwh:0.###} fuel; " +
                    $"unresolved={nationalSourceProof.Holds.Count}; full AC source qualification HOLD."));
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeExecuted, $"Temporary monthly H505x systems route executed after ISO 52016 hourly aggregation. Downstream status={downstream.Status}; scenarios={downstream.Result.Data.Scenarios.Count}."));
                var en4National=En15316Part4BoilerMonthlyRuntime.FromCalculate(materialization,
                    en4Physical,downstream.Result.Data.Scenarios,
                    model.Systems?.En15316Part4NationalRowBindings);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-4-1-6A3-200",
                    $"Explicit boiler H5050 row comparison={en4National.Status}; " +
                    $"native rows checked={en4National.Comparisons.Count}; " +
                    "no H5050 carrier row was created or overwritten."));
                var native5D = NativeH505xOwnershipRuntime.Audit(materialization,
                    emissionPhysical,downstream.Result.Data.Scenarios,
                    NativeDeviceBindingsFromInventory(model.Systems),frozenHeatBasisAndTopology.AppliedToH505x);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5D-100",
                    $"Native H505x auxiliary component lineage: {native5D.Status}; components={native5D.Scenarios.Sum(s=>s.Components.Count)}; " +
                    $"matched device components={native5D.Scenarios.Sum(s=>s.Components.Count(c=>c.PhysicalDeviceId is not null))}; " +
                    "physical energy is NOT posted to normative final-energy and the baseline thermal calculation is independent."));
                var ownership5CNational = UnifiedH505xEnergyOwnershipRuntime.Audit(materialization,
                    emissionPhysical,downstream.Result.Data.Scenarios,
                    model.Systems?.DeviceH5050Bindings ?? Array.Empty<EawCDeviceH5050Binding>(),
                    frozenHeatBasisAndTopology.AppliedToH505x);
                entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5C-100",
                    $"Unified cross-ledger read-only audit: {ownership5CNational.Status}; H5050 scenarios={ownership5CNational.Scenarios.Count}; " +
                    $"physical devices={ownership5CNational.PhysicalDeviceIds.Count}; verified single-device rows={ownership5CNational.Scenarios.Sum(x=>x.ProvenDevices.Count)}; " +
                    "H5050 carrier energy has NOT been reposted. Physical ISO thermal-feedback is NOT the normative Stage-H load basis."));
                var diagnostics = EawDiagnosticsFactory.Build(avf.Length > 0 ? "Calculate · Hourly + Stage E E4 + AT monthly systems bridge" : controls.Length > 0 ? "Calculate · Hourly + Stage E E2 + AT monthly systems bridge" : "Calculate · Hourly + AT monthly systems bridge", entries);
                var data = MergeBridgeResult(model, downstream.Result.Data, diagnostics, thermal, controls, avf, downstream.WasCacheHit) with { NativeEn48HourlyLedgers=en48Hourly, AcceptedHydronicStorage=en48Hydronic, SharedHydronicStorage=en48SharedHydronic, HourlyGeneration=projection, HourlyStorage=storageProjection.Plants.Count>0?storageProjection:null, HourlyEn15316Part1=part1 is { Hours.Count: >0 } ? part1 : null, HourlyEn15316Part2=en2Hourly, HourlyEn15316Part2Physical=emissionPhysical, UnifiedEnergyOwnership=ownership5CNational, NativeDeviceOwnership=native5D, PhysicalHeatBasisAndTopology=frozenHeatBasisAndTopology, PhysicalEquipmentProvenance=canonicalEquipmentProvenance, En15316Part4BoilerContractAudit=boilerContractAudit, En15316Part42HeatPumpContractAudit=heatPumpContractAudit, En15316Part42HeatPumpPhysical=en4HeatPumpNumerical, En15316Part42BivalentPhysical=en4Bivalent, En15316Part4BoilerPhysical=en4Physical, En15316Part4BoilerMonthly=en4National, NationalSourceProof=nationalSourceProof };
                var status = downstream.Status == Gh.CalculationStatus.Failed ? Gh.CalculationStatus.Failed : Gh.CalculationStatus.Completed;
                if(traceHandle is not null)AttachSystemTraceEvidence(traceHandle,data,true);
                return WrapWithTrace(data, status, diagnostics, traceHandle);
            }

            entries.Add(model.RequiresHourlyTerminals
                ? EawDiagnosticsFactory.Warning(DiagnosticCodes.LocalTerminalNationalSettlementHold, "Local hourly terminal properties were executed in ISO52016; national H505x settlement is withheld because the monthly bridge is not qualified to preserve these terminal properties. Thermal results only.")
                : model.Systems is null
                ? EawDiagnosticsFactory.Warning(DiagnosticCodes.HourlyMonthlyBridgeSystemsMissing, "No typed EawBuildingSystems payload is attached to this Stage-C model. ISO 52016 hourly M2 remains available, but the temporary H505x monthly systems bridge is skipped. Connect the canonical Systems component instead of a direct EawHourlySystemOwnershipSet to obtain downstream AT system/final-energy results.")
                : EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeNonAustrianHold, "The resolved Indoor Conditions use hourly non-AT operating-profile ownership (for example SIA 2024) without a B8110 usage profile. ISO 52016 hourly M2 is complete; the Austrian H505x monthly final-energy bridge is intentionally not executed and no B8110 usage mapping is fabricated."));
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5E-101",
                $"Stage5E {frozenHeatBasisAndTopology.Status}; devices={frozenHeatBasisAndTopology.AuthoredDeviceIds.Count}; no national H505x posting."));
            var nativeOnly5D=NativeH505xOwnershipRuntime.Audit(materialization,
                emissionPhysical,Array.Empty<EawScenarioResultData>(),
                NativeDeviceBindingsFromInventory(model.Systems));
            var ownership5C = UnifiedH505xEnergyOwnershipRuntime.Audit(materialization,
                emissionPhysical,Array.Empty<EawScenarioResultData>(),
                model.Systems?.DeviceH5050Bindings ?? Array.Empty<EawCDeviceH5050Binding>());
            entries.Add(EawDiagnosticsFactory.Info("EAW-EN15316-3-5C-101",
                $"Stage5C {ownership5C.Status}: physical device ledger retained without national carrier postings."));
            var m2Diagnostics = EawDiagnosticsFactory.Build(avf.Length > 0 ? "Calculate · Stage E E4 automatic AVF Table-34 runtime" : controls.Length > 0 ? "Calculate · Stage E E2 automatic adaptive runtime" : "Calculate · Stage C M2", entries);
            var m2Data = CreateData(model, "Completed", true, m2Diagnostics, thermal, controls, avf) with { NativeEn15193LightingByZoneId=hourlyExecution.En15193LightingHoursByZoneId,
                NativeEn15193AnnualElectricalKwhByZoneId=hourlyExecution.En15193AnnualElectricalKwhByZoneId,
                NativeEn15193CarrierOwner=hourlyExecution.En15193LightingHoursByZoneId is null?null:"AT_H5059_EXISTING_LEDGER", NativeEn48HourlyLedgers=en48Hourly, AcceptedHydronicStorage=en48Hydronic, SharedHydronicStorage=en48SharedHydronic, HourlyGeneration=projection, HourlyStorage=storageProjection.Plants.Count>0?storageProjection:null, HourlyEn15316Part1=part1 is { Hours.Count: >0 } ? part1 : null, HourlyEn15316Part2=en2Hourly, HourlyEn15316Part2Physical=emissionPhysical, UnifiedEnergyOwnership=ownership5C, NativeDeviceOwnership=nativeOnly5D, PhysicalHeatBasisAndTopology=frozenHeatBasisAndTopology, PhysicalEquipmentProvenance=canonicalEquipmentProvenance, En15316Part4BoilerContractAudit=boilerContractAudit, En15316Part42HeatPumpContractAudit=heatPumpContractAudit, En15316Part42HeatPumpPhysical=en4HeatPumpNumerical, En15316Part42BivalentPhysical=en4Bivalent, En15316Part4BoilerPhysical=en4Physical, En15316Part4BoilerMonthly=en4Monthly };
            if(model.RequiresHourlyTerminals) m2Data=m2Data with { IsComplete=false };
            if(traceHandle is not null)AttachSystemTraceEvidence(traceHandle,m2Data,false);
            return WrapWithTrace(m2Data, Gh.CalculationStatus.Completed, m2Diagnostics, traceHandle);
        }
        catch (OperationCanceledException)
        {
            var diagnostics = EawDiagnosticsFactory.Build("Calculate · Stage C M2", new[]
            {
                EawDiagnosticsFactory.Warning(DiagnosticCodes.CalculationCancelled, "Stage-C M2 calculation was cancelled."),
            });
            var data = CreateData(model, "Cancelled", false, diagnostics, null);
            return Wrap(data, Gh.CalculationStatus.Cancelled, diagnostics);
        }
        catch (Exception ex)
        {
            var errorEntries = BuildExceptionDiagnostics(ex);
            var diagnostics = EawDiagnosticsFactory.Build("Calculate · Stage C M2", errorEntries);
            var data = CreateData(model, "Failed", false, diagnostics, null);
            return Wrap(data, Gh.CalculationStatus.Failed, diagnostics);
        }
    }


    /// <summary>
    /// Stage J active native pressure-to-ISO mechanical airflow route. Returns M2
    /// only, never Austrian full-energy completion, until AHU latent/temperature
    /// and causal CO2/H5057/H5050 ownership are closed on the same source path.
    /// </summary>
    private static EnergyAssessmentExecution ExecuteNativeAirNetworkThermalPreview(
        EawModel model,EawResolvedEpbModel resolved,
        IReadOnlyList<En16798Part51AirNetwork.FrozenNetwork> jNetworks,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawIncidentSolarField? incidentSolarField,EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken)
    {
        const string profile="M2-ISO52016-STAGEJ-PHYSICAL-NETWORK-THERMAL-ONLY";
        // Fail closed before any thermal solver runs, rather than accepting
        // competing externally measured AHU/CO2 fan-energy owners.
        var h=model.Systems?.NativeAhus ?? Array.Empty<En16798Part51NativeAhuAuthoring.FrozenAhu>();
        En16798Part51NativeAhuAuthoring.ValidateFrozen(h);
        if(jNetworks.Count!=h.Count || jNetworks.Any(j=>!h.Any(f=>f.Plant.AhuId==j.AhuId &&
           f.Plant.EquipmentSource==j.EquipmentSource &&
           f.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(j.Nodes.Where(n=>
               n.Kind==En16798Part51AirNetwork.NodeKind.Zone).Select(n=>n.ZoneId!)))))
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: frozen AHU and network identities differ");
        cancellationToken.ThrowIfCancellationRequested();
        var materialization=EawIso52016HourlyMaterializer.Materialize(resolved,incidentSolarField);
        if(!materialization.IsReady)
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: ISO hourly materialization failed: "+
                string.Join("; ",materialization.Diagnostics));
        if(model.Systems?.PhysicalFanCoils is {} fc)
        {
            var zones=fc.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal);
            materialization=materialization with{InputsByZoneId=materialization.InputsByZoneId.ToDictionary(x=>x.Key,x=>zones.Contains(x.Key)?x.Value with{Zone=x.Value.Zone with{CoolingEmissionConvectiveFraction=1}}:x.Value,StringComparer.Ordinal)};
        }
        if(model.CanonicalHeating)
        {
            // Resolve the ordinary terminal bounds before the Stage-J transaction;
            // the existing WP21 source remains the sole dispatch authority.
            var s=model.Systems!;
            if(!AhuProfileSources.IsOrdinaryAirOnly(s) || model.RequiresHourlyTerminals ||
               s.HourlyEmitterAvailableCapacities.Count>0 || (!HeatingCoil.SupportsSharedDhw(s) && (s.Dhw.Any(d=>!d.IsPlaceholder)||s.Heating.Any(h=>h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.ServesDhw)==true))) ||
               s.Heating.Any(h=>h.Data?.ResolvedHourlyStorage is not null || h.Data?.Storage is not null || h.Data?.Dhw is not null || h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.RatedThermalPowerKilowatts is null)==true))
                throw new InvalidOperationException("HF2D-C-HOLD: competing or unsupported canonical AHU plant ownership");
            model=model with{Systems=CanonicalHeating.Bind(s,materialization),
                NativeSharedWallLayersByPairId=model.NativeSharedWallLayersByPairId.Count>0?model.NativeSharedWallLayersByPairId:
                    EawIso52016SharedInterzoneMapper.ResolveConstructionOwners(materialization)};
        }
        if(model.Systems?.PassiveAhuCoupling==true || AhuProfileSources.IsGroupAirOnly(model.Systems))
            model=AhuProfileSources.Bind(model,materialization);
        var closedLoopRequested=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId.Count>0 ||
            model.NativeEn16798Part51InitialHumidityKgKgByZoneId.Count>0;
        if(model.NativeEn16798Part51Co2BoundaryByAhuId.Count>0 ||
           model.NativeEn16798Part51SharedAhuHoursByAhuId.Count>0 ||
           model.NativeEn16798Part51SharedZoneHoursByZoneId.Count>0 ||
           model.NativeEn16798Part51SharedAhuPlantsByAhuId.Count>0 ||
           model.NativeEn16798Part51AhuHourlyByZoneId.Count>0 ||
           model.NativeEn16798Part51AhuStateByZoneId.Count>0 ||
           model.NativeEn16798Part51ControlHoursByAhuId.Count>0 ||
           (!closedLoopRequested && h.Any(f=>f.Demand==En16798Part51NativeAhuAuthoring.DemandMode.SensorCo2Hysteresis)))
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: competing AHU/CO2 source owner or incomplete Stage J.2 closed loop");
        if(model.TerminalCapacitySchedules.Count>0)
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: concurrent emitter-limited thermal feedback not yet coupled");
        // No J.6 source is allowed to become a silent, unvalidated alternate method.
        var j6Frozen=model.Systems?.AhuConditioningClaims;
        if(j6Frozen is {Count:>0} && !closedLoopRequested)
            throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: source dispatch requires closed-loop AHU execution");
        if((model.NativeJ6ConditioningSourceHours.Count>0 ||
            model.NativeJ6ExistingCarrierMonths.Count>0) && j6Frozen is not {Count:>0})
            throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: source receipts without frozen Zone Manager owners");
        var baseInput=materialization.InputsByZoneId.Values.First();
        // When a frozen Stage J.5 native heating circuit is present, use its
        // already executed generator output as the AHU heating-coil source BEFORE
        // entering the ISO 52016 hourly cycle. No late generator resolution.
        var jSource=VentilationPhysicalSourceCoordinator.Materialize(model,materialization,
            jNetworks,h,closedLoopRequested);
        var closedLoop=jSource.ClosedLoop;
        var driver=jSource.Driver;
        var physicalJ2Hours=jSource.BoundHourSources;
        var frozenJ5=model.Systems?.AhuHeatingCircuitBindings;
        var controls=adaptiveControls?.Where(x=>x is not null).ToArray() ?? Array.Empty<EawAdaptiveControlDefinition>();
        var avf=avfControls?.Where(x=>x is not null).ToArray() ?? Array.Empty<EawAvfControlDefinition>();
        foreach(var c in controls)c.Validate();foreach(var c in avf)c.Validate();
        var trace=PrepareTraceSettings(model,resolved,traceSettings,
            EawValidationTraceTemporalBasis.Hourly,"ISO52016_STAGEJ_NATIVE_PRESSURE",
            "EN16798-7 external paths + Stage J mechanical pressure network / ISO52016",
            profile);
        // R4 passes the frozen source contract through the actual production
        // EPB Model -> Calculate -> Stage J -> thermal executor call path.
        // No competing solver/ledger and no second zone-parameter authoring.
        // WP21 R2B: an explicitly frozen 4C2 plant-link requests the limited
        // native same-hour generator/terminal path. NEVER claim that a post-solve
        // research plant is equal to the physically committed generator state.
        var usePassiveAhuCoupling=model.Systems?.PassiveAhuCoupling==true || AhuProfileSources.IsGroupAirOnly(model.Systems);
        if(usePassiveAhuCoupling)PassiveAhu.Validate(model,materialization);
        var physicalPlantCoordinator=usePassiveAhuCoupling
            ?CoupledPlantHourCoordinator.CreateCanonicalHeatingAware(model.Systems,materialization,true,driver)
            :CoupledPlantHourCoordinator.Create(model.Systems,materialization,driver);
        var groupMonthProjection=AhuProfileSources.IsGroupAirOnly(model.Systems);
        if(groupMonthProjection)physicalPlantCoordinator.EnableGroupCalendarProjection();
        var execution=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,
            "ISO52016",controls,avf,trace,null,null,driver,model.NativeIso7730Coupling,model.NativeEn15193Lighting,
            approvedSharedWallLayers:model.NativeSharedWallLayersByPairId.Count>0 || (physicalPlantCoordinator.Decorator is not null && resolved.AnnexDInterfaces.Count==0)
                ? model.NativeSharedWallLayersByPairId:null,
            authoritativePlantDecorator:physicalPlantCoordinator.Decorator);
        physicalPlantCoordinator.VerifyAcceptedCalendar(baseInput.InitializationHours,baseInput.AnnualHours);
        var sameHourPlant=physicalPlantCoordinator.Plant;
        var sameHourHydronic=physicalPlantCoordinator.Hydronic;
        var passiveAhuAirflow=usePassiveAhuCoupling?PassiveAhu.Verify(model,materialization,execution.ThermalBalance,
            sameHourPlant,closedLoop,physicalPlantCoordinator.CrossServiceAcceptedDeviceHours,execution.PhysicalAirflowByZoneId):null;
        var sameHourAudit=sameHourPlant is null?null:
            AcceptedHourPlantAudit.Verify(sameHourPlant.AcceptedHours,
                execution.ThermalBalance,materialization,model.ValueFingerprint,model.Systems?.PhysicalAhuDhwConnections);
        var groupMonths=groupMonthProjection?PhysicalDeviceEnergyMonthlyProjector.ProjectGroup(model.Systems!,materialization,
            sameHourPlant!.Ownership.AcceptedCalendarProjection(),physicalPlantCoordinator.CrossServiceCalendarProjection(),sameHourAudit!,closedLoop!):null;
        if(groupMonths is not null)
            groupMonths=groupMonths with {ComponentSettlement=GroupComponentSettlement.Verify(model.Systems!,materialization,
                sameHourPlant!.AcceptedHours,sameHourPlant.AcceptedSharedCooling,groupMonths.Devices)};
        var hydronicAudit=sameHourHydronic is null?null:
            HydronicAcceptedHourAudit.Verify(sameHourHydronic.AcceptedHours,
                execution.ThermalBalance,materialization,model.Systems!,model.ValueFingerprint);
        // Stage D admission uses ONLY the accepted and independently audited
        // same-hour hydronic source. A post-solve Stage H run is not equivalent.
        var r2DPhysical=hydronicAudit is null?null:
            PhysicalNationalCandidates.FromAcceptedHydronicBalance(
                sameHourHydronic!.AcceptedHours,hydronicAudit,materialization,model.Systems!);
        var r2DLighting=r2DPhysical is null?null:
            PhysicalNationalCandidates.FromAcceptedLighting(materialization,
                execution.GlobalLightingAcceptedByHour,
                model.Systems!.FrozenLuminaires);
        // Read-only projection is an independent coordinator, never a second
        // source dispatch or another owner of bought generator energy.
        var e1Physical=AcceptedPhysicalEnergyProjectionCoordinator.Project(
            model.Systems,materialization,sameHourHydronic,hydronicAudit,r2DLighting,closedLoop);
        if(driver.CompletedAnnualHours!=baseInput.AnnualHours)
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: incomplete executed annual network calendar");
        cancellationToken.ThrowIfCancellationRequested();
        var entries=new List<EawDiagnosticEntry>();
        var physicalOwner=sameHourPlant?.Ownership ?? sameHourHydronic?.Ownership;
        if(groupMonths is not null)
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuGroupDeviceMonths,
                $"Accepted {groupMonths.Devices.Count} device-month vectors from the committed physical transactions; {groupMonths.Devices.Count(x=>x.H5057Owner is not null)} owner-keyed H5057 fans. National H5050 posting HOLD; no additional purchases."));
        if(physicalOwner is not null)
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalDeviceCoverage,
                $"Source-bound fan/luminaire device-hours={physicalPlantCoordinator.CrossServiceAcceptedDeviceHours}; " +
                $"audit-chain SHA256={physicalPlantCoordinator.CrossServiceAuditStamp}; " +
                $"full-building-device-coverage=HOLD; " +
                $"source limitations={string.Join(",",physicalPlantCoordinator.CrossServiceHolds)}. " +
                "This is pre-commit identity verification, not a second carrier ledger or general rollback."));
        if(physicalOwner is not null)
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalGeneratorOwnerAccepted,
                $"Transactional generator/pump device-hour identity: {physicalOwner.AcceptedHours} prepared hours, " +
                $"{physicalOwner.AcceptedDeviceHourReceipts} unique accepted device receipts, " +
                $"audit-chain SHA256={physicalOwner.LastCommitStamp}. " +
                "This is an audit digest, not a second energy ledger or full-building AC certification; " +
                "unidentified fans, luminaires and shared AHU generators remain HOLD."));
        if(execution.GlobalLightingAcceptedByHour is not null)
        {
            if(execution.GlobalLightingAnnualElectricalKwhByZoneId is null)
                throw new InvalidOperationException("WP05-R7-LIGHTING-HOLD: accepted native lux states were not reconciled to physical electricity");
            entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.LightingH5059EnergyHold,
                "Native global lux electrical kWh are physical read-only source receipts; no automatic H5059/H5050 carrier posting, nominal-power approval or multi-device AC closure is implied."));
        }
        entries.AddRange(resolved.Diagnostics.Select(ToDiagnostic));
        entries.AddRange(materialization.Diagnostics.Select(ToDiagnostic));
        entries.AddRange(execution.ThermalBalance.Diagnostics.Select(ToDiagnostic));
        entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AirNetworkThermalBalanceExecuted,
            $"Native Stage J solved {driver.CompletedAnnualHours} annual hours for {jNetworks.Count} shared AHU(s) inside the actual EN16798-7/ISO52016 thermal loop; physical fan electricity={driver.AnnualFanElectricKwh:0.###} kWh (read-only, no extra posting)."));
        if(closedLoop is not null)
        {
            if(closedLoop.CompletedAnnualHours!=baseInput.AnnualHours)
                throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: incomplete causal AHU/CO2/moisture year");
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuCo2ThermalCouplingClosed,
                $"Native Stage J.2 executed {closedLoop.CompletedAnnualHours} causal AHU/CO2/moisture hours; fan electricity={closedLoop.AnnualFanKwh:0.###} kWh, AHU heating coil={closedLoop.AnnualHeatingCoilKwh:0.###} kWh, cooling coil={closedLoop.AnnualCoolingCoilKwh:0.###} kWh. Read-only receipts; no second H5050 owner."));
            // Stage J.5 opt-in: the SAME executed useful heating hours must
            // equal an existing generator-owned H5056 R13 source transfer.
            // No generator is dispatched a second time; H5058 cooling and H5056
            // humidifier final-energy conversion are NOT inferred here.
            var j5Bindings=model.Systems?.AhuHeatingCircuitBindings;
            if(j5Bindings is {Count:>0})
            {
                var firstSource=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId.Values.First()[0];
                var climate=firstSource.Scenario=="SITE"
                    ? IVANCALC.Eaw.Core.Model.ClimateBasis.Site
                    : IVANCALC.Eaw.Core.Model.ClimateBasis.Reference;
                if(model.HvacGraph is not { } graph ||
                   !model.HvacSourceYears.TryGetValue(climate,out var source))
                    throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: no existing source-executed H5056 generator year for AHU");
                var j5=AhuGeneratorCoupling.ReconcileHeating(
                    closedLoop.ExecutedAnnualThermalOperations(),j5Bindings,graph,source,
                    firstSource.Scenario,baseInput.AnnualHours);
                // Enabling the J5 physical-generator option may not silently
                // present H5050 as complete when additional AHU conditioning
                // has no native generator/final-energy owner.
                var humidWater=closedLoop.ExecutedAnnualThermalOperations()
                    .Sum(t=>t.HumidifierWaterKg);
                var missingAux=closedLoop.Completed
                    .Where(t=>t.PreparedStep>=baseInput.InitializationHours)
                    .Sum(t=>t.AuxiliaryElectricKwh);
                if((j5.CoolingAwaitingH5058Kwh>1e-8 || j5.SteamAwaitingH5056Kwh>1e-8 ||
                   j5.CondensateKg>1e-8 || humidWater>1e-8 || missingAux>1e-8) &&
                   model.Systems?.AhuConditioningClaims is not {Count:>0})
                    throw new InvalidOperationException(
                        "STAGEJ5-AHU-GENERATOR-HOLD: nonzero AHU cooling/dehumidification, " +
                        "humidification or auxiliary electricity has no unique existing " +
                        "H5058/H5056/H5050 source owner; no national-complete posting");
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuH5056GeneratorSource,
                    $"Existing H5056 generator circuit delivers {j5.UsefulHeatingKwh:0.###} kWh to the physically executed AHU (non-posting). " +
                    $"H5058 coil cooling {j5.CoolingAwaitingH5058Kwh:0.###} kWh, steam humidification {j5.SteamAwaitingH5056Kwh:0.###} kWh remain unconverted to final energy. " +
                    "ISO52016 already consumed supply sensible temperature; zone moisture inventory is tracked separately without unsupported latent sensible heat addition."));
            }
            // Stage J.6 source and carrier reconciliation is READ-ONLY.
            // A national H5058 monthly result is insufficient to manufacture source hours.
            var j6Claims=model.Systems?.AhuConditioningClaims;
            if(j6Claims is {Count:>0})
            {
                if(closedLoop.AnnualHeatingCoilKwh>1e-8 &&
                   model.Systems?.AhuHeatingCircuitBindings is not {Count:>0})
                    throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: heating coil still lacks existing H5056 generator owner");
                var isoMonths=baseInput.Boundary.MonthIndexOneBased;
                if(isoMonths is null)
                    throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: ISO 52016 annual month calendar absent");
                var outcome=NativeConditioningClosure.Reconcile(
                    closedLoop.ExecutedAnnualThermalOperations(),closedLoop.Completed,
                    j6Claims,model.NativeJ6ConditioningSourceHours,
                    model.NativeJ6ExistingCarrierMonths,
                    isoMonths.Skip(baseInput.InitializationHours).Take(baseInput.AnnualHours).ToArray(),
                    physicalJ2Hours.Values.First()[0].Scenario,baseInput.AnnualHours);
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuCoolingHumidifierSource,
                    $"AHU executed cooling={outcome.CoolingUsefulKwh:0.###} kWh; steam useful={outcome.SteamUsefulKwh:0.###} kWh; " +
                    $"independently matched carrier={outcome.ReconciledCarrierInputKwh:0.###} kWh. No extra H5050 posting."));
            }
            // The physical network must have ONE canonical physical device for
            // each fan. We validate equipment identities already authored by
            // Zone Manager, never infer new H5050 component paths from energy.
            var physicalFans=closedLoop.AnnualFanByPhysicalDeviceKwh();
            var realVentilation=model.Systems?.PhysicalDeviceNodes
                .Where(d=>d.Owner=="VENTILATION")
                .ToArray() ?? Array.Empty<EawERealDevice>();
            if(realVentilation.Length>0)
                FrozenTopologyHeatBasisRuntime.ValidateTopology(realVentilation);
            var matchedFans=realVentilation
                .Where(d=>physicalFans.ContainsKey(d.EquipmentNodeId)).ToArray();
            if(j6Claims is {Count:>0} &&
               j6Claims.Any(c=>matchedFans.Any(f=>f.DeviceId==c.CanonicalComponentId)))
                throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: conditioning carrier reuses a physical fan component ID");
            if(matchedFans.Length>0)
            {
                if(matchedFans.Length!=physicalFans.Count ||
                   matchedFans.Any(d=>d.UnitCount!=1))
                    throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: incomplete single-device physical fan identities");
                var canonical=closedLoop.ReconcileFrozenFanDevices(matchedFans.ToDictionary(
                    d=>d.EquipmentNodeId,d=>d.DeviceId,StringComparer.Ordinal));
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AirNetworkFanIdentityClosed,
                    $"Verified {canonical.Count} unique frozen Zone Manager ventilation fan devices; annual physical sum={canonical.Values.Sum():0.###} kWh. H5057/H5050 component numerical and carrier posting still require independent reconciliation."));
                if(matchedFans.Any(f=>!f.HasNativeBinding))
                    entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.PhysicalFanNationalSettlementHold,
                        "Frozen physical fan identity is verified and accepted. H5057 device-component binding is absent, " +
                        "so a national H5050 result will not be materialized from this physical identity alone."));
            }
            else
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AirNetworkFanIdentityHold,
                    "Stage J fan IDs have no matching frozen Stage5E equipment node identities (AHU|FanID). H5057/H5050 posting remains prohibited."));
        }
        // Stage J.3 explicit production H5050 request: the SAME native ISO hour
        // owns physical electricity, while the ORIGINAL H5050 materializer owns
        // all final-energy carrier rows. No independent or additive AHU ledger.
        // The normal stage-J preview remains intact when no source-authorized
        // H5050 single-device bindings exist. If a source claims to be complete,
        // incomplete mapping is an error, not a silent return to defaults.
        var nativeVentilationLinks=model.Systems?.DeviceH5050Bindings
            .Where(x=>x.Owner=="VENTILATION").ToArray()
            ?? Array.Empty<EawCDeviceH5050Binding>();
        // Physical motor device identity and H5057 national-component identity
        // are different contracts. Do not force an AT materializer merely because
        // an actual fan has been source-qualified by Zone Manager.
        if((model.Systems?.PhysicalDeviceNodes.Any(d=>d.Owner=="VENTILATION") ?? false)
            && model.Systems!.PhysicalDeviceNodes.Where(d=>d.Owner=="VENTILATION").All(d=>d.HasNativeBinding)
            && closedLoop is not null)
        {
            var isoCalendar=materialization.InputsByZoneId.Values.First().Boundary.MonthIndexOneBased
                ?? throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: no source-owned ISO calendar");
            if(!materialization.InputsByZoneId.Values.All(x=>
                x.Boundary.MonthIndexOneBased is { } months && months.SequenceEqual(isoCalendar)))
                throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: zone calendars differ");
            var sourceTransaction=UnifiedVentilationBridge.Build(model,closedLoop,isoCalendar);
            var nationalModel=model with
            {
                NativeJ4UnifiedVentilationPostings=new[]{sourceTransaction},
                NativeJ3AhuElectricalPostings=Array.Empty<IVANCALC.Eaw.Orchestration.NativeAhuScenarioPosting>(),
                ValueFingerprint=EawFingerprint.Of(new
                {
                    model.ValueFingerprint,
                    UnifiedNativeVentilation=sourceTransaction,
                    SourceCalendar=isoCalendar.ToArray()
                })
            };
            // WP-21 R2: reuse the one already accepted Stage-J/ISO thermal year
            // for native generators, instead of bypassing generator execution.
            // This remains a post-solve research dispatcher; admission to H5050
            // is determined by the existing Stage6A4/6B4 source guards.
            // A same-hour native generator must NEVER be dispatched again from
            // the finished thermal year (the R2A post-solve research route).
            var r2Generation=sameHourPlant is null && sameHourHydronic is null ?
                SharedThermalGeneration.FromAcceptedVentilationYear(
                    model.Systems,materialization,execution.ThermalBalance,
                    frozenJ5 is {Count:>0}):null;
            if(sameHourHydronic is not null)
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.PumpGeneratorAcHold,
                    $"Native coupled ISO/C4/pump/plant accepted {sameHourHydronic.AcceptedHours.Count} " +
                    $"device-hour receipts, physical SHA256={hydronicAudit!.PhysicalReceiptSha256}. " +
                    "No H5056/H5059/H5050 national carrier admission; full AC HOLD."));
            if(sameHourPlant is not null)
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.SameHourGenerationAcHold,
                    $"Same-hour ISO+generator accepted {sameHourPlant.AcceptedHours.Count} physical plant-hour receipts; " +
                    $"annual generator={sameHourPlant.AnnualGeneratedKwh:0.###} kWh, " +
                    $"carrier={sameHourPlant.AnnualCarrierKwh:0.###} kWh. " +
                    "Water-side C4 and pump physics plus national device-source admission remain HOLD."));
            if(r2Generation is not null)
            {
                nationalModel=nationalModel with
                {
                    ValueFingerprint=EawFingerprint.Of(new
                    {
                        nationalModel.ValueFingerprint,
                        R2Hp=r2Generation.HpCandidates,
                        R2Boilers=r2Generation.BoilerCandidates
                    })
                };
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.SharedThermalDispatch,
                    $"One Stage-J/ISO source year now supplies native generator post-solve work: " +
                    $"plants={r2Generation.Dispatch.Plants.Count}, " +
                    $"HP proposals={r2Generation.HpCandidates.Count}, " +
                    $"boiler proposals={r2Generation.BoilerCandidates.Count}. " +
                    "Generator-to-room hourly feedback and national admission remain independently gated."));
            }
            var nationalBridge=HourlyAtMonthlyBridgeRuntime.Materialize(
                nationalModel,execution.ThermalBalance);
            entries.AddRange(nationalBridge.Diagnostics);
            if(!nationalBridge.IsReady||nationalBridge.AtSystemsModel is null)
                throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: national systems not ready: "+
                    string.Join("; ",nationalBridge.Diagnostics.Select(x=>x.Message)));
            if(nationalBridge.AtSystemsModel.RegulatoryPartitions.Count!=1)
                throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: multiple national partitions without physical AHU ownership proof");
            var r2AtModel=r2Generation is null ? nationalBridge.AtSystemsModel :
                nationalBridge.AtSystemsModel with
                {
                    NativeBoilerCandidates=r2Generation.BoilerCandidates,
                    NativeHeatPumpCandidates=r2Generation.HpCandidates,
                    ValueFingerprint=EawFingerprint.Of(new
                    {
                        nationalBridge.AtSystemsModel.ValueFingerprint,
                        R2Boilers=r2Generation.BoilerCandidates,
                        R2HeatPumps=r2Generation.HpCandidates
                    })
                };
            if(r2DPhysical is not null)
            {
                // ORIGINAL H5056/H5059/H5050 materializer, never a synthetic
                // second carrier ledger. Its native source checks may retain
                // HOLD or reject incompatible physical energy and ownership.
                r2AtModel=r2AtModel with
                {
                    NativeBoilerCandidates=r2DPhysical.Boilers,
                    NativeHeatPumpCandidates=r2DPhysical.HeatPumps,
                    NativePumpCandidates=r2DPhysical.Pumps,
                    NativeLightingCandidates=r2DLighting!.Candidates,
                    ValueFingerprint=EawFingerprint.Of(new {
                        r2AtModel.ValueFingerprint,R2D=r2DPhysical.PhysicalSha256,
                        R2DLux=r2DLighting.PhysicalLightingSha256})
                };
            }
            var downstream=AustrianEnergyAssessmentCoordinator.ExecuteComplete(r2AtModel,cancellationToken);
            // EN physical execution has already committed one fully audited
            // coupled year. A failed DIFFERENT-BASIS Austrian assessment cannot
            // retroactively invalidate the conserved physical year. Preserve
            // national failure explicitly, never create fabricated H5050 rows.
            // Older, non-hydronic Stage-J4 paths retain their fail-closed rules.
            if(e1Physical is not null &&
               (downstream.Result.Data is null || downstream.Status==Gh.CalculationStatus.Failed ||
                downstream.Result.Data.Scenarios.Count==0 ||
                downstream.Diagnostics.Entries.Any(x=>string.Equals(x.Severity,"Error",StringComparison.OrdinalIgnoreCase))))
            {
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.NationalHoldPhysicalPass,
                    "Same-hour EN physical month projection conserved, but the original H5050 " +
                    "regulatory calculation did not produce a source-closed national scenario. " +
                    "Only the physical ISO/EN result is completed; national H5056/H5059/H5050/AC remains HOLD."));
                entries.AddRange(downstream.Diagnostics.Entries.Select(x=>
                    EawDiagnosticsFactory.Warning(DiagnosticCodes.NationalDiagnosticPrefix+x.Code,
                        "Original national assessment (not physical source failure): "+x.Message)));
                var physicalDiagnostics=EawDiagnosticsFactory.Build(
                    "Calculate · same-hour EN physical / AT assessment HOLD",entries);
                var physicalData=CreateData(model,"Completed",true,physicalDiagnostics,
                    execution.ThermalBalance,controls,avf,profile,
                    "PHYSICAL_HOURLY_COMPLETED; SOURCE_EXACT_MONTHLY_CONSERVED; NATIONAL_AC_HOLD") with
                {
                    SourceModelFingerprint=model.ValueFingerprint,
                    AcceptedLightingByPreparedHour=execution.GlobalLightingAcceptedByHour,
                    ReadOnlyLightingAnnualElectricityKwhByZoneId=execution.GlobalLightingAnnualElectricalKwhByZoneId,
                    PhysicalMonthlyClosure=e1Physical,
                    SameHourHydronicSourceEvidence=sameHourHydronic!.AcceptedHours,
                    SameHourHydronicSourceAudit=hydronicAudit
                };
                return WrapWithTrace(physicalData,Gh.CalculationStatus.Completed,
                    physicalDiagnostics,execution.TraceHandle,model.ValueFingerprint);
            }
            if(downstream.Result.Data is null || downstream.Status==Gh.CalculationStatus.Failed)
                throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: original H5050 scenario materializer failed: "+
                    string.Join("; ",downstream.Diagnostics.Entries.Select(x=>x.Message)));
            entries.AddRange(downstream.Diagnostics.Entries.Select(x=>x with {Code="STAGEJ4/"+x.Code}));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.UnifiedAirTransportExecuted,
                "EN16798-5-1 physically executed fans replace the FULL H5057 air-transport aggregate in canonical H5050. " +
                "National H5057 §5.3 method equivalence, coil/generator and ISO latent closure are independent and remain uncertified."));
            // WP-21 R1: verify LIVE accepted motor hours against the actual H5050
            // committed rows, not against the proposed Stage J4 source transaction.
            // The national result remains source-open for other device families.
            var liveFanProof=LiveSourceExactOwnership.VerifyExecutedVentilationPosting(
                model,closedLoop,isoCalendar,sourceTransaction,downstream.Result.Data.Scenarios);
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.LiveFanReadbackPassed,
                $"Source-exact fan partition: {liveFanProof.VerifiedFanDevices} motors; " +
                $"{liveFanProof.AnnualHours} accepted hours; " +
                $"physical={liveFanProof.PhysicalFanElectricityKwh:0.###} kWh; " +
                $"original H5050={liveFanProof.ReadBackH5050FanElectricityKwh:0.###} kWh. " +
                "HP, pump, conditioning, lighting and whole-AC closure HOLD."));
            // WP21 R1 Stage B: retain fan-source proof and independently inspect
            // the accepted lighting year against the same ORIGINAL national rows.
            // The absence of a H5059 luminaire identity can never be inferred
            // away by comparing annual or monthly sums.
            var fanReadback=downstream.Result.Data.Scenarios.Single(s=>s.CoreScenario==sourceTransaction.Scenario);
            var fanEquipment=model.Systems!.PhysicalDeviceNodes
                .Where(d=>d.Owner=="VENTILATION").ToArray();
            var physicalFanKwh=closedLoop.AnnualFanByPhysicalDeviceKwh();
            var fanEntries=fanEquipment.Select(f=>
            {
                var carrier=fanReadback.CarrierLedger.Single(r=>
                    r.SourceId=="EN16798-5-1/DEVICE:"+f.DeviceId);
                return new NationalReadback.Receipt("VENTILATION_FAN",f.DeviceId,
                    fanReadback.ScenarioId,H5050EnergyCarrier.Electricity,
                    H5050EnergyUse.Ventilation,physicalFanKwh[f.EquipmentNodeId],
                    carrier.Annual,carrier.Path);
            }).ToArray();
            var fanPartial=new NationalReadback.Proof(
                "LIVE_FAN_SOURCE_EXACT; OTHER_DEVICES_HOLD",liveFanProof.AnnualHours,
                fanEntries,(r2Generation is null
                    ? (frozenJ5 is {Count:>0}
                        ? new[]{"GENERATION:J5_PREBOUND_H5056_SOURCE_NOT_REDISPATCHED_OR_NATIONALLY_CERTIFIED",
                            "PUMPS:NOT_EXECUTED_ON_J4_SOURCE_PATH",
                            "LIGHTING:NEEDS_EXCLUSIVE_H5059_DEVICE_SOURCE",
                            "AC:NON_FAN_SOURCES_NOT_CERTIFIED"}
                        : sameHourHydronic is not null
                            ? new[]{"HP:HYDRONIC_SAME_HOUR_NOT_NATIONALLY_ADMITTED",
                                "PUMPS:PHYSICAL_HOURLY_SOURCE_NOT_H5056_POSTED",
                                "EMISSION:C4_PHYSICAL_NOT_NATIONAL_COEFFICIENT",
                                "LIGHTING:NEEDS_EXCLUSIVE_H5059_DEVICE_SOURCE",
                                "AC:SOURCE_EXACT_NATIONAL_CLOSURE_UNVERIFIED"}
                        : sameHourPlant is not null
                            ? new[]{"HP:SAME_HOUR_PHYSICAL_SOURCE_NOT_ADMITTED_TO_H5050",
                                "GENERATOR:SAME_HOUR_PHYSICAL_SOURCE_NOT_ADMITTED_TO_H5050",
                                "PUMPS:NO_SOURCE_OWNED_HOURLY_HYDRAULIC_DISPATCH",
                                "LIGHTING:NEEDS_EXCLUSIVE_H5059_DEVICE_SOURCE",
                                "AC:NON_FAN_SOURCES_NOT_CERTIFIED"}
                            : new[]{"HP:NOT_EXECUTED_ON_J4_SOURCE_PATH",
                                "GENERATOR:NOT_EXECUTED_ON_J4_SOURCE_PATH",
                                "PUMPS:NOT_EXECUTED_ON_J4_SOURCE_PATH",
                                "LIGHTING:NEEDS_EXCLUSIVE_H5059_DEVICE_SOURCE",
                                "AC:NON_FAN_SOURCES_NOT_CERTIFIED"})
                    : new[]{"PUMPS:NO_J4_CLOSED_HOURLY_PUMP_SOURCE",
                        "LIGHTING:NEEDS_EXCLUSIVE_H5059_DEVICE_SOURCE",
                        "AC:POST_SOLVE_GENERATION_NOT_HOURLY_COUPLED"}),
                0,0,false,false,false);
            // Reconcile actual generator hours (when executed) against the SAME
            // original H5050 as the physical fans. A failed device source must
            // block before a purported complete national result is returned.
            var generatorReadback=r2Generation is null?fanPartial:
                NationalReadback.VerifyPostCommit(
                    materialization,r2Generation.HeatPumps,r2Generation.Boilers,
                    r2Generation.HpCandidates,r2Generation.BoilerCandidates,
                    downstream.Result.Data.Scenarios);
            var combinedPartial=generatorReadback with
            {
                VerifiedReceipts=generatorReadback.VerifiedReceipts.Concat(fanEntries).ToArray(),
                Holds=generatorReadback.Holds.Concat(fanPartial.Holds).Concat(
                    r2Generation?.Holds ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray(),
                AnnualHours=liveFanProof.AnnualHours,
                Status="WP21-R2-JOINT_FAN_AND_GENERATION_READBACK; AC_HOLD",
                WholeAcCertified=false
            };
            var j4SourceReadback=NationalReadback.VerifyAuxiliariesAndLighting(
                combinedPartial,materialization,model.Systems,null,
                execution.GlobalLightingAcceptedByHour,downstream.Result.Data.Scenarios);
            var unifiedGate=UnifiedNationalTransaction.Verify(
                j4SourceReadback.VerifiedReceipts,j4SourceReadback.Holds,
                downstream.Result.Data.Scenarios);
            var r2DNational=r2DPhysical is null?null:
                NativeNationalAcceptance.Verify(r2DPhysical,r2DLighting!,
                    downstream.Result.Data.Scenarios,liveFanProof.VerifiedFanDevices>0);
            if(r2DNational is not null)
                entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.NativeNationalAdmission,
                    $"Original H5050 source rows: generators {r2DNational.GeneratorDevicesVerified}/"+
                    $"{r2DNational.GeneratorDevicesExpected}, pumps {r2DNational.PumpDevicesVerified}/"+
                    $"{r2DNational.PumpDevicesExpected}, luminaires {r2DNational.LightingDevicesVerified}/"+
                    $"{r2DNational.LightingDevicesExpected}; remaining holds={r2DNational.Holds.Count}; " +
                    "temporary Stage-H monthly demand bridge is not a native AT method; full AC HOLD."));
            entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AtomicDeviceReadback,
                $"Original H5050 post-commit cross-service check: " +
                $"verified receipts={unifiedGate.VerifiedDeviceReceipts}; " +
                $"unique source SHA256={unifiedGate.SourceSha256}; " +
                $"holds={unifiedGate.Holds.Count}; full AC HOLD."));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.NonFanPhysicalSettlementHold,
                $"Fan native receipts={fanEntries.Length}; lighting/auxiliary source readback " +
                $"holds={j4SourceReadback.Holds.Count}; whole H5050 AC remains HOLD."));
            var postedDiagnostics=EawDiagnosticsFactory.Build("Calculate · EN16798-5-1 unified ventilation / H5057 interpretation",entries);
            var posted=MergeBridgeResult(nationalModel,downstream.Result.Data,postedDiagnostics,
                execution.ThermalBalance,controls,avf,downstream.WasCacheHit)
                with { SourceModelFingerprint=model.ValueFingerprint,
                    NativeEn15193LightingByZoneId=execution.En15193LightingHoursByZoneId,
                    NativeEn15193AnnualElectricalKwhByZoneId=execution.En15193AnnualElectricalKwhByZoneId,
                    NativeEn15193CarrierOwner=execution.En15193LightingHoursByZoneId is null?null:"AT_H5059_EXISTING_LEDGER",
                    AcceptedLightingByPreparedHour=execution.GlobalLightingAcceptedByHour,
                    ReadOnlyLightingAnnualElectricityKwhByZoneId=execution.GlobalLightingAnnualElectricalKwhByZoneId,
                    LiveFanSourceProof=liveFanProof,
                    NationalSourceProof=j4SourceReadback,
                    UnifiedDeviceEnergyProof=unifiedGate,
                    NativeNationalPostingProof=r2DNational,
                    PhysicalMonthlyClosure=e1Physical,
                    SameHourGeneratorSourceEvidence= sameHourPlant?.AcceptedHours,
                    SameHourGeneratorSourceAudit=sameHourAudit,
                    SameHourHydronicSourceEvidence=sameHourHydronic?.AcceptedHours,
                    SameHourHydronicSourceAudit=hydronicAudit,
                    // Original Stage-J ISO thermal year is the unique source;
                    // these are non-additive physical post-solve diagnostics.
                    HourlyGeneration=r2Generation?.Dispatch,
                    En15316Part42BivalentPhysical=r2Generation?.HeatPumps,
                    En15316Part4BoilerPhysical=r2Generation?.Boilers };
            return WrapWithTrace(posted,Gh.CalculationStatus.Completed,postedDiagnostics, execution.TraceHandle, model.ValueFingerprint);
        }
        if(nativeVentilationLinks.Length>0)
        {
            if(closedLoop is null)
                throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: national fan links require executed causal Stage J2 hours");
            var isoCalendar=materialization.InputsByZoneId.Values.First().Boundary.MonthIndexOneBased
                ?? throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: no source-owned ISO calendar");
            if(!materialization.InputsByZoneId.Values.All(x=>
                x.Boundary.MonthIndexOneBased is { } months && months.SequenceEqual(isoCalendar)))
                throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: zone calendars differ");
            var sourceTransaction=NativeNationalPostingBridge.Build(model,closedLoop,isoCalendar);
            var nationalModel=model with
            {
                NativeJ3AhuElectricalPostings=new[]{sourceTransaction},
                ValueFingerprint=EawFingerprint.Of(new
                {
                    model.ValueFingerprint,
                    FingerprintNationalAhuPosting=sourceTransaction,
                    SourceCalendar=isoCalendar.ToArray()
                })
            };
            var nationalBridge=HourlyAtMonthlyBridgeRuntime.Materialize(
                nationalModel,execution.ThermalBalance);
            entries.AddRange(nationalBridge.Diagnostics);
            if(!nationalBridge.IsReady||nationalBridge.AtSystemsModel is null)
                throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: national system bridge is not source-ready: "+
                    string.Join("; ",nationalBridge.Diagnostics.Select(x=>x.Message)));
            // Current Stage J3 posting is for one physically closed national
            // assessment partition. Mapping AHU device electricity into multiple
            // independently materialized partition ledgers would risk double counting.
            if(nationalBridge.AtSystemsModel.RegulatoryPartitions.Count!=1)
                throw new InvalidOperationException(
                    "STAGEJ3-H5050-POSTING-HOLD: multiple national regulatory partitions; native device posting cannot be projected safely without partition-owned evidence");
            var downstream=AustrianEnergyAssessmentCoordinator.ExecuteComplete(nationalBridge.AtSystemsModel,cancellationToken);
            if(downstream.Result.Data is null || downstream.Status==Gh.CalculationStatus.Failed)
                throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: source-aware original H5050 materialization failed: "+
                    string.Join("; ",downstream.Diagnostics.Entries.Select(x=>x.Message)));
            entries.AddRange(downstream.Diagnostics.Entries.Select(x=>x with {Code="STAGEJ3/"+x.Code}));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AirNetworkH5050AtomicPostingExecuted,
                "Stage J3 device electricity committed inside ORIGINAL H5050 materializer; H5050 native indicators recalculated. " +
                "Hourly-to-AT monthly bridge remains NONCERTIFYING; coil/generator latent closure is independent."));
            var postedDiagnostics=EawDiagnosticsFactory.Build("Calculate · Stage J3 physical AHU → canonical H5050",entries);
            var posted=MergeBridgeResult(nationalModel,downstream.Result.Data,postedDiagnostics,
                execution.ThermalBalance,controls,avf,downstream.WasCacheHit)
                with { SourceModelFingerprint=model.ValueFingerprint,
                    AcceptedLightingByPreparedHour=execution.GlobalLightingAcceptedByHour,
                    ReadOnlyLightingAnnualElectricityKwhByZoneId=execution.GlobalLightingAnnualElectricalKwhByZoneId,
                    SameHourGeneratorSourceEvidence=sameHourPlant?.AcceptedHours,
                    SameHourGeneratorSourceAudit=sameHourAudit,
                    PhysicalMonthlyClosure=e1Physical,
                    SameHourHydronicSourceEvidence=sameHourHydronic?.AcceptedHours,
                    SameHourHydronicSourceAudit=hydronicAudit };
            return WrapWithTrace(posted,Gh.CalculationStatus.Completed,postedDiagnostics, execution.TraceHandle, model.ValueFingerprint);
        }
        entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AirNetworkNationalSettlementHold,
            closedLoop is null
                ? "Thermal-only preview: AHU heating/cooling/humidification, native causal CO2 control and national H5057/H5050 device ownership remain HOLD. No national final-energy result has been issued."
                : "Stage J.2 physical AHU and CO2/moisture loops are source-backed; canonical device-level H5057/H5050 final-energy posting is HOLD. No national final-energy result has been issued."));
        var diagnostics=EawDiagnosticsFactory.Build("Calculate · Stage J pressure + ISO 52016 thermal preview",entries);
        var data=CreateData(model,"Completed",true,diagnostics,execution.ThermalBalance,
            controls,avf,profile,closedLoop is null
                ? "Executed native shared air-network mechanical flows inside ISO 52016; no AHU conditioning or final-energy certification."
                : "Executed Stage J.2 physically coupled AHU supply and causal CO2/moisture transport with ISO 52016; national final-energy certification HOLD.");
        data=data with {NativeEn15193LightingByZoneId=execution.En15193LightingHoursByZoneId,
            NativeEn15193AnnualElectricalKwhByZoneId=execution.En15193AnnualElectricalKwhByZoneId,
            NativeEn15193CarrierOwner=execution.En15193LightingHoursByZoneId is null?null:"AT_H5059_EXISTING_LEDGER",
            AcceptedLightingByPreparedHour=execution.GlobalLightingAcceptedByHour,
            ReadOnlyLightingAnnualElectricityKwhByZoneId=execution.GlobalLightingAnnualElectricalKwhByZoneId,
            PhysicalCoolingHours=usePassiveAhuCoupling?sameHourPlant!.AcceptedCooling:null,
            SharedPhysicalCoolingHours=usePassiveAhuCoupling&&sameHourPlant!.AcceptedSharedCooling.Count>0?sameHourPlant.AcceptedSharedCooling:null,
            PhysicalAhuHours=usePassiveAhuCoupling?closedLoop!.Completed:null,
            PhysicalAirflowHours=passiveAhuAirflow,
            PhysicalDhwServiceReceipt=model.Systems?.PhysicalAhuDhwConnections is not null && model.PhysicalDhwService is {} dhwService?DhwOwnership.HourlyShared(dhwService,sameHourPlant!.AcceptedHours,baseInput.InitializationHours):null,
            IsComplete=!usePassiveAhuCoupling&&data.IsComplete,
            GroupPhysicalDeviceMonths=groupMonths,
            SameHourGeneratorSourceEvidence=sameHourPlant?.AcceptedHours,
            SameHourGeneratorSourceAudit=sameHourAudit,
            PhysicalMonthlyClosure=e1Physical,
                    SameHourHydronicSourceEvidence=sameHourHydronic?.AcceptedHours,
                    SameHourHydronicSourceAudit=hydronicAudit};
        return WrapWithTrace(data,Gh.CalculationStatus.Completed,diagnostics, execution.TraceHandle);
    }

    /// <summary>
    /// P3: true canonical MONTHLY demand route for SIA operating profiles. The source schedule
    /// is integrated into 12 monthly input records BEFORE the monthly ISO 52016 gain/loss
    /// method executes. This method never calls an ISO 52016 hourly thermal solver.
    /// Unclosed source operations HOLD; it never substitutes hourly-aggregated results.
    /// </summary>
    public static EnergyAssessmentExecution ExecuteSiaCanonicalMonthly(
        EawModel model,EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,CancellationToken cancellationToken=default)
    {
        const string profileId=Sia2024CanonicalMonthlyThermalSolver.ProfileId;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            RejectNativeAirNetworkOutsideHourly(model,"SIA2024 canonical MONTHLY");
            if(incidentSolarField is not null)
                throw new InvalidOperationException("P3-MONTHLY-HOLD: external raytracing has no source-verified monthly surface aggregation for the new SIA monthly route.");
            var atMonthly=model.SiaAtNormativeMonthly;
            var resolved=model.ResolvedEpbModel;
            if(atMonthly is null && resolved is null)
                throw new InvalidOperationException("P3-MONTHLY-HOLD: SIA monthly building context is missing (expected EPW or AT_NORMATIVE SITE monthly source).");
            if(atMonthly is not null && !atMonthly.MonthlyAtBridgeReady ||
               atMonthly is null && (resolved is null || !resolved.MonthlyAtBridgeReady ||
                 resolved.OperatingContextByZoneId.Count!=resolved.BuildingModel.Zones.Count))
                throw new InvalidOperationException("P3-MONTHLY-HOLD: monthly building geometry, climate, ground or SIA operating ownership is incomplete.");
            if(HasAtMonthlyUseOwnership(model))
                throw new InvalidOperationException("P3-MONTHLY-HOLD: SIA monthly route cannot replace an AT B8110 monthly use owner.");
            cancellationToken.ThrowIfCancellationRequested();
            HourlyAtMonthlyBridgeRuntime.MonthlyClimateAggregation? monthlyClimate=null;
            IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> monthlyUse;
            using(var scope=EpbExecutionProfiler.Measure("SIA.CanonicalMonthlyOperatingInputs"))
            {
                if(atMonthly is not null)
                    monthlyUse=Sia2024CanonicalMonthlyOperatingAdapter.MaterializeFromAtNormative(atMonthly);
                else
                {
                    using(var climateScope=EpbExecutionProfiler.Measure("SIA.MonthlyClimateAggregation"))
                        monthlyClimate=HourlyAtMonthlyBridgeRuntime.AggregateMonthlyClimate(resolved!.Climate);
                    monthlyUse=Sia2024CanonicalMonthlyOperatingAdapter.Materialize(resolved!,monthlyClimate.MonthBySample,monthlyClimate.SampleDurationsHours);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            // P3: use the SAME source-defined permanent-shading monthly factors as the
            // AT bridge; never interpret retained physical geometry as an unshaded opening.
            // The resolver re-materializes parametric obstructions and fails closed for
            // arbitrary geometry without an authoritative factor pair.
            var sourceShading=new Dictionary<string,(double HeatingFactor,double CoolingFactor)>(StringComparer.Ordinal);
            var rematerializedCount=0;
            using(var scope=EpbExecutionProfiler.Measure("SIA.MonthlyFixedShadingResolution"))
            {
                var building=atMonthly?.BuildingModel ?? resolved!.BuildingModel;
                var construction=atMonthly?.ConstructionContext ?? resolved!.ConstructionContext;
                foreach(var opening in building.Openings.Where(x=>x.AreaM2>1e-9))
                {
                    var ov=construction.WindowOverride(opening.OpeningId);
                    var factors=FixedShadingMonthlyRuntime.Resolve(building,opening,ov);
                    if(factors.ReMaterialized)rematerializedCount++;
                    sourceShading.Add(opening.OpeningId,(factors.HeatingFactor,factors.CoolingFactor));
                }
            }
            EpbThermalBalanceResult thermal;
            using(var scope=EpbExecutionProfiler.Measure("SIA.NativeMonthlyThermalBalance"))
                thermal=atMonthly is not null
                    ? Sia2024CanonicalMonthlyThermalSolver.Calculate(atMonthly,monthlyUse,sourceShading)
                    : Sia2024CanonicalMonthlyThermalSolver.Calculate(resolved!,monthlyUse,
                        monthlyClimate!.OutdoorTemperatureCelsius,monthlyClimate.MonthBySample,monthlyClimate.SampleDurationsHours,
                        sourceShading);
            var entries=new List<EawDiagnosticEntry>
            {
                EawDiagnosticsFactory.Info("EAW-P3-SIA-MONTHLY-100",
                    $"SIA operating profile was integrated into {monthlyUse.Count*12} canonical zone-month inputs and calculated by the ISO 52016 MONTHLY balance method. NO hourly thermal solver or hourly demand aggregation was executed."),
                EawDiagnosticsFactory.Info(DiagnosticCodes.CalculationClimateOwnership,
                    atMonthly is not null
                        ? "AT_NORMATIVE SITE: 12 source-defined monthly temperatures + B 8110-5 orientation-specific monthly irradiation; REFERENCE retained for separate comparison. SIA source DaysPerWeek stationary-week weighting, 365-day month lengths; no EPW and no national B8110 usage-profile substitution."
                        : "EPW: measured/source-owned hourly weather chronology used for SIA schedule integration and monthly solar aggregation."),
                EawDiagnosticsFactory.Info("EAW-P3-SIA-SHADING-101",
                    $"Monthly permanent-shading source resolved for {sourceShading.Count} physical opening(s), including {rematerializedCount} reconstructed parametric geometry factor pair(s); movable protection uses its separately authored MONTHLY AUTOMATIC/MANUAL/NONE mode and B 8110 Table 18 reference activation (not hourly control hysteresis)."),
                EawDiagnosticsFactory.Warning("EAW-P3-SIA-MONTHLY-NONCERT",
                    "NON-AT monthly research method. National SIA monthly-method approval and H5056/H5057/H5058/H5050 final-energy routing are not asserted. Dynamic-control features not representable in MONTHLY fail closed."),
            };
            entries.AddRange(thermal.Diagnostics.Select(x=>EawDiagnosticsFactory.Info("EAW-P3-METHOD",x)));
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · SIA2024 canonical MONTHLY",entries);
            var data=CreateData(model,"Completed",true,diagnostics,thermal,null,null,profileId,
                "True twelve-step monthly useful-energy calculation from SIA operating inputs with " +
                (atMonthly is null?"EPW monthly climate aggregation":"AT_NORMATIVE SITE monthly climate")+
                "; no hourly thermal simulation, no national final-energy claim.");
            EawHourlyTraceHandle? trace=null;
            if(traceSettings is {Enabled:true})
            {
                var prepared=PrepareTraceSettings(model,resolved,traceSettings,
                    EawValidationTraceTemporalBasis.Monthly,"ISO52016_MONTHLY_SIA",
                    thermal.MethodOwner,profileId,data.CalculationFingerprint);
                using var session=EawHourlyTraceSession.Start(prepared,13);
                if(session is not null)
                {
                    EawValidationTraceProjection.RecordMonthlyThermalBalance(session,thermal);
                    trace=session.FinalizeTrace(0,12);
                    AttachSystemTraceEvidence(trace,data,false);
                }
            }
            return WrapWithTrace(data,Gh.CalculationStatus.Completed,diagnostics, trace);
        }
        catch(OperationCanceledException)
        {
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · SIA2024 canonical MONTHLY",
                new[]{EawDiagnosticsFactory.Warning("EAW-P3-SIA-CANCEL","The monthly calculation was cancelled.")});
            return Wrap(CreateData(model,"Cancelled",false,diagnostics,null,null,null,profileId),Gh.CalculationStatus.Cancelled,diagnostics);
        }
        catch(Exception ex)
        {
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · SIA2024 canonical MONTHLY",BuildExceptionDiagnostics(ex));
            return Wrap(CreateData(model,"Failed",false,diagnostics,null,null,null,profileId),Gh.CalculationStatus.Failed,diagnostics);
        }
    }

    public static EnergyAssessmentExecution ExecuteHourlyAggregatedMonthly(
        EawModel model,
        EawIncidentSolarField? incidentSolarField = null,
        CancellationToken cancellationToken = default) =>
        ExecuteHourlyAggregatedMonthly(model,incidentSolarField,null,cancellationToken);

    public static EnergyAssessmentExecution ExecuteHourlyAggregatedMonthly(
        EawModel model,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default)
    {
        const string profileId = "M2-ISO52016-HOURLY-TO-CALENDAR-MONTH-NONAT-v1";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            RejectNativeAirNetworkOutsideHourly(model,"hourly-aggregated MONTHLY");
            var resolved=model.ResolvedEpbModel ?? throw new InvalidOperationException("MONTHLY + hourly operating profile requires a resolved HOURLY_EPW model payload.");
            if(!resolved.IsResolved) throw new InvalidOperationException("EPB Model is not resolved: "+string.Join("; ",resolved.Diagnostics.Where(x=>x.StartsWith("ERROR:",StringComparison.Ordinal))));
            if(HasAtMonthlyUseOwnership(model)) throw new InvalidOperationException("Hourly-aggregated MONTHLY is reserved for non-AT operating-profile ownership; use the native AT monthly bridge for B8110 profiles.");
            var perfStart=Stopwatch.GetTimestamp();
            using var preparationScope=EpbExecutionProfiler.Measure("Hourly.Materialization");
            var materialization=EawIso52016HourlyMaterializer.Materialize(resolved,incidentSolarField);
            preparationScope.Dispose();
            var perfPrepared=Stopwatch.GetTimestamp();
            if(!materialization.IsReady) throw new InvalidOperationException("ISO 52016 hourly materialization is not ready: "+string.Join("; ",materialization.Diagnostics));
            var preparedTrace=PrepareTraceSettings(
                model,resolved,traceSettings,
                EawValidationTraceTemporalBasis.HourlyWithMonthlyProjection,
                "ISO52016_HOURLY_TO_CALENDAR_MONTH",
                "EN ISO 52016-1 hourly solver + calendar-month reporting projection",
                profileId);
            using var solveScope=EpbExecutionProfiler.Measure("Hourly.ThermalExecution");
            var hourlyExecution=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,"ISO52016",null,null,preparedTrace);
            solveScope.Dispose();
            var perfSolved=Stopwatch.GetTimestamp();
            var hourly=hourlyExecution.ThermalBalance;var traceHandle=hourlyExecution.TraceHandle;
            var en2Hourly=En15316Part2HourlyRuntime.TryFromCalculate(model,materialization,hourly,false);
            cancellationToken.ThrowIfCancellationRequested();
            var monthly=ProjectToCalendarMonthly(hourly,profileId);
            if(traceHandle is not null && preparedTrace is not null)
                traceHandle=EawHourlyTraceSession.Augment(traceHandle,EawValidationTraceProjection.BuildMonthlyThermalBalanceRecords(monthly),preparedTrace);
            var entries=new List<EawDiagnosticEntry>();
            entries.Add(EawDiagnosticsFactory.Info("EAW-PERF-SIA-MONTHLY", $"Monthly/EPW performance: materialize={Stopwatch.GetElapsedTime(perfStart,perfPrepared).TotalMilliseconds:0.##} ms; thermal-solver={Stopwatch.GetElapsedTime(perfPrepared,perfSolved).TotalMilliseconds:0.##} ms; downstream-to-diagnostics={Stopwatch.GetElapsedTime(perfSolved).TotalMilliseconds:0.##} ms; total-to-diagnostics={Stopwatch.GetElapsedTime(perfStart).TotalMilliseconds:0.##} ms."));
            entries.AddRange(resolved.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(materialization.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(hourly.Diagnostics.Select(ToDiagnostic));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.NonAustrianMonthlyHourlyAggregation,"MONTHLY result was obtained by executing ISO 52016 hourly with the connected EPW climate and hourly Operating Profile, then exposing calendar-month sums. This is not an AT2025/B8110 monthly certificate."));
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeNonAustrianHold,"H5056/H5057/H5058/H5059/H5050 are not executed for this non-AT monthly aggregation because no B8110 usage profile is owned by the zone(s)."));
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · ISO 52016 hourly → calendar-month aggregation",entries);
            var data=CreateData(model,"Completed",true,diagnostics,monthly,null,null,profileId,"ISO 52016 hourly thermal balance aggregated to calendar months for non-AT hourly operating-profile ownership; no national AT final-energy bridge.");
            data=data with {HourlyEn15316Part2=en2Hourly};
            data=data with {MonthlyEn15316Part2Heating=En15316Part2MonthlyHeatingRuntime.TryFromCalculate(model,monthly)};
            if(traceHandle is not null)AttachSystemTraceEvidence(traceHandle,data,false);
            return WrapWithTrace(data,Gh.CalculationStatus.Completed,diagnostics, traceHandle);
        }
        catch(OperationCanceledException)
        {
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · monthly aggregation",new[]{EawDiagnosticsFactory.Warning(DiagnosticCodes.CalculationCancelled,"Monthly aggregation calculation was cancelled.")});
            return Wrap(CreateData(model,"Cancelled",false,diagnostics,null,null,null,profileId),Gh.CalculationStatus.Cancelled,diagnostics);
        }
        catch(Exception ex)
        {
            var diagnostics=EawDiagnosticsFactory.Build("Calculate · monthly aggregation",BuildExceptionDiagnostics(ex));
            return Wrap(CreateData(model,"Failed",false,diagnostics,null,null,null,profileId),Gh.CalculationStatus.Failed,diagnostics);
        }
    }

    public static Task<EnergyAssessmentExecution> ExecuteHourlyAggregatedMonthlyAsync(
        EawModel model,
        EawIncidentSolarField? incidentSolarField = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(()=>ExecuteHourlyAggregatedMonthly(model,incidentSolarField,cancellationToken),cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteHourlyAggregatedMonthlyAsync(
        EawModel model,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default) =>
        Task.Run(()=>ExecuteHourlyAggregatedMonthly(model,incidentSolarField,traceSettings,cancellationToken),cancellationToken);

    private static EpbThermalBalanceResult ProjectToCalendarMonthly(EpbThermalBalanceResult hourly,string profileId)
    {
        var zones=hourly.Zones.Select(z=>z with { Hourly=null }).ToArray();
        var projected=hourly with
        {
            ProfileId=profileId,
            Method=EpbThermalBalanceMethod.Monthly,
            TimeBasis="Calendar-month sums from ISO 52016 hourly EPW execution",
            MethodOwner="ISO 52016-1 hourly solver; calendar-month reporting projection",
            Zones=zones,
            Diagnostics=hourly.Diagnostics.Concat(new[]{"NONAT_MONTHLY_PROJECTION=ISO52016_HOURLY_CALENDAR_MONTH_SUMS","AT_B8110_CERTIFICATION=NOT_CLAIMED"}).ToArray(),
        };
        projected.Validate();
        return projected;
    }

    private static EawHourlyTraceSettings? PrepareTraceSettings(
        EawModel model,
        EawResolvedEpbModel? resolved,
        EawHourlyTraceSettings? settings,
        EawValidationTraceTemporalBasis temporalBasis=EawValidationTraceTemporalBasis.Hourly,
        string calculationMethod="ISO52016_HOURLY",
        string methodOwner="EN ISO 52016-1 hourly thermal-balance solver",
        string calculationProfileId=CalculationProfileId,
        string? exactCalculationFingerprint=null)
    {
        if(settings is null||!settings.Enabled)return settings;
        settings.Validate();
        var calculationFingerprint=string.IsNullOrWhiteSpace(settings.CalculationFingerprint)
            ? (!string.IsNullOrWhiteSpace(exactCalculationFingerprint)
                ? exactCalculationFingerprint
                : EawFingerprint.Of(new{model.ValueFingerprint,trace_mode=settings.Mode.ToString(),trace_storage=settings.StorageMode.ToString(),calculationProfileId,calculationMethod,temporalBasis}))
            : settings.CalculationFingerprint;
        var climateFingerprint=string.IsNullOrWhiteSpace(settings.ClimateFingerprint)
            ? resolved is not null
                ? EawExternalSolarIrradianceImporter.ClimateFingerprint(resolved.Climate)
                : model.ClimateContext is not null
                    ? EawFingerprint.Of(model.ClimateContext)
                    : EawFingerprint.Of(new{model.ClimateBasis,model.AuthoringRoute})
            : settings.ClimateFingerprint;
        return settings with
        {
            Release=string.IsNullOrWhiteSpace(settings.Release)?HourlyTraceRelease:settings.Release,
            ModelFingerprint=string.IsNullOrWhiteSpace(settings.ModelFingerprint)?model.ValueFingerprint:settings.ModelFingerprint,
            ClimateFingerprint=climateFingerprint,
            CalculationFingerprint=calculationFingerprint,
            TemporalBasis=temporalBasis,
            CalculationMethod=calculationMethod,
            MethodOwner=methodOwner,
        };
    }

    /// <summary>
    /// Executes the native MONTHLY route and, when requested, projects the exact monthly calculation state into
    /// the shared validation-trace transport. This does not run or synthesize an hourly model.
    /// </summary>
    public static EnergyAssessmentExecution ExecuteNativeMonthly(
        EawModel model,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken=default)
    {
        if(AhuSourceRegistry.Present(model.Systems?.PhysicalProfileSources))
        {
            if(model.AuthoringRoute!="AT_NORMATIVE"||model.CoreProject is null||model.PhysicalResearchOnly||
                model.NativeIso7730Coupling is not null||model.NativeEn15193Lighting is not null||model.RegulatoryPartitions.Count>1)
                AhuSourceRegistry.RequireExecutionReady(model.Systems?.PhysicalProfileSources);
            AhuSourceRegistry.RequireNativeMonthlyComponentInputs(model.Systems!,
                model.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph,
                model.CoreProject!.UseZones.Select(z=>z.Id.Value).ToArray());
            FanCoilAuthoring.RequireExecutionReady(model.Systems);
        }
        else RejectNativeAirNetworkOutsideHourly(model,"AT2025 native MONTHLY");
        CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
        using var nativeScope=EpbExecutionProfiler.Measure("Native.MonthlySystemCalculation");
        var execution=EnergyAssessmentWorker.Execute(model,cancellationToken,allowInstalledMigration:true);
        nativeScope.Dispose();
        if(execution.ReferenceCompatible is null && execution.Result.Data is { ThermalBalance: { Method:EpbThermalBalanceMethod.Monthly } monthlyBase } nativeData)
        {
            var en2=En15316Part2MonthlyHeatingRuntime.TryFromCalculate(model,monthlyBase);
            if(en2 is not null)
                execution=execution with { Result=execution.Result with {Data=nativeData with {MonthlyEn15316Part2Heating=en2}} };
        }
        execution=DhwOwnership.AttachMonthly(model,execution);
        return AttachNativeMonthlyTrace(model,traceSettings,execution);
    }

    private static EnergyAssessmentExecution AttachNativeMonthlyTrace(EawModel model,EawHourlyTraceSettings? traceSettings,EnergyAssessmentExecution execution)
    {
        if(traceSettings is null || !traceSettings.Enabled || execution.Result.Data is not { } data || data.ThermalBalance is not { } thermal)
            return execution;
        if(thermal.Method!=EpbThermalBalanceMethod.Monthly)
            throw new InvalidOperationException($"Native MONTHLY validation trace expected a monthly thermal result but received {thermal.Method}.");

        var prepared=PrepareTraceSettings(
            model,model.ResolvedEpbModel,traceSettings,
            EawValidationTraceTemporalBasis.Monthly,
            "AT2025_NATIVE_MONTHLY",
            string.IsNullOrWhiteSpace(thermal.MethodOwner)?"AT2025 native monthly demand method":thermal.MethodOwner,
            data.CalculationProfileId,
            data.CalculationFingerprint);
        using var session=EawHourlyTraceSession.Start(prepared,13);
        if(session is null)return execution;
        EawValidationTraceProjection.RecordMonthlyThermalBalance(session,thermal);
        RecordMonthlyPhysicalAnalysis(session,data);
        var handle=session.FinalizeTrace(0,12);
        AttachSystemTraceEvidence(handle,data,true);
        return execution with { HourlyTrace = handle is null || execution.Result.Data is null
            ? handle : EawHourlyTraceSession.BindToResult(handle, execution.Result.Data.CalculationFingerprint,
                model.ValueFingerprint) };
    }

    public static Task<EnergyAssessmentExecution> ExecuteNativeMonthlyAsync(
        EawModel model,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken=default) =>
        Task.Run(()=>ExecuteNativeMonthly(model,traceSettings,cancellationToken),cancellationToken);

    private static void RecordMonthlyPhysicalAnalysis(EawHourlyTraceSession session,EawCalculationResultData data)
    {
        var physical=data.PhysicalAnalysis;
        if(physical is null)return;
        foreach(var zone in physical.Zones.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            for(var month=1;month<=12;month++)
            {
                var i=month-1;var stamp=EawValidationTraceProjection.CanonicalMonthTimestamp(month);var label=$"Month {month:00}";
                void N(string quantity,IReadOnlyList<double> values,string unit="kWh")
                {
                    if(i<values.Count)session.Record(i,stamp,"monthly_physics",quantity,EawHourlyTraceScope.Zone,zone.ZoneId,string.Empty,values[i],unit,periodLabel:label);
                }
                N("heating_demand_kwh",zone.HeatingDemand);N("cooling_demand_kwh",zone.CoolingDemand);
                N("internal_gains_heating_kwh",zone.InternalGainsHeating);N("internal_gains_cooling_kwh",zone.InternalGainsCooling);
                N("solar_gains_heating_kwh",zone.SolarGainsHeating);N("solar_gains_cooling_kwh",zone.SolarGainsCooling);
                N("total_gains_heating_kwh",zone.TotalGainsHeating);N("total_gains_cooling_kwh",zone.TotalGainsCooling);
                N("eta_heating",zone.UtilizationFactorHeating,"1");N("eta_cooling",zone.UtilizationFactorCooling,"1");
                N("cooling_correction",zone.CoolingCorrectionFactor,"1");
                N("wall_transmission_heating_kwh",zone.WallTransmissionHeating);N("roof_transmission_heating_kwh",zone.RoofTransmissionHeating);
                N("ground_transmission_heating_kwh",zone.GroundTransmissionHeating);N("floor_transmission_heating_kwh",zone.ExteriorFloorTransmissionHeating);
                N("window_transmission_heating_kwh",zone.TransparentTransmissionHeating);N("other_opaque_transmission_heating_kwh",zone.OtherOpaqueTransmissionHeating);
                N("thermal_bridge_transmission_heating_kwh",zone.ThermalBridgeTransmissionHeating);N("ventilation_transmission_heating_kwh",zone.VentilationTransmissionHeating);N("infiltration_transmission_heating_kwh",zone.InfiltrationTransmissionHeating);
                N("wall_transmission_cooling_kwh",zone.WallTransmissionCooling);N("roof_transmission_cooling_kwh",zone.RoofTransmissionCooling);
                N("ground_transmission_cooling_kwh",zone.GroundTransmissionCooling);N("floor_transmission_cooling_kwh",zone.ExteriorFloorTransmissionCooling);
                N("window_transmission_cooling_kwh",zone.TransparentTransmissionCooling);N("other_opaque_transmission_cooling_kwh",zone.OtherOpaqueTransmissionCooling);
                N("thermal_bridge_transmission_cooling_kwh",zone.ThermalBridgeTransmissionCooling);N("ventilation_transmission_cooling_kwh",zone.VentilationTransmissionCooling);N("infiltration_transmission_cooling_kwh",zone.InfiltrationTransmissionCooling);
            }
        }
        foreach(var surface in physical.Surfaces.OrderBy(x=>x.SurfaceElementId,StringComparer.Ordinal))
        {
            for(var month=1;month<=12;month++)
            {
                var i=month-1;var stamp=EawValidationTraceProjection.CanonicalMonthTimestamp(month);var label=$"Month {month:00}";
                void N(string quantity,IReadOnlyList<double> values)
                {
                    if(i<values.Count)session.Record(i,stamp,"monthly_physics",quantity,EawHourlyTraceScope.Surface,surface.ZoneId,surface.SurfaceElementId,values[i],"kWh",periodLabel:label);
                }
                N("surface_transmission_heating_kwh",surface.TransmissionHeating);N("surface_transmission_cooling_kwh",surface.TransmissionCooling);
                N("surface_solar_heating_kwh",surface.SolarGainsHeating);N("surface_solar_cooling_kwh",surface.SolarGainsCooling);
            }
        }
        session.RecordText(12,new DateTimeOffset(2001,12,31,23,0,0,TimeSpan.Zero),"method","physical_split_method",EawHourlyTraceScope.Global,string.Empty,string.Empty,physical.TransmissionSplitMethod,periodLabel:"Annual");
    }

    private static void AttachSystemTraceEvidence(EawHourlyTraceHandle handle,EawCalculationResultData data,bool atSystemLayerExecuted)
    {
        if(string.IsNullOrWhiteSpace(handle.StorageLocation)||!Directory.Exists(handle.StorageLocation))return;
        var root=Path.Combine(handle.StorageLocation,"system");Directory.CreateDirectory(root);
        var metadata=new
        {
            data.Release,data.ModelFingerprint,data.CalculationFingerprint,data.Status,data.IsComplete,data.CalculationProfileId,
            national_system_layer=atSystemLayerExecuted?"AT_H505x_MONTHLY":"NOT_APPLICABLE_OR_NOT_EXECUTED",
            temporal_authority=atSystemLayerExecuted?"MONTHLY_FINAL_ENERGY":"HOURLY_THERMAL_NEED_ONLY",
            fabricated_hourly_final_energy=false,
        };
        File.WriteAllText(Path.Combine(root,"result-metadata.json"),JsonSerializer.Serialize(metadata,new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
        if(!atSystemLayerExecuted)
        {
            File.WriteAllText(Path.Combine(root,"monthly-final-energy-not-applicable.txt"),"No Austrian H5056/H5058/H5050 monthly system/final-energy layer was executed for this result. No hourly final energy has been fabricated.\n",new UTF8Encoding(false));
            return;
        }

        var metrics=new StringBuilder("scenario_id,metric_id,month,value,unit\n");
        var ledger=new StringBuilder("scenario_id,path,carrier,use,is_export,source_id,month,value\n");
        var requirements=new StringBuilder("scenario_id,measure,path,allowable_hwb,allowable_external_cooling,allowable_eeb,allowable_peb,heating_ok,external_cooling_ok,final_energy_ok,primary_energy_ok,compliant,source,partition_id\n");
        foreach(var scenario in data.Scenarios.OrderBy(x=>x.ScenarioId,StringComparer.Ordinal))
        {
            foreach(var metric in scenario.Metrics.Values.OrderBy(x=>x.MetricId,StringComparer.Ordinal))
                for(var i=0;i<metric.Values.Count;i++)metrics.AppendLine(string.Join(',',Csv(scenario.ScenarioId),Csv(metric.MetricId),(i+1).ToString(CultureInfo.InvariantCulture),metric.Values[i].ToString("R",CultureInfo.InvariantCulture),Csv(metric.Unit)));
            foreach(var row in scenario.CarrierLedger.OrderBy(x=>x.Path,StringComparer.Ordinal).ThenBy(x=>x.SourceId,StringComparer.Ordinal))
                for(var i=0;i<row.Values.Count;i++)ledger.AppendLine(string.Join(',',Csv(scenario.ScenarioId),Csv(row.Path),Csv(row.Carrier.ToString()),Csv(row.Use.ToString()),row.IsExport?"true":"false",Csv(row.SourceId),(i+1).ToString(CultureInfo.InvariantCulture),row.Values[i].ToString("R",CultureInfo.InvariantCulture)));
            foreach(var r in scenario.RequirementChecks)
                requirements.AppendLine(string.Join(',',Csv(scenario.ScenarioId),Csv(r.Measure.ToString()),Csv(r.Path.ToString()),r.AllowableHwb.ToString("R",CultureInfo.InvariantCulture),r.AllowableExternalCooling.ToString("R",CultureInfo.InvariantCulture),r.AllowableEeb.ToString("R",CultureInfo.InvariantCulture),r.AllowablePeb.ToString("R",CultureInfo.InvariantCulture),Bool(r.HeatingCompliant),Bool(r.ExternalCoolingCompliant),Bool(r.FinalEnergyCompliant),Bool(r.PrimaryEnergyCompliant),Bool(r.IsCompliant),Csv(r.Source),Csv(r.RegulatoryPartitionId??string.Empty)));
        }
        File.WriteAllText(Path.Combine(root,"monthly-metrics.csv"),metrics.ToString(),new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(root,"carrier-ledger.csv"),ledger.ToString(),new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(root,"requirements.csv"),requirements.ToString(),new UTF8Encoding(false));

        static string Csv(string value)=>'"'+(value??string.Empty).Replace("\"","\"\"")+'"';
        static string Bool(bool value)=>value?"true":"false";
    }

    private static bool HasAtMonthlyUseOwnership(EawModel model)
    {
        var resolved=model.ResolvedEpbModel;
        return resolved is not null && resolved.BuildingModel.Zones.Count>0 && resolved.BuildingModel.Zones.All(z=>
            resolved.UseByZoneId.TryGetValue(z.ZoneId,out var use) && use.Profile is not null);
    }

    public static EnergyAssessmentExecution ExecuteLegacyIso13790(
        EawModel model,
        EawIncidentSolarField? incidentSolarField = null,
        CancellationToken cancellationToken = default)
        => ExecuteLegacyIso13790(model,incidentSolarField,null,cancellationToken);

    public static EnergyAssessmentExecution ExecuteLegacyIso13790(
        EawModel model,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            RejectNativeAirNetworkOutsideHourly(model,"legacy ISO13790");
            var resolved = model.ResolvedEpbModel ?? throw new InvalidOperationException("ISO 13790 hourly selection requires the resolved HOURLY_EPW model payload.");
            if (!resolved.IsResolved)
                throw new InvalidOperationException("EPB Model is not resolved: " + string.Join("; ", resolved.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal))));
            var perfStart=Stopwatch.GetTimestamp();
            using var preparationScope=EpbExecutionProfiler.Measure("Hourly.Materialization");
            var materialization = EawIso52016HourlyMaterializer.Materialize(resolved, incidentSolarField);
            preparationScope.Dispose();
            var perfPrepared=Stopwatch.GetTimestamp();
            if (!materialization.IsReady)
                throw new InvalidOperationException("Common EAW hourly materialization is not ready: " + string.Join("; ", materialization.Diagnostics));
            cancellationToken.ThrowIfCancellationRequested();
            var preparedTrace=PrepareTraceSettings(
                model,resolved,traceSettings,
                EawValidationTraceTemporalBasis.LegacyIso13790Hourly,
                "ISO13790_ANNEX_C_5R1C",
                "ISO 13790:2008 Annex C simple-hourly 5R1C (superseded legacy validation reference)",
                Iso13790LegacyRuntime.ProfileId);
            using var solveScope=EpbExecutionProfiler.Measure("Hourly.ThermalExecution");
            var legacyExecution = Iso13790LegacyRuntime.ExecuteWithTrace(materialization,preparedTrace);
            solveScope.Dispose();
            var perfSolved=Stopwatch.GetTimestamp();
            var thermal = legacyExecution.ThermalBalance;
            var traceHandle=legacyExecution.TraceHandle;
            var entries = new List<EawDiagnosticEntry>();
            entries.Add(EawDiagnosticsFactory.Info("EAW-PERF-13790", $"Monthly/EPW performance: materialize={Stopwatch.GetElapsedTime(perfStart,perfPrepared).TotalMilliseconds:0.##} ms; thermal-solver={Stopwatch.GetElapsedTime(perfPrepared,perfSolved).TotalMilliseconds:0.##} ms; downstream-to-diagnostics={Stopwatch.GetElapsedTime(perfSolved).TotalMilliseconds:0.##} ms; total-to-diagnostics={Stopwatch.GetElapsedTime(perfStart).TotalMilliseconds:0.##} ms."));
            entries.AddRange(resolved.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(materialization.Diagnostics.Select(ToDiagnostic));
            entries.AddRange(thermal.Diagnostics.Select(ToDiagnostic));
            entries.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.Iso13790ComparisonExecuted, "ISO 13790 Annex-C 5R1C executed as an explicit superseded/research comparison model. It is not an AT2025 certification route."));

            if (model.Systems is not null && HasAtMonthlyUseOwnership(model))
            {
                var bridge = HourlyAtMonthlyBridgeRuntime.Materialize(model, thermal);
                entries.AddRange(bridge.Diagnostics);
                if (!bridge.IsReady || bridge.AtSystemsModel is null)
                    throw new InvalidOperationException("Hourly -> AT monthly systems bridge is not ready: " + string.Join("; ", bridge.Diagnostics.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)).Select(x => x.Message)));
                var downstream = AustrianEnergyAssessmentCoordinator.ExecuteComplete(bridge.AtSystemsModel, cancellationToken);
                if (downstream.Result.Data is null) throw new InvalidOperationException("Downstream AT systems calculation returned no result data.");
                entries.AddRange(downstream.Diagnostics.Entries.Select(x => x with { Code = "STAGEH/" + x.Code }));
                entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeIso13790Aggregated, $"Legacy ISO 13790 hourly need was calendar-month aggregated for the temporary AT systems bridge. Downstream status={downstream.Status}."));
                var diagnostics = EawDiagnosticsFactory.Build("Calculate · ISO 13790 legacy hourly + AT monthly systems bridge", entries);
                var data = MergeBridgeResult(model, downstream.Result.Data, diagnostics, thermal, Array.Empty<EawAdaptiveControlDefinition>(), Array.Empty<EawAvfControlDefinition>(), downstream.WasCacheHit);
                var status = downstream.Status == Gh.CalculationStatus.Failed ? Gh.CalculationStatus.Failed : Gh.CalculationStatus.Completed;
                if(traceHandle is not null)AttachSystemTraceEvidence(traceHandle,data,true);
                return WrapWithTrace(data, status, diagnostics, traceHandle);
            }

            var m2Diagnostics = EawDiagnosticsFactory.Build("Calculate · ISO 13790 legacy hourly", entries);
            var m2Data = CreateData(model, "Completed", true, m2Diagnostics, thermal, null, null,
                Iso13790LegacyRuntime.ProfileId,
                "Superseded ISO 13790:2008 Annex-C simple-hourly 5R1C research/comparison path; not AT2025 certification.");
            if(traceHandle is not null)AttachSystemTraceEvidence(traceHandle,m2Data,false);
            return WrapWithTrace(m2Data, Gh.CalculationStatus.Completed, m2Diagnostics, traceHandle);
        }
        catch (OperationCanceledException)
        {
            var diagnostics = EawDiagnosticsFactory.Build("Calculate · ISO 13790 legacy hourly", new[] { EawDiagnosticsFactory.Warning(DiagnosticCodes.Iso13790Cancelled, "ISO 13790 calculation was cancelled.") });
            return Wrap(CreateData(model, "Cancelled", false, diagnostics, null, null, null, Iso13790LegacyRuntime.ProfileId), Gh.CalculationStatus.Cancelled, diagnostics);
        }
        catch (Exception ex)
        {
            var diagnostics = EawDiagnosticsFactory.Build("Calculate · ISO 13790 legacy hourly", BuildExceptionDiagnostics(ex));
            return Wrap(CreateData(model, "Failed", false, diagnostics, null, null, null, Iso13790LegacyRuntime.ProfileId), Gh.CalculationStatus.Failed, diagnostics);
        }
    }

    public static Task<EnergyAssessmentExecution> ExecuteLegacyIso13790Async(EawModel model, EawIncidentSolarField? incidentSolarField = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => ExecuteLegacyIso13790(model, incidentSolarField, cancellationToken), cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteLegacyIso13790Async(
        EawModel model,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => ExecuteLegacyIso13790(model, incidentSolarField, traceSettings, cancellationToken), cancellationToken);


    private static IReadOnlyList<EawDiagnosticEntry> BuildExceptionDiagnostics(Exception exception)
    {
        var entries = new List<EawDiagnosticEntry>
        {
            EawDiagnosticsFactory.Error(DiagnosticCodes.CalculationFailed, $"{exception.GetType().Name}: {exception.Message}"),
        };

        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        Exception? current = exception;
        var index = 1;
        while (current is not null && seen.Add(current))
        {
            if (!ReferenceEquals(current, exception))
                entries.Add(EawDiagnosticsFactory.Error($"EAW-STAGEC-CALC-CAUSE-{index:00}", $"{current.GetType().Name}: {current.Message}"));
            current = current.InnerException;
            index++;
        }

        var root = exception;
        while (root.InnerException is not null && seen.Add(root.InnerException)) root = root.InnerException;
        if (!ReferenceEquals(root, exception))
            entries.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.CalculationRootException, $"{root.GetType().Name}: {root.Message}"));

        var frame = exception.StackTrace?.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(x => x.Contains("IVANCALC", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(frame))
            entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.CalculationExceptionFrame, frame.Trim()));
        return entries;
    }

    public static Task<EnergyAssessmentExecution> ExecuteAsync(EawModel model, CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(model, null, null, cancellationToken), cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteAsync(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(model, adaptiveControls, null, cancellationToken), cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteAsync(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(model, adaptiveControls, avfControls, cancellationToken), cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteAsync(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawIncidentSolarField? incidentSolarField,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(model, adaptiveControls, avfControls, incidentSolarField, cancellationToken), cancellationToken);

    public static Task<EnergyAssessmentExecution> ExecuteAsync(
        EawModel model,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawIncidentSolarField? incidentSolarField,
        EawHourlyTraceSettings? traceSettings,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(model, adaptiveControls, avfControls, incidentSolarField, traceSettings, cancellationToken), cancellationToken);

    private static EawCalculationResultData MergeBridgeResult(
        EawModel model,
        EawCalculationResultData downstream,
        EawDiagnostics diagnostics,
        EpbThermalBalanceResult thermal,
        IReadOnlyList<EawAdaptiveControlDefinition> adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition> avfControls,
        bool downstreamCacheHit)
    {
        var controls = adaptiveControls?.ToArray() ?? Array.Empty<EawAdaptiveControlDefinition>();
        var avf = avfControls?.ToArray() ?? Array.Empty<EawAvfControlDefinition>();
        var bridgeProfile = HourlyAtMonthlyBridgeRuntime.ProfileFor(thermal);
        var profile = bridgeProfile + "+" + thermal.ProfileId + (avf.Length > 0 ? "+STAGEE-E4" : controls.Length > 0 ? "+STAGEE-E2" : string.Empty);
        var scenarios = downstream.Scenarios.Select(s => s with
        {
            AutomaticCompliance = false,
            CompletenessNote = $"TEMPORARY_STAGE_H_BRIDGE: {s.CompletenessNote}",
            RequirementChecks = s.RequirementChecks.Select(r => r with { Source = "NONCERTIFYING_STAGE_H_BRIDGE | " + r.Source }).ToArray(),
            ExecutionProfileId = profile + " | " + s.ExecutionProfileId,
            RegulatoryPartitions = s.RegulatoryPartitions.Select(p => p with { AutomaticCompliance = false, ExecutionProfileId = profile + " | " + p.ExecutionProfileId }).ToArray(),
        }).ToArray();
        var bridgeModule = new EawModuleClosureData(
            "StageH-HourlyToATMonthlyBridge",
            downstream.Status == "Failed" ? "Failed" : "OperationalTemporaryBridge",
            false,
            $"{thermal.MethodOwner} ({thermal.Method}) QH/QC -> calendar-month aggregation -> AT B 8110 auxiliary monthly spine -> H5056/H5057/H5058/H5059/H5050. Not a native hourly system method and not a native AT B 8110 building-demand certificate.")
        { ClosureLevel = "TemporaryBridge" };
        var closure = downstream.SourceClosure with
        {
            IsClosed = false,
            Status = downstream.Status == "Failed" ? "Failed" : "OperationalTemporaryBridge",
            Modules = downstream.SourceClosure.Modules.Concat(new[] { bridgeModule }).ToArray(),
            InterpretationProfiles = downstream.SourceClosure.InterpretationProfiles.Concat(new[] { bridgeProfile }).Distinct(StringComparer.Ordinal).ToArray(),
            Note = "Temporary Stage-H compatibility result. " + downstream.SourceClosure.Note,
        };
        var fingerprint = EawFingerprint.Of(new
        {
            model.ValueFingerprint,
            profile,
            downstream.CalculationFingerprint,
            thermal.ProfileId,
            H = thermal.Zones.SelectMany(z => z.Months.Select(m => m.HeatingNeedKilowattHours)).ToArray(),
            C = thermal.Zones.SelectMany(z => z.Months.Select(m => m.CoolingNeedKilowattHours)).ToArray(),
        });
        return downstream with
        {
            Release = EawGrasshopperRuntimeInfo.Release,
            ModelFingerprint = model.ValueFingerprint,
            SourceModelFingerprint = model.ValueFingerprint,
            CalculationFingerprint = fingerprint,
            Status = downstream.Status == "Failed" ? "Failed" : "Completed",
            IsComplete = false,
            WasCacheHit = downstreamCacheHit,
            AssessmentType = "TemporaryStageHBridge(NewBuildingSurrogate)",
            Scenarios = scenarios,
            SourceClosure = closure,
            Diagnostics = diagnostics.Entries,
            CalculationProfileId = profile,
            SystemPresetManifest = model.SystemPresetManifest ?? downstream.SystemPresetManifest,
            ThermalBalance = thermal,
            ThermalSummary = EpbThermalBalanceSummaryReader.Read(thermal),
            UseOwnershipByZoneId = model.UseOwnershipByZoneId,
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
    }

    private static EawCalculationResultData CreateData(
        EawModel model,
        string status,
        bool complete,
        EawDiagnostics diagnostics,
        EpbThermalBalanceResult? thermal,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls = null,
        IReadOnlyList<EawAvfControlDefinition>? avfControls = null,
        string? calculationProfileIdOverride = null,
        string? m2DetailOverride = null)
    {
        var controls = adaptiveControls?.ToArray() ?? Array.Empty<EawAdaptiveControlDefinition>();
        var avf = avfControls?.ToArray() ?? Array.Empty<EawAvfControlDefinition>();
        var calculationProfileId = calculationProfileIdOverride ?? (controls.Length > 0 && avf.Length > 0 ? CombinedAdaptiveCalculationProfileId : avf.Length > 0 ? AvfAdaptiveCalculationProfileId : controls.Length > 0 ? AdaptiveCalculationProfileId : CalculationProfileId);
        var modules = new[]
        {
            new EawModuleClosureData("M2", complete ? "Calculated" : status, complete, m2DetailOverride ?? "Generic ISO 52016 hourly zone/building energy-needs path."),
            new EawModuleClosureData("DownstreamSystems", "OutsideStageC", false, "H5056/H5057/H5058/H5050 active integration remains blocked until M2 Stage-C certification gate."),
        };
        var closure = new EawSourceClosureData(
            false,
            complete ? "M2CalculatedOnly" : status,
            modules,
            Array.Empty<string>(),
            "Stage C intentionally reports M2 closure separately from whole-EAW source closure.");
        var fingerprint = EawFingerprint.Of(new
        {
            model.ValueFingerprint,
            CalculationProfileId = calculationProfileId,
            status,
            adaptiveControls = controls.Select(x => new { x.ControlId, x.ElementId, x.Source, x.HcMethod }).OrderBy(x => x.ControlId, StringComparer.Ordinal).ToArray(),
            avfControls = avf.Select(x => new { x.ControlId, x.ElementId, x.Source, x.HcMethod, x.SupplyAirViaCavity, x.ExtractAirViaCavity, x.RadiationLowThresholdWattsPerSquareMetre, x.RadiationHighThresholdWattsPerSquareMetre, x.NeutralModeIdentifier }).OrderBy(x => x.ControlId, StringComparer.Ordinal).ToArray(),
            thermal?.ProfileId,
            thermal?.Method,
            zones = thermal?.Zones.Count ?? 0,
        });
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release,
            model.ValueFingerprint,
            fingerprint,
            status,
            DateTimeOffset.UtcNow,
            complete,
            false,
            "GenericEPB",
            "M2EnergyNeeds",
            Array.Empty<EawScenarioResultData>(),
            closure,
            diagnostics.Entries,
            calculationProfileId)
        {
            ThermalBalance = thermal,
            ThermalSummary = thermal is null ? null : EpbThermalBalanceSummaryReader.Read(thermal),
            UseOwnershipByZoneId = model.UseOwnershipByZoneId,
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return data;
    }

    private static EnergyAssessmentExecution WrapWithTrace(
        EawCalculationResultData data, Gh.CalculationStatus status, EawDiagnostics diagnostics,
        EawHourlyTraceHandle? trace, string? captureModelFingerprint = null)
    {
        // Only Calculate can bind its own trace to the finalized Result. This is
        // not a numerical transformation or a permissive export-time fingerprint fallback.
        var sourceModel = captureModelFingerprint ?? (string.IsNullOrWhiteSpace(data.SourceModelFingerprint)
            ? data.ModelFingerprint : data.SourceModelFingerprint);
        var attached = trace is null ? null : EawHourlyTraceSession.BindToResult(
            trace, data.CalculationFingerprint, sourceModel);
        return Wrap(data, status, diagnostics) with { HourlyTrace = attached };
    }

    private static EnergyAssessmentExecution Wrap(EawCalculationResultData data, Gh.CalculationStatus status, EawDiagnostics diagnostics)
    {
        var result = new EawResult(
            $"{data.Status}: M2 thermal balance={(data.ThermalBalance is null ? "none" : "available")}; complete={data.IsComplete}",
            data.CalculationFingerprint,
            false) { Data = data };
        return new EnergyAssessmentExecution(result, status, diagnostics, false);
    }

    private static EawDiagnosticEntry ToDiagnostic(string text)
    {
        if (text.StartsWith("ERROR:", StringComparison.Ordinal)) return EawDiagnosticsFactory.Error(DiagnosticCodes.ThermalBalanceMessage, text);
        if (text.Contains("UNRESOLVED", StringComparison.OrdinalIgnoreCase) || text.Contains("PENDING", StringComparison.OrdinalIgnoreCase)) return EawDiagnosticsFactory.Warning(DiagnosticCodes.ThermalBalanceMessage, text);
        return EawDiagnosticsFactory.Info(DiagnosticCodes.ThermalBalanceMessage, text);
    }
}
