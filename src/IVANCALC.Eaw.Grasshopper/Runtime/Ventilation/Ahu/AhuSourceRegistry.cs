using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using Group=IVANCALC.Eaw.Grasshopper.Runtime.AhuGroup;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Owner-keyed source declarations in the existing air passport. No duplicate
/// AHU/zone IDs, generator rating, EER or generated receipts are authored here.
/// Scoped to the qualified HF4 group operator. Execution remains fail-closed.</summary>
public static class AhuSourceRegistry
{
    public sealed record HeatingSection([property:JsonRequired] string GeneratorId,[property:JsonRequired] double TargetSupplyCelsius,[property:JsonRequired] double MaximumKw,[property:JsonRequired] double MinimumApproachK);
    public sealed record CoolingSection([property:JsonRequired] string GeneratorId,[property:JsonRequired] double TargetSupplyCelsius,[property:JsonRequired] double MaximumKw,[property:JsonRequired] double WaterSupplyCelsius,[property:JsonRequired] double MinimumApproachK,[property:JsonRequired] double UaWPerK,[property:JsonRequired] double WaterMassFlowKgH,[property:JsonRequired] double WaterSpecificHeatKwhKgK,[property:JsonRequired] double ApparatusDewPointC,[property:JsonRequired] double BypassFraction,[property:JsonRequired] double TargetHumidityRatio)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AhuHydronicCoilDraft? Hydraulics {get;init;}
    }
    /// <summary>One declaration per connected physical cooling machine; no rating or energy override.</summary>
    public sealed record CoolingCharacteristics(string GeneratorId,H5058Refrigerant Refrigerant,H5058CompressorKind CompressorKind,
        H5058CoolingWaterTemperaturePair CoolingWaterTemperatures,H5058ChilledWaterTemperaturePair ChilledWaterTemperatures,
        H5058PartLoadControlKind PartLoadControlKind,H5058CoolingWaterOperationKind CoolingWaterOperation,
        H5058HeatRejectionKind HeatRejectionKind,H5058CoolingOperatingTimeKind Availability);
    public sealed record HeatingDestination(string ZoneId,string CircuitId,double LocalBranchMetres,double MainFraction,double RiserFraction,double PumpRecoveryFraction);
    public sealed record CommonHeatingNetwork(string GeneratorId,string PlantId,string PumpId,double PumpRatedKw,double MainMetres,double RiserMetres,
        IReadOnlyList<HeatingDestination> Destinations,string OperationAuthority)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PhysicalBoilerInstallation? BoilerInstallation {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public bool? YearRoundAvailable {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingCircuitControlMode? CircuitControlMode {get;init;}
    }
    public sealed record CommonCoolingPump(string GeneratorId,string PlantId,string PumpId);
    public sealed record ElectricSteamSection(double TargetHumidityKgKg,double FeedWaterCelsius,double MaximumWaterKgH,double ElectricalKw);
    public sealed record Sections([property:JsonRequired] HeatingSection Heating,[property:JsonRequired] CoolingSection Cooling)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public ElectricSteamSection? ElectricSteam {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CoolingCharacteristics? CoolingCatalog {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CommonHeatingNetwork? HeatingNetwork {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CommonCoolingPump? CoolingPump {get;init;}
    }
    public sealed record Resolved(IReadOnlyList<Group.Branch> Branches,string HeatingGeneratorId,AhuOnlyCoolingBinding.Source Cooling);
    static void Need(bool b,string why){if(!b)throw new InvalidOperationException("HF7HF4HF1-ROSTER-HOLD: "+why);}
    public static bool Present(ProfileBoundaries.Passport? p)=>p?.Air?.Any(a=>a?.ActiveSections is not null)==true;
    public static IReadOnlyList<Group.Branch> Resolve(ProfileBoundaries.Passport? passport,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners)
    {
        var result=ResolveTopology(passport,zones,owners);
        if(result.Count>0)Group.ValidateRoster(result,result[0].Heating.GeneratorId,result[0].Cooling.GeneratorId,zones,owners);
        return result;
    }
    /// <summary>Validate the declared physical branches without imposing the qualified hourly
    /// common-pair dispatch restriction. No monthly energy or admission is inferred.</summary>
    public static IReadOnlyList<Group.Branch> ResolveTopology(ProfileBoundaries.Passport? passport,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners)
    {
        if(!Present(passport))return [];
        var air=passport!.Air!;
        Need(air.Count>=2&&air.All(a=>a?.ActiveSections is {Heating:not null,Cooling:not null}),"all AHUs require explicit paired active sections; no inferred passive or partially defined branch");
        var result=air.Select(a=>{
            var h=a.ActiveSections!.Heating;var c=a.ActiveSections.Cooling;
            Need(!string.IsNullOrWhiteSpace(h.GeneratorId)&&!string.IsNullOrWhiteSpace(c.GeneratorId),"both existing generator identities required");
            var draft=new AhuPhysicalSectionsDraft{Enabled=true,HeatingGeneratorId=h.GeneratorId,HeatingMaximumKw=h.MaximumKw,HeatingApproachK=h.MinimumApproachK,Cooling=AhuPhysicalSectionsDraft.CoolingKind.Wet,CoolingGeneratorId=c.GeneratorId,CoolingMaximumKw=c.MaximumKw,CoolingWaterSupplyC=c.WaterSupplyCelsius,CoolingApproachK=c.MinimumApproachK,UaWPerK=c.UaWPerK,WaterMassFlowKgH=c.WaterMassFlowKgH,WaterSpecificHeatKwhKgK=c.WaterSpecificHeatKwhKgK,ApparatusDewPointC=c.ApparatusDewPointC,BypassFraction=c.BypassFraction,TargetHumidityRatio=c.TargetHumidityRatio,HeatingChangeover=true};
            if(c.Hydraulics is {} d)draft.CoolingHydraulics=d;
            if(a.ActiveSections.ElectricSteam is {} steam)
            {
                Need(double.IsFinite(steam.TargetHumidityKgKg)&&steam.TargetHumidityKgKg>0&&steam.TargetHumidityKgKg<.1&&double.IsFinite(steam.FeedWaterCelsius)&&steam.FeedWaterCelsius>=0&&steam.FeedWaterCelsius<=100&&double.IsFinite(steam.MaximumWaterKgH)&&steam.MaximumWaterKgH>0&&double.IsFinite(steam.ElectricalKw)&&steam.ElectricalKw>0,"installed electric steam requires positive finite physical ratings and feed temperature");
                draft.Humidification=AhuPhysicalSectionsDraft.HumidifierKind.ElectricSteam;
                draft.HumidificationTarget=steam.TargetHumidityKgKg;draft.HumidifierFeedC=steam.FeedWaterCelsius;
                draft.HumidifierWaterKgH=steam.MaximumWaterKgH;draft.HumidifierElectricKw=steam.ElectricalKw;
                draft.MonthlyHumidityRequirement=IVANCALC.Eaw.Normative.At2025.H5057_1.H5057HumidityRequirement.WithTolerance;
            }
            var (heating,cooling)=AhuAuthoring.BuildSections(a.AhuId,draft,h.TargetSupplyCelsius,c.TargetSupplyCelsius);
            return new Group.Branch(a.AhuId,a.Zones.Select(z=>z.ZoneId).ToArray(),heating!,cooling!);
        }).OrderBy(b=>b.AhuId,StringComparer.Ordinal).ToArray();
        Group.ValidateTopology(result,zones,owners);
        return result;
    }
    // The pressure graph is the sole fan identity/zone authority. Derive receipts, not physical ratings.
    public static EawBuildingSystems BindFanOwners(EawBuildingSystems s,IReadOnlyCollection<string> zones,string systemSetId)
    {
        if(!Present(s.PhysicalProfileSources))return s;
        var issues=J.InspectZoneManagerInventory(s.NativeAhus,s.NativeAirNetworks,s.NativeCo2Zones,zones);
        Need(issues.Count==0,string.Join("; ",issues));
        var expected=s.NativeAirNetworks.OrderBy(n=>n.AhuId,StringComparer.Ordinal).SelectMany(n=>n.Fans.OrderBy(f=>f.Id,StringComparer.Ordinal).Select(f=>new EawERealDevice("AHU_FAN:"+Uri.EscapeDataString(n.AhuId)+":"+Uri.EscapeDataString(f.Id),"VENTILATION",n.AhuId+"|"+f.Id,systemSetId,s.NativeAhus.Single(a=>a.Plant.AhuId==n.AhuId).Plant.ZoneIds,1,"","","ZONE_MANAGER:AHU:HOURLY_SECTIONS"))).ToArray();
        var fans=s.PhysicalDeviceNodes.Count==0?expected:s.PhysicalDeviceNodes.ToArray();
        foreach(var f in fans)f.Validate();
        Need(fans.Length==expected.Length&&fans.Select(f=>f.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()==fans.Length&&fans.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()==fans.Length&&fans.All(f=>f.Owner=="VENTILATION"&&!f.HasNativeBinding&&f.UnitCount==1&&expected.Any(e=>e.EquipmentNodeId==f.EquipmentNodeId&&e.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(f.ZoneIds))),"exact physical fan identities and owner zones required");
        return s.PhysicalDeviceNodes.Count>0?s:s with{PhysicalDeviceNodes=fans,ValueFingerprint=EawFingerprint.Of(new{Base=s.ValueFingerprint,Fans=fans})};
    }
    public static Resolved? ValidateResolved(EawBuildingSystems s,IReadOnlyCollection<string> zones)
    {
        var branches=ResolveTopology(s.PhysicalProfileSources,zones,s.NativeAhus);
        if(branches.Count==0)return null;
        Need(branches.Select(b=>b.Heating.GeneratorId).Distinct(StringComparer.Ordinal).Count()==1&&branches.Select(b=>b.Cooling.GeneratorId).Distinct(StringComparer.Ordinal).Count()==1,"existing common hot/cold source required");
        // Physical validation only. Resolve/Plan still reject steam in the old hourly trial; the Master execution guard is unchanged.
        Need(!s.PassiveAhuCoupling&&s.HeatingCoil is null&&s.CoolingCoil is null ,"competing singleton or passive admission");
        var issues=J.InspectZoneManagerInventory(s.NativeAhus,s.NativeAirNetworks,s.NativeCo2Zones,zones);
        Need(issues.Count==0,string.Join("; ",issues));
        var hid=branches[0].Heating.GeneratorId;
        var heat=s.Heating.Where(h=>!h.IsPlaceholder&&h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.Id==hid)==true).ToArray();
        Need(s.Heating.Count(h=>!h.IsPlaceholder)==1&&heat.Length==1&&heat[0].Data!.ResolvedGenerationPlant is {Control.Mode:"Single",Generators.Count:1},"existing unique single heating plant required");
        var g=heat[0].Data!.ResolvedGenerationPlant!.Generators[0];
        Need(g.Id==hid&&g.ServesHeating&&HeatingCoil.SupportsSource(g),"unsupported heating generator or source identity");
        var cold=ResolveSingleCooling(s,zones);
        Need(cold is not null&&cold.GeneratorId==branches[0].Cooling.GeneratorId&&cold.ServedZones.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"existing RLT-only or combined chiller and exact served zones required");
        var ids=branches.SelectMany(b=>new[]{b.Heating.CoilId,b.Cooling.CoilId}.Concat(b.Cooling.Hydronic is {} d?HydronicCoil.Ids(d):[])).Concat(s.PhysicalDeviceNodes.Select(d=>d.DeviceId)).Concat(s.Heating.SelectMany(h=>h.Data?.ResolvedGenerationPlant?.Generators.Select(g=>g.Id)??[])).Concat(s.PhysicalFanCoils?.Terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"}.Concat(HydronicCoil.Ids(t.Hydronic?.Circuit)))??[]).Append(cold!.GeneratorId).ToArray();
        Need(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate physical device ID across the building roster");
        return new(branches,hid,cold);
    }
    private static AhuOnlyCoolingBinding.Source? ResolveSingleCooling(EawBuildingSystems s,IReadOnlyCollection<string> zones)
    {
        var cold=AhuOnlyCoolingBinding.Resolve(s);
        if(s.PhysicalFanCoils is {} fc)
        {
            var rows=s.Cooling.Where(c=>!c.IsPlaceholder).ToArray();
            Need(rows.Length==1&&rows[0].Data is not null,"one existing combined cooling system required");
            var d=rows[0].Data!;var c=d.CoreDefinition;var machine=d.Generator;
            Need(c.SystemKind==H5058CoolingSystemKind.RltPlusFanCoilCompression&&c.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic&&c.StaticCoolingSystem is H5058StaticCoolingSystemKind.FanCoil8_14 or H5058StaticCoolingSystemKind.ChilledWater6_12&&machine.SystemKind==c.SystemKind&&c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity&&machine.FinalEnergyCarrier==c.FinalEnergyCarrier&&machine.Machine.Id==fc.GeneratorId&&machine.RatedCapacityKilowatts==fc.NominalKw&&machine.Machine.NominalCoolingCapacityKilowatts==fc.NominalKw&&c.NominalCoolingCapacityKilowatts==fc.NominalKw&&(machine.DeclaredEerOrCop is null||machine.DeclaredEerOrCop==fc.Eer)&&double.IsFinite(fc.Eer)&&fc.Eer>0&&double.IsFinite(fc.NominalKw)&&fc.NominalKw>0&&d.RltOnlyCompressorEer is null&&d.SharedHydronicCooling is null&&d.HydronicCooling is null&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.HydronicCompressorEer is null&&d.Storage is null&&d.FrozenEn15316Part2Emission is null&&d.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones)&&d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds)&&fc.Terminals.Count==zones.Count&&fc.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(zones)&&fc.Terminals.All(t=>t.GeneratorId==fc.GeneratorId),"exact shared AHU/fan coil chiller, zones and physical nameplate required");
            cold=new(fc.GeneratorId,fc.NominalKw,fc.Eer,zones.ToArray());
        }
        return cold;
    }
    public sealed record AuthoringRoster(IReadOnlyList<Group.Branch> Branches,IReadOnlyDictionary<string,EawHeatingSystemData> Heating,IReadOnlyDictionary<string,AhuOnlyCoolingBinding.Source> Cooling);
    /// <summary>Validate physical source ownership separately from the qualified paired execution contract.</summary>
    public static AuthoringRoster? ValidateAuthoringResolved(EawBuildingSystems s,IReadOnlyCollection<string> zones)
    {
        var branches=ResolveTopology(s.PhysicalProfileSources,zones,s.NativeAhus);
        if(branches.Count==0)return null;
        var heatIds=branches.Select(b=>b.Heating.GeneratorId).ToHashSet(StringComparer.Ordinal);
        var coolIds=branches.Select(b=>b.Cooling.GeneratorId).ToHashSet(StringComparer.Ordinal);
        if(heatIds.Count==1&&coolIds.Count==1)
        {
            var legacy=ValidateResolved(s,zones)!;
            return new(legacy.Branches,new Dictionary<string,EawHeatingSystemData>{{legacy.HeatingGeneratorId,s.Heating.Single(h=>!h.IsPlaceholder).Data!}},new Dictionary<string,AhuOnlyCoolingBinding.Source>{{legacy.Cooling.GeneratorId,legacy.Cooling}});
        }
        Need(!s.PassiveAhuCoupling&&s.HeatingCoil is null&&s.CoolingCoil is null,"competing singleton or passive admission");
        var issues=J.InspectZoneManagerInventory(s.NativeAhus,s.NativeAirNetworks,s.NativeCo2Zones,zones);
        Need(issues.Count==0,string.Join("; ",issues));
        var heat=new Dictionary<string,EawHeatingSystemData>(StringComparer.Ordinal);
        foreach(var row in s.Heating.Where(h=>!h.IsPlaceholder))
        {
            Need(row.Data?.ResolvedGenerationPlant is {Control.Mode:"Single",Generators.Count:1},"explicit single generator per heating plant required");
            var d=row.Data!;var p=d.ResolvedGenerationPlant!;var g=p.Generators[0];
            Need(p.Control.PrimaryGeneratorId==g.Id&&heatIds.Contains(g.Id)&&g.ServesHeating&&HeatingCoil.SupportsSource(g)&&heat.TryAdd(g.Id,d),"unresolved, duplicate or unsupported heating source");
        }
        var roomZones=heat.Values.SelectMany(d=>d.ZoneIds.Select(z=>z.Value)).ToArray();
        Need(heat.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(heatIds)&&roomZones.Length==zones.Count&&roomZones.Distinct(StringComparer.Ordinal).Count()==roomZones.Length&&roomZones.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"exact disjoint room-heating ownership required");
        Need(heat.Count==1||s.PhysicalAhuDhwConnections is null&&heat.Values.All(d=>!d.ResolvedGenerationPlant!.Generators[0].ServesDhw),"independent heating with common DHW requires an explicit service allocation");
        var cold=new Dictionary<string,AhuOnlyCoolingBinding.Source>(StringComparer.Ordinal);
        if(coolIds.Count==1)
        {
            var shared=ResolveSingleCooling(s,zones);
            Need(shared is not null&&coolIds.Contains(shared.GeneratorId)&&shared.ServedZones.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"exact existing cooling source required");
            cold.Add(shared!.GeneratorId,shared);
        }
        else
        {
            Need(s.PhysicalFanCoils is null,"independent combined fan-coil plants require explicit terminal ownership");
            foreach(var row in s.Cooling.Where(c=>!c.IsPlaceholder))
            {
                Need(row.Data is not null,"missing cooling declaration");
                var c=AhuOnlyCoolingBinding.ResolveDeclared(row.Data!);
                var expected=branches.Where(b=>b.Cooling.GeneratorId==c.GeneratorId).SelectMany(b=>b.ZoneIds).ToHashSet(StringComparer.Ordinal);
                Need(coolIds.Contains(c.GeneratorId)&&expected.SetEquals(c.ServedZones)&&cold.TryAdd(c.GeneratorId,c),"exact independent RLT-only cooling owner and zone roster required");
            }
        }
        Need(cold.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(coolIds),"missing declared cooling generator");
        var ids=branches.SelectMany(b=>new[]{b.Heating.CoilId,b.Cooling.CoilId}.Concat(b.Cooling.Hydronic is {} d?HydronicCoil.Ids(d):[])).Concat(s.PhysicalDeviceNodes.Select(d=>d.DeviceId)).Concat(heat.Keys).Concat(cold.Keys).Concat(s.PhysicalFanCoils?.Terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"}.Concat(HydronicCoil.Ids(t.Hydronic?.Circuit)))??[]).ToArray();
        Need(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate physical device ID across the building roster");
        return new(branches,heat,cold);
    }
    /// <summary>Admission to the existing native MONTHLY component chain only.
    /// The full national result still requires independently closed six-state H5050.
    /// Incomplete, older dry, hourly and other physical topologies retain the old hold.</summary>
    public static void RequireNativeMonthlyComponentInputs(EawBuildingSystems systems,
        IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemModel? graph,IReadOnlyCollection<string> zones)
    {
        if(!Present(systems.PhysicalProfileSources))return;
        var air=systems.PhysicalProfileSources!.Air!;
        var final=systems.ZoneManagerFinalDefinitions;
        // An older graph-only source cannot enter the new normative component chain.
        if(graph is null||final is null||systems.Dhw.Count!=zones.Count||
            !systems.Dhw.All(LocalElectricDhwAuthoring.IsDeclared)||
            air.Any(a=>a.ActiveSections?.ElectricSteam is null||a.NormativeCavCalendar is null||
                a.NormativeAirHeating is null||a.Zones.Count<2||a.Zones.Any(z=>z.Vav is not null)||
                a.NightPath is not null||a.MinimumOutdoorFraction!=1))
        {
            RequireExecutionReady(systems.PhysicalProfileSources);
            return;
        }
        var roster=ValidateResolved(systems,zones)!;
        Need(systems.PhysicalFanCoils is null&&systems.PhysicalAhuDhwConnections is null&&
            final.Rlt.Count==zones.Count&&final.Rlt.All(d=>d.SharedFanOwner?.CommonCavCalendar is not null&&
                d.UseLoadResolvedKvsCharacteristics&&d.UseCatalogSiteClimateConversion&&!d.SourceInputsClosed&&
                d.SystemKind==IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.ConstantVolumeProcess&&
                d.Conditioning==IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ConditioningKind.HeatingHumidificationCooling)&&
            final.Cooling.Count==1&&final.Cooling[0].CoolingTopology==H5058CoolingTopology.RltOnly&&
            final.Cooling[0].GeneratorMachines is {Count:1} machines&&machines[0].Id==roster.Cooling.GeneratorId,
            "complete synchronized steam CAV, common RLT-only cooling and exact final definitions required");
        _=H5058CoolingCalculator.ResolveCommonRltPump(final.Cooling[0]);
        _=LocalElectricDhwAuthoring.ValidateRoster(systems.Dhw,zones.Select(z=>new IVANCALC.Eaw.Core.Primitives.ZoneId(z)).ToArray());
        var network=BuildingModelComponentRuntime.BindDeclaredCommonMonthlySource(systems,graph,systems.ValueFingerprint);
        Need(network is not null&&network.GeneratorId==roster.HeatingGeneratorId&&network.Destinations.Count==zones.Count,
            "explicit common monthly heating network required");
        var bound=BuildingModelComponentRuntime.BindDeclaredCommonHeatingOwner(systems,graph,final.HeatingDhw);
        Need(bound.Count==zones.Count&&bound.All(d=>d.NativeGeneratorIdentity?.GeneratorId==roster.HeatingGeneratorId&&
            d.GeneratorClassification?.BoilerInstallation is not null&&
            d.DhwTopology?.GeneratorConnection==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056DhwGeneratorConnection.IndependentDirectElectric),
            "complete installed boiler and separate DHW identities required");
    }

    /// <summary>Availability and route selection are based on the same
    /// frozen component-input authority as EPB Model and native execution.
    /// No statutory or hourly admission is implied.</summary>
    public static bool NativeMonthlyComponentScope(EawModel model)
    {
        if(model.AuthoringRoute!="AT_NORMATIVE"||model.CoreProject is null||
            !model.IsAuthoringReady||model.IsPlaceholder||model.PhysicalResearchOnly||
            model.PhysicalEquipmentSnapshot is not null||model.RequiresHourlyTerminals||
            model.NativeIso7730Coupling is not null||model.NativeEn15193Lighting is not null||
            model.RegulatoryPartitions.Count>1||model.HebStudy is not null||
            model.InstalledCatalogInputs is not null||model.InstalledPhysicalSelection is not null||
            model.InstalledT59ApSelection is not null||model.SharedMonthlyPlan is not null||
            model.IndependentMonthlyPlantGroups is not null||
            model.Systems is not {} systems||!Present(systems.PhysicalProfileSources)||
            systems.StaticEnvironmentalEquipment is not null||systems.StaticHydronicEquipment is not null||
            systems.PassiveAhuCoupling||!AhuProfileSources.IsOrdinaryAirOnly(systems))return false;
        try
        {
            RequireNativeMonthlyComponentInputs(systems,model.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph,
                model.CoreProject.UseZones.Select(z=>z.Id.Value).ToArray());
            CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
            return true;
        }
        catch(InvalidOperationException){return false;}
        catch(ArgumentException){return false;}
    }

    public static void RequireExecutionReady(ProfileBoundaries.Passport? p)
    {
        Need(!Present(p),"active Multi-AHU roster is not yet admitted to ordinary or research Calculate; shared accepted-hour plant settlement must be connected");
    }
}
