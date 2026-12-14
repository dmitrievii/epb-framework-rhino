using System.Globalization;
using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

// WP-23 R7C: explicit opt-in physical plant; never retroactively changes the
// frozen R7B generation calculation or AT national monthly assessment.
[Flags]
public enum GeneratorService { None=0, Heating=1, Cooling=2, Dhw=4 }
public enum GeneratorTechnology { HeatPump, Chiller, Boiler, DirectElectric, DistrictHeat, DistrictCool }
public enum GeneratorPerformanceMethod { Constant, ManufacturerMap }
public enum GeneratorArrangement { Independent, ParallelStaged, BivalentAlternative, BivalentParallel, SerialBooster }
public enum GeneratorDispatchStrategy { CapacityBased, MinimiseCarrierInput }
public enum GeneratorEnergyBoundary { CompressorOnly, WholeUnitIncludingAuxiliaries, ThermalNetworkImport, FuelLowerHeatingValue }

/// <summary>EN 14511-style source/sink temperature test point. Source temperature is outdoor
/// air / geothermal / heat rejection condition, and sink is the water-side reference
/// temperature per the explicit evidence; never infer inlet/outlet from a label.</summary>
public sealed record GeneratorMapPoint(double SourceCelsius, double SinkCelsius,
    double AvailableCapacityKw, double CopOrEer, string RatingLabel);
public sealed record GeneratorPartLoadPoint(double Fraction, double CopOrEerFactor);
public sealed record GeneratorPerformance(
    GeneratorPerformanceMethod Method,
    double? ConstantCapacityKw,
    double? ConstantCopOrEer,
    IReadOnlyList<GeneratorMapPoint>? MapPoints,
    GeneratorEnergyBoundary Boundary,
    string Evidence,
    IReadOnlyList<GeneratorPartLoadPoint>? PartLoadFactors=null,
    double? MinimumModulationFraction=null)
{
    public double? MaximumSinkCelsius { get; init; }
    public double? MinimumSourceCelsius { get; init; }
    public double? AuxiliaryKw { get; init; }
    public string? AuxiliaryDeviceId { get; init; }
}

/// <summary>A single physical unit with a unique identity, even if H, C and DHW share it.
/// Heating and DHW use the same source-backed heating performance (different sinks).
/// SourceGeneratorId denotes a BOOSTER with upstream heat at IntermediateSinkCelsius.</summary>
public sealed record GeneratorInstalledBoilerSource(string FuelClass,string BoilerFamily,int ConstructionYear,
    double NominalPowerKilowatts,bool? CombinationHasSmallStorage,string Evidence)
{
    // Broad fuel class is not a declaration of the exact purchased carrier.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ExactFuelCarrierId { get; init; }
}

public sealed record PhysicalGenerator(
    string Id, GeneratorTechnology Technology, GeneratorService Services,
    GeneratorPerformance? HeatingPerformance, GeneratorPerformance? CoolingPerformance,
    string? SourceGeneratorId=null, double? IntermediateSinkCelsius=null)
{
    public GeneratorInstalledBoilerSource? InstalledBoilerSource { get; init; }
    public bool AllowsSimultaneousHeatingAndCooling { get; init; } = false;
    // Explicit source-evidenced subhour changeover between 35C space-heating and
    // 65C DHW sinks. Default false; no dual instantaneous water outlet assumed.
    public bool AllowsIntraHourHeatingDhwSwitch { get; init; } = false;
    public string? IntraHourSwitchEvidence { get; init; }
    public bool Enabled { get; init; } = true;
    public string? HeatingCircuitId { get; init; }
    public string? CoolingCircuitId { get; init; }
    public string? DhwStorageId { get; init; }
    public string[]? HeatingCircuitIds { get; init; }
    public string[]? CoolingCircuitIds { get; init; }
    public IReadOnlyList<string> CircuitIds(GeneratorService service) => service switch
    {
        GeneratorService.Heating => HeatingCircuitIds ?? (HeatingCircuitId is null ? [] : [HeatingCircuitId]),
        GeneratorService.Cooling => CoolingCircuitIds ?? (CoolingCircuitId is null ? [] : [CoolingCircuitId]),
        _ => []
    };
}

public sealed record PhysicalGenerationPlant(
    IReadOnlyList<PhysicalGenerator> Generators,
    GeneratorArrangement Arrangement,
    GeneratorDispatchStrategy Strategy,
    string Evidence)
{
    public string? PrimaryGeneratorId { get; init; }
    public double? BivalenceOutdoorCelsius { get; init; }
    public double? PrimaryCutoutOutdoorCelsius { get; init; }
    public GeneratorService[] Priority { get; init; } = {GeneratorService.Dhw,GeneratorService.Heating,GeneratorService.Cooling};
    public bool DemandOptimisedSupplyTemperature { get; init; }
    public double? SupplyTemperatureSafetyMarginKelvin { get; init; }
}

/// <summary>Sink temperatures are outputs of Distribution/emitter or DHW charging requests.
/// Generation may reject infeasible temperatures, never overwrite a distribution controller.
/// Cooling sink = chilled-water operating point; may require separate dewpoint protection.</summary>
public sealed record GeneratorHourRequest(
    double DurationHours,double OutdoorCelsius,
    double HeatingDemandKw,double CoolingDemandKw,double DhwDemandKw,
    double HeatingSinkCelsius,double CoolingSinkCelsius,double DhwSinkCelsius);

/// <summary>Non-posting decomposition captured at the actual conversion operator.
/// Shared auxiliary energy and intermediate generation remain unallocated to final services.</summary>
public readonly record struct GeneratorServiceCarrierReceipt(double HeatingKwh,double CoolingKwh,double DhwKwh,double IntermediateKwh,double SharedAuxiliaryKwh)
{
    public double TotalKwh=>HeatingKwh+CoolingKwh+DhwKwh+IntermediateKwh+SharedAuxiliaryKwh;
    public void Validate(double total)
    {
        if(new[]{HeatingKwh,CoolingKwh,DhwKwh,IntermediateKwh,SharedAuxiliaryKwh,total}.Any(v=>!double.IsFinite(v)||v<0)||Math.Abs(TotalKwh-total)>1e-8*Math.Max(1,total))
            throw new InvalidOperationException("REF3D-HOLD: Service carrier decomposition does not close");
    }
}

public sealed record GeneratorUnitHour(
    string Id,GeneratorTechnology Technology,
    double HeatingKwh,double CoolingKwh,double DhwKwh,
    double IntermediateExportKwh,double CarrierInputKwh,
    double EnvironmentalHeatKwh,double HeatRejectionKwh,double ConversionLossKwh,
    string Method)
{
    public double IntermediateImportKwh {get;init;}
    public GeneratorServiceCarrierReceipt? ServiceCarrier {get;init;}
}

public sealed record GeneratorHourResult(IReadOnlyList<GeneratorUnitHour> Units,
    double HeatingDemandKwh,double CoolingDemandKwh,double DhwDemandKwh,
    double UnmetHeatingKwh,double UnmetCoolingKwh,double UnmetDhwKwh,
    string PhysicsBoundary)
{
    public double HeatingDeliveredKwh=>Units.Sum(x=>x.HeatingKwh);
    public double CoolingDeliveredKwh=>Units.Sum(x=>x.CoolingKwh);
    public double DhwDeliveredKwh=>Units.Sum(x=>x.DhwKwh);
    public double TotalCarrierInputKwh=>Units.Sum(x=>x.CarrierInputKwh);
}

public static class GenerationPlantValidator
{
    public static PhysicalGenerationPlant ReadAndValidate(string json)
    {
        if(string.IsNullOrWhiteSpace(json)) throw new ArgumentException("R7C plant JSON is empty");
        var plant=JsonSerializer.Deserialize<PhysicalGenerationPlant>(json,new JsonSerializerOptions {PropertyNameCaseInsensitive=true,
            Converters={new System.Text.Json.Serialization.JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)}})
            ?? throw new ArgumentException("R7C plant definition is null");
        Validate(plant);
        return plant;
    }
    public static string ToJson(PhysicalGenerationPlant plant)
    {
        Validate(plant);
        return JsonSerializer.Serialize(plant,new JsonSerializerOptions {WriteIndented=true,
            Converters={new System.Text.Json.Serialization.JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)}});
    }
    public static void Validate(PhysicalGenerationPlant p)
    {
        ArgumentNullException.ThrowIfNull(p);
        Require(p.Generators is {Count:>0 and <=8},"R7C-001","Between one and eight physical generators required");
        var ids=p.Generators.Select(x=>x.Id).ToArray();
        Require(ids.All(x=>!string.IsNullOrWhiteSpace(x))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,
            "R7C-002","Unique nonempty physical IDs required");
        Require(!string.IsNullOrWhiteSpace(p.Evidence),"R7C-003","Plant source/provenance required");
        if(p.SupplyTemperatureSafetyMarginKelvin is { } margin)Require(double.IsFinite(margin)&&margin>=0&&margin<=20,"R7C-004","Bad safety margin");
        Require(p.Priority is {Length:3} && p.Priority.Distinct().Count()==3 &&
            p.Priority.ToHashSet().SetEquals(new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw}),"R7C-005","Priority must list three unique services");
        var links=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var g in p.Generators)
        {
            foreach(var service in new[]{GeneratorService.Heating,GeneratorService.Cooling})
            {
                var targets=g.CircuitIds(service);
                Require(targets.All(x=>!string.IsNullOrWhiteSpace(x)) && targets.Distinct(StringComparer.Ordinal).Count()==targets.Count,
                    "R7H3-001",$"{g.Id}: duplicate or empty {service} circuit link");
                Require(targets.Count==0 || g.Services.HasFlag(service),"R7H3-002",$"{g.Id}: circuit service not supported");
            }
            if(g.InstalledBoilerSource is { } installed)
                Require(g.Technology==GeneratorTechnology.Boiler && installed.ConstructionYear>=1900 && installed.ConstructionYear<=2200 &&
                    double.IsFinite(installed.NominalPowerKilowatts)&&installed.NominalPowerKilowatts>0 &&
                    !string.IsNullOrWhiteSpace(installed.FuelClass)&&!string.IsNullOrWhiteSpace(installed.BoilerFamily)&&!string.IsNullOrWhiteSpace(installed.Evidence),
                    "R7F3B-001",$"{g.Id}: installed boiler metadata requires boiler technology, year, positive nameplate kW and evidence");
            Require(g.Services!=GeneratorService.None && (g.Services&~(GeneratorService.Heating|GeneratorService.Cooling|GeneratorService.Dhw))==0,
                "R7C-006",$"{g.Id}: services invalid");
            Require(!g.AllowsSimultaneousHeatingAndCooling || g.Technology!=GeneratorTechnology.HeatPump,
                "R7C-007",$"{g.Id}: simultaneous reversible operation requires a verified special machine model");
            Require(!g.AllowsIntraHourHeatingDhwSwitch ||
                !string.IsNullOrWhiteSpace(g.IntraHourSwitchEvidence),
                "R7C-033",$"{g.Id}: source for heat/DHW changeover required");
            if(g.Technology is GeneratorTechnology.Chiller or GeneratorTechnology.DistrictCool)
                Require((g.Services&~GeneratorService.Cooling)==0,"R7C-008",$"{g.Id}: cooling-only technology cannot serve heating/DHW");
            if(g.Technology is GeneratorTechnology.Boiler or GeneratorTechnology.DistrictHeat)
                Require((g.Services&GeneratorService.Cooling)==0,"R7C-009",$"{g.Id}: heating-only technology cannot serve cooling");
            if((g.Services&(GeneratorService.Heating|GeneratorService.Dhw))!=0)
                ValidatePerformance(g.HeatingPerformance,g.Id,"heating",g.Technology);
            if((g.Services&GeneratorService.Cooling)!=0)
                ValidatePerformance(g.CoolingPerformance,g.Id,"cooling",g.Technology);
            if(g.SourceGeneratorId is { } parent)
            {
                Require(p.Arrangement==GeneratorArrangement.SerialBooster && g.Technology==GeneratorTechnology.HeatPump,
                    "R7C-010",$"{g.Id}: only HP serial booster may have upstream thermal source");
                Require(ids.Contains(parent) && parent!=g.Id && g.IntermediateSinkCelsius is { } t && double.IsFinite(t),
                    "R7C-011",$"{g.Id}: parent or intermediate temperature missing");
                Require(g.HeatingPerformance?.PartLoadFactors is null && g.HeatingPerformance?.AuxiliaryKw is null,
                    "R7C-032",$"{g.Id}: booster PLR / auxiliaries require separate cascade source qualification");
                links[g.Id]=parent;
            }
        }
        foreach(var id in links.Keys)
        {
            var visited=new HashSet<string>(StringComparer.Ordinal);
            var current=id;
            while(links.TryGetValue(current,out var up))
            {
                Require(visited.Add(current),"R7C-012","Cyclic booster source graph");
                current=up;
            }
        }
        if(p.Arrangement==GeneratorArrangement.SerialBooster)
        {
            Require(links.Count>0,"R7C-013","Serial booster requires a thermal source connection");
            Require(links.Values.All(id=>p.Generators.Single(g=>g.Id==id).Services.HasFlag(GeneratorService.Heating)),
                "R7C-014","Booster upstream must be heating-capable");
            // First implementation supports one serial stage; arbitrary graphs stay fail-closed.
            Require(links.Count==1 && !links.ContainsKey(links.Values.Single()),"R7C-015","Only a single 2-stage booster chain is qualified");
        }
        else Require(links.Count==0,"R7C-016","Unexpected serial source in a non-booster plant");
        if(p.Arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel)
        {
            Require(p.PrimaryGeneratorId is { } primary && ids.Contains(primary) && ids.Length>=2,
                "R7C-017","Bivalence requires valid primary and backup");
            Require(p.BivalenceOutdoorCelsius is { } b && double.IsFinite(b),"R7C-018","Bivalence temperature required");
            if(p.PrimaryCutoutOutdoorCelsius is { } cut)Require(cut<p.BivalenceOutdoorCelsius,"R7C-019","Cutout must be below bivalence");
        }
    }
    private static void ValidatePerformance(GeneratorPerformance? p,string id,string service,GeneratorTechnology technology)
    {
        Require(p is not null,"R7C-020",$"{id}: {service} performance missing");
        var perf=p!;
        Require(!string.IsNullOrWhiteSpace(perf.Evidence),"R7C-021",$"{id}: evidence required");
        Require(perf.Boundary==(technology switch
        {
            GeneratorTechnology.Boiler=>GeneratorEnergyBoundary.FuelLowerHeatingValue,
            GeneratorTechnology.DistrictHeat or GeneratorTechnology.DistrictCool=>GeneratorEnergyBoundary.ThermalNetworkImport,
            _=>perf.Boundary
        }),"R7C-022",$"{id}: incorrect energy accounting boundary");
        Require(perf.AuxiliaryKw is null || perf.AuxiliaryKw is { } a && double.IsFinite(a) && a>=0 &&
            !string.IsNullOrWhiteSpace(perf.AuxiliaryDeviceId),"R7C-023",$"{id}: auxiliary requires separate device ID");
        Require(perf.MinimumModulationFraction is null || perf.MinimumModulationFraction is { } min && double.IsFinite(min)&&min>0&&min<=1,
            "R7C-024",$"{id}: invalid modulation minimum");
        Require(perf.PartLoadFactors is null || perf.PartLoadFactors.Count>=2 &&
            perf.PartLoadFactors.All(x=>double.IsFinite(x.Fraction)&&x.Fraction>0&&x.Fraction<=1 &&
                                     double.IsFinite(x.CopOrEerFactor)&&x.CopOrEerFactor>0)&&
            perf.PartLoadFactors.OrderBy(x=>x.Fraction).Select(x=>x.Fraction).Distinct().Count()==perf.PartLoadFactors.Count &&
            perf.PartLoadFactors.Any(x=>Math.Abs(x.Fraction-1)<1e-9),"R7C-025","Source-backed part-load curve must cover 1.0 and unique fractions");
        if(perf.Method==GeneratorPerformanceMethod.Constant)
        {
            Require(perf.ConstantCapacityKw is { } c&&double.IsFinite(c)&&c>0 &&
                perf.ConstantCopOrEer is { } e&&double.IsFinite(e)&&e>0,"R7C-026",$"{id}: missing constant performance");
        }
        else
        {
            var points=perf.MapPoints;
            Require(points is {Count:>=4} && points.All(x=>double.IsFinite(x.SourceCelsius)&&double.IsFinite(x.SinkCelsius)&&
                double.IsFinite(x.AvailableCapacityKw)&&x.AvailableCapacityKw>0 && double.IsFinite(x.CopOrEer)&&x.CopOrEer>0),
                "R7C-027",$"{id}: rectangular manufacturer points required");
            var sources=points!.Select(x=>x.SourceCelsius).Distinct().ToArray();
            var sinks=points!.Select(x=>x.SinkCelsius).Distinct().ToArray();
            Require(sources.Length>=2&&sinks.Length>=2&&points!.Count==sources.Length*sinks.Length&&
                points.Select(x=>(x.SourceCelsius,x.SinkCelsius)).Distinct().Count()==points.Count,
                "R7C-028",$"{id}: incomplete or duplicate source/sink grid");
        }
    }
    internal static void Require(bool ok,string code,string msg)
    {if(!ok)throw new InvalidOperationException($"{code}: {msg}");}
}

public static class GeneratorPerformanceEvaluator
{
    public sealed record Point(double CapacityKw,double CopOrEer,string Method);
    // Only constructed from a validated, privately owned run definition.
    internal sealed class Prepared
    {
        internal readonly double[] X,Y;
        internal readonly Dictionary<(double,double),GeneratorMapPoint> Grid;
        internal readonly GeneratorPartLoadPoint[]? Curve;
        internal Prepared(GeneratorPerformance p)
        {
            X=p.Method==GeneratorPerformanceMethod.Constant?[]:p.MapPoints!.Select(x=>x.SourceCelsius).Distinct().Order().ToArray();
            Y=p.Method==GeneratorPerformanceMethod.Constant?[]:p.MapPoints!.Select(x=>x.SinkCelsius).Distinct().Order().ToArray();
            Grid=p.Method==GeneratorPerformanceMethod.Constant?new():p.MapPoints!.ToDictionary(x=>(x.SourceCelsius,x.SinkCelsius));
            Curve=p.PartLoadFactors?.OrderBy(x=>x.Fraction).ToArray();
        }
    }
    public static Point Evaluate(GeneratorPerformance p,double source,double sink)=>Evaluate(p,source,sink,null);
    internal static Point Evaluate(GeneratorPerformance p,double source,double sink,Prepared? prepared)
    {
        GenerationPlantValidator.Require(double.IsFinite(source)&&double.IsFinite(sink),"R7C-029","Invalid operating temperature");
        if(p.MinimumSourceCelsius is { } min && source<min || p.MaximumSinkCelsius is { } max && sink>max)
            return new(0,0,"Outside permitted equipment envelope");
        if(p.Method==GeneratorPerformanceMethod.Constant)
            return new(p.ConstantCapacityKw!.Value,p.ConstantCopOrEer!.Value,"Explicit constant performance; not temperature-dependent");
        var map=p.MapPoints!;
        var xs=prepared?.X??map.Select(x=>x.SourceCelsius).Distinct().Order().ToArray();
        var ys=prepared?.Y??map.Select(x=>x.SinkCelsius).Distinct().Order().ToArray();
        // NO extrapolation or nearest-neighbour clamp outside manufacturer evidence.
        GenerationPlantValidator.Require(source>=xs[0]&&source<=xs[^1] && sink>=ys[0]&&sink<=ys[^1],
            "R7C-030","Operating temperature outside manufacturer map; no extrapolation");
        static (double,double) Bounds(double[] axis,double t)
        {
            var right=Array.FindIndex(axis,x=>x>=t);
            if(right==0)return(axis[0],axis[1]);
            return(axis[right-1],axis[right]);
        }
        var (x0,x1)=Bounds(xs,source);var (y0,y1)=Bounds(ys,sink);
        GeneratorMapPoint At(double x,double y)=>prepared is null?map.Single(p=>p.SourceCelsius==x && p.SinkCelsius==y):prepared.Grid[(x,y)];
        var p00=At(x0,y0);var p01=At(x0,y1);var p10=At(x1,y0);var p11=At(x1,y1);
        var a=(source-x0)/(x1-x0);var b=(sink-y0)/(y1-y0);
        double Blend(Func<GeneratorMapPoint,double> f)=>(1-a)*(1-b)*f(p00)+a*(1-b)*f(p10)+(1-a)*b*f(p01)+a*b*f(p11);
        return new(Blend(p=>p.AvailableCapacityKw),Blend(p=>p.CopOrEer),"Manufacturer bilinear interpolation; no extrapolation");
    }
    public static double Factor(GeneratorPerformance perf,double fraction)=>Factor(perf,fraction,null);
    internal static double Factor(GeneratorPerformance perf,double fraction,Prepared? prepared)
    {
        if(perf.PartLoadFactors is null)return 1.0; // Explicitly no invented PLR correction.
        var pts=prepared?.Curve??perf.PartLoadFactors.OrderBy(x=>x.Fraction).ToArray();
        GenerationPlantValidator.Require(fraction>=pts[0].Fraction-1e-9&&fraction<=1+1e-9,
            "R7C-031","Part-load point outside evidence; no cycling factor invented");
        for(var i=1;i<pts.Length;i++)if(fraction<=pts[i].Fraction+1e-9)
        {
            var a=(fraction-pts[i-1].Fraction)/(pts[i].Fraction-pts[i-1].Fraction);
            return pts[i-1].CopOrEerFactor*(1-a)+pts[i].CopOrEerFactor*a;
        }
        return pts[^1].CopOrEerFactor;
    }
}
