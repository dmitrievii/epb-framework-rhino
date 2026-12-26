using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using Route = IVANCALC.Eaw.Grasshopper.Runtime.PhysicalGraphExecution.Route;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Transitional contract over existing typed sources; no second persisted equipment registry.</summary>
public static class CanonicalEquipment
{
    public enum Owner { Building, Zone, Functional, Project }
    public enum Binding { ExistingLegacyRoute, PendingSharedAdapter, MethodSpecific, Unverified }
    public sealed record Property(string Key, Owner Owner, string Unit, Binding Monthly, Binding Hourly, string Note);
    public sealed record Asset(string Id,string Kind,Owner Owner,string OwnerId,string SourcePath,string IdentityAuthority);
    public sealed record Connection(string ZoneId,string Service,string AssetId,string Role);
    public enum RatingState { Unresolved, NotInstalled, Unlimited, Rated }
    public sealed record Terminal(string ZoneId,string Service,bool? Installed,double? DeclaredWatts,string Source,bool DormantForMonthly=false)
    {
        public RatingState State=>Installed==false||DeclaredWatts==0?RatingState.NotInstalled:
            Installed!=true||DeclaredWatts is double w&&(!double.IsFinite(w)||w<0)?RatingState.Unresolved:
            DeclaredWatts is null?RatingState.Unlimited:RatingState.Rated;
        public double? EffectiveWatts=>State==RatingState.NotInstalled?0:State==RatingState.Rated?DeclaredWatts:null;
    }
    public sealed record Endpoint(string Key,string ZoneId,string Service,string IdentityAuthority,IReadOnlyList<string> ConnectedBuildingAssets);
    public sealed record Contract(EawZoneAssignmentPlan Source,Route MonthlyRoute,IReadOnlyList<Asset> Assets,
        IReadOnlyList<Connection> Connections,IReadOnlyList<Terminal> Terminals,IReadOnlyList<Endpoint> Endpoints,IReadOnlyList<string> Findings)
    {
        public bool HourlyPhysicalAdapterPending=>MonthlyRoute!=Route.None;
    }
    private const Binding L=Binding.ExistingLegacyRoute,P=Binding.PendingSharedAdapter,U=Binding.Unverified,M=Binding.MethodSpecific;
    public static IReadOnlyList<Property> Registry {get;}=Array.AsReadOnly(new Property[] {
        new($"{nameof(EawZoneHvacLimit)}.{nameof(EawZoneHvacLimit.HeatingEmitterCapWatts)}",Owner.Zone,"W",P,L,"Legacy resolved ceiling; do not infer nameplate."),
        new($"{nameof(EawZoneHvacLimit)}.{nameof(EawZoneHvacLimit.CoolingEmitterCapWatts)}",Owner.Zone,"W",P,L,"Legacy resolved ceiling; do not infer nameplate."),
        new($"{nameof(EawZoneHvacLimit)}.{nameof(EawZoneHvacLimit.HeatingInstalled)}",Owner.Zone,"bool",P,L,"Explicit installation state."),
        new($"{nameof(EawZoneHvacLimit)}.{nameof(EawZoneHvacLimit.CoolingInstalled)}",Owner.Zone,"bool",P,L,"Explicit installation state."),
        new("EawHeatGeneratorData.RatedPowerKilowatts",Owner.Building,"kW",L,L,"Separate from design-point and hard limits; no common admission implied."),
        new("EawHeatGeneratorData.MaximumAvailableThermalPowerKilowatts",Owner.Building,"kW",L,L,"Design point, not nameplate."),
        new("EawHeatGeneratorData.AbsoluteThermalPowerLimitKilowatts",Owner.Building,"kW",L,U,"Hard limit; hourly mapping requires qualification."),
        new("EawHeatGeneratorData.DeclaredHeatConversionEfficiency",Owner.Building,"1",L,U,"Not a heat pump COP."),
        new("EawHeatGeneratorData.HeatPumpCutoutTemperatureCelsius",Owner.Building,"degC",M,L,"Distinct hourly compressor cutout."),
        new("EawHeatEmissionData.DesignSupplyTemperatureCelsius",Owner.Zone,"degC",L,U,"Emitter requirement; circuit authority to reconcile."),
        new("EawHeatEmissionData.DesignReturnTemperatureCelsius",Owner.Zone,"degC",L,U,"Emitter requirement; circuit authority to reconcile."),
        new("EawHeatingDistributionData.PipeLengthsMetres",Owner.Building,"m",L,P,"Hourly UA not inferred."),
        new("EawHeatingStorageData.VolumeLitres",Owner.Building,"L",L,P,"Shared storage binding pending."),
        new("EawCoolingGeneratorData.RatedCapacityKilowatts",Owner.Building,"kW",L,P,"Cooling common adapter pending."),
        new("EawCoolingGeneratorData.DeclaredEerOrCop",Owner.Building,"1",L,U,"Cooling performance mapping pending."),
        new("EawCoolingDistributionData.DesignFlowCubicMetresPerSecond",Owner.Building,"m3/s",U,U,"Consumption unverified."),
        new("EawRltSystemData.DesignAirFlowCubicMetresPerHour",Owner.Building,"m3/h",L,L,"Owner flow; separate terminal allocation."),
        new("EawRltSystemData.HeatRecoveryFraction",Owner.Building,"1",L,L,"Do not duplicate normative correction."),
        new("EawVentilationPhysicalCustomization.HeatRecoveryDuctCorrectionFactor",Owner.Building,"1",L,U,"Hourly applicability unverified."),
        new("Ref14c4OrdinaryTerminals.AirAllocation.FlowM3h",Owner.Zone,"m3/h",P,L,"Existing conservative local hourly allocation."),
        new("EawSolarThermalData.CollectorAreaSquareMetres",Owner.Building,"m2",L,P,"Renewable common adapter pending."),
        new("EawPhotovoltaicData.TotalAreaSquareMetres",Owner.Building,"m2",L,P,"Renewable common adapter pending."),
    });
    // Single authority for a physical nameplate, never an available operating
    // point, terminal capacity or meter. Old files may have only the override.
    public static double? GeneratorRating(EawHeatGeneratorData source) =>
        ResolvePhysicalValue("generator rated kW",source.RatedPowerKilowatts,source.Overrides.NominalHeatingPowerKilowatts);

    public static double? ResolvePhysicalValue(string field,double? declared,double? projection)
    {
        if((declared is double a&&!double.IsFinite(a))||(projection is double b&&!double.IsFinite(b))||
           (declared.HasValue&&projection.HasValue&&Math.Abs(declared.Value-projection.Value)>1e-8))
            throw new InvalidOperationException("Conflicting or nonfinite equipment input: "+field);
        return declared??projection;
    }

    // Apply authoring edits before freezing either method. A new explicit
    // declaration replaces its old projection, while untouched fields survive.
    internal static EawHeatingSystemData BindGenerator(EawHeatingSystemData system,EawHeatGeneratorData generator)
    {
        var plant=UniversalGenerationRuntime.Resolve(generator);
        return system with {Generator=generator,ResolvedGenerationPlant=plant};
    }

    internal static EawHeatingSystemData BindOwner(EawHeatingSystemData system,string id)
    {
        if(string.IsNullOrWhiteSpace(id)||system.Generator.Primary is not null||system.Generator.Secondary is not null)
            throw new InvalidOperationException("An individual physical generator ID is required.");
        var generator=system.Generator with{PhysicalOwnerId=id};
        return system.ResolvedGenerationPlant is null?system with{Generator=generator}:BindGenerator(system,generator);
    }

    // The same declared cylinder feeds both methods. Never convert a
    // normative default into an hourly tank or replicate a shared tank.
    internal static EawHeatingSystemData BindStorage(EawHeatingSystemData system,EawPhysicalServiceCustomization edit)
    {
        if(system.Storage is not {} tank||system.CoreDefinitions.Count!=1)return system;
        var row=system.CoreDefinitions[0];
        var ids=new[]{row.HeatingStorageAuthoring?.PhysicalStorageId,tank.CoreDefinition?.PhysicalStorageId,
            string.IsNullOrWhiteSpace(edit.HourlyStorageMode)?null:edit.HourlyPhysicalStorageId}
            .Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToArray();
        if(ids.Length>1)throw new InvalidOperationException("Conflicting heating storage identities.");
        var declaration=row.HeatingStorageAuthoring??tank.CoreDefinition;
        if(declaration is null)return system;
        if(ids.Length==1)declaration=declaration with {PhysicalStorageId=ids[0]!};
        if(edit.HeatingStorageLitres is double litres)
            declaration=declaration with{ExplicitVolumeLitres=litres,
                SizingRoute=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingStorageSizingRoute.ExplicitVolume};
        declaration.Validate();
        return system with{Storage=tank with{VolumeLitres=declaration.ExplicitVolumeLitres??tank.VolumeLitres,
            CoreDefinition=declaration},CoreDefinitions=Array.AsReadOnly(new[]{row with{HeatingStorageAuthoring=declaration}})};
    }

    public static void ValidateHeating(EawHeatingSystemData heating)
    {
        var primary=heating.Generator.Primary??heating.Generator;
        var rating=GeneratorRating(primary);
        if(heating.ResolvedGenerationPlant is {} plant)
        {
            UniversalGenerationRuntime.Validate(plant);
            void VerifyMachine(EawHeatGeneratorData machine,string id)
            {
                if(!string.IsNullOrWhiteSpace(machine.PhysicalOwnerId)&&machine.PhysicalOwnerId!=id)
                    throw new InvalidOperationException("Frozen generator identity differs from its equipment owner.");
                ResolvePhysicalValue("generator rated kW",GeneratorRating(machine),
                    plant.Generators.Single(g=>g.Id==id).RatedThermalPowerKilowatts);
            }
            VerifyMachine(primary,plant.Control.PrimaryGeneratorId);
            if((heating.Generator.Secondary is null)!=(plant.Control.SecondaryGeneratorId is null))
                throw new InvalidOperationException("Frozen and declared secondary generator rosters differ.");
            if(heating.Generator.Secondary is {} secondary)
                VerifyMachine(secondary,plant.Control.SecondaryGeneratorId!);
        }
        if(heating.CoreDefinitions.Count==1&&heating.Generator.Secondary is null&&
           heating.CoreDefinitions[0].GeneratorClassification is {IndependentProductionGenerator:true,AutomaticNominalPower:false} installed)
        {
            var monthly=ResolvePhysicalValue("monthly nameplate kW",installed.NominalPowerKilowatts,
                heating.CoreDefinitions[0].Overrides?.NominalHeatingPowerKilowatts);
            ResolvePhysicalValue("monthly and installed generator rating kW",rating,monthly);
        }
        if(heating.ResolvedHourlyHeatingCircuit is {} circuit && heating.Emission is {} emission)
        {
            ResolvePhysicalValue("emitter supply °C",emission.DesignSupplyTemperatureCelsius,circuit.DesignSupplyTemperatureCelsius);
            ResolvePhysicalValue("emitter return °C",emission.DesignReturnTemperatureCelsius,circuit.DesignReturnTemperatureCelsius);
        }
        if(heating.ResolvedHourlyStorage is {} storage && heating.Storage is {} tank &&
            !string.IsNullOrWhiteSpace(storage.PhysicalStorageId) && storage.PhysicalStorageId==tank.CoreDefinition?.PhysicalStorageId)
            ResolvePhysicalValue("tank volume L",tank.VolumeLitres,storage.Physical.VolumeLitres);
    }

    // Only the installed rating and service roster are common to these
    // projections. Whole-unit EER and hourly compressor EER are distinct.
    public static double CoolingNameplate(EawCoolingSystemData system)
    {
        var g=system.Generator;
        var monthly=system.CoreDefinition;
        var kw=g.RatedCapacityKilowatts;
        var zones=system.ZoneIds.ToHashSet();
        if(zones.Count==0||zones.Count!=system.ZoneIds.Count||zones.Count!=monthly.ZoneIds.Count||
            !zones.SetEquals(monthly.ZoneIds)||!double.IsFinite(kw)||kw<=0||
            g.SystemKind!=monthly.SystemKind||g.FinalEnergyCarrier!=monthly.FinalEnergyCarrier||
            string.IsNullOrWhiteSpace(g.Machine.Id)||kw!=g.Machine.NominalCoolingCapacityKilowatts||
            kw!=monthly.NominalCoolingCapacityKilowatts||
            (g.Machine.SystemKind.HasValue&&g.Machine.SystemKind!=g.SystemKind))
            throw new InvalidOperationException("Cooling nameplate, service roster or carrier does not match the physical owner.");
        if(monthly.GeneratorMachines is {Count:>0} machines&&
            (machines.Count!=1||machines[0].Id!=g.Machine.Id||machines[0].NominalCoolingCapacityKilowatts!=kw||
             (machines[0].SystemKind.HasValue&&machines[0].SystemKind!=g.SystemKind)))
            throw new InvalidOperationException("Single-machine cooling execution requires the matching monthly machine.");
        return kw;
    }

    public static Property Lookup(string key)=>Registry.SingleOrDefault(x=>x.Key==key)
        ??throw new KeyNotFoundException("REF15B1 property not classified: "+key);
    public static Contract Resolve(EawZoneAssignmentPlan source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var route=PhysicalGraphExecution.Select(source);
        var assets=new List<Asset>();var links=new List<Connection>();var findings=new List<string>();var terminals=new List<Terminal>();
        var roster=source.Rows.GroupBy(r=>r.ZoneId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).ToArray(),StringComparer.Ordinal);
        foreach(var pair in roster)if(pair.Value.Length!=1)findings.Add("Conflicting zone/building ownership: "+pair.Key);
        string Building(string id)=>roster.TryGetValue(id,out var b)&&b.Length==1?b[0]:"";
        if(route!=Route.None&&route!=Route.OrdinaryShared)
        {
            var g=PhysicalGraphExecution.Describe(source);
            var groups=source.IndependentMonthlyPlantGroups?.Groups??(source.SharedMonthlyPlan is {} sh?new[]{sh}:Array.Empty<H5056SharedMonthlyPlan>());
            foreach(var n in g.Nodes)
            {
                var declared=groups.Where(group=>group.Owner.BuildingEquipment.Any(a=>a.Id==n.Id)).Select(group=>group.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
                var bs=g.Links.Where(l=>l.NodeId==n.Id).Select(l=>Building(l.ZoneId)).Distinct(StringComparer.Ordinal).ToArray();
                var b=declared.Length==1?declared[0]:bs.Length==1?bs[0]:"";
                if(string.IsNullOrEmpty(b))findings.Add("Unresolved building owner: "+n.Id);
                if(declared.Length>1||bs.Any(x=>x!=b))findings.Add("Conflicting declared building and service owner: "+n.Id);
                assets.Add(new(n.Id,n.Kind,Owner.Building,b,n.PropertyPath,n.IdentityAuthority));
            }
            links.AddRange(g.Links.Select(l=>new Connection(l.ZoneId,l.Service,l.NodeId,l.Role)));
            foreach(var group in groups)
                foreach(var e in group.Owner.ZoneEmitters)
                {
                    assets.Add(new(e.EmissionId,"Emitter",Owner.Zone,e.ZoneId,"/owner/zoneEmitters","Declared physical ID"));
                    foreach(var plant in e.PlantIds)links.Add(new(e.ZoneId,e.Service.ToString(),plant,"Plant"));
                }
            if(source.IndependentMonthlyPlantGroups?.HeatPumps is {} hpGroups)
                foreach(var h in hpGroups)
                    foreach(var e in H5056IndependentMonthlyPlantGroups.ResolveHeatPumpOwnership(h).ZoneEmitters)
                    {
                        assets.Add(new(e.EmissionId,"Emitter",Owner.Zone,e.ZoneId,"/heatPumps/graph/zoneEmissionAssignments","Declared canonical graph ID"));
                        foreach(var plant in e.PlantIds)links.Add(new(e.ZoneId,e.Service.ToString(),plant,"Plant"));
                    }
        }
        else if(source.BuildingOwnershipView is {} old)
        {
            foreach(var e in old.BuildingEquipment)
            {
                var bs=e.ServedZoneIds.Select(Building).Distinct(StringComparer.Ordinal).ToArray();
                var single=roster.Values.SelectMany(x=>x).Distinct(StringComparer.Ordinal).ToArray();
                // A legacy asset may have no direct zone connection (e.g. plant/storage).
                // Only a unique known building roster establishes the owner in that case.
                var b=!string.IsNullOrWhiteSpace(e.BuildingId)?e.BuildingId!:bs.Length==1?bs[0]:
                    bs.Length==0&&single.Length==1?single[0]:"";
                if(string.IsNullOrWhiteSpace(b))findings.Add("Unresolved ordinary building owner: "+e.Id);
                if(bs.Any(x=>x!=b))findings.Add("Conflicting ordinary building and service owner: "+e.Id);
                assets.Add(new(e.Id,e.Kind,Owner.Building,b,"/R7HBuildingOwnership/BuildingEquipment","Existing physical ID"));
            }
            foreach(var e in old.ZoneEmitters){assets.Add(new(e.EmissionId,"Emitter",Owner.Zone,e.ZoneId,"/R7HBuildingOwnership/ZoneEmitters","Existing physical ID"));
                foreach(var id in e.CircuitIds.Concat(e.GeneratorIds).Concat(e.StorageIds).Concat(e.PlantIds).Distinct(StringComparer.Ordinal))links.Add(new(e.ZoneId,e.Service.ToString(),id,"Existing path"));}
            findings.AddRange(old.Findings.Where(f=>f.IsError).Select(f=>f.Code+": "+f.Message));
        }
        foreach(var l in source.ZoneHvacLimits.Values.OrderBy(l=>l.ZoneId,StringComparer.Ordinal))
        {
            if(!roster.ContainsKey(l.ZoneId))findings.Add("Terminal outside zone roster: "+l.ZoneId);
            void Add(string service,bool? installed,double? watts,string provenance){
                if(watts is double w&&(!double.IsFinite(w)||w<0))findings.Add("Invalid terminal capacity: "+l.ZoneId+"/"+service);
                terminals.Add(new(l.ZoneId,service,installed,watts,provenance,route!=Route.None));}
            Add("Heating",l.HeatingInstalled,l.HeatingEmitterCapWatts,l.HeatingCapSource);
            Add("Cooling",l.CoolingInstalled,l.CoolingEmitterCapWatts,l.CoolingCapSource);
        }
        if(source.Systems is {} systems)
            foreach(var d in systems.Dhw.Where(x=>!x.IsPlaceholder&&x.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is not null).Select(x=>x.Data!))
            {
                var g=d.ResolvedHourlyDirectDhw!.IndependentGenerator!;
                var buildings=d.ZoneIds.Select(z=>Building(z.Value)).Distinct(StringComparer.Ordinal).ToArray();
                if(buildings.Length!=1||string.IsNullOrWhiteSpace(buildings[0])||assets.Any(a=>a.Id==g.Id))findings.Add("Unresolved or duplicate independent DHW generator: "+g.Id);
                else
                {
                    assets.Add(new(g.Id,"Generator",Owner.Building,buildings[0],"/Systems/Dhw/ResolvedHourlyDirectDhw/IndependentGenerator","Explicit physical ID"));
                    foreach(var z in d.ZoneIds)links.Add(new(z.Value,"DHW",g.Id,"Independent generator"));
                }
            }
        if(source.Systems is {} sharedSystems)
            foreach(var d in sharedSystems.Cooling.Where(x=>!x.IsPlaceholder&&x.Data?.SharedHydronicCooling is not null).Select(x=>x.Data!))
            {
                var branches=d.SharedHydronicCooling!.Branches;var bs=d.ZoneIds.Select(z=>Building(z.Value)).Distinct(StringComparer.Ordinal).ToArray();
                if(bs.Length!=1||string.IsNullOrWhiteSpace(bs[0])){findings.Add("Unresolved shared cooling building owner: "+d.Generator.Machine.Id);continue;}
                var path="/Systems/Cooling/SharedHydronicCooling";
                void AddShared(string id,string kind,Owner owner,string ownerId)
                {
                    if(assets.Any(a=>a.Id==id))findings.Add("Duplicate shared cooling equipment: "+id);
                    else assets.Add(new(id,kind,owner,ownerId,path,"Explicit physical ID"));
                }
                AddShared(d.Generator.Machine.Id,"Generator",Owner.Building,bs[0]);
                foreach(var branch in branches)
                {
                    var physical=branch.Physical;
                    AddShared(physical.CircuitId,"Distribution",Owner.Building,bs[0]);AddShared(physical.Distribution.Supply.Id,"Pipe",Owner.Building,bs[0]);AddShared(physical.Distribution.Return.Id,"Pipe",Owner.Building,bs[0]);AddShared(physical.Distribution.Circulator.Id,"Pump",Owner.Building,bs[0]);AddShared(physical.TerminalId,"Emitter",Owner.Zone,branch.ZoneId);
                    foreach(var id in new[]{d.Generator.Machine.Id,physical.CircuitId,physical.Distribution.Supply.Id,physical.Distribution.Return.Id,physical.Distribution.Circulator.Id,physical.TerminalId})links.Add(new(branch.ZoneId,"Cooling",id,"Shared physical cooling"));
                }
            }
        foreach(var group in assets.GroupBy(a=>a.Id,StringComparer.Ordinal).Where(g=>g.Select(a=>(a.Owner,a.OwnerId,a.Kind)).Distinct().Count()>1))findings.Add("Conflicting physical ID: "+group.Key);
        foreach(var l in links.Where(l=>!roster.ContainsKey(l.ZoneId)||assets.All(a=>a.Id!=l.AssetId)))findings.Add("Unresolved service link: "+l.ZoneId+"/"+l.AssetId);
        // Endpoints are roles in a view, not invented physical IDs. Actual building connections
        // remain those of the source graph. Ordinary terminal capacities stay separate from
        // installed monthly emissions; the legacy ordinary preset may deliberately be OFF.
        var endpoints=links.GroupBy(l=>(l.ZoneId,l.Service)).Select(g=>new Endpoint(
            "zone-role:"+Uri.EscapeDataString(g.Key.ZoneId)+":"+Uri.EscapeDataString(g.Key.Service),
            g.Key.ZoneId,g.Key.Service,"Derived zone/service role; not a physical ID",g.Select(l=>l.AssetId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray())).ToArray();
        return new(source,route,Array.AsReadOnly(assets.Distinct().OrderBy(a=>a.Id,StringComparer.Ordinal).ToArray()),
            links.AsReadOnly(),terminals.AsReadOnly(),Array.AsReadOnly(endpoints),Array.AsReadOnly(findings.Distinct().ToArray()));
    }
    /// <summary>Keep existing saved schema and strict parsers. No replacement physical IDs.</summary>
    public static EawZoneAssignmentPlan AttachLegacy(EawZoneAssignmentPlan plan,string? saved,H5056InstalledPhysicalSelection? local=null,H5056SharedMonthlyPlan? shared=null,bool? automatic=null)
        =>PhysicalGraphExecution.Attach(plan,saved,local,shared,automatic);
    public static string NormalizeLegacy(string saved)=>MonthlyEquipmentAuthoring.Canonical(saved);
    // Declaration checksum, not a pure physical fingerprint: legacy climate/reference metadata is retained.
    public static string DeclarationFingerprint(Contract contract)
    {
        var baseFingerprint=EawFingerprint.Of(new {
        contract.MonthlyRoute, Saved=MonthlyEquipmentAuthoring.Seed(contract.Source),
        Terminals=contract.Terminals.OrderBy(x=>x.ZoneId,StringComparer.Ordinal).ThenBy(x=>x.Service,StringComparer.Ordinal),
        contract.Assets, Connections=contract.Connections.OrderBy(x=>x.ZoneId,StringComparer.Ordinal).ThenBy(x=>x.Service,StringComparer.Ordinal).ThenBy(x=>x.AssetId,StringComparer.Ordinal).ThenBy(x=>x.Role,StringComparer.Ordinal)
        });
        return contract.MonthlyRoute==Route.OrdinaryShared?EawFingerprint.Of(new{Base=baseFingerprint,District=contract.Source.OrdinaryDistrictEvidence}):baseFingerprint;
    }
    /// <summary>Production monthly adapter. Existing exclusive dispatch and arithmetic preserved.</summary>
    public static EawModel BindMonthly(EawModel model,EawZoneAssignmentPlan? source)
        {
        if(source is null)return model;
        var contract=Resolve(source);
        return PhysicalGraphExecution.BindSelected(model,contract.Source,contract.MonthlyRoute);
    }
}
