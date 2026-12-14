using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Configuration-only point table. No connection to accepted Calculate.</summary>
public static class TemperatureCurveAuthoring
{
    public sealed record Point([property:JsonRequired] double OutdoorCelsius,[property:JsonRequired] double SupplyCelsius);
    public static Point[] Validate(IEnumerable<Point> points,bool heating)
    {
        var p=points.ToArray();
        if(p.Length<2 || p.Length>100)throw new ArgumentException("Enter 2–100 complete temperature points.");
        if(p.Any(x=>x is null || !double.IsFinite(x.OutdoorCelsius)||!double.IsFinite(x.SupplyCelsius)||x.OutdoorCelsius< -60||x.OutdoorCelsius>60||
            (heating?(x.SupplyCelsius<=0||x.SupplyCelsius>120):(x.SupplyCelsius< -20||x.SupplyCelsius>60))))
            throw new ArgumentException("Temperature point is outside the permitted authoring range or is non-finite.");
        p=p.OrderBy(x=>x.OutdoorCelsius).ToArray();
        for(int i=1;i<p.Length;i++)if(p[i].OutdoorCelsius<=p[i-1].OutdoorCelsius)
            throw new ArgumentException("Outdoor temperatures must be unique.");
        return p;
    }
    public static string Save(IEnumerable<Point> points,bool heating)=>JsonSerializer.Serialize(Validate(points,heating));
    public static Point[] Read(string? json,bool heating)=>string.IsNullOrEmpty(json)?[]:
        Validate(JsonSerializer.Deserialize<Point[]>(json)??throw new FormatException("Invalid temperature curve."),heating);
    public static double Evaluate(IEnumerable<Point> points,bool heating,double outdoor)
    {
        if(!double.IsFinite(outdoor))throw new ArgumentOutOfRangeException(nameof(outdoor));
        var p=Validate(points,heating);
        if(outdoor<=p[0].OutdoorCelsius)return p[0].SupplyCelsius;
        if(outdoor>=p[^1].OutdoorCelsius)return p[^1].SupplyCelsius;
        for(int i=1;i<p.Length;i++)if(outdoor<=p[i].OutdoorCelsius)
            return p[i-1].SupplyCelsius+(p[i].SupplyCelsius-p[i-1].SupplyCelsius)*
                (outdoor-p[i-1].OutdoorCelsius)/(p[i].OutdoorCelsius-p[i-1].OutdoorCelsius);
        throw new InvalidOperationException();
    }
    public static bool TryNumber(string? text,out double value) =>
        (double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out value)||
         double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value))&&double.IsFinite(value);
    public static bool HistoricalInsulation(H5056PipeInsulationRatio value)=>value is
        H5056PipeInsulationRatio.OneAndHalfDiameterPre2025 or H5056PipeInsulationRatio.EqualDiameterPre2025;
    public static H5056Section18ResolvedDefaults? ResolveDeclaredBoiler(H5056GeneratorClassification? c)
    {
        if(c is null)return null;
        if(c.Section18BoilerSelector is { } selector)return H5056Section18BoilerDefaultCatalog.Resolve(selector);
        // Auto sizing is not nominal power. No inferred combination-storage selector.
        if(c.AutomaticNominalPower||c.NominalPowerKilowatts is not { } kw||c.ConstructionYear is not { } year||c.Section18BoilerFamily is not { } family||family==H5056Section18BoilerFamily.CombinationInstantaneous)return null;
        H5056Section18FuelClass? fuel=c.Fuel switch {
            H5056EnergyCarrier.NaturalGas=>H5056Section18FuelClass.Gaseous,
            H5056EnergyCarrier.HeatingOil=>H5056Section18FuelClass.Liquid,
            H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips=>H5056Section18FuelClass.Solid,_=>null};
        return fuel.HasValue?H5056Section18BoilerDefaultCatalog.Resolve(new(fuel.Value,family,year,kw)):null;
    }
}
