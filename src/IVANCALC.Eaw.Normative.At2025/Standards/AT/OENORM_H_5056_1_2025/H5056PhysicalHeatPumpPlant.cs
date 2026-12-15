using IVANCALC.Eaw.Core.Model;
using Network = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using BuildingNetwork = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
using WaterNetwork = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyDhwPreBalance;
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

    // All circuit energy vectors are the resolved post-loss generator
    // inlets. Distribution and recovery remain physical network operators,
    // not hidden corrections inside the compressor dispatch.
    public sealed record CircuitInlet(string CircuitId,EawTechnicalService Service,
        MonthlyValues<EnergyKWh> RequiredHeat,IReadOnlyList<double> SinkCelsius,
        IReadOnlyList<double> HeatingDays,double DailyHeatingHours,double IndoorCelsius,
        bool LargeAreaEmission,string Source);
    public sealed record CircuitInterval(int Month,int DailyClass,int HourlyClass,string CircuitId,EawTechnicalService Service,
        double CalendarHours,double FullPowerHours,double ActualHours,double SharedOccupancy,
        double SinkCelsius,double SourceCelsius,double CapacityKw,double PartLoadFactor,
        double DeliveredHeat,double CompressorDrive,double EnvironmentalHeat,double SourceDrive);
    public sealed record SecondaryOperatingBoundary(IReadOnlyList<double> HeatingDays,double DailyHeatingHours,
        IReadOnlyList<double> MeanCircuitCelsius,double ReferenceArea,double IndoorCelsius,string Source);
    public sealed record SecondaryCircuitClass(int Month,int DailyClass,string CircuitId,double Heat);
    public sealed record CircuitDispatch(string GeneratorId,string PlantId,ClimateBasis Climate,double NominalKw,
        IReadOnlyList<CircuitInterval> Intervals,IReadOnlyList<double> MonthlyMinimumRatingKw,string Source)
    {
        public bool StatutoryAdmission=>false;
        public IReadOnlyList<SecondaryCircuitClass>? SecondaryClasses {get;init;}
        public IReadOnlyList<H5056BivalentBoilerMonthReceipt>? SecondaryMonths {get;init;}
        public string? SecondaryGeneratorId {get;init;}
        public MonthlyValues<EnergyKWh> SecondaryDrive {get;init;}=MonthlyValues<EnergyKWh>.Zero;
        public MonthlyValues<EnergyKWh> Gas=>SecondaryMonths is null?MonthlyValues<EnergyKWh>.Zero:new(SecondaryMonths.Select(x=>x.PhysicalGaseousHeating));
        public MonthlyValues<EnergyKWh> Biomass=>SecondaryMonths is null?MonthlyValues<EnergyKWh>.Zero:new(SecondaryMonths.Select(x=>x.WoodHeating));
        public MonthlyValues<EnergyKWh> Heat(string id)=>new(Enumerable.Range(1,12).Select(m=>Intervals.Where(x=>x.Month==m&&x.CircuitId==id).Sum(x=>x.DeliveredHeat)+
            (SecondaryClasses?.Where(x=>x.Month==m&&x.CircuitId==id).Sum(x=>x.Heat)??0)));
        public MonthlyValues<EnergyKWh> Electricity(string id)=>new(Enumerable.Range(1,12).Select(m=>Intervals.Where(x=>x.Month==m&&x.CircuitId==id).Sum(x=>x.CompressorDrive+x.SourceDrive)));
    }

    /// <summary>Graph-authenticated time-sharing of one electric compressor
    /// between independently resolved heating sink curves and a DHW cylinder.
    /// A shared manifold/hydraulic simultaneous-temperature policy is not
    /// inferred. The caller supplies its resolved generator-inlet energy.</summary>
    public static CircuitDispatch CalculateMultiCircuit(EawTechnicalSystemModel graph,string generatorId,
        H5056PhysicalHeatPumpServices services,H5056GeneratorClassification classification,ClimateResult climate,ClimateResult site,
        IReadOnlyList<CircuitInlet> inlets,double? declaredQualityFactor=null,SecondaryOperatingBoundary? secondary=null)
    {
        services.Validate(services.Family);
        var backup=services.EffectiveBackup;
        Need((backup is null)==(secondary is null),"secondary boiler requires its one resolved common operating boundary");
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsTopologicallyResolved,"complete multi-circuit physical graph required");
        var generator=graph.GeneratorUnits.Single(g=>g.Id==generatorId);
        Need(generator.TechnologyId.Split('.').Last().ToUpperInvariant() is "HEAT_PUMP" or "HEATPUMP",
            "explicit heat-pump technology required");
        Need(classification.IndependentProductionGenerator&&classification.GeneratorKind==H5056GeneratorKind.HeatPump&&
            classification.Fuel==H5056EnergyCarrier.Electricity&&classification.HeatPumpSourceSinkFamily==services.Family&&
            classification.NominalPowerKilowatts is double kw&&Positive(kw),"physical HP classification and nameplate required");
        var rating=classification.NominalPowerKilowatts!.Value;
        var paths=topology.Paths.Where(x=>x.GeneratorUnitIds.Contains(generatorId)).ToArray();
        Need(paths.Length>0&&paths.All(x=>x.IsComplete&&x.Service is H or W&&x.CircuitIds.Count==1&&x.PlantIds.Count==1),
            "complete exclusive single-circuit paths required");
        var plantId=paths[0].PlantIds.Single();
        Need(paths.All(x=>x.PlantIds.Single()==plantId),"one physical compressor plant required");
        var plant=graph.Plants.Single(x=>x.Id==plantId);
        VerifyCircuitDispatch(topology,plant,generatorId,rating,backup,paths);
        Need(inlets.Count>0&&inlets.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()==inlets.Count&&
            inlets.Select(x=>x.CircuitId).ToHashSet().SetEquals(plant.CircuitIds)&&
            paths.SelectMany(x=>x.CircuitIds).ToHashSet().SetEquals(plant.CircuitIds),
            "exact physical circuit roster required");
        foreach(var inlet in inlets)
        {
            var circuit=graph.Circuits.Single(x=>x.Id==inlet.CircuitId);
            Need(inlet.Service is H or W&&circuit.Services==inlet.Service&&paths.Where(x=>x.CircuitIds[0]==inlet.CircuitId).All(x=>x.Service==inlet.Service)&&
                TextInput(inlet.Source)&&inlet.SinkCelsius.Count==12&&inlet.SinkCelsius.All(x=>double.IsFinite(x)&&x>inlet.IndoorCelsius)&&
                inlet.RequiredHeat.ToArray().All(Nonnegative)&&inlet.HeatingDays.Count==12&&
                inlet.HeatingDays.Select((x,m)=>Nonnegative(x)&&x<=new[]{31,28,31,30,31,30,31,31,30,31,30,31}[m]).All(x=>x)&&
                Positive(inlet.DailyHeatingHours)&&inlet.DailyHeatingHours<=24&&double.IsFinite(inlet.IndoorCelsius),
                "invalid resolved circuit service, heat, temperatures or calendar");
        }
        var storage=graph.StorageUnits.Where(x=>plant.StorageUnitIds.Contains(x.Id)).ToArray();
        var water=storage.Where(x=>x.Services==W).ToArray();var buffer=storage.Where(x=>x.Services==H).ToArray();
        Need(inlets.Count(x=>x.Service==W)==1&&water.Length==1&&buffer.Length<=1&&storage.Length==water.Length+buffer.Length&&
            storage.Length==plant.StorageUnitIds.Count&&storage.All(x=>x.VolumeLitres is double v&&Positive(v))&&
            paths.All(x=>x.StorageUnitIds.ToHashSet().SetEquals(x.Service==W?water.Select(y=>y.Id):buffer.Select(y=>y.Id))),
            "one connected DHW cylinder and optional common heating buffer required");
        if(secondary is not null)
        {
            Need(secondary.HeatingDays.Count==12&&secondary.MeanCircuitCelsius.Count==12&&Positive(secondary.DailyHeatingHours)&&
                secondary.DailyHeatingHours<=24&&Positive(secondary.ReferenceArea)&&double.IsFinite(secondary.IndoorCelsius)&&TextInput(secondary.Source)&&
                secondary.HeatingDays.Select((x,m)=>Nonnegative(x)&&x<=new[]{31,28,31,30,31,30,31,31,30,31,30,31}[m]).All(x=>x)&&
                secondary.MeanCircuitCelsius.All(x=>double.IsFinite(x)&&x>secondary.IndoorCelsius)&&
                inlets.Where(x=>x.Service==H).All(x=>Enumerable.Range(0,12).All(m=>x.HeatingDays[m]*x.DailyHeatingHours<=secondary.HeatingDays[m]*secondary.DailyHeatingHours+1e-8)),
                "secondary control calendar must cover all connected heating circuits");
            Need(backup!.SharedBufferId is null||buffer.Length==1&&buffer[0].Id==backup.SharedBufferId,
                "secondary boiler buffer connection differs from physical graph");
        }
        double f0=declaredQualityFactor??H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(services.Family,
            H5056HeatPumpTable41.PeriodFromConstructionYear(classification.ConstructionYear??throw new InvalidOperationException("Missing HP construction year.")));
        Need(Positive(f0)&&f0<=1,"valid thermodynamic quality factor required");
        return H5056HeatPumpGenerationCalculator.CalculateCircuitDispatch(generatorId,plantId,services,climate,site,rating,f0,
            buffer.SingleOrDefault()?.VolumeLitres??0,water[0].VolumeLitres!.Value,inlets,secondary);
        static bool TextInput(string x)=>!string.IsNullOrWhiteSpace(x);
    }

    internal static void VerifyCircuitDispatch(EawTechnicalSystemTopologyResolution topology,EawPlant plant,string generatorId,double rating,
        H5056PhysicalSecondaryBoiler? backup,IEnumerable<EawResolvedTechnicalServicePath> paths)
    {
        var ids=backup is null?new[]{generatorId}:new[]{generatorId,backup.GeneratorId};
        Need(plant.GeneratorUnitIds.Count==ids.Length&&plant.GeneratorUnitIds.ToHashSet().SetEquals(ids),"exact physical generator roster required");
        foreach(var path in paths)
        {
            var control=EawCanonicalGeneratorDispatch.Bind(topology,path);
            if(backup is null){control.VerifySingleRating(generatorId,rating,true);continue;}
            if(path.Service==W)
            {
                Need(control.Candidates.Count==1&&control.Candidates[0].GeneratorId==generatorId&&
                    control.Candidates[0].NominalKw is double waterRating&&Near(waterRating,rating)&&
                    control.Constraints.All(c=>c.Kind==EawDispatchConstraintKind.BalancePointTemperature&&c.Value is double v&&Near(v,backup.BivalenceCelsius)),
                    "secondary must not own DHW");
                continue;
            }
            var mode=backup.Dispatch==H5056PhysicalBivalentDispatch.Alternative?EawDispatchMode.BivalentAlternative:EawDispatchMode.BivalentParallel;
            Need(control.Candidates.Select(c=>c.GeneratorId).SequenceEqual(ids)&&control.Mode==mode&&
                control.Candidates[0].NominalKw is double primary&&Near(primary,rating)&&
                control.Candidates[1].NominalKw is double second&&Near(second,backup.NominalThermalKw)&&control.Constraints.Count==1&&
                control.Constraints[0].Kind==EawDispatchConstraintKind.BalancePointTemperature&&
                control.Constraints[0].Value is double threshold&&Near(threshold,backup.BivalenceCelsius),"secondary graph policy or rating differs from declared dispatch");
            _=control.EligibleTemperatureClass(backup.BivalenceCelsius,backup.ExactClassOwner==H5056BivalenceClassOwner.AdditionalGenerator);
        }
    }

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

    // Same physical DHW and thermal-period operators as common boiler plants.
    // Inputs are authored properties and B8110 results, not final-energy vectors.
    public sealed record ZoneDefinition(WaterNetwork.ZoneInput Zone,H5056HeatingEmissionInput Emission,WaterNetwork.Outlet? Outlet=null);
    public sealed class NetworkPreparation
    {
        internal NetworkPreparation(EawTechnicalSystemModel graph,string buildingId,H5056PhysicalHeatPumpServices services,
            BuildingNetwork.CommonPhysical physical,H5056AuxiliaryEnergyInput auxiliary,Network.HeatingBuffer? buffer,
            IReadOnlyList<ZoneDefinition> zones,BuildingNetwork.Operation operation,ClimateResult climate,WaterNetwork.NetworkReceipt water)
        { Graph=graph;BuildingId=buildingId;Services=services;Physical=physical;Auxiliary=auxiliary;Buffer=buffer;
          Zones=zones;Operation=operation;Climate=climate;Water=water; }
        internal EawTechnicalSystemModel Graph {get;}
        internal string BuildingId {get;}
        internal H5056PhysicalHeatPumpServices Services {get;}
        internal BuildingNetwork.CommonPhysical Physical {get;}
        internal H5056AuxiliaryEnergyInput Auxiliary {get;}
        internal Network.HeatingBuffer? Buffer {get;}
        internal IReadOnlyList<ZoneDefinition> Zones {get;}
        internal BuildingNetwork.Operation Operation {get;}
        internal ClimateResult Climate {get;}
        internal WaterNetwork.NetworkReceipt Water {get;}
        public H5056DhwPreBalanceResult PreBalance=>Water.Transfer;
    }

    /// <summary>Resolve the graph and common DHW losses before building demand.
    /// The caller posts the returned zone recovery into the full-building B8110 run.</summary>
    /// <summary>Authenticate saved numerical rows against physical ownership
    /// before a climate is selected. This same graph is consumed by PrepareNetwork.</summary>
    public static EawBuildingOwnershipView ResolveDeclaredOwnership(EawTechnicalSystemModel graph,string buildingId,string generatorId,
        H5056PhysicalHeatPumpServices services,H5056GeneratorClassification classification,BuildingNetwork.CommonPhysical physical,
        IReadOnlyList<ZoneId> zones,Network.HeatingBuffer? buffer=null)
    {
        var source=ResolveGraph(graph,generatorId,services);
        Need(!string.IsNullOrWhiteSpace(buildingId)&&zones.Count>0&&zones.Distinct().Count()==zones.Count&&
            source.Identity.Zones.ToHashSet().SetEquals(zones),"declared zone roster differs from physical graph");
        Need(classification.IndependentProductionGenerator&&classification.Fuel==H5056EnergyCarrier.Electricity&&
            classification.GeneratorKind==H5056GeneratorKind.HeatPump&&classification.HeatPumpSourceSinkFamily==services.Family&&
            classification.NominalPowerKilowatts is double kw&&Near(kw,source.NominalKw),"classification differs from physical generator rating");
        Need(physical.DhwNetwork.StorageVolumeLitres is double cylinder&&Near(cylinder,source.CylinderLitres)&&
            source.Identity.HeatingBufferId==buffer?.Boundary.Id&&Near(buffer?.Storage.ExplicitVolumeLitres??0,source.BufferLitres),
            "storage rows differ from physical graph");
        var circuit=graph.Circuits.Single(c=>c.Id==source.Identity.HeatingCircuitId);
        Need(circuit.DesignSupplyTemperatureCelsius is double supply&&Near(supply,physical.HeatingNetwork.DesignFlowTemperatureCelsius)&&
            circuit.DesignReturnTemperatureCelsius is double ret&&Near(ret,physical.HeatingNetwork.DesignReturnTemperatureCelsius),
            "circuit rows differ from physical graph");
        var roster=zones.ToHashSet();
        foreach(var b in new[]{physical.HeatingCircuit,physical.DhwCircuit,physical.DhwStorage})
            Need(b.Shares.All(s=>roster.Contains(s.ZoneId))&&(b.HeatRecipient is null||roster.Contains(b.HeatRecipient.Value)),
                "cross-plant heat allocation requires coupled physical dispatch");
        if(buffer is not null)Need(buffer.Boundary.Shares.All(s=>roster.Contains(s.ZoneId))&&
            (buffer.Boundary.HeatRecipient is null||roster.Contains(buffer.Boundary.HeatRecipient.Value)),
            "cross-plant buffer heat allocation requires coupled physical dispatch");
        var owner=EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(graph),
            zones.ToDictionary(z=>z.Value,z=>buildingId,StringComparer.Ordinal));
        Need(!owner.HasOwnershipConflicts&&owner.BuildingEquipment.All(e=>e.BuildingId==buildingId),
            "unresolved building ownership");
        return owner;
    }

    public static NetworkPreparation PrepareNetwork(EawTechnicalSystemModel graph,string buildingId,string generatorId,
        H5056PhysicalHeatPumpServices services,BuildingNetwork.CommonPhysical physical,H5056AuxiliaryEnergyInput auxiliary,
        IReadOnlyList<ZoneDefinition> zones,IReadOnlyList<double> usageDays,double dailyDhwWh,double dailyHours,
        double indoor,ClimateResult climate,IReadOnlyList<double> heatingPumpHours,Network.HeatingBuffer? buffer=null)
    {
        var source=ResolveGraph(graph,generatorId,services);
        var identity=source.Identity;
        Need(!string.IsNullOrWhiteSpace(buildingId)&&Enum.IsDefined(climate.Basis)&&
            physical.DhwNetwork.StorageVolumeLitres is double cylinder&&Near(cylinder,source.CylinderLitres)&&
            identity.HeatingBufferId==buffer?.Boundary.Id&&Near(buffer?.Storage.ExplicitVolumeLitres??0,source.BufferLitres),
            "physical store volumes, building and graph must agree before thermal preparation");
        var circuit=graph.Circuits.Single(c=>c.Id==identity.HeatingCircuitId);
        Need(circuit.DesignSupplyTemperatureCelsius is double supply&&Near(supply,physical.HeatingNetwork.DesignFlowTemperatureCelsius)&&
            circuit.DesignReturnTemperatureCelsius is double ret&&Near(ret,physical.HeatingNetwork.DesignReturnTemperatureCelsius),
            "physical circuit temperatures differ from graph before thermal preparation");
        BuildingNetwork.ComponentBoundary Freeze(BuildingNetwork.ComponentBoundary c)=>c with{Shares=Array.AsReadOnly(c.Shares.ToArray())};
        physical=physical with{HeatingCircuit=Freeze(physical.HeatingCircuit),DhwCircuit=Freeze(physical.DhwCircuit),DhwStorage=Freeze(physical.DhwStorage)};
        if(buffer is not null)buffer=buffer with{Boundary=buffer.Boundary with{Shares=Array.AsReadOnly(buffer.Boundary.Shares.ToArray())}};
        var declared=Array.AsReadOnly(zones.ToArray());
        var days=Array.AsReadOnly(usageDays.ToArray());
        var water=WaterNetwork.CalculateNetwork(identity,physical,declared.Select(z=>z.Zone).ToArray(),
            days,dailyDhwWh,dailyHours,indoor,climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
            H5056DhwStorageType.IndirectHeatPumpPost1994,declared.Where(z=>z.Outlet is not null).ToDictionary(z=>z.Zone.Id,z=>z.Outlet!));
        var op=new BuildingNetwork.Operation(days,dailyHours,dailyHours,dailyDhwWh,indoor,water.Common.StorageMeanTemperatureCelsius,
            Array.AsReadOnly(water.Common.MeanPipeTemperatureCelsius.ToArray()),Array.AsReadOnly(heatingPumpHours.ToArray()),1,services.SourceId);
        return new(graph,buildingId,services,physical,auxiliary,buffer,declared,op,climate,water);
    }

    /// <summary>Materialize the exact calculated B8110 period of this physical
    /// plant. A common generator consumes its subset of the full-building period,
    /// not a second zone thermal solve. Recovery, circuit and climate must match.</summary>
    public static CoupledPlant BindPeriods(NetworkPreparation prepared,H5056HeatingPeriodResult fullPeriod)
    {
        Need(fullPeriod.ExecutableHeatingPeriodClosed&&fullPeriod.Zones.Select(z=>z.ZoneId).Distinct().Count()==fullPeriod.Zones.Count,
            "complete unique full-building heating period required");
        var water=prepared.Water;
        var locals=prepared.Zones.Select(z=>{
            var thermal=fullPeriod.Zones.SingleOrDefault(p=>p.ZoneId==z.Zone.Id)
                ??throw new InvalidOperationException("Physical monthly HP: missing calculated zone period.");
            var pre=water.Transfer.Zones.Single(p=>p.ZoneId==z.Zone.Id);
            Need(thermal.ClimateBasis==prepared.Climate.Basis&&thermal.Months.Count==12&&
                Enumerable.Range(0,12).All(m=>Near(thermal.Months[m].MonthlyMeanOutdoorTemperatureCelsius,prepared.Climate.MonthlyOutdoorTemperatureCelsius[m])&&
                    Near(thermal.Months[m].RecoverableDhwLossesKilowattHours,pre.RecoverableDhwLossesKilowattHours[m])),
                "calculated heating period did not consume this climate and DHW recovery");
            var emission=water.LocalEmission[z.Zone.Id];
            var zero=MonthlyValues<EnergyKWh>.Zero;
            return new BuildingNetwork.ZoneLocal(thermal,z.Zone.GrossArea,z.Zone.ReferenceArea,z.Emission,
                zero,zero,emission,zero,emission,zero,prepared.Services.SourceId);
        }).ToArray();
        var bound=BuildingNetwork.BindNetwork(prepared.BuildingId,water.Identity,prepared.Physical,prepared.Operation,locals,
            prepared.Zones.Any(z=>z.Outlet is not null),prepared.Buffer);
        var coupled=BindCoupled(prepared.Graph,bound.GeneratorId,bound.Climate,bound.Timebase,prepared.Auxiliary,bound.Physical,
            bound.Zones.Select(z=>new ThermalZone(z,locals.Single(l=>l.Period.ZoneId==z.ZoneId).ReferenceArea,
                prepared.Services.SourceId+":"+z.ZoneId.Value)).ToArray(),prepared.Services);
        Need(coupled.Plant.PlantId==water.Identity.PlantId,"physical plant identity changed");
        WaterNetwork.VerifyNetwork(water,bound,coupled.Services.DhwDiagnostics,coupled.Services.Zones);
        return coupled;
    }

    /// <summary>Complete one graph-owned installed plant directly from the
    /// building heating periods. Temperatures come from the already bound
    /// physical circuit and cylinder, not a separate equipment replay.</summary>
    public static PlantEnergy CalculatePreparedNetwork(NetworkPreparation prepared,H5056HeatingPeriodResult period,
        H5056GeneratorClassification classification,ClimateResult site,double? declaredQualityFactor=null)
    {
        var coupled=BindPeriods(prepared,period);var plant=coupled.Plant;
        Need(classification.IndependentProductionGenerator&&classification.Fuel==H5056EnergyCarrier.Electricity&&
            classification.GeneratorKind==H5056GeneratorKind.HeatPump&&classification.HeatPumpSourceSinkFamily==plant.Services.Family&&
            classification.NominalPowerKilowatts is double kw&&Near(kw,plant.NominalKw),"installed classification and graph rating differ");
        double f0=declaredQualityFactor??H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(plant.Services.Family,
            H5056HeatPumpTable41.PeriodFromConstructionYear(classification.ConstructionYear
                ??throw new InvalidOperationException("Physical monthly HP: construction year or declared quality factor required.")));
        Need(Positive(f0)&&f0<=1,"quality factor must be in (0,1]");
        var h=prepared.Physical.HeatingNetwork;var climate=prepared.Climate;
        var storage=coupled.Services.DhwDiagnostics.StorageMeanTemperatureCelsius;
        // The legacy defaults record is a kernel argument container; all
        // physical generation values consumed by this operator are replaced.
        const H5056HeatingDhwPreset label=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
        var defaults=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(label)) with{
            HeatingFlowTemperatureCelsius=h.DesignFlowTemperatureCelsius,HeatingReturnTemperatureCelsius=h.DesignReturnTemperatureCelsius,
            DhwMeanTemperatureCelsius=storage,HeatPumpThermodynamicQualityFactor=f0,
            HeatPumpBivalenceTemperatureCelsius=plant.Services.EffectiveBackup?.BivalenceCelsius??0,
            SourceInputsClosed=false,SourceNote=plant.Services.SourceId+(declaredQualityFactor.HasValue?"; declared f0":"; actual construction-year Table41 f0")};
        var calendar=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        var mean=H5056NormativeEquationKernel.Eq7ConstantMeanHeatingCircuitTemperature(h.DesignFlowTemperatureCelsius,h.DesignReturnTemperatureCelsius);
        var distribution=new H5056HeatingDistributionDiagnostics(label,Enumerable.Range(0,12).Select(m=>{
            var outdoor=climate.MonthlyOutdoorTemperatureCelsius[m];
            var unconditioned=H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(outdoor,plant.IndoorCelsius);
            return new H5056HeatingCircuitMonthDiagnostics(m+1,"Constant",calendar[m],plant.HeatingDays[m],
                plant.HeatingDays[m]/calendar[m],plant.Loads.For(H)[m]>0,outdoor,climate.NormalOutdoorTemperatureCelsius,
                null,null,h.DesignFlowTemperatureCelsius,h.DesignReturnTemperatureCelsius,mean,
                H5056NormativeEquationKernel.Eq69HeatingTemperatureDifferenceConditioned(mean,plant.IndoorCelsius),
                H5056NormativeEquationKernel.Eq70HeatingTemperatureDifferenceUnconditioned(mean,unconditioned),
                coupled.Services.GrossHeatingDistribution[m],coupled.Services.ConditionedHeatingDistribution[m],
                H5056HeatingCircuitMonthSourceStatus.SourceExactConstantCircuitEq7);
        }).ToArray(),false,h.Source,"Graph-bound constant common circuit; diagnostic calendar fraction is dHeiz/calendar days, not zone fH.");
        return CalculateCoupled(coupled,classification,defaults,climate,site,distribution);
    }

    /// <summary>Bind the complete graph-defined RH and TW service roster of a
    /// common HP. All branches must share a resolved heating calendar and
    /// emitter characteristics. Upstream common losses are included once in
    /// the supplied inlet rows; no thermal subproject or hourly dispatch.</summary>
    public static Prepared BindGraph(EawTechnicalSystemModel graph,string generatorId,
        IReadOnlyList<ZoneInlet> inlets,H5056PhysicalHeatPumpServices services)
    {
        var source=ResolveGraph(graph,generatorId,services);
        return Prepare(source.Identity.PlantId,generatorId,source.Identity.Zones,inlets,
            source.NominalKw,source.BufferLitres,source.CylinderLitres,services,true);
    }

    private sealed record GraphBoundary(BuildingNetwork.NetworkIdentity Identity,double NominalKw,double BufferLitres,double CylinderLitres);
    private static GraphBoundary ResolveGraph(EawTechnicalSystemModel graph,string generatorId,H5056PhysicalHeatPumpServices services)
    {
        services.Validate(services.Family);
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
        var waterCircuits=dhw.SelectMany(p=>p.CircuitIds).Distinct().ToArray();
        Need(waterCircuits.Length==1&&dhw.All(p=>p.CircuitIds.SequenceEqual(waterCircuits)),
            "common DHW distribution circuit required");
        (string? Id,double Litres) Storage(EawResolvedTechnicalServicePath[] servicePaths,EawTechnicalService use,bool required)
        {
            var storageIds=plant.StorageUnitIds.Where(id=>graph.StorageUnits.Single(s=>s.Id==id).Services.HasFlag(use)).ToArray();
            Need(storageIds.Length<2&&(!required||storageIds.Length==1)&&servicePaths.All(p=>p.StorageUnitIds.ToHashSet().SetEquals(storageIds)),
                "exact connected storage ownership required for "+use);
            if(storageIds.Length==0)return (null,0);
            var store=graph.StorageUnits.Single(s=>s.Id==storageIds[0]);
            Need(store.Services==use&&store.VolumeLitres is double v&&Positive(v),"dedicated store and explicit volume required");
            if(use==H&&backup?.SharedBufferId is string bufferId)
                Need(store.Id==bufferId,"secondary shared buffer identity differs from graph");
            return (store.Id,store.VolumeLitres!.Value);
        }
        var buffer=Storage(heating,H,backup?.SharedBufferId is not null);
        var cylinder=Storage(dhw,W,true);
        return new(new BuildingNetwork.NetworkIdentity(plantId,generatorId,heatingCircuits[0],waterCircuits[0],cylinder.Id!,
            Array.AsReadOnly(zones),buffer.Id),nominal!.Value,buffer.Litres,cylinder.Litres);
    }
}
