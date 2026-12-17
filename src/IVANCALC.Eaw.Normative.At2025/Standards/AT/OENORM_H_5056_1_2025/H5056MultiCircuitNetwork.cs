using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.Climate;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
using J=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using P=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyDhwPreBalance;
using HP=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PhysicalHeatPumpPlant;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBoiler;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One DHW pre-balance and full building period, separate heating
/// circuits, one compressor. Loss-cost shares and physical heat destinations
/// are distinct; a conditioned pipe may heat another served zone.</summary>
public static class H5056MultiCircuitNetwork
{
    private const EawTechnicalService H=EawTechnicalService.SpaceHeating,W=EawTechnicalService.DomesticHotWater;
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Positive(double x)=>N(x)&&x>0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException("Multi-circuit physical network: "+message);}
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public sealed record HeatingCircuit(string Id,H5056HeatingDistributionInput Distribution,double MainLengthMetres,double RiserLengthMetres,
        B.ComponentBoundary Boundary,bool HasPump,IReadOnlyList<double> PumpHours)
    {
        public HeatingCircuit Freeze()=>this with{Boundary=Boundary with{Shares=Array.AsReadOnly(Boundary.Shares.ToArray())},PumpHours=Array.AsReadOnly(PumpHours.ToArray())};
    }
    // The shared boiler follows one explicitly designated control circuit
    // and its own primary design temperatures, never averaged branch sinks.
    public sealed record SecondaryControl(string ControlCircuitId,double DesignFlowCelsius,double DesignReturnCelsius,string Source);
    public sealed record BufferControl(J.HeatingBuffer Buffer,string ControlCircuitId);
    private sealed record Scope(string PlantId,string WaterCircuitId,string StorageId,IReadOnlyDictionary<string,ZoneId[]> HeatingZones);
    private static Scope Resolve(EawTechnicalSystemModel graph,string generatorId,H5056PhysicalHeatPumpServices services,
        H5056GeneratorClassification classification,B.CommonPhysical physical,IReadOnlyList<HeatingCircuit> heating,IReadOnlyList<ZoneId> zones,SecondaryControl? secondary,BufferControl? buffer)
    {
        services.Validate(services.Family);
        var backup=services.EffectiveBackup;
        Need((backup is null)==(secondary is null),"secondary boiler requires a resolved shared secondary operating boundary");
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsTopologicallyResolved&&graph.Plants.Count==1,"one complete physical plant required");
        var plant=graph.Plants.Single();
        Need(graph.GeneratorUnits.Count==(backup is null?1:2)&&graph.GeneratorUnits.Any(g=>g.Id==generatorId&&
            g.TechnologyId.Split('.').Last().ToUpperInvariant() is "HEAT_PUMP" or "HEATPUMP"),
            "one graph-owned electric compressor and only declared backup required");
        Need(classification.IndependentProductionGenerator&&classification.GeneratorKind==H5056GeneratorKind.HeatPump&&
            classification.Fuel==H5056EnergyCarrier.Electricity&&classification.HeatPumpSourceSinkFamily==services.Family&&
            classification.NominalPowerKilowatts is double kw&&Positive(kw),"physical HP classification required");
        var paths=topology.Paths.ToArray();var roster=zones.ToHashSet();
        Need(roster.Count==zones.Count&&zones.Count>0&&paths.Length==2*zones.Count&&
            paths.All(p=>p.IsComplete&&p.Service is H or W&&p.CircuitIds.Count==1&&p.PlantIds.SequenceEqual(new[]{plant.Id}))&&
            paths.Where(p=>p.Service==H).Select(p=>p.ZoneId).ToHashSet().SetEquals(roster)&&
            paths.Where(p=>p.Service==W).Select(p=>p.ZoneId).ToHashSet().SetEquals(roster),"exact heating and DHW zone paths required");
        HP.VerifyCircuitDispatch(topology,plant,generatorId,classification.NominalPowerKilowatts!.Value,backup,paths);
        var waterIds=paths.Where(p=>p.Service==W).Select(p=>p.CircuitIds[0]).Distinct().ToArray();
        var waterStores=graph.StorageUnits.Where(s=>s.Services==W).ToArray();
        var heatStores=graph.StorageUnits.Where(s=>s.Services==H).ToArray();
        Need(waterIds.Length==1&&waterStores.Length==1&&heatStores.Length==(buffer is null?0:1)&&
            graph.StorageUnits.Count==waterStores.Length+heatStores.Length&&
            plant.StorageUnitIds.ToHashSet().SetEquals(graph.StorageUnits.Select(s=>s.Id))&&
            waterStores[0].VolumeLitres is double litres&&Positive(litres)&&physical.DhwNetwork.StorageVolumeLitres is double declared&&Near(litres,declared)&&
            paths.All(p=>p.StorageUnitIds.SequenceEqual(p.Service==W?new[]{waterStores[0].Id}:heatStores.Select(s=>s.Id).ToArray())),
            "exact common DHW cylinder and optional shared heating buffer required");
        var hz=paths.Where(p=>p.Service==H).GroupBy(p=>p.CircuitIds[0]).ToDictionary(g=>g.Key,g=>g.Select(p=>p.ZoneId).ToArray(),StringComparer.Ordinal);
        Need(heating.Count==hz.Count&&heating.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()==heating.Count&&
            heating.Select(c=>c.Id).ToHashSet().SetEquals(hz.Keys)&&
            plant.CircuitIds.ToHashSet().SetEquals(hz.Keys.Append(waterIds[0]))&&graph.Circuits.Count==plant.CircuitIds.Count,
            "exact physical circuit roster required");
        void Boundary(B.ComponentBoundary b,IReadOnlySet<ZoneId> recipients)
        {
            Need(!string.IsNullOrWhiteSpace(b.Source)&&b.Shares.Count>0&&b.Shares.Select(s=>s.ZoneId).Distinct().Count()==b.Shares.Count&&
                b.Shares.All(s=>recipients.Contains(s.ZoneId)&&N(s.Fraction))&&Near(b.Shares.Sum(s=>s.Fraction),1)&&
                (b.HeatRecipient is null||roster.Contains(b.HeatRecipient.Value)),"invalid loss allocation or physical heat recipient");
        }
        foreach(var c in heating)
        {
            var graphCircuit=graph.Circuits.Single(x=>x.Id==c.Id);
            Need(graphCircuit.Services==H&&graphCircuit.DesignSupplyTemperatureCelsius is double supply&&
                graphCircuit.DesignReturnTemperatureCelsius is double ret&&Near(supply,c.Distribution.DesignFlowTemperatureCelsius)&&
                Near(ret,c.Distribution.DesignReturnTemperatureCelsius)&&supply>ret&&
                c.Distribution.CircuitControlMode==H5056HeatingCircuitControlMode.Constant&&
                c.PumpHours.Count==12&&c.PumpHours.Select((x,m)=>N(x)&&x<=24*Days[m]&&(c.HasPump||x==0)).All(x=>x),
                "circuit temperatures or explicit pump operation differ from graph");
            Boundary(c.Boundary,hz[c.Id].ToHashSet());
        }
        if(buffer is not null)
        {
            var b=buffer.Buffer;var store=heatStores[0];
            Need(b.Boundary.Id==store.Id&&b.Storage.ExplicitVolumeLitres is double volume&&Positive(volume)&&
                store.VolumeLitres is double stored&&Near(volume,stored)&&
                !b.Storage.HasElectricImmersionHeater&&!b.Storage.HasSolarRegister&&
                b.Storage.Location is H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned&&
                !string.IsNullOrWhiteSpace(b.Storage.Source)&&(b.ChargingRatingKw is null||Positive(b.ChargingRatingKw.Value)),
                "buffer physical properties differ from connected storage");
            var control=heating.SingleOrDefault(c=>c.Id==buffer.ControlCircuitId);
            Need(control is not null&&control.Distribution.DesignFlowTemperatureCelsius>=heating.Max(c=>c.Distribution.DesignFlowTemperatureCelsius),
                "shared upstream buffer requires a declared charge control circuit covering all branch sinks");
            Boundary(new B.ComponentBoundary(b.Boundary.Shares,b.Boundary.HeatRecipient,b.Boundary.Source),roster);
        }
        if(secondary is not null)Need(heating.Any(c=>c.Id==secondary.ControlCircuitId)&&
            double.IsFinite(secondary.DesignFlowCelsius)&&double.IsFinite(secondary.DesignReturnCelsius)&&secondary.DesignFlowCelsius>secondary.DesignReturnCelsius&&
            secondary.DesignFlowCelsius>=heating.Max(c=>c.Distribution.DesignFlowTemperatureCelsius)&&!string.IsNullOrWhiteSpace(secondary.Source)&&
            (backup!.SharedBufferId is null?buffer is null:buffer is not null&&backup.SharedBufferId==buffer.Buffer.Boundary.Id&&
                backup.SharedBufferChargingKw==buffer.Buffer.ChargingRatingKw),
            "explicit secondary control and connected common buffer ownership must agree");
        Boundary(physical.DhwCircuit,roster);Boundary(physical.DhwStorage,roster);
        return new(plant.Id,waterIds[0],waterStores[0].Id,hz);
    }
    public static EawBuildingOwnershipView ResolveDeclaredOwnership(EawTechnicalSystemModel graph,string buildingId,string generatorId,
        H5056PhysicalHeatPumpServices services,H5056GeneratorClassification classification,B.CommonPhysical physical,
        IReadOnlyList<HeatingCircuit> heating,IReadOnlyList<ZoneId> zones,SecondaryControl? secondary=null,BufferControl? buffer=null)
    {
        _=Resolve(graph,generatorId,services,classification,physical,heating,zones,secondary,buffer);
        var owner=EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(graph),zones.ToDictionary(z=>z.Value,z=>buildingId,StringComparer.Ordinal));
        Need(!string.IsNullOrWhiteSpace(buildingId)&&!owner.HasOwnershipConflicts&&owner.BuildingEquipment.All(e=>e.BuildingId==buildingId),"building ownership mismatch");
        return owner;
    }
    public sealed class Prepared
    {
        internal Prepared(EawTechnicalSystemModel graph,string generatorId,H5056PhysicalHeatPumpServices services,H5056GeneratorClassification classification,
            B.CommonPhysical physical,H5056AuxiliaryEnergyInput auxiliary,IReadOnlyList<HeatingCircuit> heating,IReadOnlyList<HP.ZoneDefinition> zones,
            IReadOnlyList<double> usageDays,double dailyDhwWh,double dailyHours,double room,ClimateResult climate,P.NetworkReceipt water,SecondaryControl? secondary,BufferControl? buffer)
        {Buffer=buffer;Secondary=secondary;Graph=graph;GeneratorId=generatorId;Services=services;Classification=classification;Physical=physical;Auxiliary=auxiliary;Heating=heating;Zones=zones;
            UsageDays=usageDays;DailyDhwWh=dailyDhwWh;DailyHours=dailyHours;Room=room;Climate=climate;Water=water;}
        internal EawTechnicalSystemModel Graph {get;}
        internal string GeneratorId {get;}
        internal H5056PhysicalHeatPumpServices Services {get;}
        internal H5056GeneratorClassification Classification {get;}
        internal B.CommonPhysical Physical {get;}
        internal H5056AuxiliaryEnergyInput Auxiliary {get;}
        internal IReadOnlyList<HeatingCircuit> Heating {get;}
        internal IReadOnlyList<HP.ZoneDefinition> Zones {get;}
        internal IReadOnlyList<double> UsageDays {get;}
        internal double DailyDhwWh {get;}
        internal double DailyHours {get;}
        internal double Room {get;}
        internal ClimateResult Climate {get;}
        internal P.NetworkReceipt Water {get;}
        internal SecondaryControl? Secondary {get;}
        internal BufferControl? Buffer {get;}
        public H5056DhwPreBalanceResult PreBalance=>Water.Transfer;
    }
    public sealed record Result(HP.CircuitDispatch Dispatch,IReadOnlyList<J.ZoneBalance> Zones,IReadOnlyList<S.CommonComponent> Components,
        H5056DhwLossDiagnostics Dhw,MonthlyValues<EnergyKWh> NetworkElectricity,
        MonthlyValues<EnergyKWh> CompressorHeating,MonthlyValues<EnergyKWh> CompressorDhw,
        MonthlyValues<EnergyKWh> SourceDriveHeating,MonthlyValues<EnergyKWh> SourceDriveDhw)
    {
        public MonthlyValues<EnergyKWh> TotalElectricity=>V(m=>NetworkElectricity[m]+CompressorHeating[m]+CompressorDhw[m]+SourceDriveHeating[m]+SourceDriveDhw[m]+Dispatch.SecondaryDrive[m]);
        public bool StatutoryAdmission=>false;
    }
    public static Prepared Prepare(EawTechnicalSystemModel graph,string buildingId,string generatorId,H5056PhysicalHeatPumpServices services,
        H5056GeneratorClassification classification,B.CommonPhysical physical,H5056AuxiliaryEnergyInput auxiliary,
        IReadOnlyList<HeatingCircuit> heating,IReadOnlyList<HP.ZoneDefinition> zones,IReadOnlyList<double> usageDays,double dailyDhwWh,
        double dailyHours,double room,ClimateResult climate,SecondaryControl? secondary=null,BufferControl? buffer=null)
    {
        var roster=zones.Select(z=>z.Zone.Id).ToArray();
        var scope=Resolve(graph,generatorId,services,classification,physical,heating,roster,secondary,buffer);
        _=ResolveDeclaredOwnership(graph,buildingId,generatorId,services,classification,physical,heating,roster,secondary,buffer);
        Need(auxiliary.HasHeatingStorageChargingPump==(buffer?.Buffer.ChargingRatingKw is not null)&&!auxiliary.HasDhwHeatExchangerChargingPump&&!auxiliary.HasFanCoilEmission&&
            auxiliary.HasDhwCirculationPump==physical.DhwNetwork.HasCirculation,"incompatible auxiliary topology");
        B.ComponentBoundary Freeze(B.ComponentBoundary b)=>b with{Shares=Array.AsReadOnly(b.Shares.ToArray())};
        physical=physical with{HeatingCircuit=Freeze(physical.HeatingCircuit),DhwCircuit=Freeze(physical.DhwCircuit),DhwStorage=Freeze(physical.DhwStorage)};
        var declared=Array.AsReadOnly(heating.Select(c=>c.Freeze()).ToArray());
        var first=declared[0];
        var water=P.CalculateNetwork(new B.NetworkIdentity(scope.PlantId,generatorId,first.Id,scope.WaterCircuitId,scope.StorageId,roster,buffer?.Buffer.Boundary.Id),
            physical,zones.Select(z=>z.Zone).ToArray(),usageDays,dailyDhwWh,dailyHours,room,
            climate.MonthlyOutdoorTemperatureCelsius.ToArray(),H5056DhwStorageType.IndirectHeatPumpPost1994,
            zones.Where(z=>z.Outlet is not null).ToDictionary(z=>z.Zone.Id,z=>z.Outlet!));
        return new(graph,generatorId,services,classification,physical,auxiliary,declared,Array.AsReadOnly(zones.ToArray()),
            Array.AsReadOnly(usageDays.ToArray()),dailyDhwWh,dailyHours,room,climate,water,secondary,buffer is null?null:buffer with{Buffer=buffer.Buffer with{
                Boundary=buffer.Buffer.Boundary with{Shares=Array.AsReadOnly(buffer.Buffer.Boundary.Shares.ToArray())}}});
    }
    public static Result Calculate(Prepared p,H5056HeatingPeriodResult fullPeriod,ClimateResult site,double? qualityFactor=null)
    {
        var scope=Resolve(p.Graph,p.GeneratorId,p.Services,p.Classification,p.Physical,p.Heating,p.Zones.Select(z=>z.Zone.Id).ToArray(),p.Secondary,p.Buffer);
        Need(fullPeriod.ExecutableHeatingPeriodClosed&&fullPeriod.Zones.Select(z=>z.ZoneId).Distinct().Count()==fullPeriod.Zones.Count,"complete full-building heating period required");
        var outdoor=p.Climate.MonthlyOutdoorTemperatureCelsius.ToArray();
        var periods=p.Zones.ToDictionary(z=>z.Zone.Id,z=>fullPeriod.Zones.Single(x=>x.ZoneId==z.Zone.Id));
        foreach(var z in p.Zones)
        {
            var period=periods[z.Zone.Id];var pre=p.PreBalance.Zones.Single(x=>x.ZoneId==z.Zone.Id);
            Need(period.ClimateBasis==p.Climate.Basis&&period.Months.Count==12&&Enumerable.Range(0,12).All(m=>
                Near(period.Months[m].MonthlyMeanOutdoorTemperatureCelsius,outdoor[m])&&Near(period.Months[m].RecoverableDhwLossesKilowattHours,pre.RecoverableDhwLossesKilowattHours[m])),
                "period did not consume this network's DHW recovery and climate");
        }
        var dd=p.Water.Common;var bf=p.Zones.Sum(z=>z.Zone.ReferenceArea);var bgf=p.Zones.Sum(z=>z.Zone.GrossArea);
        var gross=new Dictionary<string,MonthlyValues<EnergyKWh>>();var conditioned=new Dictionary<string,MonthlyValues<EnergyKWh>>();
        var circuits=new List<HP.CircuitInlet>();var components=new List<S.CommonComponent>();
        double Share(B.ComponentBoundary b,ZoneId id)=>b.Shares.Where(s=>s.ZoneId==id).Sum(s=>s.Fraction);
        void Receipt(string id,B.ComponentBoundary b,S.Service service,MonthlyValues<EnergyKWh> loss,MonthlyValues<EnergyKWh> drive)
            =>components.Add(new(id,id,service,b.Source,loss,drive,b.Shares.Select(s=>new S.ZoneComponentAllocation(s.ZoneId,V(m=>loss[m]*s.Fraction),V(m=>drive[m]*s.Fraction))).ToArray()));
        foreach(var c in p.Heating)
        {
            var ids=scope.HeatingZones[c.Id];var days=periods[ids[0]].MonthlyHeatingDays!;
            Need(ids.All(id=>Enumerable.Range(0,12).All(m=>Near(periods[id].MonthlyHeatingDays![m],days[m]))),"different periods within one physical circuit require a resolved circuit operation calendar");
            var served=p.Zones.Where(z=>ids.Contains(z.Zone.Id)).ToArray();
            Need(served.All(z=>z.Emission.EmitterType==c.Distribution.EmitterType),"inconsistent circuit emitter family");
            var area=served.Sum(z=>z.Zone.ReferenceArea);
            var mean=K.Eq2MeanHeatingCircuitTemperature(c.Distribution.DesignFlowTemperatureCelsius,c.Distribution.DesignReturnTemperatureCelsius);
            var t=new S.Timebase(days.ToArray(),p.UsageDays,p.DailyHours,Enumerable.Repeat(mean,12).ToArray(),outdoor,dd.MeanPipeTemperatureCelsius.ToArray(),
                area,p.DailyDhwWh,p.Room,dd.StorageMeanTemperatureCelsius,dd.StorageVolumePerSystemLitres,1,c.Boundary.Source);
            var (g,k)=J.ResolveHeatingPipeLosses(c.Distribution,served.Sum(z=>z.Zone.GrossArea),c.MainLengthMetres,c.RiserLengthMetres,t);
            Need(g.ToArray().All(N)&&k.ToArray().All(N)&&(k.AnnualSum==0||c.Boundary.HeatRecipient.HasValue),"conditioned pipe losses require a physical heat destination");
            gross.Add(c.Id,g);conditioned.Add(c.Id,k);
            var power=c.HasPump?K.Table56HydronicPumpPowerKilowatts(area,c.Distribution.DesignFlowTemperatureCelsius,c.Distribution.DesignReturnTemperatureCelsius,c.Distribution.EmitterType,null):0;
            Receipt(c.Id,c.Boundary,S.Service.Heating,g,V(m=>H5056HydronicOperatingTime.Declared(power,c.PumpHours[m],Days[m]*24).ElectricityKilowattHours));
        }
        var circulation=V(m=>p.Auxiliary.HasDhwCirculationPump?K.Eq226DhwCirculationPumpAuxiliary(bf,Days[m]):0);
        var waterNet=V(m=>dd.DistributionLosses[m]-.5*circulation[m]);Need(waterNet.ToArray().All(N),"DHW circulation credit exceeds distribution losses");
        var dhwRating=K.Eq43DhwNominalPowerWithStorage(bf,p.DailyDhwWh);
        var charging=V(m=>p.Auxiliary.HasDhwStorageChargingPump?K.Eq227DhwStorageChargingPumpAuxiliary(bf,
            K.Eq228Or230DhwDailyChargingRuntime(p.PreBalance.Zones.Sum(z=>z.UsefulDhwHeatDemandKilowattHours[m]),p.UsageDays[m],dhwRating),p.UsageDays[m]):0);
        Receipt(scope.WaterCircuitId,p.Physical.DhwCircuit,S.Service.Dhw,waterNet,circulation);
        Receipt(scope.StorageId,p.Physical.DhwStorage,S.Service.Dhw,dd.StorageLosses,charging);
        var bufferGross=MonthlyValues<EnergyKWh>.Zero;var bufferConditioned=MonthlyValues<EnergyKWh>.Zero;
        IReadOnlyList<double>? bufferDays=null;double? bufferSupply=null;
        if(p.Buffer is {} shared)
        {
            var bufferControl=p.Heating.Single(c=>c.Id==shared.ControlCircuitId);
            bufferDays=periods[scope.HeatingZones[bufferControl.Id][0]].MonthlyHeatingDays!;
            Need(p.Heating.All(c=>Enumerable.Range(0,12).All(m=>periods[scope.HeatingZones[c.Id][0]].MonthlyHeatingDays![m]<=bufferDays[m]+1e-8)),
                "shared buffer control calendar must cover connected branches");
            bufferSupply=bufferControl.Distribution.DesignFlowTemperatureCelsius;
            var mean=K.Eq2MeanHeatingCircuitTemperature(bufferSupply.Value,bufferControl.Distribution.DesignReturnTemperatureCelsius);
            var loss=H5056HeatingStorageCalculator.Calculate(shared.Buffer.Storage,0,Enumerable.Repeat(mean,12).ToArray(),
                bufferDays.ToArray(),outdoor,p.Room);
            bufferGross=loss.TotalMonthlyLosses;bufferConditioned=loss.ConditionedMonthlyLosses;
            Need(bufferGross.ToArray().All(N)&&bufferConditioned.ToArray().All(N)&&
                (bufferConditioned.AnnualSum==0||shared.Buffer.Boundary.HeatRecipient.HasValue),"conditioned buffer requires physical heat destination");
        }
        var balances=new List<J.ZoneBalance>();
        foreach(var z in p.Zones)
        {
            var id=z.Zone.Id;var period=periods[id];var f=period.MonthlyHeatingFractions!;var days=period.MonthlyHeatingDays!;
            var transfer=V(m=>K.HeatingPeriodServiceContribution(period.Months[m].HeatTransferHeatingKilowattHours,f[m]));
            var gains=V(m=>K.HeatingPeriodServiceContribution(period.Months[m].BaseHeatGainsHeatingKilowattHours,f[m]));
            var specific=H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(z.Emission.RoomControlType,z.Emission.EmitterType,z.Emission.HeatingCostAccountingType);
            var emission=V(m=>K.Eq64MonthlyHeatingEmissionLoss(specific,days[m],p.DailyHours,z.Zone.ReferenceArea));
            var rh=V(m=>K.Eq20RecoverableHeatingLosses(emission[m],p.Heating.Where(c=>c.Boundary.HeatRecipient==id).Sum(c=>conditioned[c.Id][m]),p.Buffer?.Buffer.Boundary.HeatRecipient==id?bufferConditioned[m]:0));
            var pre=p.PreBalance.Zones.Single(x=>x.ZoneId==id);var rw=pre.RecoverableDhwLossesKilowattHours;
            var service=Enumerable.Range(0,12).Select(m=>H5056PhysicalThermalOperation.ResolveServices(new(
                transfer[m],gains[m],period.Months[m].NumericalParameterHeating!.Value,emission[m],
                p.Heating.Sum(c=>Share(c.Boundary,id)*gross[c.Id][m]),
                p.Buffer is null?0:p.Buffer.Buffer.Boundary.Shares.Where(s=>s.ZoneId==id).Sum(s=>s.Fraction)*bufferGross[m],
                rh[m],rw[m]),new(pre.UsefulDhwHeatDemandKilowattHours[m],p.Water.LocalEmission[id][m],
                Share(p.Physical.DhwCircuit,id)*dd.DistributionLosses[m],Share(p.Physical.DhwStorage,id)*dd.StorageLosses[m],
                0,Share(p.Physical.DhwCircuit,id)*circulation[m]))).ToArray();
            var eta=service.Select(b=>b.Heating.Utilization).ToArray();
            var qh=V(m=>service[m].Heating.RequiredHeat);
            var qw=V(m=>service[m].RequiredWater);
            Need(qh.ToArray().All(N)&&qw.ToArray().All(N),"nonfinite or negative physical circuit inlet");
            balances.Add(new(id,rh,rw,Array.AsReadOnly(eta),qh,qw));
        }
        if(p.Buffer is {} b)
        {
            var drive=b.Buffer.ChargingRatingKw is double rating?
                H5056AuxiliaryEnergyCalculator.SharedBufferDrive(balances.Select(z=>z.HeatingInlet).ToArray(),rating,bf,bufferDays!):MonthlyValues<EnergyKWh>.Zero;
            Receipt(b.Buffer.Boundary.Id,new B.ComponentBoundary(b.Buffer.Boundary.Shares,b.Buffer.Boundary.HeatRecipient,b.Buffer.Boundary.Source),
                S.Service.Heating,bufferGross,drive);
        }
        foreach(var c in p.Heating)
        {
            var ids=scope.HeatingZones[c.Id];
            circuits.Add(new(c.Id,H,V(m=>balances.Where(z=>ids.Contains(z.ZoneId)).Sum(z=>z.HeatingInlet[m])),
                Enumerable.Repeat(bufferSupply??c.Distribution.DesignFlowTemperatureCelsius,12).ToArray(),
                bufferDays?.ToArray()??periods[ids[0]].MonthlyHeatingDays!.ToArray(),
                p.DailyHours,p.Room,c.Distribution.EmitterType==H5056EmitterType.SurfaceHeating,c.Boundary.Source));
        }
        circuits.Add(new(scope.WaterCircuitId,W,V(m=>balances.Sum(z=>z.DhwInlet[m])),Enumerable.Repeat(dd.StorageMeanTemperatureCelsius,12).ToArray(),
            Days,p.DailyHours,p.Room,p.Heating.All(c=>c.Distribution.EmitterType==H5056EmitterType.SurfaceHeating),p.Physical.DhwCircuit.Source));
        HP.SecondaryOperatingBoundary? secondary=null;
        if(p.Secondary is {} control)
        {
            var master=circuits.Single(c=>c.CircuitId==control.ControlCircuitId);
            secondary=new(master.HeatingDays,master.DailyHeatingHours,Enumerable.Repeat(K.Eq2MeanHeatingCircuitTemperature(
                control.DesignFlowCelsius,control.DesignReturnCelsius),12).ToArray(),bf,p.Room,control.Source);
        }
        var dispatch=HP.CalculateMultiCircuit(p.Graph,p.GeneratorId,p.Services,p.Classification,p.Climate,site,circuits,qualityFactor,secondary);
        foreach(var component in components)
        {
            EawMonthlyGeneratorInlets.VerifyCombined(component.NetThermalLoss,component.Allocations.Select(a=>a.NetThermalLoss).ToArray());
            EawMonthlyGeneratorInlets.VerifyCombined(component.AuxiliaryElectricity,component.Allocations.Select(a=>a.AuxiliaryElectricity).ToArray());
        }
        EawMonthlyGeneratorInlets.VerifyCombined(V(m=>balances.Sum(z=>z.HeatingInlet[m]+z.DhwInlet[m])),circuits.Select(c=>dispatch.Heat(c.CircuitId)).ToArray());
        MonthlyValues<EnergyKWh> Sum(EawTechnicalService service,Func<HP.CircuitInterval,double> select)=>V(m=>dispatch.Intervals.Where(x=>x.Month==m+1&&x.Service==service).Sum(select));
        return new(dispatch,balances.AsReadOnly(),components.AsReadOnly(),dd,V(m=>components.Sum(c=>c.AuxiliaryElectricity[m])),
            Sum(H,x=>x.CompressorDrive),Sum(W,x=>x.CompressorDrive),Sum(H,x=>x.SourceDrive),Sum(W,x=>x.SourceDrive));
    }
}
