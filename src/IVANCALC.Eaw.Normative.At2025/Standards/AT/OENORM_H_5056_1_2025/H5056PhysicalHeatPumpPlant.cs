using IVANCALC.Eaw.Core.Model;
using Network = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One physical compressor and its optional heating-only secondary
/// generator, at the post-loss service inlet. Zone contributions must already
/// include their respective allocated distribution/storage losses and recovery.
/// No division of equipment ratings, invented zone share, heating-period
/// calendar, hydraulic connection or statutory source closure.</summary>
public static class H5056PhysicalHeatPumpPlant
{
    private const EawTechnicalService H=EawTechnicalService.SpaceHeating;
    private const EawTechnicalService W=EawTechnicalService.DomesticHotWater;
    private static void Need(bool condition,string detail)
    {if(!condition)throw new InvalidOperationException("Physical monthly HP: "+detail);}
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Nonnegative(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);

    public sealed record ZoneInlet(ZoneId ZoneId,ClimateBasis Climate,
        MonthlyValues<EnergyKWh> Heating,MonthlyValues<EnergyKWh> Dhw,
        IReadOnlyList<double> HeatingDays,double DailyHeatingHours,double IndoorCelsius,
        H5056EmitterType Emitter,double ReferenceArea,string SourceId);

    public sealed class Prepared
    {
        internal Prepared(string plantId,string generatorId,IReadOnlyList<ZoneId> zones,
            ClimateBasis climate,EawMonthlyGeneratorInlets.Group loads,IReadOnlyList<double> days,
            double dailyHours,double indoor,H5056EmitterType emitter,double area,double nominal,
            double buffer,double cylinder,H5056PhysicalHeatPumpServices services,bool graphBound)
        {PlantId=plantId;GeneratorId=generatorId;Zones=zones;Climate=climate;Loads=loads;
            HeatingDays=days;DailyHeatingHours=dailyHours;IndoorCelsius=indoor;Emitter=emitter;
            ReferenceArea=area;NominalKw=nominal;BufferLitres=buffer;CylinderLitres=cylinder;
            Services=services;GraphBound=graphBound;}
        internal IReadOnlyList<double>? NetworkOutdoor {get;private set;}
        internal IReadOnlyList<double>? NetworkMean {get;private set;}
        internal void BindNetworkCalendar(H5056SharedMonthlyBoiler.Timebase time)
        {
            Need(NetworkMean is null,"network already bound");
            NetworkOutdoor=Array.AsReadOnly(time.OutdoorCelsius.ToArray());
            NetworkMean=Array.AsReadOnly(time.CircuitMeanCelsius.ToArray());
        }
        public string PlantId {get;}
        public string GeneratorId {get;}
        public IReadOnlyList<ZoneId> Zones {get;}
        public ClimateBasis Climate {get;}
        public EawMonthlyGeneratorInlets.Group Loads {get;}
        public IReadOnlyList<double> HeatingDays {get;}
        public double DailyHeatingHours {get;}
        public double IndoorCelsius {get;}
        public H5056EmitterType Emitter {get;}
        public double ReferenceArea {get;}
        public double NominalKw {get;}
        public double BufferLitres {get;}
        public double CylinderLitres {get;}
        public H5056PhysicalHeatPumpServices Services {get;}
        public bool GraphBound {get;}
    }

    private static Prepared Prepare(string plantId,string generatorId,IReadOnlyList<ZoneId> zones,
        IReadOnlyList<ZoneInlet> inlets,double nominal,double buffer,double cylinder,
        H5056PhysicalHeatPumpServices services,bool graphBound)
    {
        Need(!string.IsNullOrWhiteSpace(plantId)&&!string.IsNullOrWhiteSpace(generatorId)&&plantId!=generatorId&&
            Positive(nominal)&&Nonnegative(buffer)&&Positive(cylinder),"explicit plant, compressor rating and storage volume required");
        services.Validate(services.Family);
        if(services.EffectiveBackup is {} backup)
            Need(backup.SystemId==plantId&&backup.GeneratorId!=generatorId,"secondary must be a distinct member of the same plant");
        var roster=zones.ToHashSet();
        Need(roster.Count>0&&roster.Count==zones.Count&&inlets.Count==roster.Count&&
            inlets.Select(r=>r.ZoneId).ToHashSet().SetEquals(roster)&&
            inlets.Select(r=>r.SourceId).Distinct(StringComparer.Ordinal).Count()==inlets.Count&&
            inlets.All(r=>!string.IsNullOrWhiteSpace(r.SourceId)&&Positive(r.ReferenceArea)&&Enum.IsDefined(r.Climate)&&
                Enum.IsDefined(r.Emitter)&&r.Emitter!=H5056EmitterType.NotApplicable&&Positive(r.DailyHeatingHours)&&r.DailyHeatingHours<=24&&
                double.IsFinite(r.IndoorCelsius)&&r.HeatingDays.Count==12),
            "exact nonempty zone, service, source and operating calendar roster required");
        var first=inlets[0];
        Need(inlets.All(r=>r.DailyHeatingHours==first.DailyHeatingHours&&r.Climate==first.Climate&&r.Emitter==first.Emitter&&r.IndoorCelsius==first.IndoorCelsius&&
            r.HeatingDays.SequenceEqual(first.HeatingDays)),
            "different calendars, emitters or sink operating conditions need independently resolved thermal allocation");
        var monthDays=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
        Need(first.HeatingDays.Select((days,m)=>Nonnegative(days)&&days<=monthDays[m]).All(x=>x),
            "heating days outside the calendar month");
        var area=inlets.Sum(r=>r.ReferenceArea);
        Need(Positive(area),"invalid total reference area");
        var contributions=inlets.SelectMany(r=>new[]{
            new EawMonthlyGeneratorInlets.Contribution(generatorId,H,"RH:"+r.SourceId,r.Heating),
            new EawMonthlyGeneratorInlets.Contribution(generatorId,W,"TW:"+r.SourceId,r.Dhw)});
        var loads=EawMonthlyGeneratorInlets.Aggregate(new[]{generatorId},contributions).Single();
        Need(Enumerable.Range(0,12).All(m=>first.HeatingDays[m]>0||loads.For(H)[m]==0),
            "positive room inlet outside declared heating calendar");
        return new(plantId,generatorId,Array.AsReadOnly(zones.ToArray()),first.Climate,loads,
            Array.AsReadOnly(first.HeatingDays.ToArray()),first.DailyHeatingHours,first.IndoorCelsius,
            first.Emitter,area,nominal,buffer,cylinder,services,graphBound);
    }

    // Existing direct physical equipment contract. Its source-owned IDs and
    // service/storage consistency have already been checked by IsPhysicalHeatPump.
    internal static Prepared BindLocal(H5056HeatingDhwDefinition definition,ZoneInlet inlet,
        double nominal,double buffer,double cylinder)
    {
        Need(H5056ActualReferenceMethod.IsPhysicalHeatPump(definition)&&definition.ZoneId==inlet.ZoneId,
            "explicit compatible installed HP definition required");
        var owner=definition.NativeGeneratorIdentity!;
        Need(Near(nominal,definition.GeneratorClassification!.NominalPowerKilowatts!.Value)&&
            Near(cylinder,definition.DhwTopology!.LossInput.StorageVolumeLitres!.Value)&&
            Near(buffer,definition.HeatingStorageAuthoring?.ExplicitVolumeLitres??0),
            "numeric ratings or storage volumes differ from authored physical equipment");
        return Prepare(owner.SystemId,owner.GeneratorId,new[]{definition.ZoneId},new[]{inlet},
            nominal,buffer,cylinder,definition.PhysicalHeatPumpServices!,false);
    }

    public sealed record ThermalZone(Network.ZoneThermal Thermal,double ReferenceArea,string SourceId);
    public sealed class CoupledPlant
    {
        internal CoupledPlant(Prepared plant,Network.ServiceNetwork services)
        { Plant=plant; Services=services; }
        public Prepared Plant {get;}
        public Network.ServiceNetwork Services {get;}
    }

    public sealed record PlantEnergy(CoupledPlant Boundary,MonthlyValues<EnergyKWh> CompressorHeating,
        MonthlyValues<EnergyKWh> CompressorDhw,MonthlyValues<EnergyKWh> EnvironmentHeating,
        MonthlyValues<EnergyKWh> EnvironmentDhw,MonthlyValues<EnergyKWh> SecondaryHeat,
        MonthlyValues<EnergyKWh> Gas,MonthlyValues<EnergyKWh> Biomass,
        MonthlyValues<EnergyKWh> GenerationLossHeating,MonthlyValues<EnergyKWh> NetworkElectricity,
        MonthlyValues<EnergyKWh> SecondaryDrive,MonthlyValues<EnergyKWh> SourceDriveHeating,
        MonthlyValues<EnergyKWh> SourceDriveDhw,MonthlyValues<EnergyKWh> TotalElectricity,string Source)
    {
        public bool StatutoryAdmission=>false;
    }

    /// <summary>Execute the shared compressor once using regional site frequencies.
    /// Reference runs retain their own monthly outdoor temperatures.</summary>
    public static PlantEnergy CalculateCoupled(CoupledPlant boundary,H5056GeneratorClassification classification,
        H5056SystemDefaultSet defaults,ClimateResult climate,ClimateResult site,
        H5056HeatingDistributionDiagnostics distribution)
    {
        if(site.Basis!=ClimateBasis.Site||site.MonthlyDailyTemperatureAmplitudeKelvin is not {} daily||
            site.MonthlyTemperatureAmplitudeKelvin is not {} monthly||string.IsNullOrWhiteSpace(site.ClimateRegionCode))
            throw new InvalidOperationException("Physical monthly HP: regional site amplitudes required.");
        Need(climate.Basis!=ClimateBasis.Site||ReferenceEquals(site,climate)||site.Equals(climate),
            "competing site climates for temperature bins");
        var frequency=new H5056HeatPumpTemperatureFrequencyInput(daily,monthly,site.ClimateRegionCode,
            climate.Basis!=ClimateBasis.Site,H5056HeatPumpGenerationCalculator.InterpretationProfileId,
            "B 8110-5 site amplitudes / "+site.ClimateRegionCode);
        var plant=boundary.Plant;
        Need(Near(defaults.DhwMeanTemperatureCelsius,boundary.Services.DhwDiagnostics.StorageMeanTemperatureCelsius),
            "DHW generation and storage temperature differ");
        var generation=H5056HeatPumpGenerationCalculator.CalculatePhysicalPlant(plant,classification,defaults,
            climate,distribution,frequency,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit);
        EawMonthlyGeneratorInlets.VerifyCombined(plant.Loads.For(H),generation.HeatPumpDeliveredHeating,
            generation.AdditionalGeneratorDeliveredHeating);
        EawMonthlyGeneratorInlets.VerifyCombined(generation.HeatPumpDeliveredHeating,
            generation.FinalEnergyElectricityHeating,generation.EnvironmentalYieldHeating);
        EawMonthlyGeneratorInlets.VerifyCombined(plant.Loads.For(W),generation.FinalEnergyElectricityDhw,
            generation.EnvironmentalYieldDhw);
        MonthlyValues<EnergyKWh> Vector(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
        var auxiliary=Vector(m=>boundary.Services.Components.Sum(c=>c.AuxiliaryElectricity[m]));
        foreach(var component in boundary.Services.Components)
        {
            EawMonthlyGeneratorInlets.VerifyCombined(component.AuxiliaryElectricity,
                component.Allocations.Select(a=>a.AuxiliaryElectricity).ToArray());
            EawMonthlyGeneratorInlets.VerifyCombined(component.NetThermalLoss,
                component.Allocations.Select(a=>a.NetThermalLoss).ToArray());
        }
        var drive=plant.Services.EffectiveBackup is {} backup
            ?H5056AuxiliaryEnergyCalculator.PhysicalBackupDrive(backup,generation.PhysicalBackupMonths
                ??throw new InvalidOperationException("Secondary generator runtime missing."))
            :MonthlyValues<EnergyKWh>.Zero;
        EawMonthlyGeneratorInlets.VerifyCombined(Vector(m=>generation.AdditionalGeneratorDeliveredHeating[m]+generation.GenerationLossHeating[m]),
            generation.FinalEnergyGaseousHeating,generation.FinalEnergySolidBiogenicHeating);
        var sourcePower=plant.Services.SourceAuxiliary?.ResolvePower(plant.Services.SourceKind)
            ??throw new InvalidOperationException("Explicit heat pump source drive and COP boundary required.");
        var cells=generation.ReferenceHeatPumpCrossClassCells??throw new InvalidOperationException("Missing compressor runtime.");
        var source=Enumerable.Range(1,12).Select(m=>H5056AuxiliaryEnergyCalculator.SourceDriveMonth(cells,m,sourcePower)).ToArray();
        var power=Vector(m=>generation.FinalEnergyElectricityHeating[m]+generation.FinalEnergyElectricityDhw[m]+
            auxiliary[m]+drive[m]+source[m].Heating+source[m].Water);
        return new(boundary,generation.FinalEnergyElectricityHeating,generation.FinalEnergyElectricityDhw,
            generation.EnvironmentalYieldHeating,generation.EnvironmentalYieldDhw,generation.AdditionalGeneratorDeliveredHeating,
            generation.FinalEnergyGaseousHeating,generation.FinalEnergySolidBiogenicHeating,generation.GenerationLossHeating,
            auxiliary,drive,Vector(m=>source[m].Heating),Vector(m=>source[m].Water),power,generation.Source);
    }

    /// <summary>One common hydronic circuit, indirect DHW store and optional
    /// dedicated heating buffer. All losses enter the coupled inlet once.
    /// Pump electricity remains a physical component posting.</summary>
    public static CoupledPlant BindCoupled(EawTechnicalSystemModel graph,string generatorId,
        ClimateBasis climate,H5056SharedMonthlyBoiler.Timebase time,H5056AuxiliaryEnergyInput auxiliary,
        Network.PhysicalInput input,IReadOnlyList<ThermalZone> zones,H5056PhysicalHeatPumpServices services)
    {
        Need(auxiliary.SystemUnitCount==1&&!auxiliary.HasOilPump&&auxiliary.BurnerFanType==H5056AuxiliaryBurnerFanType.None&&
            auxiliary.BiomassFeedType==H5056AuxiliaryBiomassFeedType.None,"unexpected combustion auxiliaries or unit count");
        Need(input.HeatingPumpRating is null&&input.HeatingPumpHours.Count==12,
            "explicit pump hours required for shared heat pump");
        Need(Near(zones.Sum(z=>z.ReferenceArea),time.ReferenceAreaSquareMetres)&&
            !string.IsNullOrWhiteSpace(time.SourceId),"inconsistent area or missing calendar source");
        var network=Network.ResolveNetwork(auxiliary,time,input,zones.Select(z=>z.Thermal).ToArray(),
            null,H5056DhwStorageType.IndirectHeatPumpPost1994);
        var rows=network.Zones.Select(z=>{
            var owner=zones.Single(o=>o.Thermal.ZoneId==z.ZoneId);
            return new ZoneInlet(z.ZoneId,climate,z.HeatingInlet,z.DhwInlet,time.HeatingDays,time.DailyHeatingHours,
                time.ConditionedTemperatureCelsius,input.HeatingNetwork.EmitterType,owner.ReferenceArea,owner.SourceId);
        }).ToArray();
        var prepared=BindGraph(graph,generatorId,rows,services);
        var plant=graph.Plants.Single(p=>p.Id==prepared.PlantId);
        var expectedStorage=input.Buffer is null?new[]{input.DhwStorage.Id}:new[]{input.DhwStorage.Id,input.Buffer.Boundary.Id};
        Need(plant.StorageUnitIds.Count==expectedStorage.Length&&plant.StorageUnitIds.ToHashSet(StringComparer.Ordinal).SetEquals(expectedStorage)&&
            Near(prepared.CylinderLitres,time.DhwStorageLitres)&&
            Near(prepared.BufferLitres,network.HeatingBufferDiagnostics?.VolumeLitres??0),
            "coupled network storage identity or volume differs from physical graph");
        if(services.EffectiveBackup?.SharedBufferChargingKw is double secondaryCharging)
            Need(input.Buffer?.ChargingRatingKw is double charging&&Near(charging,secondaryCharging),
                "secondary shared buffer charging rating differs from network");
        var paths=EawTechnicalSystemTopologyResolver.Resolve(graph).Paths.Where(p=>p.GeneratorUnitIds.Contains(generatorId));
        Need(paths.All(p=>p.CircuitIds.Count==1&&p.CircuitIds.Single()==(p.Service==H?input.HeatingCircuit.Id:input.DhwCircuit.Id)),
            "physical distribution and thermal network identities differ");
        var circuit=graph.Circuits.Single(c=>c.Id==input.HeatingCircuit.Id);
        Need(circuit.DesignSupplyTemperatureCelsius is double supply&&Near(supply,input.HeatingNetwork.DesignFlowTemperatureCelsius)&&
            circuit.DesignReturnTemperatureCelsius is double ret&&Near(ret,input.HeatingNetwork.DesignReturnTemperatureCelsius),
            "thermal network design temperatures differ from graph");
        prepared.BindNetworkCalendar(time);
        return new(prepared,network);
    }

    /// <summary>Bind the complete graph-defined RH and TW service roster of a
    /// common HP. All branches must share a resolved heating calendar and
    /// emitter characteristics. Upstream common losses are included once in
    /// the supplied inlet rows; no thermal subproject or hourly dispatch.</summary>
    public static Prepared BindGraph(EawTechnicalSystemModel graph,string generatorId,
        IReadOnlyList<ZoneInlet> inlets,H5056PhysicalHeatPumpServices services)
    {
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsTopologicallyResolved,"complete physical graph required; "+string.Join("; ",
            topology.StructuralValidation.Findings.Where(f=>f.IsError).Select(f=>f.Code+": "+f.Message)
            .Concat(topology.Findings.Where(f=>f.Severity!=EawTopologyResolutionSeverity.Information).Select(f=>f.Code+": "+f.Message))));
        var primary=graph.GeneratorUnits.Single(g=>g.Id==generatorId);
        Need(primary.TechnologyId.Split('.').Last().ToUpperInvariant() is "HEAT_PUMP" or "HEATPUMP",
            "explicit heat-pump technology required");
        var paths=topology.Paths.Where(p=>p.GeneratorUnitIds.Contains(generatorId)).ToArray();
        Need(paths.Length>0&&paths.All(p=>p.IsComplete&&p.Service is H or W&&p.PlantIds.Count==1),
            "only explicitly connected RH/TW services supported at this boundary");
        var heating=paths.Where(p=>p.Service==H).ToArray();
        var dhw=paths.Where(p=>p.Service==W).ToArray();
        var zones=heating.Select(p=>p.ZoneId).ToArray();
        Need(zones.Length>0&&zones.Distinct().Count()==zones.Length&&dhw.Length==zones.Length&&
            dhw.Select(p=>p.ZoneId).ToHashSet().SetEquals(zones),"one resolved heating and DHW path per served zone required");
        var plantId=heating[0].PlantIds.Single();
        Need(paths.All(p=>p.PlantIds.Single()==plantId),"multiple plant ownership");
        var plant=graph.Plants.Single(p=>p.Id==plantId);
        var backup=services.EffectiveBackup;
        var ids=backup is null?new[]{generatorId}:new[]{generatorId,backup.GeneratorId};
        Need(plant.GeneratorUnitIds.Count==ids.Length&&plant.GeneratorUnitIds.ToHashSet(StringComparer.Ordinal).SetEquals(ids),
            "plant generation roster differs from declared physical HP services");
        var nominal=primary.Capabilities.Where(c=>c.Services.HasFlag(H)).Single().NominalOutputKilowatts;
        var waterRating=primary.Capabilities.Where(c=>c.Services.HasFlag(W)).Single().NominalOutputKilowatts;
        Need(nominal.HasValue&&waterRating.HasValue&&Positive(nominal.Value)&&Near(nominal.Value,waterRating.Value),
            "one common declared compressor rating for heating and DHW required");
        foreach(var path in heating)
        {
            var control=EawCanonicalGeneratorDispatch.Bind(topology,path);
            Need(control.Candidates.Select(c=>c.GeneratorId).SequenceEqual(ids)&&
                control.Candidates[0].NominalKw is double primaryRating&&Near(primaryRating,nominal!.Value),
                "heating path generator/priority/rating mismatch");
            if(backup is null)control.VerifySingleRating(generatorId,nominal!.Value,true);
            else
            {
                var mode=backup.Dispatch==H5056PhysicalBivalentDispatch.Alternative?
                    EawDispatchMode.BivalentAlternative:EawDispatchMode.BivalentParallel;
                Need(control.Mode==mode&&control.Candidates[1].NominalKw is double secondaryRating&&
                    Near(secondaryRating,backup.NominalThermalKw)&&control.Constraints.Count==1&&
                    control.Constraints[0].Kind==EawDispatchConstraintKind.BalancePointTemperature&&
                    control.Constraints[0].Value is double threshold&&Near(threshold,backup.BivalenceCelsius),
                    "bivalent controller differs from numerical secondary declaration");
                _=control.EligibleTemperatureClass(backup.BivalenceCelsius,backup.ExactClassOwner==H5056BivalenceClassOwner.AdditionalGenerator);
            }
        }
        foreach(var path in dhw)
        {
            var control=EawCanonicalGeneratorDispatch.Bind(topology,path);
            Need(control.Candidates.Count==1&&control.Candidates[0].GeneratorId==generatorId&&
                control.Candidates[0].NominalKw is double rating&&Near(rating,nominal!.Value),
                "DHW must be owned by the primary compressor, not the heating-only backup");
            Need(control.Constraints.All(c=>backup is not null&&c.Kind==EawDispatchConstraintKind.BalancePointTemperature),
                "unsupported DHW control constraint");
        }
        // A single plant inlet uses one common sink curve, not averaged
        // supply temperatures or an inferred merge of dissimilar circuits.
        var heatingCircuits=heating.SelectMany(p=>p.CircuitIds).Distinct().ToArray();
        Need(heatingCircuits.Length==1&&heating.All(p=>p.CircuitIds.SequenceEqual(heatingCircuits)),
            "common heating sink circuit required");
        double Storage(EawResolvedTechnicalServicePath[] servicePaths,EawTechnicalService use,bool required)
        {
            var storageIds=plant.StorageUnitIds.Where(id=>graph.StorageUnits.Single(s=>s.Id==id).Services.HasFlag(use)).ToArray();
            Need(storageIds.Length<2&&(!required||storageIds.Length==1)&&servicePaths.All(p=>p.StorageUnitIds.ToHashSet().SetEquals(storageIds)),
                "exact connected storage ownership required for "+use);
            if(storageIds.Length==0)return 0;
            var store=graph.StorageUnits.Single(s=>s.Id==storageIds[0]);
            Need(store.Services==use&&store.VolumeLitres is double v&&Positive(v),"dedicated store and explicit volume required");
            if(use==H&&backup?.SharedBufferId is string bufferId)
                Need(store.Id==bufferId,"secondary shared buffer identity differs from graph");
            return store.VolumeLitres!.Value;
        }
        var buffer=Storage(heating,H,backup?.SharedBufferId is not null);
        var cylinder=Storage(dhw,W,true);
        return Prepare(plantId,generatorId,zones,inlets,nominal!.Value,buffer,cylinder,services,true);
    }
}
