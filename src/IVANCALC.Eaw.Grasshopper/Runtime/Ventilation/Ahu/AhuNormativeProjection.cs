using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Source projection only; not monthly settlement or admission.</summary>
public static class AhuNormativeProjection
{
    const string Source="ZONE_MANAGER:AHU:CANONICAL_H5057_PROJECTION";
    public sealed record Projection(H5057HumidifierDefinition? Humidifier,H5057AirHeatingDefinition? AirHeating)
    {
        [System.Text.Json.Serialization.JsonIgnore] public bool HeatingOnlySteam {get;init;}
        public bool Present=>Humidifier is not null||AirHeating is not null;
        public bool Active=>Humidifier is {Kind:not H5057HumidifierKind.None}||AirHeating is {Topology:not H5057AirHeatingTopology.None};
    }
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("HF2DQ-HF1-HOLD: "+why);}
    public static Projection Resolve(AhuPhysicalSectionsDraft d,H5057HumidifierDefinition? legacyHumidifier=null,H5057AirHeatingDefinition? legacyHeating=null)
    {
        if(!d.Enabled)return new(legacyHumidifier,legacyHeating);
        Require(Enum.IsDefined(d.Humidification),"unknown physical humidifier kind");
        var humidOn=d.Humidification!=AhuPhysicalSectionsDraft.HumidifierKind.None;
        var heatOn=!string.IsNullOrWhiteSpace(d.HeatingGeneratorId);
        Require(legacyHumidifier is null||(!humidOn&&legacyHumidifier is {Kind:H5057HumidifierKind.None,Requirement:H5057HumidityRequirement.None,EvaporativeType:null,EvaporativeControl:null,SteamTechnology:null,HumiditySetpointGramsPerKilogram:null}),"clear separate or contradictory humidifier declaration; classify the physical section instead");
        Require(legacyHeating is null||(!heatOn&&legacyHeating is {Topology:H5057AirHeatingTopology.None,DistributionLossKind:H5057AirDistributionLossKind.InsideConditionedZone,EmissionEfficiency:1,TransferEfficiency:.95,ExternalDuctSurfaceAreaSquareMetres:null,DirectSecondStageShare:null}),"clear separate or contradictory heater declaration; classify the physical section instead");
        H5057HumidifierDefinition? humid=null;H5057AirHeatingDefinition? heating=null;
        var highPressure=d.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative;
        Require(!highPressure||d.MonthlyEvaporativeType is null or H5057EvaporativeHumidifierType.HighPressure,"physical high-pressure technology contradicts H5057 classification");
        var req=d.MonthlyHumidityRequirement;var evapFields=d.MonthlyEvaporativeType.HasValue||d.MonthlyEvaporativeControl.HasValue;
        if(req.HasValue)
        {
            Require(Enum.IsDefined(req.Value),"unknown H5057 humidity requirement");
            if(!humidOn){Require(req==H5057HumidityRequirement.None&&!evapFields,"absent physical humidifier cannot own active H5057 inputs");humid=H5057HumidifierDefinition.None;}
            else
            {
                Require(req!=H5057HumidityRequirement.None,"installed physical humidifier cannot declare normative None");
                Require(d.HumidificationTarget is double x&&double.IsFinite(x)&&x>0&&x<.1,"explicit positive physical humidity target required");
                if(d.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.ElectricSteam)
                {
                    Require(!evapFields,"electric steam cannot own evaporative classifications");
                    humid=new(H5057HumidifierKind.Steam,req.Value,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,SourceNote:Source);
                }
                else
                {
                    var technology=highPressure?H5057EvaporativeHumidifierType.HighPressure:d.MonthlyEvaporativeType;
                    Require(technology is {} t&&Enum.IsDefined(t)&&d.MonthlyEvaporativeControl is {} c&&Enum.IsDefined(c),"declare actual Table-61 technology and control; no ideal-model inference");
                    humid=new(H5057HumidifierKind.Evaporative,req.Value,technology,d.MonthlyEvaporativeControl,d.HumidificationTarget!.Value*1000,SourceInputsClosed:true,SourceNote:Source);
                }
            }
        }
        else Require(!evapFields,"declare humidity requirement before supplementary classifications");
        if(humid is null&&legacyHumidifier is not null)humid=H5057HumidifierDefinition.None;
        var lossFields=d.MonthlyDuctLossKind.HasValue||d.MonthlyEmissionEfficiency.HasValue||d.MonthlyTransferEfficiency.HasValue||d.MonthlyExternalDuctSurfaceAreaM2.HasValue;
        if(d.MonthlyHeatingTopology is {} topology)
        {
            Require(Enum.IsDefined(topology),"unknown H5057 air heating topology");
            if(topology==H5057AirHeatingTopology.None){Require(!heatOn&&!lossFields,"None conflicts with installed heating coil or active losses");heating=new(topology);}
            else
            {
                Require(heatOn&&(topology is H5057AirHeatingTopology.CentralOutdoorAirIndirect or H5057AirHeatingTopology.CentralMixedAir),"only existing indirect water coil topology may be classified; no direct/combined heater inference");
                Require(d.MonthlyDuctLossKind is {} loss&&Enum.IsDefined(loss)&&d.MonthlyEmissionEfficiency.HasValue&&d.MonthlyTransferEfficiency.HasValue,"declare loss location, emission and transfer efficiencies explicitly");
                Require(d.MonthlyDuctLossKind==H5057AirDistributionLossKind.OutsideConditionedExactSurface?d.MonthlyExternalDuctSurfaceAreaM2.HasValue:!d.MonthlyExternalDuctSurfaceAreaM2.HasValue,"external duct area is required only for exact outside loss method");
                heating=new(topology,d.MonthlyDuctLossKind!.Value,d.MonthlyEmissionEfficiency!.Value,d.MonthlyTransferEfficiency!.Value,d.MonthlyExternalDuctSurfaceAreaM2,SourceInputsClosed:true,SourceNote:Source);
            }
        }
        else Require(!lossFields,"declare normative heating topology before loss fields");
        if(heating is null&&legacyHeating is not null)heating=new(H5057AirHeatingTopology.None);
        return new(humid?.Validate(),heating?.Validate()){HeatingOnlySteam=d.Cooling==AhuPhysicalSectionsDraft.CoolingKind.None&&humid is {Kind:H5057HumidifierKind.Steam}&&heating is {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect}};
    }
    // The existing air passport owns nominal recovery performance. The monthly
    // projection consumes it; frost/summer bypass controls are not interchangeable.
    // Do not infer H5057 characteristic, process hours or final-energy closure.
    public static EawVentilationPhysicalCustomization BindRecovery(
        EawVentilationPhysicalCustomization c,
        Generation.ProfileBoundaries.Passport? passport,
        IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.FrozenAhu> roster)
    {
        if(!c.CanonicalAhuProjection)return c;
        Require(roster.Count==1&&passport?.Air is {Count:1},"one physical recovery passport required for canonical projection");
        var a=passport!.Air![0];
        Require(a.AhuId==roster[0].Plant.AhuId&&a.Zones.Count==roster[0].Plant.ZoneIds.Count&&a.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(roster[0].Plant.ZoneIds),"recovery passport must have exact physical AHU and zone ownership");
        Require(double.IsFinite(a.SensibleRecoveryEfficiency)&&a.SensibleRecoveryEfficiency>=0&&a.SensibleRecoveryEfficiency<=1&&double.IsFinite(a.MoistureRecoveryEfficiency)&&a.MoistureRecoveryEfficiency>=0&&a.MoistureRecoveryEfficiency<=1,"invalid physical recovery efficiencies");
        Require(a.MoistureRecoveryEfficiency==0||a.SensibleRecoveryEfficiency>0,"moisture-only recovery requires a separate classification");
        var eta=a.SensibleRecoveryEfficiency;
        if(a.Zones.Any(z=>z.Vav is not null))
            Require(c.SystemKind==H5057SystemKind.VariableVolumeProcess&&a.Zones.All(z=>z.Vav is not null)&&c.DesignAirFlowCubicMetresPerHour is double vavDesign&&Math.Abs(vavDesign-a.Zones.Sum(z=>z.Vav!.MaximumSupplyM3H))<1e-8,"physical VAV requires VAV classification and exact design maximum");
        if(a.CommonCavCalendar is not null)
        {
            Require(c.SystemKind==H5057SystemKind.ConstantVolumeProcess,"common CAV calendar requires CAV classification");
            a.CommonCavCalendar.ValidateStructure(roster[0].Plant.ZoneIds);
        }
        return c with{HeatRecoveryMode=eta==0?"NONE":a.MoistureRecoveryEfficiency>0?"HEAT_AND_MOISTURE":"SENSIBLE",HeatRecoveryTemperatureEfficiency=eta==0?null:eta,HeatRecoveryMoistureEfficiency=eta==0?null:a.MoistureRecoveryEfficiency,CommonCavCalendar=a.CommonCavCalendar};
    }
    /// <summary>Owner-scoped recovery source projection. No monthly settlement or
    /// normative energy admission: the caller must still validate each RLT/use branch.
    /// Existing classifications remain explicit; no building-wide averaging.</summary>
    public static IReadOnlyDictionary<string,EawVentilationPhysicalCustomization> BindRecoveryByOwner(
        IReadOnlyDictionary<string,EawVentilationPhysicalCustomization> byAhuId,
        Generation.ProfileBoundaries.Passport? passport,
        IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.FrozenAhu> roster)
    {
        Require(roster.Count>0&&passport?.Air is not null&&passport.Air.Count==roster.Count,
            "complete physical AHU recovery roster required");
        var air=passport!.Air!;
        var ids=roster.Select(o=>o.Plant.AhuId).ToArray();
        var zones=roster.SelectMany(o=>o.Plant.ZoneIds).ToArray();
        Require(ids.All(id=>!string.IsNullOrWhiteSpace(id))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&
            zones.All(z=>!string.IsNullOrWhiteSpace(z))&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&
            air.All(a=>a is not null)&&air.Select(a=>a.AhuId).Distinct(StringComparer.Ordinal).Count()==air.Count&&
            ids.ToHashSet(StringComparer.Ordinal).SetEquals(air.Select(a=>a.AhuId))&&
            ids.ToHashSet(StringComparer.Ordinal).SetEquals(byAhuId.Keys),"missing, duplicate or foreign AHU/zone owner");
        var result=new Dictionary<string,EawVentilationPhysicalCustomization>(StringComparer.Ordinal);
        foreach(var id in ids.OrderBy(x=>x,StringComparer.Ordinal))
        {
            var owner=roster.Single(o=>o.Plant.AhuId==id);
            var a=air.Single(x=>x.AhuId==id);
            var c=byAhuId[id];
            Require(c is not null&&c.CanonicalAhuProjection,"explicit canonical classification required for every projected AHU");
            result.Add(id,BindRecovery(c!,passport with{Air=new[]{a}},new[]{owner}));
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string,EawVentilationPhysicalCustomization>(result);
    }
    /// <summary>Bind the already-resolved H5057 rows to physical owners, without
    /// inventing a statutory classification or settling national energy. A use
    /// branch must never cross an AHU boundary.</summary>
    // Physical hourly projection only; no statutory energy settlement.
    private static H5057HumidifierDefinition GroupedHumidifier(Generation.ProfileBoundaries.AirUnit a)
    {
        if(a.ActiveSections?.ElectricSteam is null)return H5057HumidifierDefinition.None;
        // This is the installed technology classification, not a closed common treatment receipt.
        return new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,
            SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,
            SourceNote:Source+":"+a.AhuId+": installed physical electric steam").Validate();
    }
    public static void ValidateGroupedNormativeHeater(Generation.ProfileBoundaries.AirUnit a)
    {
        if(a.NormativeAirHeating is not {} h)return;
        // Grouped sections are existing water coils, not direct electric or mixed-air heaters.
        // Restrict common duct losses to inside-zone scope: an external common duct area cannot be copied to each branch.
        Require(a.ActiveSections?.Heating is not null&&a.MinimumOutdoorFraction==1&&h.Topology==H5057AirHeatingTopology.CentralOutdoorAirIndirect&&
            h.DistributionLossKind==H5057AirDistributionLossKind.InsideConditionedZone&&h.ExternalDuctSurfaceAreaSquareMetres is null&&
            h.DirectSecondStageShare is null&&h.SourceInputsClosed&&!string.IsNullOrWhiteSpace(h.SourceNote),"grouped native heater requires explicit indirect full-outdoor-air inside-zone loss classification: "+a.AhuId);
        _=h.Validate();
    }
    public static EawBuildingSystems MaterializeOrdinaryOwners(EawBuildingSystems systems,IReadOnlyDictionary<string,double> volumeByZone)
    {
        if(!AhuSourceRegistry.Present(systems.PhysicalProfileSources))return systems;
        Require(AhuProfileSources.IsGroupAirOnly(systems),"exclusive active group passport required");
        var air=systems.PhysicalProfileSources!.Air!;
        var zones=air.SelectMany(a=>a.Zones.Select(z=>z.ZoneId)).ToArray();
        _=AhuSourceRegistry.ResolveTopology(systems.PhysicalProfileSources,zones,systems.NativeAhus);
        Require(volumeByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones)&&volumeByZone.Values.All(v=>double.IsFinite(v)&&v>0),"complete positive zone volume roster required");
        var oldVent=systems.Ventilation.ToArray();var oldRlt=systems.Rlt.ToArray();
        bool Exact(IEnumerable<string> a)=>a.Distinct(StringComparer.Ordinal).Count()==zones.Length&&a.Count()==zones.Length&&a.ToHashSet(StringComparer.Ordinal).SetEquals(zones);
        Require(oldVent.All(v=>!v.IsPlaceholder&&v.CoreVentilation is {Mode:VentilationMode.Mechanical,MechanicalVentilatedVolumeFraction:1,GroundHeatExchangerEfficiencyHeating:0,GroundHeatExchangerEfficiencyCooling:0})&&Exact(oldVent.SelectMany(v=>v.CoreVentilation!.ZoneIds.Select(z=>z.Value))),"exclusive resolved mechanical use branches required");
        Require(oldRlt.All(r=>!r.IsPlaceholder&&r.Data is {Conditioning:H5057ConditioningKind.HeatingHumidificationCooling,GroundHeatExchangerEfficiencyHeating:0,GroundHeatExchangerEfficiencyCooling:0} d&&(d.SystemKind is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess)&&d.Humidifier is not {Kind:not H5057HumidifierKind.None,SourceInputsClosed:true}&&d.AirHeating is not {Topology:not H5057AirHeatingTopology.None}&&d.FrostProtection is null&&d.FanDefinitionMode=="NORMATIVE_SFP"&&d.UseNormativeDefaultSfp&&d.SupplySpecificFanPower is null&&d.ExtractSpecificFanPower is null)&&Exact(oldRlt.SelectMany(r=>r.Data!.ZoneIds.Select(z=>z.Value))),"process preset required; competing closed humidifier, heater, frost or fan source not admitted");
        var vents=new List<EawVentilation>();var rlts=new List<EawRltSystem>();
        foreach(var a in air.OrderBy(a=>a.AhuId,StringComparer.Ordinal))
        {
            var ids=a.Zones.Select(z=>new ZoneId(z.ZoneId)).OrderBy(z=>z.Value,StringComparer.Ordinal).ToArray();
            var vav=a.Zones.All(z=>z.Vav is not null);
            Require(vav||a.Zones.All(z=>z.Vav is null),"mixed CAV/VAV within one physical owner");
            var eta=a.SensibleRecoveryEfficiency;var moisture=a.MoistureRecoveryEfficiency;
            var kind=eta==0?H5057HeatRecoveryKind.None:moisture>0?H5057HeatRecoveryKind.HeatAndMoisture:H5057HeatRecoveryKind.Heat;
            var night=a.NightPath is not null;
            double Design(Generation.ProfileBoundaries.AirZone z)=>vav?z.Vav!.MaximumSupplyM3H:z.MinimumSupplyM3H;
            foreach(var z in a.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal))
            {
                var original=oldVent.Single(v=>v.CoreVentilation!.ZoneIds.Any(i=>i.Value==z.ZoneId));var c=original.CoreVentilation!;
                var zid=new[]{new ZoneId(z.ZoneId)};var suffix=Uri.EscapeDataString(a.AhuId)+":"+Uri.EscapeDataString(z.ZoneId);
                var core=c with{Id=new VentilationId("AHU:VENT:"+suffix),ZoneIds=zid,MechanicalAirFlowCubicMetresPerHour=Design(z),HeatRecoveryTemperatureEfficiency=eta,HeatRecoveryMoistureEfficiency=moisture,NightVentilationAvailable=night,SummerBypassAvailable=night||c.SummerBypassAvailable};
                var tight=original.AirTightness;
                if(tight is not null)
                {
                    Require(tight.ZoneIds.ToHashSet().SetEquals(c.ZoneIds)&&double.IsFinite(tight.ReferenceVolumeCubicMetres)&&tight.ReferenceVolumeCubicMetres>0,"airtightness branch owner mismatch");
                    tight=tight with{Id=new AirTightnessId("AHU:AIR:"+suffix),ZoneIds=zid,ReferenceVolumeCubicMetres=tight.ReferenceVolumeCubicMetres*volumeByZone[z.ZoneId]/c.ZoneIds.Sum(i=>volumeByZone[i.Value])};
                }
                vents.Add(original with{Summary="AHU "+a.AhuId+" / "+z.ZoneId,CoreVentilation=core,AirTightness=tight,ValueFingerprint=EawFingerprint.Of(new{core,tight})});
            }
            ValidateGroupedNormativeHeater(a);
            var data=new EawRltSystemData(ids,"OWNER_KEYED_HOURLY_PROCESS",vav?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,a.Zones.Sum(Design),kind,eta,moisture,GroupedHumidifier(a),a.NormativeAirHeating,null,null,null,true,null,false,Source+":"+a.AhuId+": hourly physical projection; national source open") {CanonicalSharedProcessProjection=ids.Length>1,CommonCavCalendar=a.CommonCavCalendar,PhysicalAhuOwnerId=a.AhuId,NormativeCavCalendar=a.NormativeCavCalendar,MechanicalVentilatedVolumeFraction=1,SummerBypassAvailable=night,HeatingSupplyTemperatureLimitCelsius=a.ActiveSections!.Heating.TargetSupplyCelsius,CoolingSupplyTemperatureLimitCelsius=a.ActiveSections.Cooling.TargetSupplyCelsius};
            rlts.Add(new EawRltSystem("AHU "+a.AhuId,EawFingerprint.Of(data),false){Data=data});
        }
        var result=systems with{Ventilation=vents.ToArray(),Rlt=rlts.ToArray(),ValueFingerprint=EawFingerprint.Of(new{Base=systems.ValueFingerprint,OwnerRlt=rlts.Select(x=>x.ValueFingerprint).ToArray(),OwnerVent=vents.Select(x=>x.ValueFingerprint).ToArray()})};
        result=BindCoolingCharacteristics(result);
        _=BindOrdinaryOwners(result);
        return result;
    }
    public static EawBuildingSystems BindCoolingCharacteristics(EawBuildingSystems s)
    {
        var air=s.PhysicalProfileSources?.Air;
        if(air is null)return s;
        var declared=air.Where(a=>a.ActiveSections?.CoolingCatalog is not null).Select(a=>(Owner:a,Catalog:a.ActiveSections!.CoolingCatalog!)).ToArray();
        var pumpDeclarations=air.Where(a=>a.ActiveSections?.CoolingPump is not null).Select(a=>(Owner:a,Pump:a.ActiveSections!.CoolingPump!)).ToArray();
        Require(pumpDeclarations.All(p=>p.Owner.ActiveSections!.Cooling.GeneratorId==p.Pump.GeneratorId&&
            !string.IsNullOrWhiteSpace(p.Pump.PumpId)&&p.Pump.PumpId!=p.Pump.GeneratorId&&declared.Count(d=>d.Catalog.GeneratorId==p.Pump.GeneratorId)==1)&&
            pumpDeclarations.Select(p=>p.Pump.GeneratorId).Distinct(StringComparer.Ordinal).Count()==pumpDeclarations.Length&&
            pumpDeclarations.Select(p=>p.Pump.PumpId).Distinct(StringComparer.Ordinal).Count()==pumpDeclarations.Length,
            "exact unique common cooling pump must bind to its declared physical catalog source");
        if(declared.Length==0)return s;
        Require(declared.All(d=>d.Catalog.GeneratorId==d.Owner.ActiveSections!.Cooling.GeneratorId)&&
            declared.Select(d=>d.Catalog.GeneratorId).Distinct(StringComparer.Ordinal).Count()==declared.Length,"one explicit catalog declaration per connected physical cooling source");
        var rows=s.Cooling.ToArray();
        foreach(var (_,x) in declared)
        {
            var match=rows.Select((row,i)=>(row,i)).Where(a=>!a.row.IsPlaceholder&&a.row.Data?.Generator.Machine.Id==x.GeneratorId).ToArray();
            Require(match.Length==1,"catalog physical cooling generator not unique: "+x.GeneratorId);
            var (entry,index)=match[0];var data=entry.Data!;var core=data.CoreDefinition;
            var served=air.Where(a=>a.ActiveSections?.Cooling.GeneratorId==x.GeneratorId).ToArray();
            Require(served.Length>0&&served.SelectMany(a=>a.Zones.Select(z=>z.ZoneId)).ToHashSet(StringComparer.Ordinal).SetEquals(data.ZoneIds.Select(z=>z.Value))&&
                served.All(a=>a.SensibleRecoveryEfficiency>0)&&core.RltHeatRecoveryPresent&&core.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&core.CoolingTopology==H5058CoolingTopology.RltOnly&&
                core.StaticPumpCircuit is null&&core.GeneratorMachines is not {Count:>1}&&core.DeclaredMonthlyRatedEer is null&&
                data.Generator.RatedCapacityKilowatts>0&&data.RltOnlyCompressorEer is >0&&x.Refrigerant!=H5058Refrigerant.Unspecified&&x.CompressorKind!=H5058CompressorKind.Unspecified&&
                x.CoolingWaterTemperatures!=H5058CoolingWaterTemperaturePair.Unspecified&&x.ChilledWaterTemperatures!=H5058ChilledWaterTemperaturePair.Unspecified&&
                x.HeatRejectionKind==H5058HeatRejectionKind.Dry&&x.CoolingWaterOperation is H5058CoolingWaterOperationKind.ConstantDry or H5058CoolingWaterOperationKind.VariableDry&&Enum.IsDefined(x.Availability),
                "catalog requires exact RLT-only water-cooled dry-rejection source and separate physical hourly rating");
            var physicalPump=pumpDeclarations.SingleOrDefault(p=>p.Pump.GeneratorId==x.GeneratorId).Pump;
            if(physicalPump is null)
                Require(core.RltPumpCircuit is not null&&core.IndependentPumps is null,"legacy aggregate RLT circuit requires no independent pump declaration");
            else
            {
                Require(served.All(a=>a.ActiveSections!.Cooling.Hydraulics is null),"common RLT pump cannot coexist with branch-local pumps");
                // Bind the existing component sizing contract to the single physical pump.
                // No generator-derived stand-in, duplicate aggregate circuit or energy vector.
                if(core.IndependentPumps is null)
                {
                    Require(core.RltPumpCircuit is not null,"explicit component circuit required for common pump");
                    core=core with{IndependentPumps=new[]{new H5058IndependentPumpDefinition(physicalPump.PumpId,null,core.RltPumpCircuit!)},RltPumpCircuit=null};
                }
                else
                    Require(core.RltPumpCircuit is null&&core.IndependentPumps.Count==1&&core.IndependentPumps[0].Id==physicalPump.PumpId&&core.IndependentPumps[0].ZoneId is null,
                        "common RLT pump cannot have competing aggregate, duplicate or zone owner");
                var circuit=core.IndependentPumps![0].Circuit;
                Require(circuit is not null&&circuit.GeneratorHeatExchanger==H5058PumpComponent.PlateEvaporator&&
                    circuit.ControlValve==H5058PumpValveKind.ThrottleOnOff&&circuit.ConsumerHeatExchanger==H5058PumpComponent.CentralAirCooler,
                    "declared RLT component-based circuit required");
            }
            // Resolve the existing tables now; unsupported/blank selectors never get published.
            _=H5058NormativeDefaults.WaterCooledEer(x.Refrigerant,x.CompressorKind,x.CoolingWaterTemperatures,x.ChilledWaterTemperatures);
            _=H5058GenerationCatalog.WaterCooledPartLoad(x.PartLoadControlKind,true,true,x.CoolingWaterOperation);
            var machine=data.Generator.Machine with{Refrigerant=x.Refrigerant,CompressorKind=x.CompressorKind,CoolingWaterTemperatures=x.CoolingWaterTemperatures,
                ChilledWaterTemperatures=x.ChilledWaterTemperatures,PartLoadControlKind=x.PartLoadControlKind,CoolingWaterOperation=x.CoolingWaterOperation,
                RltHeatRecoveryPresent=true,DeclaredEnergyEfficiencyRatio=null,UseNormativeDefaults=true};
            core=core with{Refrigerant=x.Refrigerant,CompressorKind=x.CompressorKind,CoolingWaterTemperatures=x.CoolingWaterTemperatures,
                ChilledWaterTemperatures=x.ChilledWaterTemperatures,PartLoadControlKind=x.PartLoadControlKind,CoolingWaterOperation=x.CoolingWaterOperation,
                HeatRejectionKind=x.HeatRejectionKind,CoolingOperatingTimeKind=x.Availability,UseNormativeGenerationDefaults=true,GeneratorMachines=new[]{machine}};
            var updated=data with{CoreDefinition=core,Generator=BuildingModelComponentRuntime.GeneratorDataFromDefinition(core)};
            rows[index]=entry with{Data=updated,ValueFingerprint=EawFingerprint.Of(updated)};
        }
        return s with{Cooling=rows,ValueFingerprint=EawFingerprint.Of(new{Base=s.ValueFingerprint,Catalog=rows.Select(x=>x.ValueFingerprint).ToArray()})};
    }
    public static IReadOnlyDictionary<string,EawRltSystemData> BindOrdinaryOwners(EawBuildingSystems systems)
    {
        if(systems.PhysicalProfileSources?.Air is not {Count:>1} air||!AhuSourceRegistry.Present(systems.PhysicalProfileSources))throw new InvalidOperationException("HF2C-HF2: active Multi-AHU source required");
        var zones=air.SelectMany(a=>a.Zones.Select(z=>z.ZoneId)).ToArray();
        _=AhuSourceRegistry.ResolveTopology(systems.PhysicalProfileSources,zones,systems.NativeAhus);
        var rlt=systems.Rlt.Select(x=>x.Data??throw new InvalidOperationException("HF2C-HF2: missing RLT definition")).ToArray();
        var vents=systems.Ventilation.Select(x=>x.CoreVentilation??throw new InvalidOperationException("HF2C-HF2: missing ventilation definition")).ToArray();
        bool Exact(IEnumerable<string> a,IEnumerable<string> b)=>a.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(b.OrderBy(x=>x,StringComparer.Ordinal))&&a.Distinct(StringComparer.Ordinal).Count()==a.Count();
        Require(rlt.Length==air.Count&&Exact(rlt.SelectMany(x=>x.ZoneIds.Select(z=>z.Value)),zones)&&Exact(vents.SelectMany(x=>x.ZoneIds.Select(z=>z.Value)),zones)&&vents.Select(v=>v.Id).Distinct().Count()==vents.Length,"exact disjoint statutory owner partitions required");
        var result=new Dictionary<string,EawRltSystemData>(StringComparer.Ordinal);
        foreach(var a in air.OrderBy(x=>x.AhuId,StringComparer.Ordinal))
        {
            var ids=a.Zones.Select(z=>z.ZoneId).ToArray();
            var owners=rlt.Where(x=>Exact(x.ZoneIds.Select(z=>z.Value),ids)).ToArray();
            Require(owners.Length==1,"exact RLT owner required: "+a.AhuId);
            var d=owners[0];
            ValidateGroupedNormativeHeater(a);
            Require(a.ActiveSections?.ElectricSteam is null ? d.Humidifier is null or {Kind:H5057HumidifierKind.None} : d.Humidifier==GroupedHumidifier(a),"normative humidifier classification mismatch: "+a.AhuId);
            Require(a.NormativeAirHeating is null?d.AirHeating is null or {Topology:H5057AirHeatingTopology.None}:d.AirHeating==a.NormativeAirHeating,"normative heating classification mismatch: "+a.AhuId);
            var branches=VentilationSourceBinding.Bind(d,vents);
            var vav=a.Zones.All(z=>z.Vav is not null);
            var design=a.Zones.Sum(z=>vav?z.Vav!.MaximumSupplyM3H:z.MinimumSupplyM3H);
            var eta=a.SensibleRecoveryEfficiency;var moisture=a.MoistureRecoveryEfficiency;
            var kind=eta==0?H5057HeatRecoveryKind.None:moisture>0?H5057HeatRecoveryKind.HeatAndMoisture:H5057HeatRecoveryKind.Heat;
            Require((vav?a.VavCalendar is not null:a.CommonCavCalendar is not null&&a.Zones.All(z=>z.Vav is null))&&d.SystemKind==(vav?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess)&&d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling&&d.DesignAirFlowCubicMetresPerHour is double q&&Math.Abs(q-design)<1e-8,"explicit CAV/VAV and design flow required: "+a.AhuId);
            Require(vav?d.CommonCavCalendar is null:a.CommonCavCalendar!.SameSource(d.CommonCavCalendar),"physical CAV calendar mismatch: "+a.AhuId);
            // Legacy typed test rosters may omit the owner field; authored projections always set it.
            Require(d.PhysicalAhuOwnerId is null||d.PhysicalAhuOwnerId==a.AhuId,"physical AHU identity mismatch: "+a.AhuId);
            Require(a.NormativeCavCalendar is null?d.NormativeCavCalendar is null:
                !vav&&ids.Length>1&&d.PhysicalAhuOwnerId==a.AhuId&&a.NormativeCavCalendar.SameSource(d.NormativeCavCalendar),"normative CAV source must match the declared common CAV owner: "+a.AhuId);
            if(a.NormativeCavCalendar is {} nc)
            {
                nc.ValidateStructure(ids);
                Require(!string.IsNullOrWhiteSpace(nc.SourceId)&&nc.SourceId!=a.CommonCavCalendar!.SourceId,"independent normative calendar provenance required: "+a.AhuId);
            }
            Require(double.IsFinite(eta)&&eta>=0&&eta<=1&&double.IsFinite(moisture)&&moisture>=0&&moisture<=1&&(moisture==0||eta>0)&&d.HeatRecoveryKind==kind&&(d.HeatRecoveryFraction??0)==eta&&(d.MoistureRecoveryFraction??0)==moisture&&branches.All(b=>(b.Ventilation.HeatRecoveryTemperatureEfficiency??0)==eta&&(b.Ventilation.HeatRecoveryMoistureEfficiency??0)==moisture),"physical/statutory recovery mismatch: "+a.AhuId);
            Require(a.GroundHeatExchanger is null&&d.GroundHeatExchangerEfficiencyHeating==0&&d.GroundHeatExchangerEfficiencyCooling==0&&branches.All(b=>b.Ventilation.GroundHeatExchangerEfficiencyHeating==0&&b.Ventilation.GroundHeatExchangerEfficiencyCooling==0),"group ground source not qualified: "+a.AhuId);
            var night=a.NightPath is not null;
            Require(night?vav&&ids.Length==1&&branches.Count==1&&a.Zones[0].NightControl is not null&&branches[0].Ventilation.NightVentilationAvailable&&branches[0].Ventilation.SummerBypassAvailable:a.Zones.All(z=>z.NightControl is null)&&branches.All(b=>!b.Ventilation.NightVentilationAvailable),"physical/statutory night authority mismatch: "+a.AhuId);
            Require(branches.All(b=>b.DesignFlow is double f&&Math.Abs(f-b.Ventilation.ZoneIds.Sum(z=>{var az=a.Zones.Single(x=>x.ZoneId==z.Value);return vav?az.Vav!.MaximumSupplyM3H:az.MinimumSupplyM3H;}))<1e-8),"use-branch design flow mismatch: "+a.AhuId);
            result.Add(a.AhuId,d);
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string,EawRltSystemData>(result);
    }
    public static void ValidatePhysicalTopology(EawBuildingSystems s,AhuPhysicalSectionsDraft d)
    {
        var p=Resolve(d);if(!d.Enabled||p.AirHeating is not {Topology:not H5057AirHeatingTopology.None} h)return;
        Require(s.NativeAhus.Count==1&&s.NativeAirNetworks.Count==1,"one physical AHU/network required for projected heater");
        var plant=s.NativeAhus[0].Plant;var network=s.NativeAirNetworks[0];
        var recirc=network.Ducts.Any(x=>x.Kind==J.PathKind.Recirculation&&x.DesignOpening>0);
        Require(h.Topology==H5057AirHeatingTopology.CentralMixedAir?recirc&&plant.VerifiedSharedReturnMixingPlenum&&plant.MinimumOutdoorAirFraction<1:!recirc&&plant.MinimumOutdoorAirFraction==1,"normative air-heating topology must agree with physical outdoor/mixed air path");
    }
    public static void ValidateNormativeOwner(EawBuildingSystems s,Projection p)
    {
        if(!p.Active)return;
        var vents=s.Ventilation.Select(x=>x.CoreVentilation??throw new InvalidOperationException("HF2A: missing ventilation branch")).ToArray();
        var rz=s.Rlt.SelectMany(x=>x.Data?.ZoneIds??throw new InvalidOperationException("HF2A: missing RLT owner")).ToArray();
        var vz=vents.SelectMany(x=>x.ZoneIds).ToArray();
        Require(s.Rlt.Count>0&&vents.Length>0&&s.NativeAhus.Count==1&&rz.Distinct().Count()==rz.Length&&vz.Distinct().Count()==vz.Length&&
            rz.ToHashSet().SetEquals(vz)&&rz.Select(z=>z.Value).ToHashSet().SetEquals(s.NativeAhus[0].Plant.ZoneIds),"exact disjoint statutory roster must match one physical AHU");
        Require(s.Rlt.Count==1||s.Rlt.Count==vents.Length&&s.Rlt.All(x=>vents.Count(v=>v.ZoneIds.ToHashSet().SetEquals(x.Data!.ZoneIds))==1),"ambiguous statutory branch ownership");
    }
    internal static void ValidateSharedProjectionInputs(EawVentilationPhysicalCustomization c,IReadOnlyList<EawVentilation> ventilation)
    {
        if(!c.CanonicalAhuProjection||ventilation.Count<=1)return;
        var fanMode=(c.FanDefinitionMode??"NORMATIVE_SFP").Trim().ToUpperInvariant();
        Require(string.Equals(c.AirflowMode,"CUSTOM",StringComparison.OrdinalIgnoreCase)&&c.DesignAirFlowCubicMetresPerHour is double q&&double.IsFinite(q)&&q>0&&
            c.MechanicalCoverageFraction==1&&c.NightVentilationAvailable!=true&&
            c.SystemKind is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess&&
            !ResidentialFanBinding.IsHeatingOnly(fanMode)&&fanMode!=LocalFanOwnership.Mode&&c.AirHeating?.ExternalDuctSurfaceAreaSquareMetres is null&&
            ventilation.All(v=>v.CoreVentilation is {} cv&&cv.ZoneIds.Count==1&&!cv.NightVentilationAvailable&&cv.Mode!=IVANCALC.Eaw.Core.Model.VentilationMode.Natural),
            "shared process projection requires an explicit common design flow, full mechanical coverage, CAV/VAV, single-zone use branches, no competing fan/night owner and no replicated absolute duct area");
    }
    public static void ValidateResolvedOwner(EawZoneAssignmentPlan plan,Projection p)
    {
        if(!p.Active)return;
        var systems=plan.Systems??throw new InvalidOperationException("HF2A: missing resolved systems");
        ValidateNormativeOwner(systems,p);
        Require(systems.Rlt.Count==1,"one resolved physical RLT owner required");
        var data=systems.Rlt[0].Data!;
        Require((p.Humidifier is null||data.Humidifier==p.Humidifier)&&(p.AirHeating is null||data.AirHeating==p.AirHeating),"resolved normative source lost the physical classification");
        var rows=plan.H505xCompleteAuthoring?.RltCoreDefinitions;
        var branches=VentilationSourceBinding.Bind(data,systems.Ventilation.Select(x=>x.CoreVentilation!).ToArray());
        Require(rows is not null&&rows.Count==branches.Count&&rows.Select(x=>x.VentilationId).Distinct().Count()==rows.Count&&
            branches.All(b=>rows.Count(x=>x.VentilationId==b.Ventilation.Id&&x.MaximumVolumeFlowCubicMetresPerHour==b.DesignFlow)==1)&&
            rows.All(x=>(p.Humidifier is null||x.Humidifier==p.Humidifier)&&(p.AirHeating is null||x.AirHeating==p.AirHeating)),"expected exact H5057 projection per use branch");
        Require(branches.Count==1||data.CanonicalSharedProcessProjection&&!data.SourceInputsClosed&&rows!.All(x=>!x.SourceInputsClosed),"shared process cannot claim independent energy closure");
        var a=systems.PhysicalProfileSources?.Air?.SingleOrDefault();
        Require(a is not null,"missing physical recovery source in resolved model");
        var eta=a!.SensibleRecoveryEfficiency;
        var moisture=a.MoistureRecoveryEfficiency;
        var kind=eta==0?H5057HeatRecoveryKind.None:moisture>0?H5057HeatRecoveryKind.HeatAndMoisture:H5057HeatRecoveryKind.Heat;
        Require(data.HeatRecoveryKind==kind&&
            (data.HeatRecoveryFraction??0)==eta&&(data.MoistureRecoveryFraction??0)==moisture&&
            rows!.All(x=>x.HeatRecoveryKind==kind&&(x.HeatRecoveryFraction??0)==eta&&(x.MoistureRecoveryFraction??0)==moisture)&&
            branches.All(b=>(b.Ventilation.HeatRecoveryTemperatureEfficiency??0)==eta&&(b.Ventilation.HeatRecoveryMoistureEfficiency??0)==moisture),
            "resolved H5057 or thermal ventilation recovery differs from physical source");
    }

    public static void ValidateConditioning(Projection p,H5057SystemKind? kind,string treatment)
    {
        if(!p.Active)return;
        Require(kind is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess,"active projection requires explicit CAV/VAV process classification");
        if(p.HeatingOnlySteam){Require(kind==H5057SystemKind.ConstantVolumeProcess&&treatment=="HEATING","heating-only outdoor-air steam requires CAV HEATING classification");return;}
        Require(p.Humidifier is {Kind:not H5057HumidifierKind.None}?treatment=="HEATING_HUMIDIFICATION_COOLING":treatment is "HEATING" or "HEATING_HUMIDIFICATION_COOLING","explicit matching normative conditioning required");
    }
}
