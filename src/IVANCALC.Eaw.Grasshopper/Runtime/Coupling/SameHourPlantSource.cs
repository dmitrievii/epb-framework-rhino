using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;
using J2Supply=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.SupplyState;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP-21 R2 Stage B — source-owned, limited same-hour physical generator/ISO52016
/// coupling. Existing native Stage-J/J2 source remains the ONLY ventilation owner.
/// All generator probes are pure until an ISO hour is accepted. Real generator
/// state and one physical receipt are committed exactly once per accepted hour.
/// This implementation additionally admits the scoped REF15B3 HF1 direct outlet or
/// two-mass tank route. It does NOT claim C.4 water-side dynamics, pump-to-water
/// heat, national H5056 source admission, or whole AC closure.
/// </summary>
public sealed class SameHourPlantSource : IIso52016LoadAwareHourSource
{
    public sealed record HourReceipt(int PreparedHour, string SystemId,
        IReadOnlyDictionary<string,double> RoomHeatKwhByZone,
        double NonRecoverableDistributionKwh,
        double GeneratedHeatKwh,double CarrierInputKwh,
        IReadOnlyList<EawHourlyGeneratorEnergy> Generators,
        string Source)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwTankSource.TankHour? Tank {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwTankSource.DirectHour? DirectDhw {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public HeatingCoil.Receipt? AhuHeatingCoil {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<HeatingCoil.Receipt>? AhuHeatingCoils {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<AhuHeatingCircuitBinding.Hour>? HeatingBranches {get;init;}
    }

    private sealed record Plant(int Index,string Id,EawUniversalGenerationPlant Generation,
        EawResolvedHourlyHeatingCircuit Circuit,
        IReadOnlyDictionary<string,double> Weights, EawResolvedHourlyStorage? Tank,DhwTankSource.DirectDemand? Direct,double[]? Draw,int[] Clock);
    private sealed record Prepared(IReadOnlyList<HourReceipt> Receipts,
        IReadOnlyDictionary<int,EawHourlyGenerationState> States,
        IReadOnlyDictionary<int,TankInTankRuntime.State> Tanks);

    private readonly IIso52016IterativeMultizoneHourSource _inner;
    private readonly AhuSourceRegistry.Resolved? _group;
    private readonly IReadOnlyList<En16798Part51NativeAhuAuthoring.FrozenAhu>? _groupOwners;
    private AhuGroup.Hour? _groupTrial;
    private IReadOnlyDictionary<string,En16798Part51ClosedLoop.DryCoilBoundary>? _groupBaseline;
    private AhuGroup.Plant? _groupBudget;
    private AhuGroup.HeatingAllocation? _groupAllocation;
    private double _groupAhuDemand;
    private void SetGroupTrial(int hour,VentilationHourlyCouplingAdapter bridge,double heatBudget)
    {
        _groupTrial=AhuGroup.Plan(hour,_group!.Branches,_groupBudget! with{HeatingAvailableKwh=heatBudget},_inputs.Keys.ToArray(),_groupOwners!,_groupBaseline!);
        _heatingTrials.Clear();_coolingTrials.Clear();
        foreach(var branch in _groupTrial.Branches){_heatingTrials.Add(branch.AhuId,branch.Heating);_coolingTrials.Add(branch.AhuId,branch.Cooling);}
        bridge.ApplyMoistTreatment(hour,_groupTrial.Branches.ToDictionary(x=>x.AhuId,x=>x.State,StringComparer.Ordinal));
    }
    private void PreviewAhuGroup(int hour,double dt,VentilationHourlyCouplingAdapter bridge)
    {
        if(dt!=1||_group is null||_groupOwners is null)throw new InvalidOperationException("HF2C-GROUP-HOLD: invalid hour or group");
        var p=_plants.Single();var outside=_inputs.Values.First().Boundary.OutdoorAirTemperatureCelsius[hour];
        var curve=HeatingCurve(p,outside,1,dt);
        var available=outside<p.Circuit.HeatingLimitOutdoorTemperatureCelsius?Generation.HourlyHeatGenerationDispatcher.Step(p.Generation,
            GenerationRequest(p,hour,1e9,curve.GeneratorRequiredSupplyTemperatureCelsius),_states.GetValueOrDefault(p.Index)).ByGenerator.Sum(g=>g.HeatingHeatKilowattHours):0;
        var budget=Math.Max(0,available-curve.NonRecoverableDistributionLossKilowattHours-BranchHeat(p));
        var cold=_group.Cooling;
        _groupBudget=new(_group.HeatingGeneratorId,cold.GeneratorId,budget,curve.GeneratorRequiredSupplyTemperatureCelsius,cold.NominalKw,cold.Eer);
        _groupBaseline=bridge.DryCoilBoundaries(hour,dt);
        _groupAhuDemand=AhuGroup.Plan(hour,_group.Branches,_groupBudget,_inputs.Keys.ToArray(),_groupOwners,_groupBaseline).HeatingKwh;
        SetGroupTrial(hour,bridge,0);
    }
    private readonly IReadOnlyDictionary<string,CoolingCoil.Binding> _coolingCoils;
    private readonly Dictionary<string,CoolingCoil.Receipt> _coolingTrials=new(StringComparer.Ordinal);
    // Existing single-branch physics and reporting remain explicitly single-owner.
    private CoolingCoil.Binding? LegacyCoolingCoil=>_coolingCoils.Values.SingleOrDefault();
    private readonly FanCoilAuthoring.Group? _fanCoils;
    private FanCoilAcceptedDelivery? _fanCoilTrial;
    private readonly AhuOnlyCoolingBinding.Source? _rltOnly;
    private readonly string? _rltOnlyBuilding;
    private string CoolingBuilding=>_rltOnlyBuilding??(_fanCoils is {} fc?"Building:"+fc.BuildingId:_dxBuilding[_dx.Values.First().ZoneId]);
    private double CoolingGeneratorKw=>_rltOnly?.NominalKw??_fanCoils?.NominalKw??_dx.Values.First().SharedGeneratorCapacityKw!.Value;
    private IEnumerable<AcceptedDeviceEnergyTransaction.Device> FanCoilDevices()
    {
        if(_rltOnly is {} r)yield return new(r.GeneratorId,CoolingBuilding,"HydronicCoolingCompressor","Electricity","MODEL:HF7HF3HF2:RLT_ONLY_CHILLER");
        if(_fanCoils is not {} f)yield break;
        yield return new(f.GeneratorId,"Building:"+f.BuildingId,"HydronicCoolingCompressor","Electricity","MODEL:HF2B:SHARED_CHILLER");
        foreach(var t in f.Terminals){yield return new(t.FanId,"Zone:"+t.ZoneId,"FanCoilFan","Electricity","MODEL:HF2B:ZONE_FAN_COIL");
            if(t.Hydronic is {} b)yield return new(b.Circuit.Distribution.Circulator.Id,"Building:"+f.BuildingId,"FanCoilCirculationPump","Electricity",b.Circuit.HeaderEvidence);}
    }
    private IEnumerable<AcceptedDeviceEnergyTransaction.Purchase> FanCoilPurchases(FanCoil.SharedReceipt? receipt)
    {
        if(receipt is null)yield break;
        foreach(var t in receipt.Terminals){yield return new(t.FanId,"Zone:"+t.ZoneId,"FanCoilFan","Electricity",t.FanElectricKwh);
            if(_fanCoils!.Terminals.Single(d=>d.ZoneId==t.ZoneId).Hydronic is {} b)yield return new(b.Circuit.Distribution.Circulator.Id,"Building:"+_fanCoils.BuildingId,"FanCoilCirculationPump","Electricity",t.Distribution?.PumpElectricKwh??0);}
    }
    private CoolingCoil.Receipt? LegacyCoolingTrial
    {
        get=>_coolingTrials.Values.SingleOrDefault();
        set
        {
            if(value is null){_coolingTrials.Clear();return;}
            if(!_coolingCoils.TryGetValue(value.AhuId,out var owner)||owner.CoilId!=value.CoilId||owner.GeneratorId!=value.GeneratorId)
                throw CoolingCoil.Hold("trial differs from physical owner");
            _coolingTrials[value.AhuId]=value;
        }
    }
    private void PreviewAhuCoolingCoil(int hour,double dt,VentilationHourlyCouplingAdapter bridge)
    {
        var c=LegacyCoolingCoil!;var rating=CoolingGeneratorKw;
        var boundaries=bridge.DryCoilBoundaries(hour,dt);
        if(c.MoistCoil is not null)
        {
            var result=MoistCoil.Plan(hour,c,boundaries[c.AhuId],dt,rating);
            LegacyCoolingTrial=result.Receipt;
            bridge.ApplyMoistTreatment(hour,new Dictionary<string,J2Supply>{{c.AhuId,result.State}});
        }
        else
        {
            LegacyCoolingTrial=CoolingCoil.Plan(c,boundaries[c.AhuId],dt,rating);
            bridge.ApplyDryCoils(hour,boundaries,new Dictionary<string,double>{{c.AhuId,-LegacyCoolingTrial.DeliveredKwh}});
        }
    }
    private readonly IReadOnlyDictionary<string,HeatingCoil.Binding> _heatingCoils;
    private readonly Dictionary<string,HeatingCoil.Receipt> _heatingTrials=new(StringComparer.Ordinal);
    private HeatingCoil.Binding? LegacyHeatingCoil=>_heatingCoils.Values.SingleOrDefault();
    private HeatingCoil.Receipt? LegacyHeatingTrial
    {
        get=>_heatingTrials.Values.SingleOrDefault();
        set
        {
            if(value is null){_heatingTrials.Clear();return;}
            if(!_heatingCoils.TryGetValue(value.AhuId,out var owner)||owner.CoilId!=value.CoilId||owner.GeneratorId!=value.GeneratorId)
                throw HeatingCoil.Hold("trial differs from physical owner");
            _heatingTrials[value.AhuId]=value;
        }
    }
    private static bool CoilOwner(Plant p,string generatorId)=>p.Generation.Generators.Any(g=>g.Id==generatorId);
    private bool CoilOwner(Plant p)=>_heatingCoils.Values.Any(c=>CoilOwner(p,c.GeneratorId));
    private double HeatingTrialEnergy(Plant p)=>_heatingTrials.Values.Where(t=>CoilOwner(p,t.GeneratorId)).Sum(t=>t.GeneratorKwh);
    private HeatingCoil.Receipt PlanAhuCoil(int hour,double dt,IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.DryCoilBoundary boundary,bool exact=false)
    {
        var c=LegacyHeatingCoil!;var p=_plants.Single(CoilOwner);
        var outside=_inputs[p.Weights.Keys.First()].Boundary.OutdoorAirTemperatureCelsius[hour];
        var curve=HeatingCurve(p,outside,1,dt);
        var available=outside<p.Circuit.HeatingLimitOutdoorTemperatureCelsius?Generation.HourlyHeatGenerationDispatcher.Step(p.Generation,
            GenerationRequest(p,hour,1e9,curve.GeneratorRequiredSupplyTemperatureCelsius),_states.GetValueOrDefault(p.Index)).ByGenerator.Sum(g=>g.HeatingHeatKilowattHours):0;
        return HeatingCoil.Plan(c,boundary,dt,available,curve.NonRecoverableDistributionLossKilowattHours+BranchHeat(p),curve.GeneratorRequiredSupplyTemperatureCelsius,exact);
    }
    private void PreviewAhuCoil(int hour,double dt,VentilationHourlyCouplingAdapter bridge)
    {
        var c=LegacyHeatingCoil!;var boundaries=bridge.DryCoilBoundaries(hour,dt);
        var b=boundaries[c.AhuId];
        if(b.Passive.CalendarOff||b.Passive.PhysicalNightPurge)
        {
            LegacyHeatingTrial=PlanAhuCoil(hour,dt,b,true);
            bridge.ApplyDryCoils(hour,boundaries,new Dictionary<string,double>{{c.AhuId,0}});
            return;
        }
        // Heating-only electric steam reuses the existing exact humidifier operator.
        if(c.Humidifier is {} u)
        {
            if(dt!=1||!b.Passive.FullMoistAirChain||u.Evaporative||LegacyCoolingCoil is not null)
                throw HeatingCoil.Hold("heating-only steam requires exact whole-hour air boundary");
            LegacyHeatingTrial=PlanAhuCoil(hour,dt,b,true);
            var state=b.Passive with{SupplyC=LegacyHeatingTrial.ActualSupplyCelsius,HeatingCoilKwh=LegacyHeatingTrial.DeliveredKwh,
                ExecutedPostCoolingC=b.Passive.MixedC,ExecutedPostCoolingX=b.Passive.MixedX};
            var inlet=b.Passive.MixedC+state.HeatingCoilKwh/b.SensibleCapacityKwhPerK;
            if(state.SupplyX<u.TargetHumidityRatio&&inlet>=0&&inlet<=50)
                state=Generation.MoistAirRuntime.Steam(b,state,u);
            bridge.ApplyMoistTreatment(hour,new Dictionary<string,J2Supply>{{c.AhuId,state}});
        }
        else
        {
            LegacyHeatingTrial=PlanAhuCoil(hour,dt,b);
            bridge.ApplyDryCoils(hour,boundaries,new Dictionary<string,double>{{c.AhuId,LegacyHeatingTrial.DeliveredKwh}});
        }
    }
    private void PreviewAhuChangeover(int hour,double dt,VentilationHourlyCouplingAdapter bridge)
    {
        var c=LegacyCoolingCoil!;var b=bridge.DryCoilBoundaries(hour,dt)[c.AhuId];
        var result=MoistCoil.Plan(hour,c,b,dt,CoolingGeneratorKw);
        LegacyCoolingTrial=result.Receipt;
        LegacyHeatingTrial=PlanAhuCoil(hour,dt,b,true);
        var state=result.State;
        if(b.Passive.CalendarOff||b.Passive.PhysicalNightPurge)
        {
            if(LegacyCoolingTrial.DeliveredKwh!=0||LegacyHeatingTrial.DeliveredKwh!=0||LegacyHeatingTrial.RequestedKwh!=0||state!=b.Passive)throw HeatingCoil.Hold("nonzero changeover while CAV OFF");
            bridge.ApplyMoistTreatment(hour,new Dictionary<string,J2Supply>{{c.AhuId,state}});
            return;
        }
        if(LegacyHeatingCoil!.ReheatWaterSide is not null)
            LegacyHeatingTrial=HeatingCoil.PlanWaterSide(hour,LegacyHeatingCoil,b,state,LegacyHeatingTrial,LegacyCoolingTrial.RequestedKwh>0,LegacyCoolingTrial.MoistCoil?.CondensateKg>1e-10);
        else if(LegacyCoolingTrial.RequestedKwh>0)
            LegacyHeatingTrial=LegacyHeatingTrial with{DeliveredKwh=0,ActualSupplyCelsius=b.Passive.SupplyC};
        if(LegacyHeatingTrial.DeliveredKwh>0)
            state=state with{SupplyC=LegacyHeatingTrial.ActualSupplyCelsius,HeatingCoilKwh=LegacyHeatingTrial.DeliveredKwh};
        // Never humidify against a cooling/dehumidification request. Existing steam operator owns feed and electric limits.
        if(LegacyHeatingCoil.Humidifier is {} u && LegacyCoolingTrial.RequestedKwh==0 && state.SupplyX<u.TargetHumidityRatio && b.Passive.MixedC+state.HeatingCoilKwh/b.SensibleCapacityKwhPerK>=0 && b.Passive.MixedC+state.HeatingCoilKwh/b.SensibleCapacityKwhPerK<=50)
            state=Generation.MoistAirRuntime.Steam(b,state,u);
        bridge.ApplyMoistTreatment(hour,new Dictionary<string,J2Supply>{{c.AhuId,state}});
    }
    private IEnumerable<AcceptedDeviceEnergyTransaction.Device> AhuPumpDevices()
    {
        foreach(var b in _heatingCoils.Values)
            if(b.Hydronic is {} h)yield return new(h.Distribution.Circulator.Id,_plants.Single(p=>CoilOwner(p,b.GeneratorId)).Id,"AhuHeatingCirculationPump","Electricity",h.HeaderEvidence);
        foreach(var b in _coolingCoils.Values)
            if(b.Hydronic is {} c)yield return new(c.Distribution.Circulator.Id,CoolingBuilding,"AhuCoolingCirculationPump","Electricity",c.HeaderEvidence);
    }
    private IEnumerable<AcceptedDeviceEnergyTransaction.Purchase> AhuPumpPurchases()
    {
        foreach(var b in _heatingCoils.Values)
            if(b.Hydronic is {} h)yield return new(h.Distribution.Circulator.Id,_plants.Single(p=>CoilOwner(p,b.GeneratorId)).Id,"AhuHeatingCirculationPump","Electricity",_heatingTrials.GetValueOrDefault(b.AhuId)?.Distribution?.PumpElectricKwh??0);
        foreach(var b in _coolingCoils.Values)
            if(b.Hydronic is {} c)yield return new(c.Distribution.Circulator.Id,CoolingBuilding,"AhuCoolingCirculationPump","Electricity",_coolingTrials.GetValueOrDefault(b.AhuId)?.Distribution?.PumpElectricKwh??0);
    }
    private readonly IReadOnlyList<Plant> _plants;
    private readonly IReadOnlyList<AhuHeatingCircuitBinding.Branch> _heatingBranches;
    private IReadOnlyList<AhuHeatingCircuitBinding.Hour> _branchTrial=Array.Empty<AhuHeatingCircuitBinding.Hour>();
    private double BranchHeat(Plant p)=>_branchTrial.Where(b=>p.Weights.ContainsKey(b.ZoneId)).Sum(b=>b.PipeHeatKwh);
    private HourlyHeatingCircuitRuntime.StepResult HeatingCurve(Plant p,double outdoor,double demand,double dt)
    {
        if(_heatingBranches.Count==0)return HourlyHeatingCircuitRuntime.Evaluate(p.Circuit,outdoor,demand,dt);
        var effective=p.Circuit with{NonRecoverableDistributionUaWattsPerKelvin=0,DistributionLossEnvironmentTemperatureCelsius=p.Circuit.IndoorDesignTemperatureCelsius};
        var curve=HourlyHeatingCircuitRuntime.Evaluate(effective,outdoor,demand,dt);
        // The source is shared; fixed design temperatures are validated against the monthly circuit.
        return curve with{EmitterSupplyTemperatureCelsius=p.Circuit.DesignSupplyTemperatureCelsius,EmitterReturnTemperatureCelsius=p.Circuit.DesignReturnTemperatureCelsius,
            GeneratorRequiredSupplyTemperatureCelsius=p.Circuit.DesignSupplyTemperatureCelsius,GeneratorRequiredReturnTemperatureCelsius=p.Circuit.DesignReturnTemperatureCelsius};
    }
    private IEnumerable<AcceptedDeviceEnergyTransaction.Device> HeatingPumpDevices()=>_heatingBranches.Select(b=>new AcceptedDeviceEnergyTransaction.Device(b.PumpId,_plants.Single(p=>p.Weights.ContainsKey(b.ZoneId)).Id,"ZoneHeatingCirculationPump","Electricity","ZONE_MANAGER:HF2C_HF5:"+b.Physical.Evidence));
    private IEnumerable<AcceptedDeviceEnergyTransaction.Purchase> HeatingPumpPurchases()=>_branchTrial.Select(b=>new AcceptedDeviceEnergyTransaction.Purchase(b.PumpId,_plants.Single(p=>p.Weights.ContainsKey(b.ZoneId)).Id,"ZoneHeatingCirculationPump","Electricity",b.PumpElectricKwh));
    private readonly IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> _terminals;
    private readonly IReadOnlyDictionary<string,Iso52016HourlySolverInput> _inputs;
    private readonly Dictionary<int,EawHourlyGenerationState> _states=new();
    private readonly Dictionary<int,TankInTankRuntime.State> _tankStates=new();
    private readonly List<HourReceipt> _accepted=new();
    private readonly IReadOnlyDictionary<string,DirectCooling.Unit> _dx;
    private readonly Dictionary<string,HydronicCooling.Probe> _hydronicTrial=new(StringComparer.Ordinal);
    private readonly Dictionary<string,DirectCooling.Unit> _dynamicCoolingUnits=new(StringComparer.Ordinal);
    private CoolingCapacityDispatch.Allocation? _dynamicCoolingAllocation;
    private readonly Dictionary<string,CoolingRecovery.Receipt> _coolingRecoveryPreview=new(StringComparer.Ordinal);
    private readonly Dictionary<string,CoolingRecovery.Receipt> _coolingRecoveryUsed=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _sharedOwners=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _dxBuilding=new(StringComparer.Ordinal);
    private readonly List<DirectCooling.Hour> _acceptedCooling=new();
    public IReadOnlyList<DirectCooling.Hour> AcceptedCooling=>_acceptedCooling.AsReadOnly();
    private readonly List<SharedCooling.Hour> _acceptedSharedCooling=new();
    public IReadOnlyList<SharedCooling.Hour> AcceptedSharedCooling=>_acceptedSharedCooling.AsReadOnly();
    internal AcceptedDeviceEnergyTransaction Ownership {get;}
    private readonly CrossServiceDeviceHourAdmission? _crossService;
    private bool _terminalCommitFault;
    private IReadOnlyDictionary<string,double>? _available;
    private Prepared? _prepared;
    private int _next;
    private IReadOnlyDictionary<string,double>? _previousAir;
    private readonly Dictionary<int,DhwHeatRecovery.Receipt> _recoveryPreview=new();
    private readonly Dictionary<int,DhwStorageRecovery.Receipt> _storagePreview=new();
    private readonly Dictionary<int,DhwStorageRecovery.Receipt> _storageUsed=new();
    public Iso52016CoupledHourSettings CoupledSettings=>(_plants.Any(p=>p.Tank?.ZoneHeatRecovery is not null)||_dx.Values.Any(c=>c.Hydronic?.Physical.RecoveryZoneId is not null))
        ? _inner.CoupledSettings with{SensibleSourceToleranceWatts=Math.Min(_inner.CoupledSettings.SensibleSourceToleranceWatts,1e-5)} : _inner.CoupledSettings;
    public IReadOnlyList<HourReceipt> AcceptedHours=>_accepted.AsReadOnly();
    public int InitializationHours {get;}
    public int AnnualHours {get;}
    public double AnnualGeneratedKwh=>_accepted.Where(x=>x.PreparedHour>=InitializationHours).Sum(x=>x.GeneratedHeatKwh);
    public double AnnualCarrierKwh=>_accepted.Where(x=>x.PreparedHour>=InitializationHours).Sum(x=>x.CarrierInputKwh);
    public bool IsNationalH5050Qualified=>false;
    public string QualificationBoundary=>"SAME_HOUR_NATIVE_GENERATOR_POWER_BOUND_AND_ACCEPTED_DISPATCH; " +
        "NO_C4_WATER_OR_PUMP_THERMAL_SOURCE; NO_NATIVE_H5056/H5059_DEVICE_RECEIPT; AC_HOLD";

    public SameHourPlantSource(IIso52016IterativeMultizoneHourSource inner,
        EawBuildingSystems systems,EawIso52016HourlyMaterialization materialization)
        : this(inner,systems,materialization,null) { }

    internal SameHourPlantSource(IIso52016IterativeMultizoneHourSource inner,
        EawBuildingSystems systems,EawIso52016HourlyMaterialization materialization,
        CrossServiceDeviceHourAdmission? crossService,bool allowIndependentHeating=false,bool qualifyMultiAhu=false)
    {
        _inner=inner??throw new ArgumentNullException(nameof(inner));
        _crossService=crossService;
        ArgumentNullException.ThrowIfNull(systems);
        ArgumentNullException.ThrowIfNull(materialization);
        // Never allow a caller bypassing StageCCalculateRuntime to drop active group sources.
        if(!qualifyMultiAhu)AhuSourceRegistry.RequireExecutionReady(systems.PhysicalProfileSources);
        _inputs=materialization.InputsByZoneId;
        _group=qualifyMultiAhu?AhuSourceRegistry.ValidateResolved(systems,_inputs.Keys.ToArray()):null;
        _groupOwners=_group is null?null:systems.NativeAhus;
        if(qualifyMultiAhu&&(_group is null||!allowIndependentHeating||inner is not PassiveAhu.CausalPreview))throw new InvalidOperationException("HF2B-GROUP-HOLD: explicit qualification requires the real causal source");
        _fanCoils=systems.PhysicalFanCoils;
        _rltOnly=allowIndependentHeating?AhuOnlyCoolingBinding.Resolve(systems):null;
        if(_rltOnly is {} rlt)
        {
            var buildings=materialization.ResolvedModel.BuildingModel.Zones.Where(z=>rlt.ServedZones.Contains(z.ZoneId)).Select(z=>z.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
            if(buildings.Length!=1||string.IsNullOrWhiteSpace(buildings[0])||!rlt.ServedZones.ToHashSet(StringComparer.Ordinal).SetEquals(_inputs.Keys)||(systems.CoolingCoil is null&&_group is null)||_inputs.Values.Any(i=>i.Zone.MaximumCoolingPowerWatts!=0||i.Boundary.DurationSeconds.Any(d=>d!=3600)))throw CoolingCoil.Hold("RLT-only requires one building, whole hours and no direct zonal cooling");
            _rltOnlyBuilding="Building:"+buildings[0];
        }
        if(_fanCoils is {} f&&(!allowIndependentHeating||inner is not PassiveAhu.CausalPreview||(systems.CoolingCoil?.MoistCoil is null&&_group is null)||!f.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(_inputs.Keys)||materialization.ResolvedModel.BuildingModel.Zones.Any(z=>z.BuildingId!=f.BuildingId)||_inputs.Values.Any(i=>i.Boundary.DurationSeconds.Any(d=>d!=3600)||i.Zone.CoolingEmissionConvectiveFraction!=1)))throw new InvalidOperationException("HF2B-HF2-HOLD: exact canonical wet AHU and fan coil scope required");
        _dx=allowIndependentHeating?DirectCooling.Resolve(systems):new Dictionary<string,DirectCooling.Unit>();
        foreach(var zone in _dx.Keys)
        {
            var bm=materialization.ResolvedModel.BuildingModel;
            var z=bm.Zones.SingleOrDefault(x=>x.ZoneId==zone);
            if(z is null || string.IsNullOrWhiteSpace(z.BuildingId) || bm.Buildings.Count(b=>b.BuildingId==z.BuildingId && b.ZoneIds.Contains(zone))!=1)
                throw new InvalidOperationException("REF15B4-DX-HOLD: missing unique building owner");
            _dxBuilding.Add(zone,"Building:"+z.BuildingId);
        }
        if(_dx.Values.Any(c=>c.SharedGeneratorCapacityKw.HasValue)&&_dxBuilding.Values.Distinct(StringComparer.Ordinal).Count()!=1)
            throw new InvalidOperationException("REF15B4-HF1D-HOLD: one building owner required");
        var first=_inputs.Values.First();
        InitializationHours=first.InitializationHours;AnnualHours=first.AnnualHours;
        var n=first.Boundary.Count;
        if(_inputs.Count<(allowIndependentHeating?1:2)||_inputs.Values.Any(v=>v.Boundary.Count!=n||
            v.InitializationHours!=InitializationHours||v.AnnualHours!=AnnualHours ||
            v.Boundary.MonthIndexOneBased is null))
            throw new InvalidOperationException("WP21-R2B-HOLD: synchronized two-zone source calendar required");
        if(_dx.Values.Any(c=>c.SharedGeneratorCapacityKw.HasValue)&&_dx.Keys.Any(z=>!_inputs[z].Boundary.DurationSeconds.SequenceEqual(first.Boundary.DurationSeconds)||!_inputs[z].Boundary.OutdoorAirTemperatureCelsius.SequenceEqual(first.Boundary.OutdoorAirTemperatureCelsius)))
            throw new InvalidOperationException("REF15B4-HF1D-HOLD: shared plant requires common duration and outdoor boundary");
        if(systems.HourlySourceCouplingLinks.Count==0)
            throw new InvalidOperationException("WP21-R2B-HOLD: missing frozen plant-to-zone source links");
        if(systems.HourlyC4HydronicBoundaries.Count>0 ||
           systems.FrozenPumps.Count>0 ||systems.PumpControls.Count>0||
           systems.PumpRoutings.Count>0 ||systems.HourlyEmissionAuxiliaryDevices.Count>0)
            throw new InvalidOperationException("WP21-R2B-HOLD: water-side emitter or pump physics requires native same-hour coupled model; simplified thermal bound forbidden");
        _terminals=systems.HourlyEmitterAvailableCapacities.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        if(_terminals.Count!=_inputs.Count ||_inputs.Keys.Any(id=>!_terminals.ContainsKey(id)))
            throw new InvalidOperationException("WP21-R2B-HOLD: frozen terminal capacity ownership missing");
        foreach(var (zone,input) in _inputs)
        {
            var t=_terminals[zone];
            if(t.ZoneId!=zone || string.IsNullOrWhiteSpace(t.Source) ||
                !(t.Source.StartsWith("MODEL:",StringComparison.Ordinal)||t.Source.StartsWith("MEASURED:",StringComparison.Ordinal)||t.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)) ||
                t.AvailableHeatingWatts.Count!=n ||t.AvailableCoolingWatts.Count!=n||
                t.AvailableHeatingWatts.Any(v=>!double.IsFinite(v)||v<0)||
                t.AvailableCoolingWatts.Any(v=>!double.IsFinite(v)||v<0))
                throw new InvalidOperationException("WP21-R2B-HOLD: invalid terminal heat power evidence for "+zone);
        }
        var plants=new List<Plant>();var claimed=new HashSet<string>(StringComparer.Ordinal);
        var plantIndexes=new HashSet<int>();
        foreach(var link in systems.HourlySourceCouplingLinks)
        {
            link.Validate();
            if(!plantIndexes.Add(link.HeatingSystemIndex)||link.HeatingSystemIndex>=systems.Heating.Count)
                throw new InvalidOperationException("WP21-R2B-HOLD: duplicate or missing generator identity");
            if(link.SharedHydraulicNetwork is not null||link.EnableThermalFeedback||link.ThermalPipeSections.Count>0)
                throw new InvalidOperationException("WP21-R2B-HOLD: hydraulic network requires exact pump/emission feedback");
            var data=systems.Heating[link.HeatingSystemIndex].Data;
            if(data?.ResolvedGenerationPlant is not { } generation ||
               data.ResolvedHourlyHeatingCircuit is not { } circuit ||
               (!allowIndependentHeating && data.ResolvedHourlyStorage is not null)||
               circuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw new InvalidOperationException("WP21-R2B-HOLD: generator, explicit circuit UA and no-storage ownership required");
            UniversalGenerationRuntime.Validate(generation);
            circuit.Validate();
            if(!data.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal)
                .SetEquals(link.AllocationWeights.Keys)||
               link.AllocationWeights.Keys.Any(id=>!_inputs.ContainsKey(id)||!claimed.Add(id)))
                throw new InvalidOperationException("WP21-R2B-HOLD: conflicting zone plant allocation");
            var tank=allowIndependentHeating?data.ResolvedHourlyStorage:null;
            if(tank is not null)
            {
                tank.Validate();
                if(tank.TankInTank is null || tank.DhwDemand is null || data.Storage is null || (tank.ZoneHeatRecovery is {} tr ? data.Storage.LocationId!="Conditioned" || !link.AllocationWeights.ContainsKey(tr.ZoneId) : data.Storage.LocationId!="Unconditioned" && tank.Physical.StandbyUaWattsPerKelvin!=0))
                    throw DhwTankSource.Hold("unqualified tank boundary");
                StorageIdentity.Validate(tank.PhysicalStorageId);
                _tankStates.Add(link.HeatingSystemIndex,new(tank.InitialTemperatureCelsius,tank.TankInTank.InitialTemperatureCelsius));
            }
            var direct=allowIndependentHeating?DhwTankSource.ResolveDirect(systems,data):null;
            if(direct?.Recovery is {} rec)
            {
                // DHW-first pure probe is independent of heating demand only in this subset.
                if(!link.AllocationWeights.ContainsKey(rec.ZoneId)||generation.Control.Mode!="Single"||generation.Generators.Count!=1||
                   generation.Generators.Any(g=>g.Kind is not (IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.Boiler or IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.CondensingBoiler or IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.CombinationBoiler or IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.DirectElectric)||g.MinimumSourceOperatingTemperatureCelsius is not null||g.MaximumSinkOperatingTemperatureCelsius is not null))
                    throw DhwTankSource.Hold("recoverable potable heat requires an explicit served zone and a single constant-capacity converter");
            }
            if(tank is null && direct is null && generation.Generators.Any(g=>g.ServesDhw))
                throw new InvalidOperationException("WP21-R2B-HOLD: joint DHW dispatch must share a qualified same-hour generator budget");
            plants.Add(new Plant(link.HeatingSystemIndex,"HeatingSystem-"+(link.HeatingSystemIndex+1),
                generation,circuit,link.AllocationWeights,tank,direct,tank is not null?DhwTankSource.DrawCalendar(tank,materialization,link.AllocationWeights.Keys):direct is null?null:(direct.Demand.Provenance==DhwAuthoring.AutoSource?DhwAuthoring.ResolveProfileCalendar(direct,materialization,link.AllocationWeights.Keys):DhwTankSource.DrawCalendar(direct.Demand,materialization,link.AllocationWeights.Keys)),direct?.Circulation is null?Array.Empty<int>():materialization.OperatingStatesByZoneId[link.AllocationWeights.Keys.First()].Select(s=>s.SourceHour1To24).ToArray()));
        }
        if(!claimed.SetEquals(_inputs.Keys))
            throw new InvalidOperationException("WP21-R2B-HOLD: not all zone heat generators are owned");
        var identities=plants.SelectMany(p=>p.Generation.Generators.Select(g=>p.Id+":"+g.Id).Concat(p.Direct?.IndependentGenerator is {} ig?new[]{p.Id+":"+ig.Id}:Array.Empty<string>())).ToArray();
        if(identities.Distinct(StringComparer.Ordinal).Count()!=identities.Length)
            throw new InvalidOperationException("WP21-R2B-HOLD: repeated generator identity");
        _plants=plants;
        _heatingBranches=AhuHeatingCircuitBinding.Resolve(systems);
        if(_heatingBranches.Count>0&&(plants.Count!=1||plants[0].Tank is not null||plants[0].Direct is not null||_inputs.Values.Any(x=>!x.Boundary.DurationSeconds.SequenceEqual(first.Boundary.DurationSeconds)||!x.Boundary.OutdoorAirTemperatureCelsius.SequenceEqual(first.Boundary.OutdoorAirTemperatureCelsius))))throw new InvalidOperationException("HF2C-HF5-HOLD: only one heating-only source");
        if(_group is not null)
        {
            if(plants.Count!=1||(_rltOnly is null&&_fanCoils is null)||_dx.Count!=0||_heatingBranches.Count!=0||plants[0].Tank is not null||plants[0].Direct is {Pipe:not null} or {Circulation:not null} or {Recovery:not null} or {IndependentGenerator:not null}||plants[0].Circuit.NonRecoverableDistributionUaWattsPerKelvin!=0||!plants[0].Generation.Generators.Any(g=>g.Id==_group.HeatingGeneratorId)||(_fanCoils is null&&_terminals.Values.Any(x=>x.AvailableCoolingWatts.Any(w=>w!=0)))||(_fanCoils is {} groupFc&&groupFc.Terminals.Any(t=>_inputs[t.ZoneId].Zone.MaximumCoolingPowerWatts!=1000*t.RatedCoolingKw||_terminals[t.ZoneId].AvailableCoolingWatts.Any(w=>w>1000*t.RatedCoolingKw)))||_inputs.Values.Any(x=>!x.Boundary.DurationSeconds.SequenceEqual(first.Boundary.DurationSeconds)||!x.Boundary.OutdoorAirTemperatureCelsius.SequenceEqual(first.Boundary.OutdoorAirTemperatureCelsius)))
                throw new InvalidOperationException("HF2B-GROUP-HOLD: scoped direct heat/DHW and RLT-only plant required");
            _coolingCoils=_group.Branches.ToDictionary(b=>b.AhuId,b=>b.Cooling,StringComparer.Ordinal);
            _heatingCoils=_group.Branches.ToDictionary(b=>b.AhuId,b=>b.Heating,StringComparer.Ordinal);
            ((PassiveAhu.CausalPreview)inner).BindBeforeSupply(PreviewAhuGroup);
        }
        else
        {
        _coolingCoils=systems.CoolingCoil is {} legacyCooling
            ?new Dictionary<string,CoolingCoil.Binding>(StringComparer.Ordinal){{legacyCooling.AhuId,legacyCooling}}
            :new Dictionary<string,CoolingCoil.Binding>(StringComparer.Ordinal);
        if(LegacyCoolingCoil is not null)
        {
            CoolingCoil.Validate(systems,_dx);
            if(inner is not PassiveAhu.CausalPreview causal)throw CoolingCoil.Hold("missing causal coil owner");
            if(LegacyCoolingCoil.MoistCoil?.HeatingChangeover!=true)causal.BindBeforeSupply(PreviewAhuCoolingCoil);
        }
        _heatingCoils=systems.HeatingCoil is {} legacyHeating
            ?new Dictionary<string,HeatingCoil.Binding>(StringComparer.Ordinal){{legacyHeating.AhuId,legacyHeating}}
            :new Dictionary<string,HeatingCoil.Binding>(StringComparer.Ordinal);
        if(LegacyHeatingCoil is not null)
        {
            HeatingCoil.Validate(systems);
            if(inner is not PassiveAhu.CausalPreview causal||plants.Count(CoilOwner)!=1)throw HeatingCoil.Hold("missing causal coil owner");
            causal.BindBeforeSupply(LegacyCoolingCoil?.MoistCoil?.HeatingChangeover==true?PreviewAhuChangeover:PreviewAhuCoil);
        }
        }
        foreach(var c in _dx.Values.Where(x=>x.ReversibleHeatingGeneratorId is not null))
            _sharedOwners.Add(c.ReceiptId,_dxBuilding[c.ZoneId]);
        Ownership=new AcceptedDeviceEnergyTransaction(plants.SelectMany(p=>
            p.Generation.Generators.Select(g=>
                new AcceptedDeviceEnergyTransaction.Device(g.Id,_sharedOwners.GetValueOrDefault(g.Id,p.Id),
                    (_sharedOwners.ContainsKey(g.Id)?"ReversibleHeatingCoolingGenerator":p.Tank is not null?"SharedHeatingDhwStorageGenerator":p.Direct is not null&&p.Direct.IndependentGenerator is null?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator"),g.Carrier.ToString(),g.Provenance)).Concat(p.Direct?.IndependentGenerator is {} ig?new[]{new AcceptedDeviceEnergyTransaction.Device(ig.Id,p.Id,"IndependentDhwGenerator",ig.Carrier.ToString(),ig.Provenance)}:Array.Empty<AcceptedDeviceEnergyTransaction.Device>()).Concat(p.Direct?.Circulation is {} c?new[]{new AcceptedDeviceEnergyTransaction.Device(c.PumpId,p.Id,"DhwCirculationPump","Electricity","ZONE_MANAGER:REF15B3HF3:EXTERNAL_CIRCULATION")}:Array.Empty<AcceptedDeviceEnergyTransaction.Device>())).Concat(_dx.Values.Where(c=>c.ReversibleHeatingGeneratorId is null).DistinctBy(c=>c.ReceiptId,StringComparer.Ordinal).Select(c=>new AcceptedDeviceEnergyTransaction.Device(c.ReceiptId,_dxBuilding[c.ZoneId],c.Hydronic is null?"DXCoolingCompressor":"HydronicCoolingCompressor","Electricity",c.Hydronic is null?"MODEL:REF15B4:DECLARED_CONSTANT_DX_COMPRESSOR":"MODEL:REF15B4HF1A:DECLARED_CHILLER"))).Concat(_dx.Values.Where(c=>c.IndoorFanWatts.HasValue).Select(c=>new AcceptedDeviceEnergyTransaction.Device(c.FanReceiptId,_dxBuilding[c.ZoneId],"DXIndoorFan","Electricity","MODEL:REF15B4HF1:CYCLING_INDOOR_FAN"))).Concat(_dx.Values.Where(c=>c.Hydronic is not null).Select(c=>new AcceptedDeviceEnergyTransaction.Device(c.Hydronic!.Physical.Distribution.Circulator.Id,_dxBuilding[c.ZoneId],"CoolingCirculationPump","Electricity","MODEL:REF15B4HF1A:EXTERNAL_HYDRONIC"))).Concat(AhuPumpDevices()).Concat(HeatingPumpDevices()).Concat(FanCoilDevices()),n);
    }

    private IReadOnlyDictionary<string,double> CapacityFor(int hour)
    {
        if(hour!=_next)throw new InvalidOperationException("WP21-R2B-HOLD: plant hour out of sequence");
        var available=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var p in _plants)
        {
            var input=_inputs[p.Weights.Keys.First()];
            var dt=input.Boundary.DurationSeconds[hour]/3600d;
            var outside=input.Boundary.OutdoorAirTemperatureCelsius[hour];
            if(!double.IsFinite(dt)||Math.Abs(dt-1)>1e-9||!double.IsFinite(outside))
                throw new InvalidOperationException("WP21-R2B-HOLD: native one-hour generator calendar required");
            // At or above the frozen heating cut-off no heating cycle exists;
            // do not fabricate an HP Carnot operating point at a summer sink
            // temperature below its heat-source temperature.
            var usable=0d;
            if(outside<p.Circuit.HeatingLimitOutdoorTemperatureCelsius)
            {
                var curve=HeatingCurve(p,outside,1,dt);
                var state=_states.GetValueOrDefault(p.Index);
                // Probe does not mutate a generator, thermostat or national receipt.
                var probe=p.Tank is null?global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(p.Generation,
                    GenerationRequest(p,hour,1e9,curve.GeneratorRequiredSupplyTemperatureCelsius),state):null;
                var max=p.Tank is null?probe!.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours)/dt:TankStep(p,hour,1e9).Tank.DeliveredHeatingKwh/dt;
                var loss=(curve.NonRecoverableDistributionLossKilowattHours+BranchHeat(p))/dt;
                if(_heatingBranches.Count>0&&loss>max+1e-8)throw new InvalidOperationException("HF2C-HF5-HOLD: hot branch standing loss exceeds generator capacity");
                usable=Math.Max(0,max-loss-HeatingTrialEnergy(p)/dt);
            }
            foreach(var (zone,weight) in p.Weights)
            {
                var terminal=_terminals[zone].AvailableHeatingWatts[hour];
                available.Add(zone,Math.Min(terminal,1000*usable*weight));
            }
        }
        return available;
    }

    private Iso52016MultizoneHourPreview Overlay(Iso52016MultizoneHourPreview other)
    {
        if(_available is null)throw new InvalidOperationException("WP21-R2B-HOLD: plant trial missing");
        var result=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (zone,source) in other.ByZone)
        {
            if(source.ActualAvailableHeatingWatts.HasValue ||source.PlantCapacitySourceId is not null)
                throw new InvalidOperationException("WP21-R2B-HOLD: competing plant power owner for "+zone);
            var gains=_recoveryPreview.Values.Where(r=>r.ZoneId==zone).ToArray();
            var storage=_storagePreview.Values.Where(r=>r.ZoneId==zone).ToArray();
            var cooling=_coolingRecoveryPreview.Values.Where(r=>r.ZoneId==zone).ToArray();
            result.Add(zone,source with {
                AdditionalConvectiveHeatWatts=source.AdditionalConvectiveHeatWatts+1000*(gains.Sum(r=>r.ConvectiveKwh)+storage.Sum(r=>r.ConvectiveKwh)+cooling.Sum(r=>r.ConvectiveKwh)+_branchTrial.Where(b=>b.ZoneId==zone).Sum(b=>b.ZoneHeatKwh)),
                AdditionalRadiantHeatWatts=source.AdditionalRadiantHeatWatts+1000*(gains.Sum(r=>r.RadiantKwh)+storage.Sum(r=>r.RadiantKwh)+cooling.Sum(r=>r.RadiantKwh)),
                ActualAvailableHeatingWatts=_available[zone],
                ActualAvailableCoolingWatts=_fanCoilTrial is not null?_fanCoilTrial.CoolingCapsWatts[zone]:_dx.TryGetValue(zone,out var dx)?(dx.Hydronic is null?DirectCooling.BoundWatts(dx,_terminals[zone].AvailableCoolingWatts[_next]):1000*_hydronicTrial[zone].AvailableRoomKwh/_hydronicTrial[zone].DurationHours):_terminals[zone].AvailableCoolingWatts[_next],
                PlantCapacitySourceId="MODEL:WP21-R2B:NATIVE_GENERATOR_AND_TERMINAL:"+zone
            });
        }
        return new(_next,result);
    }
    private double CoolingCeiling(DirectCooling.Unit c,int hour)
    {
        if(c.ReversibleHeatingGeneratorId is not null)
        {
            var p=_plants.Single(x=>x.Generation.Generators.Any(g=>g.Id==c.ReversibleHeatingGeneratorId));
            if(!ReversibleHeatPumpBinding.CoolingMode(_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour],p.Circuit.HeatingLimitOutdoorTemperatureCelsius))return 0;
        }
        return _terminals[c.ZoneId].AvailableCoolingWatts[hour];
    }
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(_terminalCommitFault)
            throw new InvalidOperationException("WP23-R3.1-ATOMICITY-HOLD: terminal nested-commit failure");
        if(hour!=_next||_available is not null)
            throw new InvalidOperationException("WP21-R2B-HOLD: duplicated current physical hour");
        _previousAir=previousAirCelsius;_fanCoilTrial=null;
        _branchTrial=_heatingBranches.Select(b=>AhuHeatingCircuitBinding.Evaluate(b,_inputs[b.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour],_plants.Single(p=>p.Weights.ContainsKey(b.ZoneId)).Circuit.HeatingLimitOutdoorTemperatureCelsius,previousAirCelsius[b.ZoneId],_inputs[b.ZoneId].Boundary.DurationSeconds[hour]/3600d)).ToArray();
        _hydronicTrial.Clear();_dynamicCoolingUnits.Clear();_dynamicCoolingAllocation=null;
        foreach(var c in _dx.Values.Where(x=>x.Hydronic is not null))
        {
            // Demand discovery only: each branch sees the full plant rating in the first
            // non-committable thermal trial. A common feasible budget replaces these views.
            var view=c.DemandDrivenCapacity?CoolingCapacityDispatch.WithCapacity(c,c.SharedGeneratorCapacityKw!.Value):c;
            _hydronicTrial.Add(c.ZoneId,view.SharedGeneratorCapacityKw.HasValue?SharedCooling.Preview(view,_inputs[c.ZoneId].Boundary.DurationSeconds[hour]/3600d,_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour],previousAirCelsius[c.ZoneId],CoolingCeiling(c,hour)):HydronicCooling.Preview(c.Hydronic!.Snapshot,c.Hydronic.Physical,_inputs[c.ZoneId].Boundary.DurationSeconds[hour]/3600d,_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour],previousAirCelsius[c.ZoneId],CoolingCeiling(c,hour)));
        }
        _coolingRecoveryPreview.Clear();_coolingRecoveryUsed.Clear();
        foreach(var c in _dx.Values.Where(c=>c.Hydronic?.Physical.RecoveryZoneId is not null))
            _coolingRecoveryPreview.Add(c.ZoneId,ComputeCoolingRecovery(c,0));
        _recoveryPreview.Clear();
        _available=CapacityFor(hour);
        _storagePreview.Clear();_storageUsed.Clear();
        foreach(var p in _plants.Where(p=>p.Tank?.ZoneHeatRecovery is not null))
            _storagePreview.Add(p.Index,StorageRecovery(p,hour,0));
        foreach(var p in _plants.Where(p=>p.Direct?.Recovery is not null))
        {
            var input=_inputs[p.Weights.Keys.First()];var dt=input.Boundary.DurationSeconds[hour]/3600d;
            var sink=HourlyHeatingCircuitRuntime.Evaluate(p.Circuit,input.Boundary.OutdoorAirTemperatureCelsius[hour],0,dt).GeneratorRequiredSupplyTemperatureCelsius;
            var trial=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(p.Generation,GenerationRequest(p,hour,0,sink),_states.GetValueOrDefault(p.Index));
            _recoveryPreview.Add(p.Index,SettleDirect(p,hour,dt,trial)!.Recovery!);
        }
        _heatingTrials.Clear();_coolingTrials.Clear();_groupTrial=null;_groupAllocation=null;_groupBaseline=null;_groupBudget=null;
        var air=_inner.Preview(hour,previousAirCelsius);
        if(!_coolingCoils.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_coolingTrials.Keys))throw CoolingCoil.Hold("missing or foreign coil trial");
        if(_heatingCoils.Count>0)
        {
            if(!_heatingCoils.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_heatingTrials.Keys))throw HeatingCoil.Hold("missing or foreign coil trial");
            _available=CapacityFor(hour);
            if(_group is not null)
                _available=_inputs.Keys.ToDictionary(z=>z,z=>Math.Min(_terminals[z].AvailableHeatingWatts[hour],1000*_groupBudget!.HeatingAvailableKwh),StringComparer.Ordinal);
        }
        if(_fanCoils is {} fc)
        {
            var causal=(PassiveAhu.CausalPreview)_inner;
            var boundaries=fc.Terminals.ToDictionary(t=>t.ZoneId,t=>new FanCoilAcceptedDelivery.Boundary(previousAirCelsius[t.ZoneId],causal.PreviousFanCoilZoneHumidityRatio(t.ZoneId),causal.FanCoilPressurePa(hour,t.ZoneId),_terminals[t.ZoneId].AvailableCoolingWatts[hour]),StringComparer.Ordinal);
            _fanCoilTrial=_group is null?new(hour,fc,boundaries,LegacyCoolingTrial):FanCoilAcceptedDelivery.ForGroup(hour,fc,boundaries,_coolingTrials.Values.OrderBy(x=>x.AhuId,StringComparer.Ordinal).ToArray());
        }
        return Overlay(air);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(_terminalCommitFault)
            throw new InvalidOperationException("WP23-R3.1-ATOMICITY-HOLD: terminal nested-commit failure");
        if(hour!=_next||iteration<1||_available is null)
            throw new InvalidOperationException("WP21-R2B-HOLD: invalid generator Picard candidate");
        return Overlay(_inner.PreviewCandidate(hour,previousAcceptedAirCelsius,
            provisionalAirCelsius,provisionalMeanRadiantCelsius,iteration));
    }

    public Iso52016MultizoneHourPreview PreviewLoadCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,IReadOnlyDictionary<string,double> provisionalDeliveredHvacWatts,int iteration)
    {
        if(hour!=_next||_available is null||iteration<1)throw DhwTankSource.Hold("invalid storage trial");
        if(iteration==1&&_group is not null)
        {
            if(_groupAllocation is not null)throw new InvalidOperationException("HF2C-GROUP-HOLD: duplicate demand discovery");
            var demand=_inputs.Keys.ToDictionary(z=>z,z=>Math.Max(0,provisionalDeliveredHvacWatts[z])/1000,StringComparer.Ordinal);
            _groupAllocation=AhuGroup.AllocateHeating(_groupBudget!.HeatingAvailableKwh,_groupAhuDemand,demand);
            ((PassiveAhu.CausalPreview)_inner).RefreshTreatment(hour,previousAcceptedAirCelsius,bridge=>SetGroupTrial(hour,bridge,_groupAllocation.AhuBudgetKwh));
            _available=_groupAllocation.RoomBudgetKwh.ToDictionary(x=>x.Key,x=>1000*x.Value,StringComparer.Ordinal);
        }
        if(iteration==1&&_fanCoilTrial is not null)_fanCoilTrial.Allocate(provisionalDeliveredHvacWatts);
        if(iteration==1&&_dx.Values.Any(c=>c.DemandDrivenCapacity))
        {
            var units=_dx.Values.Where(c=>c.DemandDrivenCapacity).ToArray();
            if(_dynamicCoolingAllocation is not null)throw new InvalidOperationException("HF1E-HOLD: duplicate demand discovery");
            _dynamicCoolingAllocation=CoolingCapacityDispatch.Allocate(units,_hydronicTrial,provisionalDeliveredHvacWatts,LegacyCoolingTrial?.RemainingGeneratorKw);
            foreach(var c in units)
            {
                var cap=_dynamicCoolingAllocation.BranchCapacityKw[c.ZoneId];
                var view=CoolingCapacityDispatch.WithCapacity(c,cap);
                _dynamicCoolingUnits.Add(c.ZoneId,view);
                var dt=_inputs[c.ZoneId].Boundary.DurationSeconds[hour]/3600d;var outdoor=_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour];var room=previousAcceptedAirCelsius[c.ZoneId];
                _hydronicTrial[c.ZoneId]=cap>0?SharedCooling.Preview(view,dt,outdoor,room,CoolingCeiling(c,hour)):HydronicCooling.Preview(c.Hydronic!.Snapshot,c.Hydronic.Physical,dt,outdoor,room,0) with{ReservationLimited=false};
            }
        }
        // Record the source actually used by the matrix, not the next candidate.
        _storageUsed.Clear();foreach(var pair in _storagePreview)_storageUsed.Add(pair.Key,pair.Value);
        foreach(var p in _plants.Where(p=>p.Tank?.ZoneHeatRecovery is not null))
        {
            var input=_inputs[p.Weights.Keys.First()];var dt=input.Boundary.DurationSeconds[hour]/3600d;
            var room=p.Weights.Keys.Sum(z=>Math.Max(0,provisionalDeliveredHvacWatts[z]))*dt/1000d;
            var curve=HourlyHeatingCircuitRuntime.Evaluate(p.Circuit,input.Boundary.OutdoorAirTemperatureCelsius[hour],room/dt,dt);
            _storagePreview[p.Index]=StorageRecovery(p,hour,room>0?curve.GeneratorHeatingRequestKilowattHours:0);
        }
        _coolingRecoveryUsed.Clear();foreach(var pair in _coolingRecoveryPreview)_coolingRecoveryUsed.Add(pair.Key,pair.Value);
        foreach(var c in _dx.Values.Where(c=>c.Hydronic?.Physical.RecoveryZoneId is not null))
            _coolingRecoveryPreview[c.ZoneId]=ComputeCoolingRecovery(c,Math.Max(0,-provisionalDeliveredHvacWatts[c.ZoneId]));
        return PreviewCandidate(hour,previousAcceptedAirCelsius,provisionalAirCelsius,provisionalMeanRadiantCelsius,iteration);
    }
    private DhwStorageRecovery.Receipt StorageRecovery(Plant p,int hour,double load)
        => DhwStorageRecovery.FromAccepted(p.Tank!.ZoneHeatRecovery!,_previousAir![p.Tank.ZoneHeatRecovery!.ZoneId],TankStep(p,hour,load).Tank.OuterAmbientExchangeKwh);

    private double RecoveryAmbient(Plant p)=>_previousAir![p.Direct!.Recovery!.ZoneId];
    private DhwPotablePipe.Boundary PipeBoundary(Plant p)=>p.Direct!.Recovery is null?p.Direct.Pipe!:p.Direct.Pipe! with{AmbientCelsius=RecoveryAmbient(p)};
    private DhwCirculation.Boundary LoopBoundary(Plant p)=>p.Direct!.Recovery is null?p.Direct.Circulation!:p.Direct.Circulation! with{AmbientCelsius=RecoveryAmbient(p)};
    private EawHourlyGenerationRequest GenerationRequest(Plant p,int hour,double heatingKw,double sink)
    {
        var input=_inputs[p.Weights.Keys.First()];var dt=input.Boundary.DurationSeconds[hour]/3600d;
        var pipe=p.Direct?.Pipe is {} b?DhwPotablePipe.Plan(PipeBoundary(p),p.Direct,p.Draw![hour],dt):null;
        var circulation=CirculationRequest(p,hour,dt);
        return new(dt,input.Boundary.OutdoorAirTemperatureCelsius[hour],heatingKw,sink,
            p.Direct is null||p.Direct.IndependentGenerator is not null?0:((pipe?.GeneratorNeedKwh??p.Direct.NeedKwh(p.Draw![hour]))+(circulation?.GeneratorNeedKwh??0))/dt,circulation?.SupplyCelsius??pipe?.InletCelsius??p.Direct?.Demand.RequiredOutletCelsius??55);
    }
    private DhwCirculation.Request? CirculationRequest(Plant p,int hour,double dt)
    {
        if(p.Direct?.Circulation is not {} c)return null;
        var b=PipeBoundary(p);
        // Same generator outlet temperature even with no draw; independent loop and branch.
        var supply=DhwPotablePipe.Plan(b,p.Direct,Math.Min(1,b.OnFlowLitresPerHour*dt),dt).InletCelsius;
        return DhwCirculation.Plan(LoopBoundary(p),p.Direct,supply,p.Clock[hour]);
    }
    private TankInTankDispatchRuntime.Hour TankStep(Plant p,int hour,double circuitDemand)
    {
        var input=_inputs[p.Weights.Keys.First()];var dt=input.Boundary.DurationSeconds[hour]/3600d;
        var outside=input.Boundary.OutdoorAirTemperatureCelsius[hour];
        var curve=HourlyHeatingCircuitRuntime.Evaluate(p.Circuit,outside,0,dt);
        var tank=p.Tank!;var d=tank.DhwDemand!;
        if(tank.ZoneHeatRecovery is {} recovery)
            tank=tank with{Physical=tank.Physical with{AmbientTemperatureCelsius=_previousAir![recovery.ZoneId]}};
        return TankInTankDispatchRuntime.Step(p.Generation,tank,_tankStates[p.Index],_states.GetValueOrDefault(p.Index),
            new(dt,outside,circuitDemand,curve.GeneratorRequiredSupplyTemperatureCelsius,p.Draw![hour],d.ColdInletCelsius,d.RequiredOutletCelsius));
    }

    private DhwTankSource.DirectHour? SettleDirect(Plant p,int hour,double dt,EawHourlyGenerationResult result)
    {
            var direct=p.Direct is null?null:new DhwTankSource.DirectHour(p.Draw![hour],result.DhwDemandKilowattHours,
                result.ByGenerator.Sum(g=>g.DhwHeatKilowattHours),result.UnmetDhwKilowattHours);
            if(p.Direct?.Pipe is {} boundary)
            {
                var plan=DhwPotablePipe.Plan(PipeBoundary(p),p.Direct,p.Draw![hour],dt);
                var drawHeat=Math.Min(plan.GeneratorNeedKwh,direct!.DeliveredDhwKwh);
                var settled=DhwPotablePipe.Settle(plan,drawHeat);
                var circulation=CirculationRequest(p,hour,dt);
                var loop=circulation is null?null:DhwCirculation.Settle(circulation,Math.Max(0,direct.DeliveredDhwKwh-drawHeat));
                direct=new(p.Draw[hour],plan.TapNeedKwh,settled.TapDeliveredKwh,Math.Max(0,plan.TapNeedKwh-settled.TapDeliveredKwh)){Pipe=settled,Circulation=loop,Recovery=p.Direct.Recovery is {} rec?DhwHeatRecovery.FromAccepted(rec,RecoveryAmbient(p),settled,loop):null};
            }
        if(direct is not null&&p.Direct!.IndependentGenerator is {} independent)
            direct=direct with{IndependentGeneratorId=independent.Id};
        return direct;
    }

    private Prepared Prepare(int hour,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next||_available is null)
            throw new InvalidOperationException("WP21-R2B-HOLD: unprepared accepted generator hour");
        var rows=new List<HourReceipt>();var next=new Dictionary<int,EawHourlyGenerationState>();
        var tanks=new Dictionary<int,TankInTankRuntime.State>();
        foreach(var p in _plants)
        {
            var input=_inputs[p.Weights.Keys.First()];
            var dt=input.Boundary.DurationSeconds[hour]/3600d;
            var outside=input.Boundary.OutdoorAirTemperatureCelsius[hour];
            var room=p.Weights.Keys.ToDictionary(zone=>zone,zone=>
                Math.Max(0,accepted.DeliveredHvacWatts[zone])*dt/1000d,StringComparer.Ordinal);
            foreach(var (zone,roomKwh) in room)
                if(roomKwh*1000/dt>_available[zone]+1e-5)
                    throw new InvalidOperationException("WP21-R2B-HOLD: room heat exceeds native generator capacity: "+zone);
            var roomHeat=room.Values.Sum();
            var curve=HeatingCurve(p,outside,roomHeat/dt,dt);
            var coil=_group is null&&CoilOwner(p)?LegacyHeatingTrial??throw HeatingCoil.Hold("missing accepted coil"):null;
            var requested=(roomHeat>0 ?curve.GeneratorHeatingRequestKilowattHours:0)+HeatingTrialEnergy(p)+BranchHeat(p);
            if(p.Tank is not null)
            {
                var t=TankStep(p,hour,requested);
                if(Math.Abs(t.Tank.DeliveredHeatingKwh-requested)>1e-6*Math.Max(1,requested))
                    throw DhwTankSource.Hold("accepted zone load exceeds tank discharge");
                DhwStorageRecovery.Receipt? recoveredTank=null;
                if(p.Tank.ZoneHeatRecovery is {} recovery)
                {
                    recoveredTank=DhwStorageRecovery.FromAccepted(recovery,_previousAir![recovery.ZoneId],t.Tank.OuterAmbientExchangeKwh);
                    if(!_storageUsed.TryGetValue(p.Index,out var used)||Math.Abs(used.TotalKwh-recoveredTank.TotalKwh)>2.1e-8||Math.Abs(used.ConvectiveKwh-recoveredTank.ConvectiveKwh)>1.1e-8)
                        throw DhwTankSource.Hold($"accepted storage heat differs from thermal matrix source: h={hour}, used={used?.TotalKwh:R}, actual={recoveredTank.TotalKwh:R}");
                    recoveredTank=recoveredTank with{MatrixAppliedKwh=used.TotalKwh};
                }
                rows.Add(new HourReceipt(hour,p.Id,room,curve.NonRecoverableDistributionLossKilowattHours,
                    t.GeneratedHeatKwh,t.CarrierInputKwh,t.Generator.ByGenerator,"MODEL:WP21-R2B:REF15B3HF1:"+p.Id){
                    Tank=new(p.Tank.PhysicalStorageId,p.Draw![hour],t.DhwRequiredKwh,_tankStates[p.Index],t.Tank){Recovery=recoveredTank}});
                next.Add(p.Index,t.Generator.NextState);tanks.Add(p.Index,t.Tank.EndState);continue;
            }
            var result=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(p.Generation,
                GenerationRequest(p,hour,requested/dt,curve.GeneratorRequiredSupplyTemperatureCelsius),
                _states.GetValueOrDefault(p.Index));
            var heat=result.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours);
            if(Math.Abs(heat-requested)>1e-6*Math.Max(1,requested) ||
               result.UnmetHeatingKilowattHours>1e-6)
                throw new InvalidOperationException("WP21-R2B-HOLD: generator did not deliver ISO52016-accepted heat and distribution loss");
            if(p.Direct?.IndependentGenerator is {} independent)
            {
                var dhw=HourlyGenerationRuntime.Step(IndependentDhwSystems.Plant(independent),new(dt,outside,0,curve.GeneratorRequiredSupplyTemperatureCelsius,p.Direct.NeedKwh(p.Draw![hour])/dt,p.Direct.Demand.RequiredOutletCelsius));
                result=result with{ByGenerator=result.ByGenerator.Concat(dhw.ByGenerator).ToArray(),DhwDemandKilowattHours=dhw.DhwDemandKilowattHours,UnmetDhwKilowattHours=dhw.UnmetDhwKilowattHours};
            }
            var energy=result.ByGenerator.Sum(g=>g.CarrierInputKilowattHours);
            if(!double.IsFinite(energy)||energy<0)
                throw new InvalidOperationException("WP21-R2B-HOLD: unsourced generator carrier input");
            var direct=SettleDirect(p,hour,dt,result);
            if(direct?.Recovery is {} recovered && (!_recoveryPreview.TryGetValue(p.Index,out var preview)||Math.Abs(preview.TotalKwh-recovered.TotalKwh)>1e-8||Math.Abs(preview.ConvectiveKwh-recovered.ConvectiveKwh)>1e-8))
                throw DhwTankSource.Hold("recovered heat differs from accepted DHW dispatch");
            rows.Add(new HourReceipt(hour,p.Id,room,curve.NonRecoverableDistributionLossKilowattHours,
                heat+(direct?.Pipe?.GeneratorDeliveredKwh??direct?.DeliveredDhwKwh??0)+(direct?.Circulation?.GeneratorDeliveredKwh??0),energy,result.ByGenerator,"MODEL:WP21-R2B:"+p.Id){DirectDhw=direct,AhuHeatingCoil=coil,AhuHeatingCoils=_group is null?null:_heatingTrials.Values.OrderBy(x=>x.AhuId,StringComparer.Ordinal).ToArray(),HeatingBranches=_heatingBranches.Count>0?_branchTrial.Where(b=>p.Weights.ContainsKey(b.ZoneId)).ToArray():null});
            next.Add(p.Index,result.NextState);
        }
        return new Prepared(rows,next,tanks);
    }

    private CoolingRecovery.Receipt ComputeCoolingRecovery(DirectCooling.Unit c,double watts)
        =>CoolingRecovery.FromAccepted(c.Hydronic!.Physical,HydronicCooling.Settle(c.Hydronic.Physical,_hydronicTrial[c.ZoneId],watts));
    private DirectCooling.Hour SettleHydronic(DirectCooling.Unit c,int hour,double watts)
    {
        var h=HydronicCooling.Settle(c.Hydronic!.Physical,_hydronicTrial[c.ZoneId],watts);
        if(c.Hydronic.Physical.RecoveryZoneId is not null)
        {
            var r=CoolingRecovery.FromAccepted(c.Hydronic.Physical,h);
            if(!_coolingRecoveryUsed.TryGetValue(c.ZoneId,out var used)||Math.Abs(used.ConvectiveKwh-r.ConvectiveKwh)>1.1e-8||Math.Abs(used.RadiantKwh-r.RadiantKwh)>1.1e-8)
                throw new InvalidOperationException($"REF15B4-HF1C-HOLD: accepted cooling distribution heat differs from thermal matrix h={hour}, used={used?.TotalKwh:R}, actual={r.TotalKwh:R}");
            h=h with{Recovery=r with{MatrixAppliedKwh=used.TotalKwh}};
        }
        return new(hour,c.ZoneId,c.ReceiptId,h.RoomCoolingKwh,h.CompressorElectricityKwh,h.RejectionKwh){Hydronic=h,SharedGeneratorAllocation=c.SharedGeneratorCapacityKw.HasValue?true:null};
    }
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(_terminalCommitFault)
            throw new InvalidOperationException("WP23-R3.1-ATOMICITY-HOLD: terminal nested-commit failure");
        if(_dx.Values.Any(c=>c.DemandDrivenCapacity)&&(_dynamicCoolingAllocation is null||_dynamicCoolingUnits.Count!=_dx.Values.Count(c=>c.DemandDrivenCapacity)))
            throw new InvalidOperationException("HF1E-HOLD: unallocated discovery trial cannot be committed");
        if(_group is not null&&_groupAllocation is null)throw new InvalidOperationException("HF2C-GROUP-HOLD: discovery trial cannot commit");
        var fc=_fanCoilTrial?.Settle(accepted.DeliveredHvacWatts);
        if(_fanCoils is not null&&fc is null)throw new InvalidOperationException("HF2B-HF2-HOLD: missing accepted fan coil hour");
        var condensate=fc?.Terminals.ToDictionary(t=>t.ZoneId,t=>t.CondensateKg,StringComparer.Ordinal);
        if(condensate is not null)foreach(var (z,kg) in condensate)_=((PassiveAhu.CausalPreview)_inner).PreviewFanCoilHumidityRatio(hour,z,kg);
        _prepared=Prepare(hour,accepted); // fail BEFORE any physical controller advances
        var cooling=_dx.Values.Select(c=>c.Hydronic is not null?SettleHydronic(c,hour,Math.Max(0,-accepted.DeliveredHvacWatts[c.ZoneId])):DirectCooling.Settle(c,hour,_inputs[c.ZoneId].Boundary.DurationSeconds[hour]/3600d,_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour],Math.Max(0,-accepted.DeliveredHvacWatts[c.ZoneId]),_terminals[c.ZoneId].AvailableCoolingWatts[hour])).ToArray();
        var sharedUnits=_dx.Values.Where(c=>c.SharedGeneratorCapacityKw.HasValue).Select(c=>c.DemandDrivenCapacity?_dynamicCoolingUnits[c.ZoneId]:c).ToArray();
        var sharedCooling=sharedUnits.Length==0?null:SharedCooling.Settle(hour,sharedUnits,cooling.Where(c=>c.ReceiptId==sharedUnits[0].ReceiptId).ToArray(),_inputs[sharedUnits[0].ZoneId].Boundary.DurationSeconds[hour]/3600d);
        if(sharedCooling is not null&&_dynamicCoolingAllocation is not null)sharedCooling=sharedCooling with{DynamicAllocation=_dynamicCoolingAllocation};
        if(_group is not null)
        {
            var g=_groupTrial??throw new InvalidOperationException("HF2B-GROUP-HOLD: missing accepted group trial");
            var r=_prepared.Receipts.Single();var p=_plants.Single();var cold=_group.Cooling;
            // Reuse the qualified group validator before the EXISTING device transaction.
            // No second purchase ledger or generator dispatch is created.
            _=AhuEnergySettlement.Purchases(hour,p.Id,p.Generation.Generators.Single(),cold,_group.Branches,g,r.Generators.Single(),r.RoomHeatKwhByZone.Values.Sum(),r.NonRecoverableDistributionKwh,r.DirectDhw?.DeliveredDhwKwh??0);
            if(fc is not null)
            {
                if(fc.GeneratorId!=cold.GeneratorId||fc.NominalKw!=cold.NominalKw||Math.Abs(fc.AhuKwh-g.CoolingKwh)>1e-8||Math.Abs(fc.GeneratorCoolingKwh-g.CoolingKwh-fc.Terminals.Sum(t=>t.GeneratorKwh))>1e-8)throw CoolingCoil.Hold("group/fan coil accepted chiller mismatch");
                sharedCooling=new(hour,fc.GeneratorId,fc.NominalKw,1,fc.GeneratorCoolingKwh,fc.CompressorElectricKwh,fc.RejectionKwh,fc.Terminals.ToDictionary(t=>t.ZoneId,t=>t.GeneratorKwh,StringComparer.Ordinal)){FanCoils=fc,AhuCoolingCoils=g.Branches.Select(x=>x.Cooling).ToArray()};
            }
            else sharedCooling=new(hour,cold.GeneratorId,cold.NominalKw,1,g.CoolingKwh,g.CompressorKwh,g.RejectionKwh,new Dictionary<string,double>()){AhuCoolingCoils=g.Branches.Select(x=>x.Cooling).ToArray()};
        }
        else if(fc is not null)
        {
            var coil=LegacyCoolingTrial??throw CoolingCoil.Hold("missing accepted cooling coil");
            sharedCooling=new(hour,fc.GeneratorId,fc.NominalKw,1,fc.GeneratorCoolingKwh,fc.CompressorElectricKwh,fc.RejectionKwh,fc.Terminals.ToDictionary(t=>t.ZoneId,t=>t.GeneratorKwh,StringComparer.Ordinal)){FanCoils=fc,AhuCoolingCoil=coil};
        }
        else if(_rltOnly is {} rlt)
        {
            sharedCooling=AhuOnlyCoolingBinding.Settle(rlt,hour,_inputs.Values.First().Boundary.DurationSeconds[hour]/3600d,LegacyCoolingTrial??throw CoolingCoil.Hold("missing accepted RLT-only coil"));
        }
        else if(LegacyCoolingCoil is not null)
        {
            var coil=LegacyCoolingTrial??throw CoolingCoil.Hold("missing accepted cooling coil");
            if(sharedCooling is null||sharedCooling.GeneratorId!=coil.GeneratorId||sharedCooling.NominalKw!=coil.NominalGeneratorKw||
               sharedUnits.Sum(u=>u.CapacityKw)>coil.RemainingGeneratorKw+1e-10||sharedCooling.GeneratorCoolingKwh+coil.GeneratorKwh>sharedCooling.NominalKw*sharedCooling.DurationHours+1e-8)
                throw CoolingCoil.Hold("shared coil/terminal capacity exceeded");
            var electricity=coil.GeneratorKwh/sharedUnits[0].Eer;
            sharedCooling=sharedCooling with{AhuCoolingCoil=coil,GeneratorCoolingKwh=sharedCooling.GeneratorCoolingKwh+coil.GeneratorKwh,
                CompressorElectricityKwh=sharedCooling.CompressorElectricityKwh+electricity,RejectionKwh=sharedCooling.RejectionKwh+coil.GeneratorKwh+electricity};
        }
        var purchase=Ownership.Prepare(hour,_prepared.Receipts.SelectMany(r=>
            r.Generators.Select(g=>new AcceptedDeviceEnergyTransaction.Purchase(
                g.GeneratorId,_sharedOwners.GetValueOrDefault(g.GeneratorId,r.SystemId),_sharedOwners.ContainsKey(g.GeneratorId)?"ReversibleHeatingCoolingGenerator":r.Tank is not null?"SharedHeatingDhwStorageGenerator":r.DirectDhw?.IndependentGeneratorId==g.GeneratorId?"IndependentDhwGenerator":r.DirectDhw is not null&&r.DirectDhw.IndependentGeneratorId is null?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator",
                g.Carrier.ToString(),_sharedOwners.ContainsKey(g.GeneratorId)?ReversibleHeatPumpBinding.CombinePurchase(g,cooling.Single(c=>c.ReceiptId==g.GeneratorId)):g.CarrierInputKilowattHours)).Concat(r.DirectDhw?.Circulation is {} c?new[]{new AcceptedDeviceEnergyTransaction.Purchase(c.Requested.PumpId,r.SystemId,"DhwCirculationPump","Electricity",c.PumpElectricKwh)}:Array.Empty<AcceptedDeviceEnergyTransaction.Purchase>())).Concat(cooling.Where(c=>!_sharedOwners.ContainsKey(c.ReceiptId)&&(sharedCooling is null||c.ReceiptId!=sharedCooling.GeneratorId)).Select(c=>new AcceptedDeviceEnergyTransaction.Purchase(c.ReceiptId,_dxBuilding[c.ZoneId],c.Hydronic is null?"DXCoolingCompressor":"HydronicCoolingCompressor","Electricity",c.ElectricityKwh))).Concat(sharedCooling is null?Array.Empty<AcceptedDeviceEnergyTransaction.Purchase>():new[]{new AcceptedDeviceEnergyTransaction.Purchase(sharedCooling.GeneratorId,CoolingBuilding,"HydronicCoolingCompressor","Electricity",sharedCooling.CompressorElectricityKwh)}).Concat(cooling.Where(c=>c.IndoorFanReceiptId is not null).Select(c=>new AcceptedDeviceEnergyTransaction.Purchase(c.IndoorFanReceiptId!,_dxBuilding[c.ZoneId],"DXIndoorFan","Electricity",c.IndoorFanElectricityKwh!.Value))).Concat(cooling.Where(c=>c.Hydronic is not null).Select(c=>new AcceptedDeviceEnergyTransaction.Purchase(c.Hydronic!.PumpId,_dxBuilding[c.ZoneId],"CoolingCirculationPump","Electricity",c.Hydronic.PumpElectricityKwh))).Concat(AhuPumpPurchases()).Concat(HeatingPumpPurchases()).Concat(FanCoilPurchases(fc)));
        var crossPurchase=_crossService?.Prepare(hour,previousAirCelsius,accepted);
        try
        {
            PhysicalHourCommitCoordinator.CommitPrepared(Ownership,purchase,
                _crossService,crossPurchase,
                ()=>{if(condensate is null)_inner.CommitAcceptedHour(hour,previousAirCelsius,accepted);else ((PassiveAhu.CausalPreview)_inner).CommitAcceptedHourWithFanCoils(hour,previousAirCelsius,accepted,condensate);});
        }
        catch
        {
            _terminalCommitFault=true;
            throw;
        }
        // All entries have been preverified; no second Step or national posting.
        foreach(var (index,state) in _prepared.States)_states[index]=state;
        foreach(var (index,state) in _prepared.Tanks)_tankStates[index]=state;
        _accepted.AddRange(_prepared.Receipts);_acceptedCooling.AddRange(cooling);if(sharedCooling is not null)_acceptedSharedCooling.Add(sharedCooling);
        _next++;_available=null;_prepared=null;_previousAir=null;_recoveryPreview.Clear();_storagePreview.Clear();_storageUsed.Clear();_coolingRecoveryPreview.Clear();_coolingRecoveryUsed.Clear();
    }
}
