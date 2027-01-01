using IVANCALC.Eaw.Grasshopper.Runtime.Authoring;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 7.23.3 production authoring seam.
///
/// Existing Stage-G/H505x objects remain the numerical source of truth.  This class projects the
/// already-resolved production authoring into the provider-neutral Phase 7.23.1/7.23.2 graph and
/// attaches explicit per-zone Emission/Circuit/Plant ownership to Assignment Plan.  It never feeds
/// canonical values back into H5056/H5057/H5058 in this phase.
/// </summary>
public static class CanonicalSystemAuthoringRuntime
{
    public const string SchemaVersion = "7.23.3-production-authoring-seam-1";
    public const string NumericalProviderId = "AT2025-H505X-CURRENT-PRODUCTION";
    private const string SourceId = "STAGE-G/CANONICAL-SYSTEM-AUTHORING/7.23.3";

    public static EawTechnicalSystemProductionResolution Resolve(
        BuildingModelSnapshot model,
        EawBuildingSystems systems)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(systems);

        var heating = systems.Heating
            .Where(x => !x.IsPlaceholder && x.Data is not null)
            .SelectMany(x => x.Data!.CoreDefinitions)
            .GroupBy(x => new { Zone = x.ZoneId.Value, x.Preset, x.SourceId })
            .Select(x => x.Last())
            .ToArray();

        var cooling = systems.Cooling
            .Where(x => !x.IsPlaceholder && x.Data is not null)
            .Select(x => x.Data!.CoreDefinition)
            .GroupBy(x => new { Zones = string.Join("|", x.ZoneIds.Select(z => z.Value).OrderBy(z => z, StringComparer.Ordinal)), x.SystemKind, x.SourceId })
            .Select(x => x.Last())
            .ToArray();

        var rlt = BindRltDefinitions(systems).ToArray();

        var bootstrap = H505xTechnicalSystemBootstrap.Materialize(
            heatingDhw: heating,
            rlt: rlt,
            cooling: cooling,
            sourceId: SourceId);
        var authoringBootstrap = PresetTopologyAuthoringBootstrap.Augment(model, systems, bootstrap.Model);
        var canonicalModel = ReconcileDefaultDistrictOwner(authoringBootstrap.Model,systems);
        var topology = EawTechnicalSystemTopologyResolver.Resolve(canonicalModel);

        var findings = new List<EawTechnicalSystemAuthoringFinding>();
        findings.AddRange(bootstrap.Findings.Select(x => new EawTechnicalSystemAuthoringFinding(
            x.Code,
            x.Severity switch
            {
                H505xBootstrapFindingSeverity.Error => EawTechnicalSystemAuthoringFindingSeverity.Error,
                H505xBootstrapFindingSeverity.Warning => EawTechnicalSystemAuthoringFindingSeverity.Warning,
                _ => EawTechnicalSystemAuthoringFindingSeverity.Information,
            },
            x.Message,
            x.SourceId)));
        findings.AddRange(authoringBootstrap.Findings);
        findings.AddRange(topology.Findings.Select(x => new EawTechnicalSystemAuthoringFinding(
            x.Code,
            x.Severity switch
            {
                EawTopologyResolutionSeverity.Error => EawTechnicalSystemAuthoringFindingSeverity.Error,
                EawTopologyResolutionSeverity.Warning => EawTechnicalSystemAuthoringFindingSeverity.Warning,
                _ => EawTechnicalSystemAuthoringFindingSeverity.Information,
            },
            x.Message,
            x.SourceId ?? SourceId,
            x.ZoneId)));

        var zoneSelections = systems.ZoneSubsystemSelections.ToDictionary(x => x.ZoneId, StringComparer.Ordinal);
        var ownership = new List<EawZoneTechnicalServiceOwnership>();
        foreach (var zone in model.Zones.OrderBy(x => x.LevelIndex).ThenBy(x => x.ComponentIndex).ThenBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            zoneSelections.TryGetValue(zone.ZoneId, out var perZone);
            ownership.Add(ProjectService(zone.ZoneId, "Heating", perZone?.Heating ?? systems.TechnicalSystemSelections?.Heating,
                perZone?.HeatingSource ?? "BUILDING_DEFAULT", EawTechnicalService.SpaceHeating | EawTechnicalService.AirHeating,
                topology, canonicalModel, systems, findings));
            ownership.Add(ProjectService(zone.ZoneId, "Cooling", perZone?.Cooling ?? systems.TechnicalSystemSelections?.Cooling,
                perZone?.CoolingSource ?? "BUILDING_DEFAULT", EawTechnicalService.SpaceCooling | EawTechnicalService.AirCooling,
                topology, canonicalModel, systems, findings));
            ownership.Add(ProjectService(zone.ZoneId, "Ventilation", perZone?.Ventilation ?? systems.TechnicalSystemSelections?.Ventilation,
                perZone?.VentilationSource ?? "BUILDING_DEFAULT", EawTechnicalService.Ventilation,
                topology, canonicalModel, systems, findings));
        }

        findings.Add(new EawTechnicalSystemAuthoringFinding(
            "EAW-TSA-100",
            EawTechnicalSystemAuthoringFindingSeverity.Information,
            $"Projected Stage-G production authoring into canonical topology: zones={model.Zones.Count}; emissions={canonicalModel.Emissions.Count}; circuits={canonicalModel.Circuits.Count}; plants={canonicalModel.Plants.Count}; generators={canonicalModel.GeneratorUnits.Count}. H505x remains authoritative for numerical calculation.",
            SourceId));

        return new EawTechnicalSystemProductionResolution(
            SchemaVersion,
            model.ModelId,
            canonicalModel,
            topology,
            ownership,
            findings,
            NumericalProviderId,
            NumericalProviderAuthoritative: true,
            SourceId);
    }

    // Structural reconciliation only: circuit references are not physical pipe evidence.
    private static EawTechnicalSystemModel ReconcileDefaultDistrictOwner(EawTechnicalSystemModel graph,EawBuildingSystems systems)
    {
        var owner=systems.Heating.Where(h=>h.Data?.Generator.PhysicalOwnerId?.StartsWith("ZONE_MANAGER:DISTRICT:DEFAULT:",StringComparison.Ordinal)==true).Select(h=>h.Data!).ToArray();
        if(owner.Length==0)return graph;
        if(owner.Select(h=>h.Generator.PhysicalOwnerId).Distinct(StringComparer.Ordinal).Count()!=owner.Length ||
            owner.SelectMany(h=>h.ZoneIds).Distinct().Count()!=owner.Sum(h=>h.ZoneIds.Count))
            throw new InvalidOperationException("REF18B: ambiguous default district source");
        foreach(var h in owner.OrderBy(h=>h.Generator.PhysicalOwnerId,StringComparer.Ordinal))graph=ReconcileDistrictOwner(graph,h);
        return graph;
    }

    private static EawTechnicalSystemModel ReconcileDistrictOwner(EawTechnicalSystemModel graph,EawHeatingSystemData h)
    {
        var id=h.Generator.PhysicalOwnerId!;
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        var paths=topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&h.ZoneIds.Contains(p.ZoneId)).ToArray();
        void Need(bool b,string text){if(!b)throw new InvalidOperationException("REF18B: "+text);}
        Need(paths.Length==h.ZoneIds.Count&&paths.Select(p=>p.ZoneId).ToHashSet().SetEquals(h.ZoneIds)&&paths.All(p=>p.IsComplete&&p.GeneratorUnitIds.Count==1&&p.CircuitIds.Count==1&&p.PlantIds.Count==1&&p.StorageUnitIds.Count==0),"unresolved original district paths");
        var aliases=paths.SelectMany(p=>p.GeneratorUnitIds).ToHashSet(StringComparer.Ordinal);
        var oldPlants=paths.SelectMany(p=>p.PlantIds).ToHashSet(StringComparer.Ordinal);
        var gen=graph.GeneratorUnits.Where(g=>aliases.Contains(g.Id)).OrderBy(g=>g.Id,StringComparer.Ordinal).ToArray();
        var plants=graph.Plants.Where(p=>oldPlants.Contains(p.Id)).ToArray();
        Need(gen.Length==paths.Length&&plants.Length==paths.Length&&gen.All(g=>g.TechnologyId=="DISTRICTHEATING"&&g.Services==gen[0].Services&&g.Ports.Count==2&&g.Capabilities.Count==1&&g.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).CarrierId==gen[0].Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).CarrierId)&&plants.All(p=>p.GeneratorUnitIds.Count==1&&aliases.Contains(p.GeneratorUnitIds[0])&&p.StorageUnitIds.Count==0&&p.CircuitIds.Count==1),"district alias contract mismatch");
        Need(!graph.Plants.Any(p=>!oldPlants.Contains(p.Id)&&p.GeneratorUnitIds.Any(aliases.Contains))&&!graph.GeneratorUnits.Any(g=>g.Id==id),"competing generator owner");
        var oldDispatch=plants.Select(p=>p.DispatchPolicyId).ToHashSet(StringComparer.Ordinal);
        Need(graph.DispatchPolicies.Count(p=>oldDispatch.Contains(p.Id))==plants.Length&&graph.DispatchPolicies.Where(p=>oldDispatch.Contains(p.Id)).All(p=>p.Mode==EawDispatchMode.SingleGenerator&&p.GeneratorPriorities.Count==1&&p.Constraints.Count==0),"unexpected original dispatch");
        var oldPorts=gen.SelectMany(g=>g.Ports).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
        var oldOut=gen.SelectMany(g=>g.Ports).Where(p=>p.Direction==EawEnergyPortDirection.Output).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
        Need(graph.Connections.Count(c=>oldOut.Contains(c.FromPortId))==paths.Length&&!graph.Connections.Any(c=>oldPorts.Contains(c.ToPortId)||oldPorts.Contains(c.FromPortId)&&!oldOut.Contains(c.FromPortId)),"unresolved district generator port connections");
        var template=gen[0];var newGen=template with{Id=id,Ports=template.Ports.Select(p=>p with{Id=id+(p.Direction==EawEnergyPortDirection.Output?".OUT":".IN"),OwnerId=id}).ToArray(),Capabilities=new[]{template.Capabilities[0] with{OutputPortId=id+".OUT",NominalOutputKilowatts=h.Generator.RatedPowerKilowatts}},SourceNote="One default building district source; topology only, not MONTHLY settlement."};
        var circuits=plants.SelectMany(p=>p.CircuitIds).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Need(circuits.Length>0,"missing district distribution circuit");
        var oldCircuits=graph.Circuits.Where(c=>circuits.Contains(c.Id,StringComparer.Ordinal)).ToArray();
        Need(oldCircuits.Length==circuits.Length&&oldCircuits.All(c=>c.Services.HasFlag(EawTechnicalService.SpaceHeating)&&c.Medium==oldCircuits[0].Medium),"incompatible district circuit topology");
        // The bootstrap graph creates one circuit alias per zone so that every
        // terminal can be authored independently.  Those aliases are not
        // independent physical networks.  Collapse them at the building-owned
        // boundary while retaining every terminal-facing port and connection.
        var circuitId=id+":CIRCUIT";
        var canonicalCircuit=oldCircuits[0] with
        {
            Id=circuitId,
            Ports=oldCircuits.SelectMany(c=>c.Ports.Select(p=>p with{OwnerId=circuitId})).ToArray(),
            ScopeReferenceId=id,
            SourceNote="One building-owned district circuit; zone terminals remain independent."
        };
        var plant=new EawPlant(id+":PLANT","AT.H5056.PLANT",newGen.Services,new[]{id},Array.Empty<string>(),new[]{circuitId},id+":DISPATCH",SourceId,"One building source and one common distribution circuit.");
        var dispatch=new EawDispatchPolicy(id+":DISPATCH",EawDispatchMode.SingleGenerator,Array.Empty<EawDispatchServicePriority>(),new[]{new EawGeneratorDispatchPriority(id,newGen.Services,1)},Array.Empty<EawDispatchConstraint>(),SourceId);
        var result=graph with{GeneratorUnits=graph.GeneratorUnits.Where(g=>!aliases.Contains(g.Id)).Append(newGen).ToArray(),Plants=graph.Plants.Where(p=>!oldPlants.Contains(p.Id)).Append(plant).ToArray(),Circuits=graph.Circuits.Where(c=>!circuits.Contains(c.Id,StringComparer.Ordinal)).Append(canonicalCircuit).ToArray(),DispatchPolicies=graph.DispatchPolicies.Where(p=>!oldDispatch.Contains(p.Id)).Append(dispatch).ToArray(),Connections=graph.Connections.Select(c=>oldOut.Contains(c.FromPortId)?c with{FromPortId=id+".OUT"}:c).ToArray()};
        var resolved=EawTechnicalSystemTopologyResolver.Resolve(result);
        Need(resolved.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&h.ZoneIds.Contains(p.ZoneId)).Count(p=>p.IsComplete&&p.GeneratorUnitIds.SequenceEqual(new[]{id}))==paths.Length,"reconciled graph has unresolved paths");
        return result;
    }

    private static EawZoneTechnicalServiceOwnership ProjectService(
        string zoneId,
        string authoringService,
        EawSubsystemSelection? selection,
        string authoringSource,
        EawTechnicalService canonicalServices,
        EawTechnicalSystemTopologyResolution topology,
        EawTechnicalSystemModel canonicalModel,
        EawBuildingSystems systems,
        ICollection<EawTechnicalSystemAuthoringFinding> findings)
    {
        var zid = new ZoneId(zoneId);
        var identity = SelectionIdentity(selection);
        if (selection is null)
        {
            findings.Add(new EawTechnicalSystemAuthoringFinding(
                "EAW-TSA-010", EawTechnicalSystemAuthoringFindingSeverity.Warning,
                $"Zone '{zoneId}' has no resolved {authoringService} authoring selection; canonical ownership remains unresolved.",
                SourceId, zoneId, authoringService));
            return Empty(EawTechnicalSystemAuthoringState.Unresolved);
        }

        if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled)
            return Empty(EawTechnicalSystemAuthoringState.NotInstalled);

        var paths = topology.Paths
            .Where(x => x.ZoneId == zid && ServiceIntersects(x.Service, canonicalServices))
            .OrderBy(x => x.EmissionId, StringComparer.Ordinal)
            .ToArray();

        if (paths.Length > 0)
        {
            var state = paths.All(x => x.IsComplete)
                ? EawTechnicalSystemAuthoringState.CanonicalResolved
                : EawTechnicalSystemAuthoringState.CanonicalIncomplete;
            if (state == EawTechnicalSystemAuthoringState.CanonicalIncomplete)
                findings.Add(new EawTechnicalSystemAuthoringFinding(
                    "EAW-TSA-020", EawTechnicalSystemAuthoringFindingSeverity.Information,
                    $"Zone '{zoneId}' {authoringService} is numerically retained by the current provider but its canonical physical path is not yet complete ({string.Join(",", paths.Select(x => x.State).Distinct())}).",
                    SourceId, zoneId, authoringService));

            return new EawZoneTechnicalServiceOwnership(
                zid, authoringService, canonicalServices, state, identity, authoringSource,
                paths.Select(x => x.EmissionId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                paths.SelectMany(x => x.CircuitIds).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                paths.SelectMany(x => x.StorageUnitIds).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                paths.SelectMany(x => x.GeneratorUnitIds).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                paths.SelectMany(x => x.PlantIds).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                paths.SelectMany(x => x.ConnectionIds).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                NumericalProviderId, SourceId);
        }

        // Ventilation is intentionally not represented as a zone-emission assignment in 7.23.1. Retain
        // explicit air-circuit ownership where H5057 can be matched to the zone's VentilationDefinition.
        if (string.Equals(authoringService, "Ventilation", StringComparison.Ordinal))
        {
            var ventilationIds = systems.Ventilation
                .Where(x => !x.IsPlaceholder && x.CoreVentilation is not null && x.CoreVentilation.ZoneIds.Any(z => z.Value == zoneId))
                .Select(x => x.CoreVentilation!.Id.Value)
                .ToHashSet(StringComparer.Ordinal);
            var circuitIds = canonicalModel.Circuits
                .Where(x => (x.Services & EawTechnicalService.Ventilation) != 0 && x.ScopeReferenceId is not null && ventilationIds.Contains(x.ScopeReferenceId))
                .Select(x => x.Id)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            findings.Add(new EawTechnicalSystemAuthoringFinding(
                "EAW-TSA-030", EawTechnicalSystemAuthoringFindingSeverity.Information,
                circuitIds.Length > 0
                    ? $"Zone '{zoneId}' Ventilation retains H5057 numerical ownership and canonical air-circuit identity, but zone-to-air-emission/AHU plant ownership is intentionally deferred."
                    : $"Zone '{zoneId}' Ventilation remains current-provider-owned; no canonical mechanical air circuit is required/resolved for this authoring selection.",
                SourceId, zoneId, authoringService));
            return new EawZoneTechnicalServiceOwnership(
                zid, authoringService, canonicalServices, EawTechnicalSystemAuthoringState.ProviderOnly,
                identity, authoringSource, Array.Empty<string>(), circuitIds, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                NumericalProviderId, SourceId);
        }

        // This is the expected bridge for non-AT/custom hourly routes during the migration phase: the
        // authoring choice is explicit, but no H505x-derived canonical physical graph exists yet.
        findings.Add(new EawTechnicalSystemAuthoringFinding(
            "EAW-TSA-031", EawTechnicalSystemAuthoringFindingSeverity.Information,
            $"Zone '{zoneId}' {authoringService} has an installed authoring selection '{identity}' but no H505x-derived canonical path. Current production provider ownership is retained without fabricating topology.",
            SourceId, zoneId, authoringService));
        return Empty(EawTechnicalSystemAuthoringState.ProviderOnly);

        EawZoneTechnicalServiceOwnership Empty(EawTechnicalSystemAuthoringState state) =>
            new(zid, authoringService, canonicalServices, state, identity, authoringSource,
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                NumericalProviderId, SourceId);
    }

    private static IEnumerable<H5057RltDefinition> BindRltDefinitions(EawBuildingSystems systems)
    {
        var ventilation = systems.Ventilation
            .Where(x => !x.IsPlaceholder && x.CoreVentilation is not null)
            .Select(x => x.CoreVentilation!)
            .ToArray();

        foreach (var system in systems.Rlt.Where(x => !x.IsPlaceholder && x.Data is not null))
        {
            var data = system.Data!;
            var matches = ventilation.Where(v => v.ZoneIds.Any(data.ZoneIds.Contains)).ToArray();
            foreach (var v in matches)
            {
                if(LocalFanOwnership.ExcludesIndependentRlt(data,v))continue;
                yield return ResidentialFanBinding.Apply(data,v,new H5057RltDefinition(
                    v.Id,
                    data.SystemKind,
                    data.Conditioning,
                    $"{SourceId}; {data.PresetId}",
                    MaximumVolumeFlowCubicMetresPerHour: data.CanonicalSharedProcessProjection ? VentilationSourceBinding.Bind(data,ventilation).Single(b=>b.Ventilation.Id==v.Id).DesignFlow : data.DesignAirFlowCubicMetresPerHour,
                    SupplySpecificFanPowerWattsPerCubicMetrePerSecond: data.SupplySpecificFanPower,
                    ExtractSpecificFanPowerWattsPerCubicMetrePerSecond: data.ExtractSpecificFanPower,
                    SupplyPressureRisePascal: data.SupplyPressureRisePascal, ExtractPressureRisePascal: data.ExtractPressureRisePascal,
                    SupplyFanEfficiency: data.SupplyFanEfficiency, ExtractFanEfficiency: data.ExtractFanEfficiency,
                    HeatingSupplyTemperatureLimitCelsius: data.HeatingSupplyTemperatureLimitCelsius ?? 35.0,
                    CoolingSupplyTemperatureLimitCelsius: data.CoolingSupplyTemperatureLimitCelsius ?? 17.0,
                    GroundHeatExchangerHeatingEfficiency: data.GroundHeatExchangerEfficiencyHeating,
                    GroundHeatExchangerCoolingEfficiency: data.GroundHeatExchangerEfficiencyCooling,
                    SourceInputsClosed: data.SourceInputsClosed,
                    SourceNote: data.SourceNote,
                    Humidifier: data.Humidifier,
                    HeatRecoveryKind: data.HeatRecoveryKind,
                    HeatRecoveryFraction: data.HeatRecoveryFraction,
                    MoistureRecoveryFraction: data.MoistureRecoveryFraction,
                    SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,
                    UseNormativeDefaultSfp: data.UseNormativeDefaultSfp)
                {
                    AirHeating = data.AirHeating,
                    FrostProtection = data.FrostProtection,
                });
            }
        }
    }

    private static bool ServiceIntersects(EawTechnicalService actual, EawTechnicalService requested) =>
        (actual & requested) != 0;

    private static string SelectionIdentity(EawSubsystemSelection? selection)
    {
        if (selection is null) return "UNRESOLVED";
        return selection.Mode switch
        {
            EawSubsystemAuthoringMode.NotInstalled => "NOT_INSTALLED",
            EawSubsystemAuthoringMode.PresetReference => selection.PresetId ?? "PRESET_UNRESOLVED",
            EawSubsystemAuthoringMode.Custom => $"CUSTOM:{selection.CustomContractTypeId}:{selection.CustomFingerprint}",
            _ => "UNRESOLVED",
        };
    }
}
