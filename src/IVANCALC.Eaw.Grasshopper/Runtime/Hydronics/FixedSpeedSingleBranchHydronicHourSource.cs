using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP-21 R2 Stage C, physically limited opt-in hydraulic branch. A frozen
/// single-emitter circuit with its own fixed-speed, demand-switched pump is
/// previewed with the REAL C.4 water/room kernel inside every native ISO52016
/// Picard candidate. Generator, pump and water source remain pure until the
/// ONE accepted thermal hour; no annual demand disaggregation or national posting.
/// Shared primary/secondary networks, heat storage, mixing valves, branches with
/// shared distribution UA and zone motor gains require a more general solver.
/// </summary>
public sealed class FixedSpeedSingleBranchHydronicHourSource : IIso52016IterativeMultizoneHourSource
{
    public sealed record HourReceipt(int PreparedHour,string SystemId,string ZoneId,
        string GeneratorId,string PumpId,double RoomHeatKwh,double GeneratedHeatKwh,
        double GeneratorCarrierKwh,double PumpElectricityKwh,double PumpHeatToWaterKwh,
        double FlowM3h,double SupplyC,double ReturnC,double PumpHeadKpa,
        double HourlyFirstLawResidualKwh,string Source)
    {
        public double EmitterOnHours {get;init;}
        public double EmitterOnPowerKw {get;init;}
        public double WaterExtractedKwh {get;init;}
        public H5056EnergyCarrier Carrier {get;init;}
    }
    private sealed record Circuit(int Index,string Id,string ZoneId,
        EawUniversalGenerationPlant Generation,EawResolvedHourlyHeatingCircuit HeatCurve,
        EawHourlyC4HydronicBoundary Emitter,EawHydraulicNetwork Pump,
        EawHourlyEmitterCapacitySchedule Terminal);
    private sealed record Trial(double AvailableWatts,double OnPowerKw,double OnLimitHours,
        double PumpPowerW,double HeadKpa,double FlowM3h,double SupplyC,double ReturnC,
        string GeneratorId,string PumpId);
    private sealed record Prepared(IReadOnlyList<HourReceipt> Receipts,
        IReadOnlyDictionary<int,EawHourlyGenerationState> NextStates);

    private readonly IIso52016IterativeMultizoneHourSource _inner;
    private readonly IReadOnlyDictionary<string,Iso52016HourlySolverInput> _inputs;
    private readonly IReadOnlyList<Circuit> _circuits;
    private readonly Dictionary<int,EawHourlyGenerationState> _states=new();
    private readonly List<HourReceipt> _accepted=new();
    internal AcceptedDeviceEnergyTransaction Ownership {get;}
    private readonly CrossServiceDeviceHourAdmission? _crossService;
    private bool _terminalCommitFault;
    private Dictionary<string,Trial>? _trial;
    private int _next;
    public Iso52016CoupledHourSettings CoupledSettings=>_inner.CoupledSettings;
    public IReadOnlyList<HourReceipt> AcceptedHours=>_accepted.AsReadOnly();
    public int InitializationHours {get;}
    public int AnnualHours {get;}
    public bool FullAcCertified=>false;
    public const string Boundary="WP21_R2C_REAL_C4_PUMP_GENERATOR_ISO_HOUR; " +
        "ONE_BRANCH_PER_PUMP; FIXED_SPEED; FULL_PUMP_HEAT_TO_WATER; ZERO_EXTERNAL_UA; " +
        "NO_STORAGE_NO_DHW_NO_SHARED_AHU_GENERATOR; H5050_H5059_AC_HOLD";

    public FixedSpeedSingleBranchHydronicHourSource(IIso52016IterativeMultizoneHourSource inner,
        EawBuildingSystems systems,EawIso52016HourlyMaterialization materialization)
        : this(inner,systems,materialization,null) { }

    internal FixedSpeedSingleBranchHydronicHourSource(IIso52016IterativeMultizoneHourSource inner,
        EawBuildingSystems systems,EawIso52016HourlyMaterialization materialization,
        CrossServiceDeviceHourAdmission? crossService)
    {
        _inner=inner??throw new ArgumentNullException(nameof(inner));
        _crossService=crossService;
        ArgumentNullException.ThrowIfNull(systems);
        ArgumentNullException.ThrowIfNull(materialization);
        _inputs=materialization.InputsByZoneId;
        if(_inputs.Count<2)throw Hold("MULTIZONE_REQUIRED");
        var first=_inputs.Values.First();
        InitializationHours=first.InitializationHours;AnnualHours=first.AnnualHours;
        var n=first.Boundary.Count;
        if(_inputs.Values.Any(x=>x.Boundary.Count!=n||x.InitializationHours!=InitializationHours||
            x.AnnualHours!=AnnualHours||x.Boundary.MonthIndexOneBased is null))
            throw Hold("CLOCK_MISMATCH");
        if(systems.HourlyC4HydronicBoundaries.Count!=_inputs.Count||
           systems.HourlySourceCouplingLinks.Count!=_inputs.Count||
           systems.HourlyEmitterAvailableCapacities.Count!=_inputs.Count)
            throw Hold("COMPLETE_FROZEN_CIRCUIT_ROSTER_REQUIRED");
        // A new, unsupported R8/R9 pump or separate auxiliary would own the same electricity.
        if(systems.FrozenPumps.Count>0||systems.PumpControls.Count>0||
           systems.PumpRoutings.Count>0||systems.HourlyEmissionAuxiliaryDevices.Count>0)
            throw Hold("COMPETING_PUMP_OWNER");
        var emitters=Unique(systems.HourlyC4HydronicBoundaries,x=>x.ZoneId);
        var terminals=Unique(systems.HourlyEmitterAvailableCapacities,x=>x.ZoneId);
        if(!emitters.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_inputs.Keys)||
           !terminals.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_inputs.Keys))
            throw Hold("TERMINAL_ZONE_OWNERSHIP_INCOMPLETE");
        var claimed=new HashSet<string>(StringComparer.Ordinal);
        var ownedPumps=new HashSet<string>(StringComparer.Ordinal);
        var ownedGenerators=new HashSet<string>(StringComparer.Ordinal);
        var plantIndexes=new HashSet<int>();
        var circuits=new List<Circuit>();
        foreach(var link in systems.HourlySourceCouplingLinks)
        {
            link.Validate();
            if(link.HeatingSystemIndex>=systems.Heating.Count||!plantIndexes.Add(link.HeatingSystemIndex)||
               link.AllocationWeights.Count!=1||Math.Abs(link.AllocationWeights.Values.Single()-1)>1e-9||
               link.EnableThermalFeedback||link.ThermalPipeSections.Count!=0)
                throw Hold("COMPLEX_OR_DUPLICATE_PLANT_TO_ZONE");
            var zone=link.AllocationWeights.Keys.Single();
            if(!_inputs.ContainsKey(zone)||!claimed.Add(zone))throw Hold("ZONE_OWNER_DUPLICATED");
            var data=systems.Heating[link.HeatingSystemIndex].Data;
            if(data?.ResolvedGenerationPlant is not { } generator ||
               data.ResolvedHourlyHeatingCircuit is not { } heating ||
               data.ResolvedHourlyStorage is not null||
               !data.ZoneIds.Select(z=>z.Value).SequenceEqual(new[]{zone}))
                throw Hold("FROZEN_PLANT_CIRCUIT_OR_STORAGE_UNSUPPORTED");
            UniversalGenerationRuntime.Validate(generator);
            heating.Validate();
            if(heating.NonRecoverableDistributionUaWattsPerKelvin is not 0)
                throw Hold("SHARED_DISTRIBUTION_LOSS_UNRESOLVED");
            if(generator.Generators.Count!=1||generator.Control.Mode!="Single"||
               generator.Generators[0].ServesDhw||
               !ownedGenerators.Add(generator.Generators[0].Id))
                throw Hold("GENERATOR_OWNER_OR_SHARED_DHW_UNRESOLVED");
            var pump=link.SharedHydraulicNetwork??throw Hold("PHYSICAL_PUMP_MISSING");
            pump.Validate(new[]{zone},n);
            if(!ownedPumps.Add(pump.PumpDeviceId)||pump.Branches.Count!=1||pump.ThreeWayConstantFlowBypass||
               pump.ThermalPartition is not { } partition||
               Math.Abs(partition.HeatToWaterFraction-1)>1e-9||
               Math.Abs(partition.HeatToConditionedZoneFraction)>1e-9||
               Math.Abs(partition.HeatToExternalFraction)>1e-9)
                throw Hold("PUMP_HEAT_LOCATION_OR_BRANCH_NETWORK_UNSUPPORTED");
            if(!emitters.TryGetValue(zone,out var boundary)||!terminals.TryGetValue(zone,out var terminal))
                throw Hold("C4_AND_TERMINAL_MISSING");
            boundary.Equipment.Validate();
            if(boundary.Equipment.Network is not null||
               boundary.Equipment.MixingValvePresent||
               boundary.Equipment.RatedPowerScope!="POWER_PER_ZONE_IDENTICAL"||
               boundary.FlowModulationPermitted||
               !Authored(boundary.Source)||
               boundary.SourceInletTemperatureC.Count!=n||
               boundary.SourceAvailableOnPowerKw.Count!=n||
               boundary.FlowAvailableFraction.Count!=n||
               boundary.AllowedOnFraction.Count!=n||
               boundary.SourceInletTemperatureC.Any(x=>!double.IsFinite(x))||
               boundary.SourceAvailableOnPowerKw.Any(x=>!double.IsFinite(x)||x<0)||
               boundary.FlowAvailableFraction.Any(x=>!double.IsFinite(x)||x<0||x>1)||
               boundary.AllowedOnFraction.Any(x=>!double.IsFinite(x)||x<0||x>1))
                throw Hold("UNSUPPORTED_C4_FLOW_OR_CLOCK");
            if(!Authored(terminal.Source)||terminal.AvailableHeatingWatts.Count!=n||
               terminal.AvailableCoolingWatts.Count!=n||
               terminal.AvailableHeatingWatts.Any(x=>!double.IsFinite(x)||x<0)||
               terminal.AvailableCoolingWatts.Any(x=>!double.IsFinite(x)||x<0))
                throw Hold("INVALID_TERMINAL_OWNERSHIP");
            circuits.Add(new Circuit(link.HeatingSystemIndex,"HeatingSystem-"+(link.HeatingSystemIndex+1),
                zone,generator,heating,boundary,pump,terminal));
        }
        if(!claimed.SetEquals(_inputs.Keys))throw Hold("UNOWNED_ZONE");
        _circuits=circuits;
        Ownership=new AcceptedDeviceEnergyTransaction(circuits.SelectMany(c=>new[]{
            new AcceptedDeviceEnergyTransaction.Device(c.Generation.Generators[0].Id,
                c.ZoneId,"SpaceHeatingGenerator",c.Generation.Generators[0].Carrier.ToString(),
                c.Generation.Generators[0].Provenance),
            new AcceptedDeviceEnergyTransaction.Device(c.Pump.PumpDeviceId,
                c.ZoneId,"HeatingCirculationPump","Electricity","MODEL:WP21-R2C:PHYSICAL_PUMP")
        }),n);
    }
    private static bool Authored(string? source)=>source is not null&&
        (source.StartsWith("MODEL:",StringComparison.Ordinal)||
         source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
         source.StartsWith("MEASURED:",StringComparison.Ordinal));
    private static Dictionary<string,T> Unique<T>(IReadOnlyList<T> values,Func<T,string> id)
    {
        var d=new Dictionary<string,T>(StringComparer.Ordinal);
        foreach(var v in values)if(!d.TryAdd(id(v),v))throw Hold("DUPLICATE_DEVICE_ZONE");
        return d;
    }
    private static InvalidOperationException Hold(string message)=>
        new("WP21-R2C-HOLD:"+message);
    private Trial Evaluate(Circuit c,int hour,double roomC)
    {
        var input=_inputs[c.ZoneId];
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.evaluate","hydronic",c.ZoneId,
            "roomTemperatureC",roomC,"C4_AND_PUMP_PREVIEW_NO_COMMIT");
        var dt=input.Boundary.DurationSeconds[hour]/3600d;
        var outside=input.Boundary.OutdoorAirTemperatureCelsius[hour];
        if(!double.IsFinite(dt)||Math.Abs(dt-1)>1e-9||!double.IsFinite(outside)||!double.IsFinite(roomC))
            throw Hold("INVALID_HOURLY_PHYSICAL_STATE");
        var generatorId=c.Generation.Generators[0].Id;
        var empty=new Trial(0,0,0,0,0,0,0,roomC,generatorId,c.Pump.PumpDeviceId);
        if(outside>=c.HeatCurve.HeatingLimitOutdoorTemperatureCelsius ||
           c.Emitter.AllowedOnFraction[hour]<=0 ||c.Pump.PumpAvailableDutyByHour[hour]<=0||
           c.Emitter.FlowAvailableFraction[hour]<=0 ||
           c.Emitter.SourceAvailableOnPowerKw[hour]<=0)return empty;
        var curve=HourlyHeatingCircuitRuntime.Evaluate(c.HeatCurve,outside,1,dt);
        var supply=c.Emitter.SourceInletTemperatureC[hour];
        if(Math.Abs(supply-curve.GeneratorRequiredSupplyTemperatureCelsius)>0.05)
            throw Hold("FROZEN_WATER_SUPPLY_DISAGREES_WITH_GENERATOR_CURVE");
        if(supply<=roomC)return empty;
        var emitters=new Dictionary<string,EawHourlyC4HydronicBoundary>(StringComparer.Ordinal)
            {[c.ZoneId]=c.Emitter};
        var demand=new Dictionary<string,double>(StringComparer.Ordinal){{c.ZoneId,1}};
        var point=global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve(c.Pump,demand,emitters,hour,
            input.Boundary.Count,dt);
        if(point.TotalFlowM3h<=0||point.ElectricalPowerW<=0)throw Hold("PUMP_NO_VALID_OPERATING_POINT");
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.pump.preview","hydronic",c.ZoneId,
            "flowM3h",point.TotalFlowM3h,"NATIVE_C3_OPERATING_POINT");
        var e=c.Emitter.Equipment;
        var nominal=e.NominalEmitterPowerKw/(e.WaterVolumetricHeatCapacityKwhPerM3K*e.NominalWaterDeltaK);
        var fraction=point.BranchFlowM3h[c.ZoneId]/nominal;
        if(fraction>c.Emitter.FlowAvailableFraction[hour]+1e-8||fraction>1+1e-8)
            throw Hold("PHYSICAL_PUMP_FLOW_EXCEEDS_EMITTER_RATING");
        var on=global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(roomC,supply,
            e.NominalEmitterPowerKw,e.NominalMeanWaterToAirDeltaK,e.NominalWaterDeltaK,
            e.EmitterExponent,e.WaterVolumetricHeatCapacityKwhPerM3K,
            e.MaximumEmitterFlowTemperatureC,false,fraction);
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.emitter.preview","hydronic",c.ZoneId,
            "emitterPowerKw",on.HeatPowerKw,"NATIVE_C4_ROOM_WATER_COUPLING");
        var plant=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(c.Generation,
            new EawHourlyGenerationRequest(dt,outside,1e9,supply),_states.GetValueOrDefault(c.Index));
        var maxGenerationKw=plant.DeliveredHeatKilowattHours/dt;
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.generator.preview","hydronic",c.ZoneId,
            "availableHeatKw",maxGenerationKw,"NATIVE_STAGE_H_PROBE_NO_COMMIT");
        var pumpHeatKw=point.ElectricalPowerW/1000d;
        if(on.HeatPowerKw>Math.Min(c.Emitter.SourceAvailableOnPowerKw[hour],maxGenerationKw+pumpHeatKw)+1e-7)
            throw Hold($"FIXED_FLOW_SOURCE_POWER_INSUFFICIENT:zone={c.ZoneId},hour={hour},outside={outside:R},supply={supply:R},room={roomC:R},on={on.HeatPowerKw:R},gen={maxGenerationKw:R},pump={pumpHeatKw:R}");
        var limit=Math.Min(c.Emitter.AllowedOnFraction[hour],point.DutyFraction);
        var watts=Math.Min(c.Terminal.AvailableHeatingWatts[hour],1000*on.HeatPowerKw*limit);
        return new Trial(watts,on.HeatPowerKw,limit,point.ElectricalPowerW,
            point.PumpHeadKpa,point.TotalFlowM3h,supply,on.ReturnTemperatureC,generatorId,c.Pump.PumpDeviceId);
    }
    private Iso52016MultizoneHourPreview Decorate(Iso52016MultizoneHourPreview source,
        IReadOnlyDictionary<string,Trial> trials)
    {
        var result=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (zone,existing) in source.ByZone)
        {
            if(existing.ActualAvailableHeatingWatts.HasValue||existing.PlantCapacitySourceId is not null)
                throw Hold("COMPETING_SOURCE_CAPACITY_OWNER");
            var c=_circuits.Single(x=>x.ZoneId==zone);
            result.Add(zone,existing with {
                ActualAvailableHeatingWatts=trials[zone].AvailableWatts,
                ActualAvailableCoolingWatts=c.Terminal.AvailableCoolingWatts[_next],
                PlantCapacitySourceId="MODEL:WP21-R2C:HYDRONIC:"+c.Id+":"+zone
            });
        }
        return new(_next,result);
    }
    public Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(_terminalCommitFault)throw Hold("POST_NESTED_COMMIT_FAILURE_TERMINAL");
        if(hour!=_next||_trial is not null)throw Hold("NONSEQUENTIAL_PREVIEW");
        _trial=_circuits.ToDictionary(c=>c.ZoneId,c=>Evaluate(c,hour,previousAirCelsius[c.ZoneId]),
            StringComparer.Ordinal);
        return Decorate(_inner.Preview(hour,previousAirCelsius),_trial);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(_terminalCommitFault)throw Hold("POST_NESTED_COMMIT_FAILURE_TERMINAL");
        if(hour!=_next||iteration<1||_trial is null)throw Hold("CANDIDATE_WITHOUT_PREVIEW");
        _trial=_circuits.ToDictionary(c=>c.ZoneId,c=>Evaluate(c,hour,provisionalAirCelsius[c.ZoneId]),
            StringComparer.Ordinal);
        return Decorate(_inner.PreviewCandidate(hour,previousAcceptedAirCelsius,
            provisionalAirCelsius,provisionalMeanRadiantCelsius,iteration),_trial);
    }
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(_terminalCommitFault)throw Hold("POST_NESTED_COMMIT_FAILURE_TERMINAL");
        if(hour!=_next||_trial is null)throw Hold("ACCEPT_WITHOUT_CONVERGENCE");
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.commit.prepare","hydronic",
            quantity:"circuits",value:_circuits.Count);
        var prepared=new List<HourReceipt>();
        var next=new Dictionary<int,EawHourlyGenerationState>();
        foreach(var c in _circuits)
        {
            var trial=Evaluate(c,hour,accepted.AirTemperatureCelsius[c.ZoneId]);
            var dt=_inputs[c.ZoneId].Boundary.DurationSeconds[hour]/3600d;
            var room=Math.Max(0,accepted.DeliveredHvacWatts[c.ZoneId])*dt/1000d;
            if(room>Math.Min(trial.AvailableWatts,_trial[c.ZoneId].AvailableWatts)*dt/1000+0.002)
                throw Hold("ACCEPTED_ISO_EXCEEDS_WATER_CAPACITY");
            var onHours=room>0?room/trial.OnPowerKw:0;
            if(!double.IsFinite(onHours)||onHours>trial.OnLimitHours+0.001)
                throw Hold("EMITTER_DUTY_EXCEEDED");
            // A sub-watt Picard acceptance tolerance must never extend an actual
            // physical pump ON period beyond its frozen available duty.
            onHours=Math.Min(onHours,trial.OnLimitHours);
            var pumpKwh=trial.PumpPowerW*onHours/1000;
            if(room>0&&pumpKwh>room+1e-8)throw Hold("PUMP_WATER_HEAT_EXCEEDS_ROOM_EXTRACTION");
            var genRequest=Math.Max(0,room-pumpKwh);
            var outside=_inputs[c.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour];
            var step=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(c.Generation,
                new EawHourlyGenerationRequest(dt,outside,genRequest/dt,
                    trial.SupplyC>0?trial.SupplyC:c.HeatCurve.DesignSupplyTemperatureCelsius),
                _states.GetValueOrDefault(c.Index));
            var generated=step.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
            if(step.UnmetHeatingKilowattHours>1e-7||Math.Abs(generated-genRequest)>1e-7)
                throw Hold("GENERATOR_CANNOT_SUPPLY_ACCEPTED_C4_HEAT");
            var carrier=step.ByGenerator.Sum(x=>x.CarrierInputKilowattHours);
            var residual=generated+pumpKwh-room;
            if(!double.IsFinite(carrier)||carrier<0||Math.Abs(residual)>1e-7)
                throw Hold("GENERATOR_PUMP_EMITTER_FIRST_LAW");
            prepared.Add(new HourReceipt(hour,c.Id,c.ZoneId,trial.GeneratorId,trial.PumpId,
                room,generated,carrier,pumpKwh,pumpKwh,
                onHours>0?trial.FlowM3h:0,trial.SupplyC,
                onHours>0?trial.ReturnC:trial.SupplyC,
                onHours>0?trial.HeadKpa:0,residual,"MODEL:WP21-R2C:ACCEPTED_HOUR")
            {EmitterOnHours=onHours,EmitterOnPowerKw=trial.OnPowerKw,WaterExtractedKwh=room,
             Carrier=step.ByGenerator.Single().Carrier});
            next.Add(c.Index,step.NextState);
        }
        // The physical device-hour owner verifies the COMPLETE frozen roster,
        // carrier and purchase BEFORE advancing any nested controller.
        var purchase=Ownership.Prepare(hour,prepared.SelectMany(r=>new[]{
            new AcceptedDeviceEnergyTransaction.Purchase(r.GeneratorId,r.ZoneId,
                "SpaceHeatingGenerator",r.Carrier.ToString(),r.GeneratorCarrierKwh),
            new AcceptedDeviceEnergyTransaction.Purchase(r.PumpId,r.ZoneId,
                "HeatingCirculationPump","Electricity",r.PumpElectricityKwh)
        }));
        // All individual physical steps and identity ownership are preverified.
        var crossPurchase=_crossService?.Prepare(hour,previousAirCelsius,accepted);
        try
        {
            PhysicalHourCommitCoordinator.CommitPrepared(Ownership,purchase,
                _crossService,crossPurchase,
                ()=>_inner.CommitAcceptedHour(hour,previousAirCelsius,accepted));
        }
        catch
        {
            _terminalCommitFault=true;
            throw;
        }
        Iso52016RuntimeObservation.Emit(hour,0,"hydronic.commit.confirmed","hydronic",
            quantity:"receipts",value:prepared.Count);
        foreach(var (id,value) in next)_states[id]=value;
        _accepted.AddRange(prepared);
        _trial=null;_next++;
    }
}
