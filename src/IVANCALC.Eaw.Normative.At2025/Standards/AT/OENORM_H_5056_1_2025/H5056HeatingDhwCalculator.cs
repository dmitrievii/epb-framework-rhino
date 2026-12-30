using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// One state-specific physical heating/service execution boundary. Reuse the
/// exact resolved inputs for baseline and additional generation-only heat.
/// The caller still owns the thermal method, independent equipment sizing
/// and carrier admission. Comparative nonposting RLT is posted externally.
/// </summary>
public sealed class H5056MonthlyServiceNetwork(
    EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions,
    H5056DhwPreBalanceResult preBalance,MonthlyDemandResult demand,ClimateResult climate,
    IUsageProfileService profiles,H5056HeatingPeriodResult? periods,
    TransmissionConductanceResult? transmission,VentilationConductanceResult? ventilation,
    H5056ExecutionContext? executionContext,H5057RltResult? rlt,
    IReadOnlyList<H5057RltDefinition>? rltDefinitions,bool postRltAuxiliary,
    IReadOnlyDictionary<ZoneId,H5056En15316Part43NativePosting.Posting>? renewablePostings=null,
    IReadOnlyDictionary<ZoneId,H5056En48NativeGenerationSource>? en48GenerationSources=null)
{
    public H5056CoupledPlant? Plant {get;init;}
    public bool InstalledProcessCalendar {get;init;}
    public H5056HeatingDhwResult Calculate(
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>>? additionalGenerationHeat=null,
        Func<H5056HeatingDhwResult,(H5056HeatingDhwResult Heating,H5057RltResult? FinalRlt)>? closeThermalRecovery=null)
    {
        if(Plant?.LocalFanEnergy is not null&&(rlt?.Zones.Any(z=>z.FanFinalEnergyHeating.AnnualSum!=0||z.FanFinalEnergyCooling.AnnualSum!=0)==true||
            rltDefinitions is {Count:>0}))
            throw new InvalidOperationException("Local and RLT fan owners overlap.");
        if(additionalGenerationHeat is {Count:>0}&&en48GenerationSources is {Count:>0})
            throw new InvalidOperationException("EN48-6F4R3-ABSORPTION_FEEDBACK_HOLD: must replay H5056 with the same source and complete cooling generation coupling");
        var result=new H5056HeatingDhwCalculator {Plant=Plant}.CompleteSystemCalculation(
            project,definitions,preBalance,demand,climate,profiles,periods,transmission,ventilation,
            executionContext:executionContext,rlt:rlt,rltDefinitions:rltDefinitions,
            annexBAdditionalGenerationHeat:additionalGenerationHeat,renewablePostings:renewablePostings,
            en48GenerationSources:en48GenerationSources);
        // Thermal recovery may resolve a new operating calendar and RLT receipt.
        // Auxiliary settlement belongs to the converged state, never the seed.
        var finalRlt=rlt;
        if(closeThermalRecovery is not null)
            (result,finalRlt)=closeThermalRecovery(result);
        if(Plant?.LocalFanEnergy is not null&&finalRlt?.Zones.Any(z=>
            z.FanFinalEnergyHeating.AnnualSum!=0||z.FanFinalEnergyCooling.AnnualSum!=0)==true)
            throw new InvalidOperationException("Thermal recovery introduced a competing fan posting.");
        return postRltAuxiliary?H5056RltCoupling.Apply(result,finalRlt,rltDefinitions,InstalledProcessCalendar?project:null):result;
    }
}

/// <summary>
/// H 5056-1:2025 facade. Alpha.5 executes the registered source branches using typed H 5056-1
/// defaults/overrides. Published H 5056-2 expected values are never inserted into production code;
/// numerical validation remains an independent acceptance layer.
/// </summary>
public sealed class H5056HeatingDhwCalculator
{
    public H5056CoupledPlant? Plant {get;init;}
    private const double GrossFloorAreaReferenceFactor = 0.8;
    private const double ConditionedRoomTemperatureCelsius = 20.0;

    // Existing monthly zone loop is an exclusive-equipment path. Explicitly shared
    // physical IDs must go through a building-level settlement instead of repeating
    // the same generator or cylinder loss in independent zone calls.
    public static void RequireExclusivePhysicalOwners(IReadOnlyList<H5056HeatingDhwDefinition> definitions)
    {
        var claims=new List<(string Kind,string Id,ZoneId Zone)>();
        void Claim(string kind,string? id,ZoneId zone)
        { if(!string.IsNullOrWhiteSpace(id)) claims.Add((kind,id,zone)); }
        foreach(var d in definitions)
        {
            Claim("Generator",d.NativeGeneratorIdentity?.GeneratorId,d.ZoneId);
            Claim("Generator",d.DhwTopology?.GeneratorPhysicalId,d.ZoneId);
            foreach(var tank in d.StorageTopology) Claim("Storage",tank.PhysicalStorageId,d.ZoneId);
            Claim("Storage",d.HeatingStorageAuthoring?.PhysicalStorageId,d.ZoneId);
        }
        var conflict=claims.GroupBy(x=>(x.Kind,x.Id)).FirstOrDefault(g=>g.Select(x=>x.Zone).Distinct().Count()>1);
        if(conflict is not null) throw new InvalidOperationException($"REF9I-HOLD: {conflict.Key.Kind} '{conflict.Key.Id}' has several zone owners. The exclusive-zone monthly solver must not duplicate shared equipment; building-level settlement is required.");
    }

    public H5056DhwPreBalanceResult CalculatePreBalance(
        EawProject project, IReadOnlyList<H5056HeatingDhwDefinition>? definitions, IUsageProfileService usageProfiles)
        => CalculatePreBalance(project, definitions, usageProfiles, null);

    public H5056DhwPreBalanceResult CalculatePreBalance(
        EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition>? definitions,
        IUsageProfileService usageProfiles,
        H5056ExecutionContext? executionContext)
        => CalculatePreBalanceCore(project,definitions,usageProfiles,executionContext,null);

    public H5056DhwPreBalanceResult CalculateThermalPreBalance(EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IUsageProfileService usageProfiles,
        H5056ExecutionContext? executionContext,H5056DhwLossInput network)
    {
        ArgumentNullException.ThrowIfNull(network);
        if(definitions.Count!=1||definitions[0].DhwTopology is not null||
           H5056ResolvedHeatingEquipment.TryDhw(definitions[0],out _)||
           executionContext?.DiagnosticInstantaneousCombinedBoilerLocalTopology==true)
            throw new InvalidOperationException("Thermal DHW network cannot displace an existing service or serve multiple owners.");
        return CalculatePreBalanceCore(project,definitions,usageProfiles,executionContext,network);
    }

    private H5056DhwPreBalanceResult CalculatePreBalanceCore(EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition>? definitions,IUsageProfileService usageProfiles,
        H5056ExecutionContext? executionContext,H5056DhwLossInput? thermalNetwork)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(usageProfiles);
        executionContext = (executionContext ?? H5056ExecutionContext.Production).Validate();
        var input = (definitions ?? Array.Empty<H5056HeatingDhwDefinition>()).ToArray();
        var diagnostics = new List<Diagnostic>();
        var results = new List<H5056ZonePreBalanceResult>();
        try { RequireExclusivePhysicalOwners(input); }
        catch(InvalidOperationException ex)
        {
            diagnostics.Add(Error("EAW-H5056-REF9I-OWNER",ex.Message,input[0].ZoneId));
            return new H5056DhwPreBalanceResult(results,Order(diagnostics));
        }

        foreach (var duplicate in input.GroupBy(x => x.ZoneId).Where(x => x.Count() > 1))
            diagnostics.Add(Error("EAW-H5056-DEF-001", "Only one EAW Heating & DHW definition may be assigned to a zone.", duplicate.Key));

        foreach (var definition in input)
        {
            var zone = project.UseZones.FirstOrDefault(x => x.Id == definition.ZoneId);
            if (zone is null)
            {
                diagnostics.Add(Error("EAW-H5056-DEF-002", "Heating & DHW definition references an unknown EAW zone.", definition.ZoneId));
                continue;
            }

            var profile = zone.ResolveUsageProfile(usageProfiles);
            var metadata = H5056HeatingDhwCatalog.Metadata(definition.Preset);
            // A registered H 5056-2 case supplies a source-backed service topology.  The
            // production usage quantities, schedules and DHW demand remain those of the actual
            // zone profile resolved above.  Therefore an exact profile-id equality is not a
            // legitimate production guard: it made every same-family profile except the one used
            // by the validation fixture fail with EAW-H5056-DEF-003.  What must remain forbidden
            // is cross-family reuse (residential <-> non-residential), because those branches use
            // materially different normative semantics/default rows.
            if (profile.Group != metadata.IntendedUsageGroup)
            {
                diagnostics.Add(Error("EAW-H5056-DEF-003",
                    $"Preset '{metadata.DisplayName}' belongs to usage group '{metadata.IntendedUsageGroup}', but zone '{zone.Name}' uses profile '{profile.Id.Value}' from group '{profile.Group}'. Cross-family reuse is rejected.",
                    zone.Id));
                continue;
            }

            var referenceArea = ResolveZoneReferenceArea(project, zone);
            try
            {
                var annex = H5056AnnexD.ResolveInstalledUnits(definition, project.Building, zone.ConditionedGrossFloorAreaSquareMetres);
                results.Add(CalculateZonePreBalanceCore(zone, profile, referenceArea, definition, annex.Applies ? annex.UnitCount : null, executionContext,thermalNetwork));
            }
            catch (InvalidOperationException ex)
            {
                diagnostics.Add(Error("EAW-H5056-PRE-051", ex.Message, zone.Id));
            }
        }

        return new H5056DhwPreBalanceResult(results, Order(diagnostics));
    }

    public H5056ZonePreBalanceResult CalculateZonePreBalance(
        EawUseZone zone, ResolvedUsageProfile profile, double referenceFloorAreaSquareMetres,
        H5056HeatingDhwDefinition definition, double? annexDUnitCount = null)
        => CalculateZonePreBalance(zone, profile, referenceFloorAreaSquareMetres, definition, annexDUnitCount, null);

    public H5056ZonePreBalanceResult CalculateZonePreBalance(
        EawUseZone zone,
        ResolvedUsageProfile profile,
        double referenceFloorAreaSquareMetres,
        H5056HeatingDhwDefinition definition,
        double? annexDUnitCount,
        H5056ExecutionContext? executionContext)
        => CalculateZonePreBalanceCore(zone,profile,referenceFloorAreaSquareMetres,definition,annexDUnitCount,executionContext,null);

    private H5056ZonePreBalanceResult CalculateZonePreBalanceCore(EawUseZone zone,
        ResolvedUsageProfile profile,double referenceFloorAreaSquareMetres,H5056HeatingDhwDefinition definition,
        double? annexDUnitCount,H5056ExecutionContext? executionContext,H5056DhwLossInput? thermalNetwork)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(profile);
        if (zone.Id != definition.ZoneId)
            throw new ArgumentException("H 5056 definition ZoneId does not match the supplied zone.", nameof(definition));
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres), "Reference floor area must be finite and > 0 m².");

        var metadata = H5056HeatingDhwCatalog.Metadata(definition.Preset);
        if (profile.Group != metadata.IntendedUsageGroup)
            throw new InvalidOperationException($"Preset '{metadata.DisplayName}' belongs to usage group '{metadata.IntendedUsageGroup}', not '{profile.Group}'.");

        executionContext = (executionContext ?? H5056ExecutionContext.Production).Validate();
        if(definition.AnnexCProjectPlant is {} plant)
        {
            plant.Validate(definition);
            if(!executionContext.ValidationOnlyContext || executionContext.SourceNote!=H5056AnnexCProjectPlant.ProfileId || annexDUnitCount.HasValue)
                throw new InvalidOperationException("REF8D: project prebalance is a seed for the guarded coupled route only.");
        }
        if(definition.DirectEquipmentRows is {} directRows && !executionContext.ValidationOnlyContext)
            directRows.RequireProductionSourceRows(definition);
        executionContext.RequireB8DDefinition(definition, annexDUnitCount);
        executionContext.RequireB9Definition(definition, annexDUnitCount);
        executionContext.RequireB11GDefinition(definition, annexDUnitCount);
        var qtw = new MonthlyValues<EnergyKWh>(profile.MonthlyUsageDays.ToArray().Select(days =>
            H5056NormativeEquationKernel.Eq8MonthlyUsefulDhw(
                profile.DailyDhwHeatDemandWhPerSquareMetre,
                zone.ConditionedGrossFloorAreaSquareMetres,
                days)));

        H5056CoupledPlant.WaterDispatch? localWater=null;
        H5056RecoverableDhwBreakdown breakdown;
        MonthlyValues<EnergyKWh> monthlyRecoverable;
        if (thermalNetwork is not null || definition.DhwTopology is not null || H5056ResolvedHeatingEquipment.TryDhw(definition, out _))
        {
            var dhwRow = thermalNetwork ?? H5056ResolvedHeatingEquipment.Dhw(definition, executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology);
            // Match full Annex-D mean-unit topology before injecting gains into B8110.
            // A fractional virtual dwelling count is an aggregation factor, not an equipment count.
            var scale = annexDUnitCount ?? 1.0;
            if (!double.IsFinite(scale) || scale <= 0) throw new InvalidOperationException("EAW-H5056-PRE-ANNEXD: invalid dwelling count.");
            if (annexDUnitCount.HasValue)
                dhwRow = dhwRow with { SystemUnitCount = 1, GrossFloorAreaPerSystemSquareMetres = zone.ConditionedGrossFloorAreaSquareMetres / scale };
            var exactDhw = H5056DhwLossCalculator.Calculate(
                definition.Preset, dhwRow, zone.ConditionedGrossFloorAreaSquareMetres / scale, referenceFloorAreaSquareMetres / scale,
                profile.MonthlyUsageDays.ToArray(), profile.DailyHeatingHours,
                Enumerable.Repeat(0.0, 12).ToArray(), profile.HeatingSetpointCelsius);
            monthlyRecoverable = H5056AnnexD.Scale(exactDhw.RecoverableLosses, scale);
            if(!executionContext.ValidationOnlyContext && !annexDUnitCount.HasValue && thermalNetwork is null)
                localWater=Plant?.DispatchLocalWater(definition,qtw,exactDhw);
            var annualOperatingHours = profile.MonthlyUsageDays.AnnualSum * profile.DailyHeatingHours;
            var emissionPower = (H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(dhwRow.FittingType)
                                 + H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(dhwRow.AccountingType))
                                * exactDhw.TotalReferenceFloorAreaSquareMetres * scale;
            var branchPower = exactDhw.SystemUnitCount * exactDhw.BranchLengthPerSystemMetres
                              * exactDhw.BranchTemperatureChangeLossWattsPerMetre * scale;
            var conditionedPower = annualOperatingHours > 0.0
                ? exactDhw.ConditionedDistributionLosses.AnnualSum * scale * 1000.0 / annualOperatingHours
                : 0.0;
            var storageEquivalentPower = annualOperatingHours > 0.0
                ? exactDhw.ConditionedStorageLosses.AnnualSum * scale * 1000.0 / annualOperatingHours
                : 0.0;
            breakdown = new H5056RecoverableDhwBreakdown(
                exactDhw.TotalReferenceFloorAreaSquareMetres * scale, emissionPower, branchPower, conditionedPower,
                exactDhw.ConditionedStorageLosses.AnnualSum * scale, emissionPower + branchPower + conditionedPower + storageEquivalentPower,
                exactDhw.StorageMeanTemperatureCelsius, profile.DailyHeatingHours,
                $"distribution={dhwRow.DistributionInsulation}; riser={dhwRow.RiserInsulation}",
                dhwRow.BranchMaterial.ToString(), exactDhw.BranchTemperatureChangeLossWattsPerMetre,
                dhwRow.RiserLocation == H5056PipeLocation.Conditioned && dhwRow.DistributionLocation != H5056PipeLocation.Conditioned
                    ? exactDhw.RiserPipeHeatEmissionWattsPerMetreKelvin : exactDhw.DistributionPipeHeatEmissionWattsPerMetreKelvin,
                dhwRow.RiserLocation == H5056PipeLocation.Conditioned && dhwRow.DistributionLocation != H5056PipeLocation.Conditioned
                    ? exactDhw.RiserEquivalentLengthFactor : exactDhw.DistributionEquivalentLengthFactor)
            {
                DistributionPipeSource = new(dhwRow.DistributionInsulation, dhwRow.DistributionLocation,
                    exactDhw.DistributionPipeHeatEmissionWattsPerMetreKelvin, exactDhw.DistributionEquivalentLengthFactor,
                    dhwRow.Source, definition.DhwTopology is not null && dhwRow.ProjectDeclaredAndValidated),
                RiserPipeSource = new(dhwRow.RiserInsulation, dhwRow.RiserLocation,
                    exactDhw.RiserPipeHeatEmissionWattsPerMetreKelvin, exactDhw.RiserEquivalentLengthFactor,
                    dhwRow.Source, definition.DhwTopology is not null && dhwRow.ProjectDeclaredAndValidated),
                PipeSourceOwnership = definition.OperatingBranches is not null ? dhwRow.Source :
                    executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology
                    ? "B8D validation only: branch-only DHW topology; source adjudication open"
                    : thermalNetwork is not null
                    ? $"Thermal DHW network only, no generator settlement: {thermalNetwork.Source}"
                    : definition.DhwTopology is null
                    ? "Preset catalog selection; fixture installation era not independently established"
                    : $"Explicit DHW topology: {definition.DhwTopology.SourceId}; use individual pipe receipts for mixed segments"
            };
        }
        else
        {
            if (!H5056HeatingDhwCatalog.TryResolve(definition.Preset, out var parameters) || parameters is null)
                throw new InvalidOperationException(
                    $"Preset '{metadata.DisplayName}' has no independently transcribed H 5056 pre-balance topology. " +
                    "Phase 5.1 blocks the former generalized fallback; use a source-closed preset or wait for the dedicated repair wave.");

            var emissionPower =
                (H5056HeatingDhwCatalog.DhwEmissionControlLossWattsPerSquareMetre +
                 H5056HeatingDhwCatalog.IndividualDhwAccountingLossWattsPerSquareMetre) * referenceFloorAreaSquareMetres;
            var branchPower = parameters.BranchLengthPerReferenceFloorArea * referenceFloorAreaSquareMetres * parameters.BranchPipeHeatEmissionWattsPerMetre;
            var conditionedPower = 0.0;
            if (parameters.HasConditionedDistributionAndRiser)
            {
                var deltaTheta = parameters.DhwMeanTemperatureCelsius - ConditionedRoomTemperatureCelsius;
                conditionedPower = deltaTheta * (
                    parameters.ConditionedDistributionLengthPerReferenceFloorArea * referenceFloorAreaSquareMetres * parameters.PipeHeatEmissionWattsPerMetreKelvin * parameters.ConditionedPipeEquivalentLengthFactor +
                    parameters.ConditionedRiserLengthPerReferenceFloorArea * referenceFloorAreaSquareMetres * parameters.PipeHeatEmissionWattsPerMetreKelvin * parameters.ConditionedPipeEquivalentLengthFactor);
            }

            var equivalentPower = emissionPower + branchPower + conditionedPower;
            monthlyRecoverable = new MonthlyValues<EnergyKWh>(profile.MonthlyUsageDays.ToArray().Select(days =>
                H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(
                    emissionPower * days * parameters.DhwOperatingHoursPerUsageDay / 1000.0,
                    (branchPower + conditionedPower) * days * parameters.DhwOperatingHoursPerUsageDay / 1000.0,
                    0.0,
                    0.0)));

            breakdown = new H5056RecoverableDhwBreakdown(
                referenceFloorAreaSquareMetres, emissionPower, branchPower, conditionedPower, 0.0, equivalentPower,
                parameters.DhwMeanTemperatureCelsius, parameters.DhwOperatingHoursPerUsageDay, parameters.PipeInsulationClass,
                "Steel", parameters.BranchPipeHeatEmissionWattsPerMetre, parameters.PipeHeatEmissionWattsPerMetreKelvin,
                parameters.ConditionedPipeEquivalentLengthFactor);
        }

        return new H5056ZonePreBalanceResult(
            zone.Id,
            zone.UsageProfileId,
            definition.Preset,
            zone.ConditionedGrossFloorAreaSquareMetres,
            referenceFloorAreaSquareMetres,
            qtw,
            monthlyRecoverable,
            breakdown,
            string.IsNullOrWhiteSpace(definition.SourceId) ? metadata.NormativeSource : definition.SourceId.Trim()) {LocalWater=localWater,SelectedWaterRecovery=definition.SelectedWaterRecovery};
    }

    /// <summary>
    /// Alpha.5 complete H 5056-1 post-balance entry point.  The building demand, climate and physical
    /// system definition stay typed and internal to orchestration; no GH transport component exists.
    /// CompleteHeatingEnergyDemandCalculated means the H 5056-1 calculation branch executed.  The
    /// independent H 5056-2 numerical-acceptance flag remains separate.
    /// </summary>
    public H5056HeatingDhwResult CompleteSystemCalculation(
        EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition>? definitions,
        H5056DhwPreBalanceResult preBalance,
        MonthlyDemandResult monthlyDemand,
        ClimateResult climate,
        IUsageProfileService usageProfiles,
        H5056HeatingPeriodResult? heatingPeriods = null,
        TransmissionConductanceResult? transmission = null,
        VentilationConductanceResult? ventilation = null,
        H5056ExecutionContext? executionContext = null,
        H5057RltResult? rlt = null,
        IReadOnlyList<H5057RltDefinition>? rltDefinitions = null,
        IReadOnlyDictionary<ZoneId, MonthlyValues<EnergyKWh>>? annexBAdditionalGenerationHeat = null,
        IReadOnlyDictionary<ZoneId, H5056En15316Part43NativePosting.Posting>? renewablePostings = null,
        IReadOnlyDictionary<ZoneId, H5056En48NativeGenerationSource>? en48GenerationSources = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(preBalance);
        ArgumentNullException.ThrowIfNull(monthlyDemand);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(usageProfiles);
        executionContext = (executionContext ?? H5056ExecutionContext.Production).Validate();
        if(executionContext.ApEquivalentAirHeatingComparison && (rlt is not null &&
            (rlt.ExecutionProfileId!="REF11F-AP-COMPARISON-NONPOSTING" || rlt.SourceSurfaceClosed || rlt.H5057_2NumericallyAccepted || rlt.Zones.Any(z=>z.SourceInputsClosed))))
            throw new InvalidOperationException("REF11H: only explicit nonposting AP RLT receipt is eligible for the comparative air-heating handoff.");

        if(executionContext.ApEquivalentAirHeatingComparison && executionContext.DiagnosticMaximumReferenceEquipment &&
            (project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding || project.UseZones.Count!=1 ||
             definitions is not {Count:1} || definitions[0].Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35 ||
             rlt is not {Zones.Count:1} || rltDefinitions is not {Count:1}))
            throw new InvalidOperationException("REF12H12: coupled B9 context restricted to single-zone NWG district-heating with independent nonposting RLT evidence.");
        if(executionContext.ApEquivalentAirHeatingComparison && executionContext.DiagnosticOfficeMaximumExchangerRating &&
            (project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding || project.UseZones.Count!=1 ||
             definitions is not {Count:1} || !H5056ActualReferenceMethod.IsCoupledNwgSecondary(definitions[0]) ||
             (rlt is not null && (rlt.Zones.Count!=1 || rltDefinitions is not {Count:1}))))
            throw new InvalidOperationException("REF12H20: coupled office context requires one compatible physical secondary-exchanger owner.");
        RequireExclusivePhysicalOwners(definitions ?? Array.Empty<H5056HeatingDhwDefinition>());
        heatingPeriods ??= new H5056HeatingPeriodCalculator().Calculate(project, preBalance, monthlyDemand, climate);
        var periodByZone = heatingPeriods.Zones.ToDictionary(x => x.ZoneId);
        var defs = (definitions ?? Array.Empty<H5056HeatingDhwDefinition>()).ToDictionary(x => x.ZoneId);
        if (renewablePostings is not null)
            foreach (var entry in renewablePostings)
                if (!defs.ContainsKey(entry.Key) ||
                    !preBalance.Zones.Any(z => z.ZoneId == entry.Key) ||
                    entry.Value is null || entry.Value.ZoneId != entry.Key.Value)
                    throw new InvalidOperationException("EN43-6C4-ZONE-CLAIM: renewable posting has an unknown, duplicate or mismatched H5056 zone owner");
        if(en48GenerationSources is not null)
        {
            foreach(var source in en48GenerationSources)
            {
                if(!defs.TryGetValue(source.Key,out var sourceDef) ||
                   !preBalance.Zones.Any(z=>z.ZoneId==source.Key) || source.Value is null)
                    throw new InvalidOperationException("EN48-6F4R2-UNKNOWN_SOURCE_ZONE");
                source.Value.Validate(sourceDef,preBalance.Zones.Single(z=>z.ZoneId==source.Key));
            }
        }
        var rltByZone = (rlt?.Zones ?? Array.Empty<H5057ZoneResult>()).ToDictionary(x => x.ZoneId);
        var rltDefsByVentilation = (rltDefinitions ?? Array.Empty<H5057RltDefinition>()).ToDictionary(x => x.VentilationId);
        var diagnostics = preBalance.Diagnostics.Concat(heatingPeriods.Diagnostics).ToList();
        bool serviceSourceHeld=false;
        bool serviceCapacityHeld=false;
        var zones = new List<H5056ZoneHeatingDhwSystemResult>();
        var fullCalculator = new H5056FullSystemCalculator {Plant=Plant};
        var requiresHeatPumpFrequency = defs.Values.Any(x =>
            x.Preset is H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler ||
            x.GeneratorClassification is { IndependentProductionGenerator: true, GeneratorKind: H5056GeneratorKind.HeatPump, HeatPumpSourceSinkFamily: not null });
        var heatPumpTemperatureFrequency = requiresHeatPumpFrequency
            ? ResolveHeatPumpTemperatureFrequency(project, climate, executionContext.DiagnosticBivalentSiteFrequency || executionContext.DiagnosticReferenceHeatPumpSiteFrequency, executionContext.DiagnosticReferenceHeatPumpSiteFrequency, executionContext.DiagnosticReferenceHeatPumpMeanCentered)
            : null;

        foreach (var pre in preBalance.Zones)
        {
            if (!defs.TryGetValue(pre.ZoneId, out var definition))
            {
                diagnostics.Add(Error("EAW-H5056-POST-002", "The H 5056 physical system definition is missing during post-balance calculation.", pre.ZoneId));
                continue;
            }
            var projectZone = project.UseZones.FirstOrDefault(x => x.Id == pre.ZoneId);
            var buildingZone = monthlyDemand.Zones.FirstOrDefault(x => x.ZoneId == pre.ZoneId);
            if (projectZone is null || buildingZone is null)
            {
                diagnostics.Add(Error("EAW-H5056-POST-001", "B 8110 useful heating demand or project zone is missing for the H 5056 zone.", pre.ZoneId));
                continue;
            }

            if (!periodByZone.TryGetValue(pre.ZoneId, out var heatingPeriod))
            {
                diagnostics.Add(Error("EAW-H5056-PERIOD-005", "Typed H 5056 heating-period result is missing for the zone.", pre.ZoneId));
                continue;
            }

            try
            {
                // B10A: validate supplied period against the original whole-zone state before
                // Annex D reduction. A validation-only context can deliberately run historical ablations.
                if (!executionContext.ValidationOnlyContext)
                    H5056HeatingPeriodCalculator.RequireCanonicalPeriod(buildingZone, pre, heatingPeriod, climate);
                var profile = projectZone.ResolveUsageProfile(usageProfiles);
                var zoneTransmission = transmission?.Zones.FirstOrDefault(x => x.ZoneId == pre.ZoneId);
                var zoneVentilation = ventilation?.Zones.FirstOrDefault(x => x.ZoneId == pre.ZoneId);
                rltByZone.TryGetValue(pre.ZoneId, out var rltZone);
                H5057RltDefinition? rltDefinition = null;
                if (rltZone is not null) rltDefsByVentilation.TryGetValue(rltZone.VentilationId, out rltDefinition);
                var airHeating = H5056AirHeatingCalculator.Resolve(rltZone, rltDefinition, executionContext.ApEquivalentAirHeatingComparison);
                if(executionContext.ApProcessAirRecoveryCalendarComparison)
                {
                    if(rltDefinition is not {AirHeating:{Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true}} ||
                        rltDefinition.SystemKind is not (H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess))
                        throw new InvalidOperationException("REF12H33 requires typed central indirect process-air heating.");
                    airHeating=airHeating with {RecoverableLoss=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>airHeating.RecoverableLoss[m]+airHeating.TransferLoss[m])),
                        Source=airHeating.Source+" REF12H33 AP comparative transfer-loss recovery; Eq.26 production unchanged."};
                }
                MonthlyValues<EnergyKWh>? annexBZoneHeat = null;
                if (annexBAdditionalGenerationHeat is not null)
                    annexBAdditionalGenerationHeat.TryGetValue(pre.ZoneId, out annexBZoneHeat);
                var annexDResolution = H5056AnnexD.ResolveInstalledUnits(definition, project.Building, pre.GrossFloorAreaSquareMetres);
                var annexDUnits = annexDResolution.UnitCount;
                H5056En15316Part43NativePosting.Posting? renewablePosting = null;
                renewablePostings?.TryGetValue(pre.ZoneId, out renewablePosting);
                H5056En48NativeGenerationSource? en48Source = null;
                en48GenerationSources?.TryGetValue(pre.ZoneId,out en48Source);
                if(en48Source is not null && (renewablePosting is not null || annexBZoneHeat is not null ||
                    annexDResolution.Applies && Math.Abs(annexDUnits-1)>1e-12))
                    throw new InvalidOperationException("EN48-6F4R2-OVERLAPPING_GENERATOR_TOPOLOGY");
                if (renewablePosting is not null && annexDResolution.Applies && Math.Abs(annexDUnits-1.0)>1e-12)
                    throw new InvalidOperationException("EN43-6C4-ANNEX-D: source/storage monthly settlement cannot be divided across virtual dwelling units without a device-specific distribution ledger");
                H5056FullSystemCalculation full;
                H5056AnnexDAggregationDiagnostics? annexD = null;
                if (annexDResolution.Applies)
                {
                    var unitPre = H5056AnnexD.ToMeanUnit(pre, annexDUnits);
                    var unitBuilding = H5056AnnexD.ToMeanUnit(buildingZone, annexDUnits);
                    var unitTransmission = zoneTransmission?.TotalTransmissionConductanceHeatingWattsPerKelvin / annexDUnits;
                    var unitVentilation = zoneVentilation is null
                        ? null
                        : H5056AnnexD.Scale(zoneVentilation.TotalConductanceHeating, 1.0 / annexDUnits);
                    var unitFull = fullCalculator.Calculate(
                        unitPre, unitBuilding, definition, climate, profile, heatingPeriod,
                        heatPumpTemperatureFrequency, unitTransmission, unitVentilation, 1, executionContext, annexDUnits,
                        H5056AirHeatingCalculator.Scale(airHeating, 1.0 / annexDUnits),
                        annexBZoneHeat is null ? null : H5056AnnexD.Scale(annexBZoneHeat, 1.0 / annexDUnits));
                    full = H5056AnnexD.Aggregate(unitFull, annexDUnits, annexDResolution.EquipmentMultiplicity);
                    var maxIdentity = Enumerable.Range(0, 12)
                        .Max(i => Math.Abs(full.HeatingEnergyDemand[i] - annexDUnits * unitFull.HeatingEnergyDemand[i]));
                    annexD = new H5056AnnexDAggregationDiagnostics(
                        annexDUnits,
                        $"{annexDResolution.UnitCountBasis}; {H5056AnnexDProfiles.ActualOrVirtualDwellingUnitCount}",
                        pre.GrossFloorAreaSquareMetres,
                        unitPre.GrossFloorAreaSquareMetres,
                        pre.ReferenceFloorAreaSquareMetres,
                        unitPre.ReferenceFloorAreaSquareMetres,
                        buildingZone.HeatingDemand,
                        unitBuilding.HeatingDemand,
                        pre.UsefulDhwHeatDemandKilowattHours,
                        unitPre.UsefulDhwHeatDemandKilowattHours,
                        unitFull.HeatingEnergyDemand,
                        full.HeatingEnergyDemand,
                        maxIdentity,
                        $"H 5056-1:2025 Annex D a)-c); {H5056AnnexD.InterpretationId}")
                    {
                        EquipmentMultiplicity = annexDResolution.EquipmentMultiplicity
                    };
                }
                else
                {
                    full = fullCalculator.Calculate(
                        pre, buildingZone, definition, climate, profile, heatingPeriod,
                        heatPumpTemperatureFrequency,
                        zoneTransmission?.TotalTransmissionConductanceHeatingWattsPerKelvin,
                        zoneVentilation?.TotalConductanceHeating, null, executionContext, null, airHeating, annexBZoneHeat,
                        renewablePosting, en48Source);
                }
                var metadata = H5056HeatingDhwCatalog.Metadata(pre.Preset);
                zones.Add(new H5056ZoneHeatingDhwSystemResult(
                    pre.ZoneId,
                    pre.Preset,
                    buildingZone.HeatingDemand,
                    pre.UsefulDhwHeatDemandKilowattHours,
                    full.DhwLosses?.RecoverableLosses ?? pre.RecoverableDhwLossesKilowattHours,
                    full.HeatingEnergyDemand,
                    full.HeatingTechnologyEnergyDemand,
                    full.Ledger,
                    full.SourceInputsClosed && !executionContext.ApEquivalentAirHeatingComparison,
                    metadata.H5056_2NumericallyAccepted && full.SourceInputsClosed && !executionContext.ValidationOnlyContext,
                    full.CoverageNote)
                {
                    RuntimeSourceEvidence = full.RuntimeSourceEvidence,
                    Readiness = metadata.Readiness.WithRuntimeEvidence(full.SourceInputsClosed, executionContext.ValidationOnlyContext),
                    ExecutionProfileId = executionContext.ValidationOnlyContext
                        ? H5056ExecutionProfiles.ValidationOnlyExecutionProfileId
                        : H5056ExecutionProfiles.ReconciledProduction.ProfileId,
                    HeatingPeriod = heatingPeriod,
                    HeatingGeneration = full.HeatingGeneration,
                    RequiredHeatingGeneratorInletKilowattHours = full.RequiredHeatingGeneratorInletKilowattHours,
                    ReferenceHeatPumpIntervals = full.ReferenceHeatPumpIntervals,
                    ReferenceHeatPumpCrossClassCells = full.ReferenceHeatPumpCrossClassCells,
                    BivalentJointCells = full.BivalentJointCells,
                    BivalentDispatchTrace = full.BivalentDispatchTrace,
                    PhysicalBackupMonths=full.PhysicalBackupMonths,
                    PhysicalSecondaryBoiler=full.PhysicalSecondaryBoiler,
                    HourlyDiagnosticMonths = full.HourlyDiagnosticMonths,
                    DhwLosses = full.DhwLosses,
                    AuxiliaryEnergy = full.AuxiliaryEnergy,
                    FinalBalance = full.FinalBalance,
                    HeatingDistribution = full.HeatingDistribution,
                    HeatingStorage = full.HeatingStorage,
                    AnnexDAggregation = annexD,
                    AirHeating = full.AirHeating,
                    Section17Indicators = full.Section17Indicators,
                    GeneratorClassification = definition.GeneratorClassification,
                    NativeGeneratorIdentity = definition.NativeGeneratorIdentity,
                    En48NativeGenerationSource = en48Source
                });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                serviceSourceHeld=ex is H5056SourceUnavailableException or H5056UnallocatedCombinedGenerationLossException;
                serviceCapacityHeld |= ex is H5056HeatPumpCapacityException;
                diagnostics.Add(Error("EAW-H5056-POST-003", $"H 5056-1 full system calculation failed: {ex.Message}", pre.ZoneId));
            }
        }

        return new H5056HeatingDhwResult(preBalance, zones, Order(diagnostics))
        {
            HeatingPeriods = heatingPeriods,
            ServiceSourceHeld=serviceSourceHeld,
            ServiceCapacityHeld=serviceCapacityHeld
        };
    }

    internal static H5056HeatPumpTemperatureFrequencyInput ResolveHeatPumpTemperatureFrequency(
        EawProject project,
        ClimateResult calculationClimate, bool diagnosticSiteFrequency = false, bool referenceSiteFrequency = false, bool meanCentered = false)
    {
        if (calculationClimate.MonthlyDailyTemperatureAmplitudeKelvin is not null &&
            calculationClimate.MonthlyTemperatureAmplitudeKelvin is not null)
        {
            return new H5056HeatPumpTemperatureFrequencyInput(
                calculationClimate.MonthlyDailyTemperatureAmplitudeKelvin,
                calculationClimate.MonthlyTemperatureAmplitudeKelvin,
                calculationClimate.ClimateRegionCode,
                UsesReferenceMonthlyClimateWithSiteAnnexCFrequency: false,
                H5056HeatPumpGenerationCalculator.InterpretationProfileId,
                $"H 5056-1 §9.1 and B 8110-5 Annex C: site-climate temperature-frequency distribution for region {calculationClimate.ClimateRegionCode}.") { DiagnosticMeanCentered = meanCentered };
        }

        // H 5056-1 §9.1 requires the temperature-frequency distribution at the building site and
        // permits the B 8110-5 Annex-C semi-synthetic model when measured values are unavailable.
        // In an H 5050 reference-climate branch, the monthly reference temperatures remain unchanged;
        // only the Annex-C amplitudes are resolved from the physical building location.  This mixed
        // contract is explicit and profile-bound rather than silently replacing missing RK amplitudes by zero.
        if (!double.IsFinite(project.Location.ElevationMetres))
            throw new InvalidOperationException(
                "EAW-H5056-HP-CLIMATE-002: reference-climate heat-pump frequency materialization requires a finite physical building elevation.");

        var cadastral = project.Location.CadastralCommunityNumber;
        var repository = new At2025ClimateDataRepository();
        if (!cadastral.HasValue && !string.IsNullOrWhiteSpace(project.Location.Municipality))
        {
            var elevation = project.Location.ElevationMetres;
            var matches = repository.FindLocationsByName(project.Location.Municipality)
                .Where(x => elevation >= x.ElevationMinimumMetres && elevation <= x.ElevationMaximumMetres)
                .ToArray();
            if (matches.Length == 1) cadastral = matches[0].CadastralCommunityNumber;
        }
        if (!cadastral.HasValue)
            throw new InvalidOperationException(
                "EAW-H5056-HP-CLIMATE-003: reference-climate heat-pump frequency materialization could not resolve a unique cadastral location.");

        var siteClimate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
            ClimateBasis.Site, cadastral, project.Location.ElevationMetres, Array.Empty<SurfaceOrientation>()));
        if (siteClimate.MonthlyDailyTemperatureAmplitudeKelvin is null || siteClimate.MonthlyTemperatureAmplitudeKelvin is null)
            throw new InvalidOperationException(
                "EAW-H5056-HP-CLIMATE-004: B 8110-5 Annex-C amplitude rows are unavailable for the resolved building location.");

        return new H5056HeatPumpTemperatureFrequencyInput(
            siteClimate.MonthlyDailyTemperatureAmplitudeKelvin,
            siteClimate.MonthlyTemperatureAmplitudeKelvin,
            siteClimate.ClimateRegionCode,
            UsesReferenceMonthlyClimateWithSiteAnnexCFrequency: !diagnosticSiteFrequency,
            diagnosticSiteFrequency ? (referenceSiteFrequency ? "AT2025-H5056-B12U-REFERENCE-SITE-FREQUENCY-DIAGNOSTIC-v1" : "AT2025-H5056-B11L-SITE-FREQUENCY-ONLY-DIAGNOSTIC-v1") : H5056HeatPumpGenerationCalculator.ReferenceFrequencyInterpretationProfileId,
            diagnosticSiteFrequency ? $"{(referenceSiteFrequency ? "B12U" : "B11L")} validation only: H 5056-1 §9.1 site-frequency means and Annex C amplitudes for {siteClimate.ClimateRegionCode}; RK building climate unchanged; source admission HOLD." : $"H 5056-1 §9.1 temperature-frequency-at-building-site contract with B 8110-5 Annex C amplitudes for region {siteClimate.ClimateRegionCode}; H 5050 reference monthly temperatures are retained. Profile {H5056HeatPumpGenerationCalculator.ReferenceFrequencyInterpretationProfileId}.")
        { DiagnosticFrequencyMonthlyMeans = diagnosticSiteFrequency ? siteClimate.MonthlyOutdoorTemperatureCelsius : null, DiagnosticMeanCentered = meanCentered };
    }

    public static double ResolveZoneReferenceArea(EawProject project, EawUseZone zone)
    {
        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
            zone.ConditionedNetFloorAreaSquareMetres is { } ngf && ngf > 0.0)
            return ngf;

        return GrossFloorAreaReferenceFactor * zone.ConditionedGrossFloorAreaSquareMetres;
    }

    private static Diagnostic Error(string code, string message, ZoneId zoneId) =>
        new(code, DiagnosticSeverity.Error, message, zoneId.Value);

    private static IReadOnlyList<Diagnostic> Order(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(x => x.Severity).ThenBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.ObjectId, StringComparer.Ordinal).ToArray();
}

/// <summary>Connect the H5056 post-recovery service inlets to installed machines.
/// A monthly inlet is a demand, never a declaration of available capacity.
/// Interval controls and conversion remain with the applicable equipment operator.</summary>
public sealed class H5056CoupledPlant
{
    private readonly EawTechnicalSystemModel model;
    private readonly EawCanonicalGeneratorDispatch.Binding space;
    private readonly EawCanonicalGeneratorDispatch.Binding water;
    public H5056CoupledPlant(EawTechnicalSystemModel installed,ZoneId zone)
    {
        model=installed;
        var topology=EawTechnicalSystemTopologyResolver.Resolve(model);
        if(!topology.IsCalculationReady)throw new InvalidOperationException("Incomplete coupled thermal network.");
        var bindings=EawCanonicalGeneratorDispatch.BindServices(topology,
            new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.DomesticHotWater});
        EawCanonicalGeneratorDispatch.Binding Path(EawTechnicalService service)
        {
            var paths=bindings.Where(b=>b.Path.ZoneId==zone&&b.Path.Service==service).ToArray();
            if(paths.Length!=1)throw new InvalidOperationException("One resolved inlet per zone and service required: "+service);
            return paths[0];
        }
        space=Path(EawTechnicalService.SpaceHeating);
        water=Path(EawTechnicalService.DomesticHotWater);
    }

    // Combined operating duty belongs to each independently materialized
    // stored plant, regardless of which of its service ledger rows are selected.
    public bool CombinedStoredReference {get;init;}
    // Set only on the independently materialized §8.2 space benchmark. The
    // checked selected-water receipt may own building feedback, not its duty.
    public bool IndependentSpaceReference {get;init;}

    // The RefVent thermal service uses calculated Eq.60–63 fractions on
    // the coupled NWG air/cooling boundary. Preserve the installed graph
    // and its full-active-month calendar for Actual.
    internal bool ReferenceAirPeriod {get;private set;}
    public H5056CoupledPlant ForReferenceAirPeriod(H5056HeatingDhwDefinition definition)
    {
        if(CombinedStoredReference || Operation is not null ||
           !H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(definition) ||
           ResolveSharedSecondaryExchanger(definition) is null)
            throw new InvalidOperationException("Reference air period requires one shared NWG exchanger.");
        var copy=(H5056CoupledPlant)MemberwiseClone();
        copy.ReferenceAirPeriod=true;
        return copy;
    }

    internal sealed record LocalOperation(H5056HeatingDhwDefinition Definition,
        H5056ZoneHeatingPeriodResult Period,bool CylinderBank,double? InfraredFactor,H5056LocalHeatPumpEquipment? Groundwater);
    internal LocalOperation? Operation {get;private set;}

    // State-local copy. Never replace the building or ventilation calendar.
    public H5056CoupledPlant ForInstalledServices(H5056HeatingDhwDefinition d,EawProject project,
        H5056HeatingPeriodResult periods,double characteristicLength,H5056LocalHeatPumpEquipment? equipment)
    {
        if(CombinedStoredReference || d.DirectEquipmentRows is null || d.GeneratorClassification is not null ||
           d.PhysicalHeatPumpServices is not null || project.UseZones.Count!=1 || periods.Zones.Count!=1 ||
           !periods.ExecutableHeatingPeriodClosed || space.Path.ZoneId!=d.ZoneId || periods.Zones[0].ZoneId!=d.ZoneId ||
           space.Candidates.Count!=1 || water.Candidates.Count!=1) return this;
        var carrier=H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(d);
        var independent=IsIndependentCylinder(d,water.RequireSingleGenerator(),water.Path.StorageUnitIds.SingleOrDefault());
        var bank=H5056ActualReferenceMethod.IsGasAbsorption(d) &&
            d.DhwTopology?.LossInput is {LocalStorageUnitCount:>0} bankRow &&
            d.HeatingDistributionAuthoring is {DistributionLengthMetres:0,RiserLengthMetres:0} &&
            RequireCylinderBank(d,bankRow)>0;
        var localHp=independent && H5056ActualReferenceMethod.IsElectricalHeatPump(d) &&
            d.HeatingDistributionAuthoring is {DistributionLengthMetres:0,RiserLengthMetres:0};
        if(!bank && !localHp && !(independent && carrier.HasValue)) return this;
        var period=periods.Zones[0];
        _=H5056CombinedServiceCalendar.ServiceFractions(period,"Local service calendar");
        double? factor=null;
        if(carrier==H5056EnergyCarrier.Electricity && H5056ActualReferenceMethod.IsInfrared(d) &&
           d.DhwTopology?.LossInput is {DistributionAndRiserApplicable:false,HasCirculation:false} &&
           d.HeatingDistributionAuthoring is null && d.HeatingStorageAuthoring is null)
            factor=H5056ActualReferenceMethod.LightInfraredFactor(
                project.UseZones.Single().ConstructionMassClass==ConstructionMassClass.Light,characteristicLength,
                period.Months.Sum(m=>m.UsefulHeatingDemandForMonthStateKilowattHours)/project.Building.ConditionedGrossFloorAreaSquareMetres);
        var result=(H5056CoupledPlant)MemberwiseClone();
        if(localHp && equipment is not null &&
           (equipment.Validate(true).NominalHeatPumpKilowatts!=space.Candidates[0].NominalKw ||
            d.Overrides?.NominalHeatingPowerKilowatts!=equipment.NominalHeatPumpKilowatts))
            throw new InvalidOperationException("Groundwater heat pump and connected compressor rating differ.");
        result.Operation=new(d,period,bank,factor,localHp?equipment:null);
        return result;
    }

    internal string RequireStoredReferenceOwner(H5056HeatingDhwDefinition definition)
    {
        var owner=space.RequireSingleGenerator();
        if(space.Path.ZoneId!=definition.ZoneId || water.RequireSingleGenerator()!=owner ||
           definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
               LossInput:{SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectPost1994}} waterSystem ||
           waterSystem.GeneratorPhysicalId!=owner || water.Path.StorageUnitIds.Count!=1 ||
           (model.GeneratorUnits.Single(g=>g.Id==owner).EquipmentMultiplicity??1)!=1)
            throw new InvalidOperationException("Stored reference requires one shared generator and one DHW cylinder.");
        return owner;
    }

    // The released storage-free secondary-exchanger service row has a
    // previously qualified common-drive engineering interpretation. Bind
    // that interpretation to the actual graph rather than a case/provider.
    // The row and graph do not certify normative pump topology or runtime.
    public string? ResolveSharedSecondaryExchanger(H5056HeatingDhwDefinition definition)
    {
        if(!H5056ActualReferenceMethod.IsCoupledNwgSecondary(definition))
        {
            if(definition.DirectEquipmentRows is not {Generation:{Route:H5056HeatingGenerationRoute.CombinedDistrictSecondary,
                    HasDhwStorage:false,SystemUnitCount:1},
                Dhw:{StorageType:H5056DhwStorageType.None,SystemUnitCount:1},
                Auxiliaries:{SystemUnitCount:1,HasHydronicHeatingDistributionPump:true,
                    HasDhwHeatExchangerChargingPump:true,HasDhwStorageChargingPump:false,HasHeatingStorageChargingPump:false}} rows||
               definition.GeneratorClassification is {IndependentProductionGenerator:true}||definition.Overrides is not null||
               definition.ActualDhwServiceRating is not null||definition.ActualHeatingServiceRating is not null||
               definition.HeatingStorageAuthoring is not null||definition.StorageTopology.Count!=0||
               definition.DhwTopology is {GeneratorConnection:not H5056DhwGeneratorConnection.SharedHeatingGenerator})
                return null;
            rows.RequireProductionSourceRows(definition);
        }
        if(space.Path.ZoneId!=definition.ZoneId||space.Candidates.Count!=1||water.Candidates.Count!=1||
           space.Path.StorageUnitIds.Count!=0||water.Path.StorageUnitIds.Count!=0)
            return null;
        var owner=space.RequireSingleGenerator();
        if(water.RequireSingleGenerator()!=owner||
           definition.DhwTopology is {} declared&&declared.GeneratorPhysicalId!=owner||
           model.GeneratorUnits.Single(g=>g.Id==owner) is not {TechnologyId:"DISTRICTHEATING"} machine||
           (machine.EquipmentMultiplicity??1)!=1||
           !machine.Services.HasFlag(EawTechnicalService.SpaceHeating)||
           !machine.Services.HasFlag(EawTechnicalService.DomesticHotWater))
            return null;
        return owner;
    }

    // The existing authored heating buffer can serve both residual loads.
    // It is distinct from a DHW cylinder; its explicit physical ID, if
    // present in the graph, must be the same on both paths.
    internal MonthlyValues<EnergyKWh>? LocalFanEnergy {get;private set;}

    // Local monthly plant owns air renewal only when no separate RLT is posted.
    // Eq.9 defines the comparison volume. Installed B8110 airflow stays untouched.
    public H5056CoupledPlant WithLocalAirRenewal(H5056HeatingDhwDefinition definition,
        EawProject project,IUsageProfileService profiles,MonthlyDemandResult fanBalance)
    {
        if(CombinedStoredReference||Operation is not null||LocalFanEnergy is not null||
           ResolveSolarBufferBoiler(definition) is null||
           project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||
           project.UseZones.Count!=1||project.VentilationDefinitions.Count!=1||
           project.VentilationDefinitions[0] is not {Mode:VentilationMode.Mechanical,MechanicalVentilatedVolumeFraction:1})
            throw new InvalidOperationException("Local air renewal requires a single full-coverage residential plant.");
        var zone=project.UseZones.Single();
        var demand=fanBalance.Zones.Single();
        if(zone.Id!=definition.ZoneId||demand.ZoneId!=zone.Id||
           !project.VentilationDefinitions[0].ZoneIds.SequenceEqual(new[]{zone.Id}))
            throw new InvalidOperationException("Local fan zone mismatch.");
        var volume=H5050_1.H5050ReferenceVentilationConventions.ReferenceEffectiveAirVolumeCubicMetres(
            zone.ConditionedGrossFloorAreaSquareMetres);
        var flow=volume*profiles.Resolve(zone.UsageProfileId).HygienicAirChangePerHour;
        double Sfp(bool extract)=>H5057NormativeDefaults.DefaultSpecificFanPower(
            H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily,false,extract)
            ??throw new InvalidOperationException("Missing Table 2 air renewal SFP.");
        var power=flow*(Sfp(false)+Sfp(true))/3600/1000;
        if(!double.IsFinite(power)||power<=0||demand.HeatingDemand.ToArray().Any(q=>!double.IsFinite(q)||q<0))
            throw new InvalidOperationException("Invalid local fan power or heating calendar.");
        var copy=(H5056CoupledPlant)MemberwiseClone();
        copy.LocalFanEnergy=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
            demand.HeatingDemand[m]>1e-12?power*24*DateTime.DaysInMonth(2025,m+1):0));
        return copy;
    }

    public bool HasLocalSolarBuffer(H5056HeatingDhwDefinition definition)=>ResolveSolarBufferBoiler(definition) is not null;

    internal string? ResolveSolarBufferBoiler(H5056HeatingDhwDefinition definition)
    {
        if(definition.DirectEquipmentRows is not {Generation:{Route:H5056HeatingGenerationRoute.CombinedBoiler,
                IsBoiler:true,Modulating:true,HasDhwStorage:false,SystemUnitCount:1,
                Fuel:H5056BoilerFuel.Solid},
            Dhw:{StorageType:H5056DhwStorageType.None,SystemUnitCount:1}} rows||
           definition.GeneratorClassification is {IndependentProductionGenerator:true}||
           definition.ActualHeatingServiceRating is not null||definition.ActualDhwServiceRating is not null||
           definition.SolarStorageLossOwnership is not null||definition.PhysicalHeatPumpServices is not null||
           definition.HeatingStorageAuthoring is not {HasSolarRegister:true,SolarRegisterConnectionsInsulated:true} buffer||
           definition.DhwTopology is {GeneratorConnection:not H5056DhwGeneratorConnection.SharedHeatingGenerator}||
           !H5056ActualReferenceMethod.IsSolarWoodchip(definition)||
           space.Path.ZoneId!=definition.ZoneId||space.Candidates.Count!=1||water.Candidates.Count!=1)
            return null;
        rows.RequireProductionSourceRows(definition);
        if(space.Path.StorageUnitIds.Count!=0||water.Path.StorageUnitIds.Count!=0)
            return null; // Actual graph storage dispatch has its own independent solar posting.
        var owner=space.RequireSingleGenerator();
        if(water.RequireSingleGenerator()!=owner||
           definition.DhwTopology is {} declared&&declared.GeneratorPhysicalId!=owner||
           model.GeneratorUnits.Single(g=>g.Id==owner) is not {TechnologyId:"BOILER"} machine||
           (machine.EquipmentMultiplicity??1)!=1||
           !machine.Services.HasFlag(EawTechnicalService.SpaceHeating)||
           !machine.Services.HasFlag(EawTechnicalService.DomesticHotWater))
            return null;
        return owner;
    }

    public sealed record Inlets(string? FixedHeatingOwner,string WaterOwner,string? TankId,
        int CylinderCount,double UnitWeight,MonthlyValues<EnergyKWh> Heating,MonthlyValues<EnergyKWh> Dhw)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056ServiceBalanceMonth>? ServiceMonths {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public bool ProcessRecoveryCalendar {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<double>? ServiceFractions {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public H5056MonthlySystemLedger? ServiceLedger {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<double>? HeatingRecovery {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<double>? TransferLoss {get;internal init;}
        // Runtime graph authority, not a normative source-closure claim.
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056HeatingGenerationMonthDiagnostic>? SolarBoilerMonths {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056RenewableSpecialRoutes.CollectorServiceMonth>? SolarServiceMonths {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056RenewableSpecialRoutes.CollectorAuxiliaryMonth>? SolarAuxiliaryMonths {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056HeatingGenerationMonthDiagnostic>? BoilerMonths {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? BoilerAuxiliaries {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public string? SharedSecondaryExchangerOwner {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public MonthlyValues<EnergyKWh>? SeparateExchangerHeatCredit {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? LocalServiceAuxiliaries {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<H5056ReferenceHeatPumpIntervalReceipt>? GroundwaterIntervals {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<double>? LocalHeatingDays {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public double? LocalInfraredFactor {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore]
        public bool LocalCylinderBank {get;internal init;}
        public bool IndependentElectricWater {get;init;}
        public MonthlyValues<EnergyKWh>? IndependentWaterElectricity {get;init;}
        // Annex D computes the physical mean unit first. Keep its original
        // inlet and exact multiplicity for conversion, but expose a separate
        // building-scale boundary for coupled settlement and qualification.
        // Fractional virtual dwelling counts are energy weights, never device counts.
        [System.Text.Json.Serialization.JsonIgnore]
        public MonthlyValues<EnergyKWh> BuildingHeating => AtBuildingScale(Heating);
        [System.Text.Json.Serialization.JsonIgnore]
        public MonthlyValues<EnergyKWh> BuildingDhw => AtBuildingScale(Dhw);
        [System.Text.Json.Serialization.JsonIgnore]
        public MonthlyValues<EnergyKWh>? BuildingWaterElectricity => IndependentWaterElectricity is {} e?AtBuildingScale(e):null;
        private MonthlyValues<EnergyKWh> AtBuildingScale(MonthlyValues<EnergyKWh> input)
        {
            if(!double.IsFinite(UnitWeight)||UnitWeight<=0||
                input.ToArray().Any(v=>!double.IsFinite(v)||v<0||!double.IsFinite(v*UnitWeight)))
                throw new InvalidOperationException("Invalid graph-owned Annex D energy basis.");
            return UnitWeight==1?input:H5056AnnexD.Scale(input,UnitWeight);
        }
        [System.Text.Json.Serialization.JsonIgnore]
        public WaterDispatch? Conversion {get;internal init;}
    }

    public sealed class WaterDispatch
    {
        public string Owner {get;}
        public string Tank {get;}
        public IReadOnlyList<H5056PhysicalThermalOperation.DirectElectricDhwBalance> Months {get;}
        internal WaterDispatch(string owner,string tank,Func<int,H5056PhysicalThermalOperation.DirectElectricDhwBalance> resolve)
        {
            Owner=owner;
            Tank=tank;
            Months=Array.AsReadOnly(Enumerable.Range(0,12).Select(m=>
            {
                var point=resolve(m);
                if(!double.IsFinite(point.Inlet)||point.Inlet<0||!double.IsFinite(point.GenerationLoss)||
                   point.GenerationLoss<0||!double.IsFinite(point.Electricity)||point.Electricity<0||
                   Math.Abs(point.Inlet+point.GenerationLoss-point.Electricity)>1e-8)
                    throw new InvalidOperationException("Unbalanced local water conversion.");
                return point;
            }).ToArray());
        }
    }

    // A noncirculating indoor immersion heater can run at prebalance when
    // every active pipe segment is independent of outdoor temperature.
    internal WaterDispatch? DispatchLocalWater(H5056HeatingDhwDefinition definition,
        MonthlyValues<EnergyKWh> useful,H5056DhwLossDiagnostics losses)
    {
        if(definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric,
           LossInput:{StorageLocation:H5056PipeLocation.Conditioned,StorageHasElectricImmersionHeater:true,
               StorageHasSolarRegister:false,HasCirculation:false,
               LocalStorageUnitCount:null} row} declared ||
           definition.ActualDhwServiceRating is not null||definition.PhysicalHeatPumpServices is not null)
            return null;
        if(losses.DistributionLengthPerSystemMetres>0&&row.DistributionLocation!=H5056PipeLocation.Conditioned||
           losses.RiserLengthPerSystemMetres>0&&row.RiserLocation!=H5056PipeLocation.Conditioned)
            return null;
        var owner=water.RequireSingleGenerator();
        var tank=model.StorageUnits.Single(t=>t.Id==water.Path.StorageUnitIds.Single());
        var machine=model.GeneratorUnits.Single(g=>g.Id==owner);
        if(!IsIndependentCylinder(definition,owner,tank.Id)||space.Path.ZoneId!=definition.ZoneId||
           declared.GeneratorPhysicalId!=owner||tank.Services!=EawTechnicalService.DomesticHotWater||
           machine.Ports.Single(p=>p.Role==EawEnergyPortRole.DrivingEnergy).CarrierId!="ELECTRICITY"||
           (tank.EquipmentMultiplicity??1)!=row.SystemUnitCount||(machine.EquipmentMultiplicity??1)!=row.SystemUnitCount||
           losses.SystemUnitCount!=row.SystemUnitCount||losses.Preset!=definition.Preset||
           losses.UnconditionedDistributionLosses.AnnualSum!=0||losses.UnconditionedStorageLosses.AnnualSum!=0||
           row.StorageVolumeLitres is double volume&&
             (volume!=losses.StorageVolumePerSystemLitres||tank.VolumeLitres!=volume*row.SystemUnitCount))
            throw new InvalidOperationException("Local water dispatch differs from the physical service path.");
        return new WaterDispatch(owner,tank.Id,m=>H5056PhysicalThermalOperation.ResolveDirectElectricDhw(
            useful[m],losses.EmissionLosses[m],losses.DistributionLosses[m],losses.StorageLosses[m]));
    }

    /// <summary>Bind the existing local cylinder and its existing heat source.
    /// No generator, fuel, storage volume or usage schedule is synthesized.</summary>
    public H5056HeatingDhwDefinition BindLocalWater(H5056HeatingDhwDefinition input)
    {
        if(input.DhwTopology is not null||input.NativeGeneratorIdentity is not null||
           input.GeneratorClassification is not null||input.DirectEquipmentRows is not {} rows||
           rows.Generation is not {Route:H5056HeatingGenerationRoute.RoomHeaterOrStove} generation||
           rows.Dhw is not {HasCirculation:false,StorageHasSolarRegister:false,
               StorageType:H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.DirectElectric1989To1993
                    or H5056DhwStorageType.DirectElectricPost1994} loss)
            return input;
        rows.RequireProductionSourceRows(input);
        var fuel=H5056HeatingGenerationCatalog.ReleasedLocalHeatingCarrier(generation);
        if(fuel is null)return input;
        var heater=model.GeneratorUnits.Single(g=>g.Id==space.RequireSingleGenerator());
        var cylinder=model.GeneratorUnits.Single(g=>g.Id==water.RequireSingleGenerator());
        var tank=model.StorageUnits.Single(s=>s.Id==water.Path.StorageUnitIds.Single());
        static string? Driver(EawGeneratorUnit g)=>g.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input&&
            p.Role==EawEnergyPortRole.DrivingEnergy).CarrierId;
        if(space.Path.ZoneId!=input.ZoneId||heater.Id==cylinder.Id||heater.Services!=EawTechnicalService.SpaceHeating||
           cylinder.Services!=EawTechnicalService.DomesticHotWater||cylinder.TechnologyId!="DIRECT_ELECTRIC_DHW"||
           Driver(cylinder)!="ELECTRICITY"||tank.Services!=EawTechnicalService.DomesticHotWater||
           space.Path.StorageUnitIds.Contains(tank.Id)||(tank.EquipmentMultiplicity??1)!=loss.SystemUnitCount||
           (cylinder.EquipmentMultiplicity??1)!=loss.SystemUnitCount||(heater.EquipmentMultiplicity??1)!=generation.SystemUnitCount||
           generation.SystemUnitCount!=loss.SystemUnitCount||
           (fuel==H5056EnergyCarrier.Biomass
               ?heater.TechnologyId!="INDIVIDUAL_STOVE"||Driver(heater)!="BIOMASS"
               :fuel!=H5056EnergyCarrier.NaturalGas||heater.TechnologyId!="GAS_ROOM_HEATER"||Driver(heater)!="NATURAL_GAS"))
            throw new InvalidOperationException("Local heater, cylinder or service inventory differs from the released graph.");
        var topology=new H5056DhwPhysicalTopology(loss,H5056DhwGeneratorConnection.IndependentDirectElectric,
            cylinder.Id,loss.Source).Validate();
        var bound=input with {DhwTopology=topology};
        if(H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(bound)!=fuel)
            throw new InvalidOperationException("Local service carrier changed while binding the cylinder.");
        return bound;
    }

    public sealed record AlternativeSources(EawCanonicalGeneratorDispatch.Binding Heating,
        string CompressorId,string BackupId,double? BackupKw)
    {
        public bool CompressorOwns(double outsideCelsius) =>
            Heating.EligibleTemperatureClass(outsideCelsius,false).Single()==CompressorId;
    }

    // One binding for charging, space heat and every temperature class.
    // The compressor rating is never a substitute for a backup nameplate.
    public AlternativeSources RequireAlternative(ZoneId zone,double balanceCelsius,double compressorKw)
    {
        if(space.Path.ZoneId!=zone||space.Mode!=EawDispatchMode.BivalentAlternative||
           space.Candidates.Count!=2||space.Constraints.Count!=1||
           space.Constraints[0].Value!=balanceCelsius||!double.IsFinite(balanceCelsius)||
           !double.IsFinite(compressorKw)||compressorKw<=0)
            throw new InvalidOperationException("Alternative plant zone, ratings or control differ from the service definition.");
        var compressor=space.Candidates[0];
        var backup=space.Candidates[1];
        if(water.RequireSingleGenerator()!=compressor.GeneratorId||
           (compressor.NominalKw is double k&&k!=compressorKw)||
           (backup.NominalKw is double b&&(!double.IsFinite(b)||b<=0))||
           model.GeneratorUnits.Single(g=>g.Id==compressor.GeneratorId).TechnologyId!="HEAT_PUMP"||
           model.GeneratorUnits.Single(g=>g.Id==backup.GeneratorId).TechnologyId!="LOG_WOOD_BOILER"||
           space.EligibleTemperatureClass(balanceCelsius,false).Single()!=compressor.GeneratorId)
            throw new InvalidOperationException("Alternative heat pump, backup or cylinder owner mismatch.");
        return new(space,compressor.GeneratorId,backup.GeneratorId,backup.NominalKw);
    }

    // Annex D has already separated the dwelling weight from the equipment
    // inventory. Only a branch-only, single-stage local transfer station can
    // use the tertiary-only comparison boundary. A common two-pipe network
    // or an independently declared exchanger pump must keep its own balance.
    internal bool OwnsLocalTertiaryStation(H5056HeatingDhwDefinition d,double dwellings)
    {
        if(d.DirectEquipmentRows is not {GeneratorKind:H5056GeneratorKind.DistrictHeating,
               Generation:{Route:H5056HeatingGenerationRoute.CombinedDistrictTertiary,HasDhwStorage:true},
               Auxiliaries:{SourceTranscribed:false,HasHydronicHeatingDistributionPump:true,
                   HasDhwStorageChargingPump:true,HasDhwCirculationPump:false,HasHeatingStorageChargingPump:false}} rows ||
           d.GeneratorClassification is not null || d.Overrides is not null || d.HeatingStorageAuthoring is not null ||
           H5056ActualReferenceMethod.IsTwoPipe(d) ||
           d.HeatingDistributionAuthoring is not {DistributionLengthMetres:0,RiserLengthMetres:0} ||
           d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
               LossInput:{StorageType:H5056DhwStorageType.IndirectPost1994,DistributionAndRiserApplicable:false,
                   HasCirculation:false,LocalStorageUnitCount:null}} connection ||
           space.Path.ZoneId!=d.ZoneId || space.Candidates.Count!=1 || water.Candidates.Count!=1 ||
           space.Path.StorageUnitIds.Count!=0 || water.Path.StorageUnitIds.Count!=1)
            return false;
        rows.RequireProductionSourceRows(d);
        var count=H5056AnnexD.InstalledMultiplicity(d);
        var owner=space.RequireSingleGenerator();
        return count==dwellings && connection.LossInput.SystemUnitCount==count &&
            owner==connection.GeneratorPhysicalId && owner==water.RequireSingleGenerator() &&
            model.GeneratorUnits.Single(g=>g.Id==owner) is {TechnologyId:"DISTRICTHEATING"} unit &&
            unit.EquipmentMultiplicity==count &&
            model.StorageUnits.Single(t=>t.Id==water.Path.StorageUnitIds[0]).EquipmentMultiplicity==count;
    }

    public int RequireCylinderBank(H5056HeatingDhwDefinition definition,H5056DhwLossInput loss)
    {
        var owner=water.RequireSingleGenerator();
        if(space.Path.ZoneId!=definition.ZoneId||space.RequireSingleGenerator()!=owner||
           definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator} connection||
           connection.GeneratorPhysicalId!=owner||connection.LossInput!=loss||
           loss.SystemUnitCount!=1||loss.LocalStorageUnitCount is not int count||count<1||
           loss.StorageType!=H5056DhwStorageType.IndirectHeatPumpPost1994||loss.DistributionAndRiserApplicable||
           loss.HasCirculation||loss.StorageHasElectricImmersionHeater||loss.StorageHasSolarRegister||
           water.Path.StorageUnitIds.Count!=1||space.Path.StorageUnitIds.Intersect(water.Path.StorageUnitIds).Any()||
           (model.GeneratorUnits.Single(g=>g.Id==owner).EquipmentMultiplicity??1)!=1)
            throw new InvalidOperationException("Local cylinders require a single connected central charging source and separate storage ownership.");
        var tank=model.StorageUnits.Single(t=>t.Id==water.Path.StorageUnitIds[0]);
        if(tank.Services!=EawTechnicalService.DomesticHotWater||(tank.EquipmentMultiplicity??1)!=count||
           loss.StorageVolumeLitres is double volume&&tank.VolumeLitres!=volume*count)
            throw new InvalidOperationException("DHW cylinder bank differs from the connected inventory.");
        return count;
    }

    private bool IsIndependentCylinder(H5056HeatingDhwDefinition definition,string waterId,string? tankId)
        =>definition.DhwTopology is {
            GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric,
            LossInput:{StorageType:H5056DhwStorageType.DirectElectricPre1989 or
                H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPost1994}}
            &&tankId is not null&&space.Candidates.All(c=>c.GeneratorId!=waterId)&&
            !space.Path.StorageUnitIds.Contains(tankId)&&
            model.GeneratorUnits.Single(g=>g.Id==waterId) is {
                TechnologyId:"DIRECT_ELECTRIC_DHW",Services:EawTechnicalService.DomesticHotWater};

    public Inlets Resolve(H5056HeatingDhwDefinition definition,MonthlyValues<EnergyKWh> heating,
        MonthlyValues<EnergyKWh> dhw,double unitWeight)
    {
        if(space.Path.ZoneId!=definition.ZoneId||!double.IsFinite(unitWeight)||unitWeight<=0)
            throw new InvalidOperationException("Invalid heating inlet zone or mean-unit basis.");
        var waterId=water.RequireSingleGenerator();
        if(definition.DhwTopology is {} declared&&declared.GeneratorPhysicalId!=waterId)
            throw new InvalidOperationException("DHW generator differs from the resolved service owner.");
        var tankId=water.Path.StorageUnitIds.SingleOrDefault();
        var count=tankId is null?0:model.StorageUnits.Single(t=>t.Id==tankId).EquipmentMultiplicity??1;
        var rows=new List<EawMonthlyGeneratorInlets.Contribution>{
            new(waterId,EawTechnicalService.DomesticHotWater,water.Path.EmissionId,dhw)};
        string? heatId=null;
        if(space.Candidates.Count==1)
        {
            heatId=space.RequireSingleGenerator();
            if(definition.NativeGeneratorIdentity is {} source&&source.GeneratorId!=heatId)
                throw new InvalidOperationException("Heating generator differs from the declared machine.");
            rows.Add(new(heatId,EawTechnicalService.SpaceHeating,space.Path.EmissionId,heating));
        }
        else
        {
            // The plant operator allocates this inlet by temperature class or
            // by priority using actual interval availability, never a rating ratio.
            var temperature=space.Mode==EawDispatchMode.BivalentAlternative&&space.Candidates.Count==2&&
                H5056ResolvedHeatingEquipment.GeneratorKind(definition)==H5056GeneratorKind.BivalentHeatPump&&
                space.Candidates[0].GeneratorId==waterId;
            var priority=space.Mode==EawDispatchMode.AlternatePriority&&space.Constraints.Count==0&&
                H5056ResolvedHeatingEquipment.IsHydrogenFuelCell(definition)&&
                space.Candidates.All(c=>c.GeneratorId!=waterId&&c.NominalKw is >0);
            if(!(temperature||priority)||heating.ToArray().Any(v=>!double.IsFinite(v)||v<0))
                throw new InvalidOperationException("Multi-source inlet requires an explicit operating-class dispatch.");
        }
        var groups=EawMonthlyGeneratorInlets.Aggregate(model.GeneratorUnits.Select(g=>g.Id),rows);
        var independentElectricWater=count>0&&IsIndependentCylinder(definition,waterId,tankId);
        return new(heatId,waterId,tankId,count,unitWeight,
            heatId is null?heating:groups.Single(g=>g.GeneratorId==heatId).For(EawTechnicalService.SpaceHeating),
            groups.Single(g=>g.GeneratorId==waterId).For(EawTechnicalService.DomesticHotWater))
            {IndependentElectricWater=independentElectricWater};
    }
}
