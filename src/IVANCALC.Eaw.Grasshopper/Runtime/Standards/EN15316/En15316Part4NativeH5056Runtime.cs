using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Zone Manager frozen single-generator lineage -> H5056 source inputs.
/// No generator is created, no static value is recomputed in Calculate, and no
/// energy is posted here. Bivalent/multi-plant systems remain aggregated and unclaimed.</summary>
public static class En15316Part4NativeH5056Runtime
{
    public sealed record Evidence(string SystemId,string GeneratorId,string ZoneId,string Status);
    public sealed record Result(IReadOnlyList<H5056HeatingDhwDefinition> Definitions,
        IReadOnlyList<Evidence> Evidence, int VerifiedRows, int AggregatedRows);

    public static Result Bind(EawBuildingSystems? systems,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,
        IReadOnlyList<H5050NativeEn48HeatingCandidate>? en48Candidates = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        if(systems is null || (systems.Heating.Count == 0 && (en48Candidates?.Count ?? 0)==0))
            return new(definitions.ToArray(),Array.Empty<Evidence>(),0,definitions.Count);
        if(AhuSourceRegistry.Present(systems.PhysicalProfileSources))
            return BindGrouped(systems,definitions,en48Candidates);
        var evidence=new List<Evidence>();
        var result=new List<H5056HeatingDhwDefinition>();
        var used=new HashSet<(string SystemId,string GeneratorId,string ZoneId)>();
        foreach(var def in definitions)
        {
            // Existing non-null identity must already have been frozen by Zone Manager;
            // Calculate never upgrades an authored arbitrary label into proof.
            if(def.NativeGeneratorIdentity is not null)
                throw new InvalidOperationException("EN4-6A4-200: generator lineage may only be resolved from the frozen systems graph");
            // Stage6F4R3: the frozen EN48 heater, not a borrowed boiler preset,
            // is the unique source of national generator identity. This path
            // only runs for verified independent hourly SITE/REFERENCE receipts.
            var claims=(en48Candidates ?? Array.Empty<H5050NativeEn48HeatingCandidate>())
                .Where(c=>c.ZoneId==def.ZoneId.Value).ToArray();
            if(claims.Length>0)
            {
                H5050NativeEn48HeatingCoupling.ValidateClimatePair(en48Candidates!);
                var unique=claims.Select(c=>(c.SystemSetId,c.HeaterId,c.FuelCarrier,
                    c.FrozenGeneratorReceipt)).Distinct().ToArray();
                if(unique.Length!=1)
                    throw new InvalidOperationException("EN48-6F4R3-AMBIGUOUS_FROZEN_DEVICE");
                var a=unique[0];
                var matches=systems.FrozenEn48Heaters.Where(f=>
                    f.Authoring.HeaterId==a.HeaterId &&
                    f.Authoring.SystemSetId==a.SystemSetId &&
                    f.Authoring.InstallationRoomId==def.ZoneId.Value &&
                    f.Authoring.ZoneManagerSourceReference==a.FrozenGeneratorReceipt).ToArray();
                if(matches.Length!=1)
                    throw new InvalidOperationException("EN48-6F4R3-FROZEN_DEVICE_NOT_UNIQUE");
                En15316Part48FrozenValidator.Validate(matches[0]);
                if(matches[0].Authoring.WaterConnection is not null ||
                    matches[0].Authoring.DedicatedRoomTransfers.Count!=0 ||
                    matches[0].Authoring.AirMoverOwner==En15316Part48AirMoverOwner.SharedVentilation)
                    throw new InvalidOperationException("EN48-6F4R3-SHARED_AIR_WATER_HOLD");
                if(systems.Heating.Any(h=>h.Data?.ZoneIds.Contains(def.ZoneId)==true &&
                    h.Data.ResolvedGenerationPlant is {Generators.Count:>0}))
                    throw new InvalidOperationException("EN48-6F4R3-CONFLICTING_HEATING_PLANT");
                var carrier=a.FuelCarrier switch {
                    H5050EnergyCarrier.GaseousFossil=>H5056EnergyCarrier.NaturalGas,
                    H5050EnergyCarrier.LiquidFossil=>H5056EnergyCarrier.HeatingOil,
                    H5050EnergyCarrier.SolidBiogenic=>H5056EnergyCarrier.Biomass,
                    _=>throw new InvalidOperationException("EN48-6F4R3-UNSUPPORTED_CARRIER")};
                var kind=matches[0].Authoring.Family==En15316Part48HeaterFamily.LocalStove
                    ?H5056GeneratorKind.IndividualStove:H5056GeneratorKind.RoomHeater;
                if(def.GeneratorClassification is { } authoredClassification &&
                    (authoredClassification.GeneratorKind!=kind || authoredClassification.Fuel!=carrier))
                    throw new InvalidOperationException("EN48-6F4R3-STATIC_CLASSIFICATION_MISMATCH");
                var identity=new H5056NativeGeneratorIdentity(a.SystemSetId,a.HeaterId,
                    def.ZoneId,kind,carrier,true,false,a.FrozenGeneratorReceipt);
                identity.Validate();
                if(!used.Add((identity.SystemId,identity.GeneratorId,def.ZoneId.Value)))
                    throw new InvalidOperationException("EN48-6F4R3-DUPLICATE_IDENTITY");
                result.Add(def with{NativeGeneratorIdentity=identity});
                evidence.Add(new(identity.SystemId,identity.GeneratorId,def.ZoneId.Value,
                    "EN48_FROZEN_SITE_REFERENCE_HOURLY_SOURCE"));
                continue;
            }
            var owners=systems.Heating.Select((h,i)=>(h,i))
                .Where(x=>!x.h.IsPlaceholder && x.h.Data is { } data &&
                    data.ZoneIds.Contains(def.ZoneId)).ToArray();
            if(owners.Length!=1)
            {
                evidence.Add(new("","",def.ZoneId.Value, owners.Length==0?
                    "NO_FROZEN_GENERATION_OWNER":"AMBIGUOUS_MULTI_SYSTEM_ZONE"));
                result.Add(def);
                continue;
            }
            var owner=owners[0];
            var plant=owner.h.Data!.ResolvedGenerationPlant;
            if(plant is not { Generators.Count: 1 })
            {
                evidence.Add(new($"HeatingSystem-{owner.i+1}","",def.ZoneId.Value,
                    "AGGREGATED_BIVALENT_OR_UNRESOLVED_PLANT"));
                result.Add(def);
                continue;
            }
            var gen=plant.Generators[0];
            // WP21-R2E: the physical electric HP already has a frozen EN15316-4-2
            // contract in the SAME Zone Manager graph. The boiler-only binding
            // used to lose this lineage, leaving H5056 with an unclaimed
            // generator even when full HP product provenance was available.
            // No identity is inferred from a monthly carrier row or input label.
            if(gen.Kind==H5056GeneratorKind.HeatPump &&
               gen.Carrier==H5056EnergyCarrier.Electricity &&
               gen.En15316Part42HeatPump is not null &&
               gen.En15316Part4Boiler is null &&
               gen.ServesHeating && !gen.ServesDhw &&
               gen.HeatPumpFamily.HasValue &&
               def.GeneratorClassification is { } hpClassification &&
               hpClassification.GeneratorKind==gen.Kind &&
               hpClassification.Fuel==gen.Carrier &&
               hpClassification.IndependentProductionGenerator &&
               hpClassification.HeatPumpSourceSinkFamily==gen.HeatPumpFamily &&
               H5056HeatingDhwCatalog.Metadata(def.Preset).EnergyCarrier==gen.Carrier &&
               H5056HeatingDhwCatalog.Metadata(def.Preset).GeneratorKind==gen.Kind &&
               // A water/water validation case cannot certify an air/water HP.
               // The currently registered single-HP preset is the groundwater case;
               // other technologies require their OWN normative input rows.
               def.Preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump &&
               H5056HeatPumpTable41.FamilyForPreset(def.Preset)==gen.HeatPumpFamily)
            {
                En15316Part42HeatPumpContractRuntime.ValidateFrozen(gen);
                var hpEvidence=gen.En15316Part42HeatPump;
                var hpIdentity=new H5056NativeGeneratorIdentity(
                    $"HeatingSystem-{owner.i+1}",gen.Id,def.ZoneId,gen.Kind,gen.Carrier,
                    true,false,"ZONE_MANAGER:single-source frozen heat-pump graph; " +
                    hpEvidence.PerformanceEvidenceReference);
                hpIdentity.Validate();
                if(!used.Add((hpIdentity.SystemId,hpIdentity.GeneratorId,def.ZoneId.Value)))
                    throw new InvalidOperationException("EN4-6B1-200: duplicate frozen HP generator ownership");
                result.Add(def with {NativeGeneratorIdentity=hpIdentity});
                evidence.Add(new(hpIdentity.SystemId,hpIdentity.GeneratorId,def.ZoneId.Value,
                    "SINGLE_FROZEN_EN15316_4_2_HEAT_PUMP_SOURCE"));
                continue;
            }
            if(gen.En15316Part4Boiler is null ||
               gen.Kind is not (H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler
                   or H5056GeneratorKind.CombinationBoiler) ||
               gen.Carrier is not (H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil
                   or H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood
                   or H5056EnergyCarrier.WoodChips) ||
               def.GeneratorClassification is { } classification &&
                   (classification.GeneratorKind!=gen.Kind || classification.Fuel!=gen.Carrier) ||
               (H5056HeatingDhwCatalog.Metadata(def.Preset).EnergyCarrier!=gen.Carrier ||
                H5056HeatingDhwCatalog.Metadata(def.Preset).GeneratorKind!=gen.Kind))
            {
                evidence.Add(new($"HeatingSystem-{owner.i+1}",gen.Id,def.ZoneId.Value,
                    "NO_EXCLUSIVE_H5056_BOILER_SOURCE"));
                result.Add(def);
                continue;
            }
            // This checks frozen rating, carrier, generation identity and Zone Manager provenance.
            En15316Part4BoilerContractRuntime.ValidateFrozen(gen);
            var id=new H5056NativeGeneratorIdentity($"HeatingSystem-{owner.i+1}",gen.Id,
                def.ZoneId,gen.Kind,gen.Carrier,gen.ServesHeating,gen.ServesDhw,
                "ZONE_MANAGER:single-source frozen generator graph; " + gen.En15316Part4Boiler.EvidenceReference);
            id.Validate();
            if(!used.Add((id.SystemId,id.GeneratorId,def.ZoneId.Value)))
                throw new InvalidOperationException("EN4-6A4-201: duplicate zone ownership for canonical generator");
            result.Add(def with { NativeGeneratorIdentity=id });
            evidence.Add(new(id.SystemId,id.GeneratorId,def.ZoneId.Value,"SINGLE_FROZEN_GENERATOR_SOURCE"));
        }
        return new(result.AsReadOnly(),evidence.AsReadOnly(),
            result.Count(x=>x.NativeGeneratorIdentity is not null),
            result.Count(x=>x.NativeGeneratorIdentity is null));
    }

    /// <summary>Bind the explicit native common monthly network. A heating-only
    /// boiler and separate, validated point-of-use electric devices are distinct
    /// physical service owners. The older grouped EN15316 route is unchanged.
    /// No generator is dispatched and no energy or normative closure is inferred here.</summary>
    internal static Result BindCommonMonthly(EawBuildingSystems systems,
        IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,
        H5056CommonMonthlyHeatingSource source,
        IReadOnlyList<H5050NativeEn48HeatingCandidate>? en48Candidates)
    {
        void Need(bool condition,string detail)
        {if(!condition)throw new InvalidOperationException("EAW-COMMON-MONTHLY-H5056-OWNER: "+detail);}
        var zones=definitions.Select(d=>d.ZoneId).ToArray();
        Need(zones.Length>=2&&zones.Distinct().Count()==zones.Length&&
            (en48Candidates?.Count??0)==0&&systems.AhuMonthlyHeatingSources?.Installation is null&&
            definitions.All(d=>d.NativeGeneratorIdentity is null),
            "exact unbound zone roster and no competing EN48 or legacy heating installation required");
        AhuSourceRegistry.RequireNativeMonthlyComponentInputs(systems,graph,zones.Select(z=>z.Value).ToArray());
        var devices=LocalElectricDhwAuthoring.ValidateRoster(systems.Dhw,zones);
        var bound=BuildingModelComponentRuntime.BindDeclaredCommonHeatingOwner(systems,graph,definitions);
        Need(bound.Count==zones.Length&&source.Destinations.Count==zones.Length&&
            source.Destinations.Select(d=>d.ZoneId).ToHashSet().SetEquals(zones)&&
            bound.All(d=>d.NativeGeneratorIdentity is {} n&&n.GeneratorId==source.GeneratorId&&
                n.SystemId==source.PlantId&&n.ZoneId==d.ZoneId&&n.ServesHeating&&!n.ServesDhw&&
                d.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric} water&&
                water.GeneratorPhysicalId==devices[d.ZoneId].Generator.PhysicalOwnerId&&
                water.GeneratorPhysicalId!=source.GeneratorId),
            "common heating owner or independent DHW identity mismatch");
        var expected=devices.Values.Select(d=>d.Generator.PhysicalOwnerId!).ToHashSet(StringComparer.Ordinal);
        Need(graph.GeneratorUnits.Where(g=>g.Services.HasFlag(IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService.DomesticHotWater))
            .Select(g=>g.Id).ToHashSet(StringComparer.Ordinal).SetEquals(expected)&&
            bound.All(d=>graph.Circuits.Count(c=>c.Id==LocalElectricDhwAuthoring.CircuitId(d.DhwTopology!.GeneratorPhysicalId!)&&
                c.Services==IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService.DomesticHotWater&&
                c.ScopeReferenceId==d.DhwTopology.GeneratorPhysicalId&&c.DetailedModelId==d.ZoneId.Value)==1),
            "exact local DHW physical circuit and generator roster required");
        var evidence=bound.Select(d=>new Evidence(d.NativeGeneratorIdentity!.SystemId,
            d.NativeGeneratorIdentity!.GeneratorId,d.ZoneId.Value,
            "COMMON_MONTHLY_HEATING_OWNER_BOUND_INDEPENDENT_DHW_BUILDING_SETTLEMENT_REQUIRED")).ToArray();
        return new(bound,evidence,bound.Count,0);
    }

    // The existing physical generator is the sole identity authority. This binds ownership,
    // not per-zone capacity or fuel purchases. The original shared execution guard stays active.
    private static Result BindGrouped(EawBuildingSystems systems,IReadOnlyList<H5056HeatingDhwDefinition> definitions,
        IReadOnlyList<H5050NativeEn48HeatingCandidate>? en48Candidates)
    {
        void Need(bool condition,string detail){if(!condition)throw new InvalidOperationException("RC2HF3-H5056-OWNER: "+detail);}
        var zones=definitions.Select(d=>d.ZoneId.Value).ToArray();
        Need(zones.Length>=2&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&
            (en48Candidates?.Count??0)==0,"exact disjoint zone roster and no competing EN48 owner required");
        var roster=AhuSourceRegistry.ValidateResolved(systems,zones)??throw new InvalidOperationException("RC2HF3: missing physical roster");
        var h=systems.Heating.Single().Data!;
        var g=h.ResolvedGenerationPlant!.Generators.Single();
        Need(g.Id==roster.HeatingGeneratorId&&g.ServesHeating&&h.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones),"shared generator and zone reachability differ");
        Need(g.RatedThermalPowerKilowatts is double kw&&double.IsFinite(kw)&&kw>0,"one explicit positive shared nameplate required");
        if(g.ServesDhw)_=SharedDhw.Resolve(systems,h);
        else Need(systems.Dhw.All(d=>d.IsPlaceholder),"competing DHW owner");
        var output=new List<H5056HeatingDhwDefinition>();var receipts=new List<Evidence>();
        foreach(var d in definitions)
        {
            Need(d.NativeGeneratorIdentity is null&&d.GeneratorClassification is {} c&&c.GeneratorKind==g.Kind&&c.Fuel==g.Carrier,
                "missing or competing normative generator classification: "+d.ZoneId.Value);
            var dhw=d.DhwTopology;
            Need(g.ServesDhw?dhw is not null&&dhw.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&
                dhw.GeneratorPhysicalId==BuildingModelComponentRuntime.GeneratorIdentity(h.Generator):dhw is null,
                "DHW physical identity does not match the final frozen authoring owner: "+d.ZoneId.Value);
            var id=new H5056NativeGeneratorIdentity("HeatingSystem-1",g.Id,d.ZoneId,g.Kind,g.Carrier,true,g.ServesDhw,
                "ZONE_MANAGER:RC2HF3:grouped frozen generator graph; ownership only");
            id.Validate();
            output.Add(d with{NativeGeneratorIdentity=id,DhwTopology=dhw is null?null:dhw with{GeneratorPhysicalId=g.Id}});
            receipts.Add(new(id.SystemId,id.GeneratorId,id.ZoneId.Value,"SHARED_PHYSICAL_OWNER_BOUND_BUILDING_SETTLEMENT_REQUIRED"));
        }
        return new(output.AsReadOnly(),receipts.AsReadOnly(),output.Count,0);
    }
}
