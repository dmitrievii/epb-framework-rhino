using Dispatch = IVANCALC.Eaw.Core.TechnicalSystems.EawGeneratorDispatch;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

public static class HourlyHeatGenerationDispatcher
{
    /// <summary>Sequential calculation retains controller state between successive
    /// intervals. Caller supplies demands from the actual building/plant coupled model;
    /// never disaggregates monthly demand into invented hours.</summary>
    public static IReadOnlyList<EawHourlyGenerationResult> ExecuteSeries(
        EawUniversalGenerationPlant plant,IReadOnlyList<EawHourlyGenerationRequest> steps,
        EawHourlyGenerationState? initialState=null)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var output=new EawHourlyGenerationResult[steps.Count];
        var previous=initialState;
        for(var i=0;i<steps.Count;i++)
        {
            output[i]=Step(plant,steps[i],previous);
            previous=output[i].NextState;
        }
        return Array.AsReadOnly(output);
    }

    private const double Tol=1e-8;
    private sealed record Point(double PowerKilowatts,double? Cop,double Efficiency,string Method);

    public static EawHourlyGenerationResult Step(
        EawUniversalGenerationPlant plant,EawHourlyGenerationRequest input,
        EawHourlyGenerationState? previousState=null)
    {
        UniversalGenerationRuntime.Validate(plant);
        foreach(var (name,v) in new[]{("duration",input.DurationHours),
            ("outdoor temperature",input.OutdoorTemperatureCelsius),
            ("heating demand",input.HeatingDemandKilowatts),
            ("DHW demand",input.DhwDemandKilowatts),
            ("heating sink",input.HeatingSinkTemperatureCelsius),
            ("DHW sink",input.DhwSinkTemperatureCelsius)})
            if(!double.IsFinite(v) || (name is "duration" or "heating demand" or "DHW demand") && v<0)
                throw new ArgumentOutOfRangeException(nameof(input),$"REPAIR5-HOURLY-001: {name} invalid.");
        if(input.DurationHours<=0)throw new ArgumentOutOfRangeException(nameof(input.DurationHours));
        var c=plant.Control;
        var primary=plant.Generators.Single(g=>g.Id==c.PrimaryGeneratorId);
        var secondary=c.SecondaryGeneratorId is not null ? plant.Generators.Single(g=>g.Id==c.SecondaryGeneratorId) : null;
        var condition=PrimaryPermission(c,input.OutdoorTemperatureCelsius,previousState,input.DurationHours);
        var primaryAllowed=condition.Enabled;
        if(primary.MinimumSourceOperatingTemperatureCelsius is { } minimumSource &&
           (input.ExplicitHeatPumpSourceTemperatureCelsius??input.OutdoorTemperatureCelsius)<minimumSource)
            primaryAllowed=false;
        if(primary.MaximumSinkOperatingTemperatureCelsius is { } maxSink &&
           input.HeatingSinkTemperatureCelsius>maxSink && input.DhwSinkTemperatureCelsius>maxSink)
            primaryAllowed=false;
        var backupAllowed=secondary is not null && (c.Mode=="Alternative" ? !primaryAllowed :
            Dispatch.SecondaryOwnsTemperature(input.OutdoorTemperatureCelsius,c.BivalenceOutdoorTemperatureCelsius!.Value,false) || !primaryAllowed);
        // Below a part-parallel HP cutout, the secondary must carry the whole load.
        if(c.Mode=="PartParallel" && Dispatch.SecondaryOwnsTemperature(input.OutdoorTemperatureCelsius,c.HeatPumpCutoutOutdoorTemperatureCelsius!.Value,true))
        { primaryAllowed=false;backupAllowed=true; }
        var byId=plant.Generators.ToDictionary(g=>g.Id,g=>new MutableOutput(g),StringComparer.Ordinal);
        var budget=plant.Generators.ToDictionary(g=>g.Id,g=>1.0,StringComparer.Ordinal);
        var demandD=input.DhwDemandKilowatts;
        var demandH=input.HeatingDemandKilowatts;
        // DHW priority on a shared generator: the same physical machine cannot
        // deliver its rated output twice to Heating and DHW in one hour.
        Serve(ref demandD,true,input.DhwSinkTemperatureCelsius);
        Serve(ref demandH,false,input.HeatingSinkTemperatureCelsius);
        var results=byId.Values.Select(x=>x.Finish()).ToArray();
        var output=new EawHourlyGenerationResult(results,input.HeatingDemandKilowatts*input.DurationHours,
            input.DhwDemandKilowatts*input.DurationHours,Math.Max(0,demandH)*input.DurationHours,
            Math.Max(0,demandD)*input.DurationHours,
            new EawHourlyGenerationState(primaryAllowed,condition.Elapsed),c.Mode,
            "PHYSICAL_GENERATOR_ONLY; not a normative H5056 monthly result; no fabricated cycling, exchanger or distribution losses");
        new Dispatch.ServiceBalance(output.HeatingDemandKilowattHours,results.Sum(x=>x.HeatingHeatKilowattHours),output.UnmetHeatingKilowattHours).Verify(1e-6);
        new Dispatch.ServiceBalance(output.DhwDemandKilowattHours,results.Sum(x=>x.DhwHeatKilowattHours),output.UnmetDhwKilowattHours).Verify(1e-6);
        return output;

        void Serve(ref double demand,bool dhw,double sink)
        {
            if(demand<=Tol)return;
            if(primaryAllowed) Take(primary,ref demand,dhw,sink);
            if(backupAllowed && secondary is not null && demand>Tol)Take(secondary,ref demand,dhw,sink);
        }
        void Take(EawUniversalGenerator gen,ref double remaining,bool dhw,double sink)
        {
            if(dhw && !gen.ServesDhw || !dhw && !gen.ServesHeating) return;
            if(gen.MaximumSinkOperatingTemperatureCelsius is { } maxSink && sink>maxSink) return;
            if(gen.MinimumSourceOperatingTemperatureCelsius is { } minSource &&
               (input.ExplicitHeatPumpSourceTemperatureCelsius??input.OutdoorTemperatureCelsius)<minSource)return;
            var point=EvaluatePoint(gen,input.OutdoorTemperatureCelsius,sink,
                input.ExplicitHeatPumpSourceTemperatureCelsius);
            var max=point.PowerKilowatts*budget[gen.Id];
            var supply=Math.Min(remaining,Math.Max(0,max));
            if(supply<=Tol)return;
            // Capacity fractions across different sink temperatures are conserved.
            budget[gen.Id]=Math.Max(0,budget[gen.Id]-supply/point.PowerKilowatts);
            byId[gen.Id].Add(supply*input.DurationHours,dhw,point);
            remaining-=supply;
        }
    }

    private static (bool Enabled,double Elapsed) PrimaryPermission(
        EawUniversalGenerationControl control,double outdoor,
        EawHourlyGenerationState? prev,double hours)
    {
        if(control.Mode=="Single")return (true,(prev?.HoursSincePrimaryTransition??0)+hours);
        // Parallel mode keeps the primary HP permitted across the entire bin range;
        // a separate manufacturer minimum-source limit may further block it.
        if(control.Mode=="Parallel")return (true,(prev?.HoursSincePrimaryTransition??0)+hours);
        var threshold=control.Mode=="PartParallel"
            ? control.HeatPumpCutoutOutdoorTemperatureCelsius!.Value
            : control.BivalenceOutdoorTemperatureCelsius!.Value;
        var half=control.TemperatureHysteresisKelvin*0.5;
        var currentlyOn=prev?.PrimaryEnabled??(outdoor>=threshold);
        var desired=currentlyOn ? outdoor>=threshold-half : outdoor>=threshold+half;
        if(prev is not null && desired!=currentlyOn)
        {
            var dwell=currentlyOn?control.MinimumOnTimeHours:control.MinimumOffTimeHours;
            if(prev.HoursSincePrimaryTransition<dwell) desired=currentlyOn;
        }
        var elapsed=prev is not null && desired!=currentlyOn ? hours :
            (prev?.HoursSincePrimaryTransition??0)+hours;
        return(desired,elapsed);
    }

    private static Point EvaluatePoint(EawUniversalGenerator gen,double outdoor,double sink,double? overrideSource)
    {
        if(gen.RatedThermalPowerKilowatts is not { } rated || rated<=0)
            throw new InvalidOperationException($"REPAIR5-HOURLY-002: {gen.Id} missing rated power: cannot dispatch hourly.");
        var power=rated;
        if(gen.Kind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump)
        {
            if(gen.HeatPumpFamily is not { } family || gen.ThermodynamicQualityFactor is not { } f0)
                throw new InvalidOperationException($"REPAIR5-HOURLY-003: {gen.Id} missing verified H5056 heat-pump family or Table-41 Gütegrad.");
            H5056HeatPumpTechnologyRegistry.EnsureExecutable(family);
            var source=overrideSource??H5056HeatPumpTable45.SourceTemperatureCelsius(family,outdoor);
            power=H5056HeatPumpTable43.ThermalCapacityKilowatts(family,rated,sink,source);
            var cop=H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(f0,sink,source);
            if(cop<=1) throw new InvalidOperationException($"REPAIR5-HOURLY-004: {gen.Id} COP<=1: cannot attribute nonnegative environmental heat without a special electric-heating branch.");
            if(gen.AbsoluteThermalPowerLimitKilowatts is { } hard)power=Math.Min(power,hard);
            // Deliberately NOT applying the H5056 MONTHLY f_pl or EN14825 cycling
            // penalty here: that would be a fabricated hourly cycling model.
            return new(power,cop,1,$"H5056 Table41/43/45 full-load physics; source={source:0.###}°C; no cycling/auxiliary claim");
        }
        if(gen.AbsoluteThermalPowerLimitKilowatts is { } limit)power=Math.Min(power,limit);
        if(gen.DeclaredAvailablePowerAtDesignPointKilowatts is { } design)
            power=Math.Min(power,design); // Constant point cap for non-HP until equipment map is supplied.
        if(gen.ConversionEfficiency is not { } eta)
            throw new InvalidOperationException($"REPAIR5-HOURLY-005: {gen.Id} has no supported source-specific heat conversion model.");
        return new(power,null,eta,gen.Kind switch
        {
            H5056GeneratorKind.DistrictHeating => "District building-import boundary; H5056 exchanger/network losses EXCLUDED",
            H5056GeneratorKind.DirectElectric => "Direct electric conversion; auxiliary excluded",
            _ => "Declared or H5056 Section18 full-load conversion; no unverified cycling/standby losses"
        });
    }

    private sealed class MutableOutput
    {
        private readonly EawUniversalGenerator _g;
        private double _heating,_dhw,_input,_environment,_loss;
        private double? _copH,_copD,_availableH;
        private readonly List<string> _methods=new();
        public MutableOutput(EawUniversalGenerator g){_g=g;}
        public void Add(double heat,bool dhw,Point point)
        {
            if(dhw){_dhw+=heat;_copD=point.Cop;}
            else {_heating+=heat;_copH=point.Cop;_availableH=point.PowerKilowatts;}
            var electricalOrFuel=heat/(point.Cop??point.Efficiency);
            _input+=electricalOrFuel;
            if(point.Cop is not null)_environment+=heat-electricalOrFuel;
            else _loss+=electricalOrFuel-heat;
            _methods.Add(point.Method);
        }
        public EawHourlyGeneratorEnergy Finish() => new(_g.Id,_g.Carrier,_heating,_dhw,_input,
            _environment,_loss,_copH,_copD,_availableH,string.Join(" | ",_methods.Distinct()));
    }
}
