using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using IVANCALC.Epb.Core.TechnicalSystems;
using N = IVANCALC.Epb.Core.TechnicalSystems.En15316Part410NumericalWind;
using V = IVANCALC.Epb.Core.TechnicalSystems.En15316Part410FrozenWindValidator;

static class Program
{
    private static int pass, fail;
    private static double D(JsonElement x, string name) => x.GetProperty(name).GetDouble();
    private static string S(JsonElement x, string name) => x.GetProperty(name).GetString()!;
    private static En15316Part410SourcedValue Val(double value) => new(value, "PRODUCT:parity-fixture");
    private static void Check(bool value, string msg) {if (!value) throw new Exception(msg);}
    private static void Close(double result, double expected, string msg)
    {
        // All Python/C# final values are double precision; tolerate only rounding from libm.
        if (!double.IsFinite(result) || Math.Abs(result - expected) > 3e-11 * Math.Max(1, Math.Abs(expected)))
            throw new Exception($"{msg}: C# {result:R} Python {expected:R}");
    }
    private static void Run(string id, Action test)
    {
        try {test(); pass++;} catch(Exception e) {fail++; Console.WriteLine("FAIL " + id + ": " + e.Message);}
    }
    private static void Reject(string id, Action test)
    {
        Run(id, () => {try {test();} catch (ArgumentException) {return;} catch (InvalidOperationException) {return;} throw new Exception("Invalid input silently accepted");});
    }
    private static En15316Part410WindAuthoring Make(JsonElement x)
    {
        bool product = S(x,"route") == "product";
        var classes = new List<En15316Part410ProductPowerClass>();
        if (product)
            foreach(var c in x.GetProperty("classes").EnumerateArray())
                classes.Add(new(D(c,"lower"),D(c,"upper"),D(c,"watts"),"PRODUCT:parity-fixture"));
        return new("set-410", "turbine-410", "bus-410", "owner-410", "station-410",
            En15316Part410TurbineCategory.XS,
            product ? En15316Part410PowerRoute.ProductDeclaredDiscretePowerCurve : En15316Part410PowerRoute.Clauses5_5To5_8Simplified,
            En15316Part410EvidenceKind.ProductDeclaration,
            "ZONE_MANAGER:wind-parity", "STANDARD:EN15316-4-10:2017/ANNEX_A/PROJECT",
            Val(D(x,"area")), Val(5), Val(D(x,"hubHeight")),
            Val(product ? classes[0].LowerWindSpeedMetresPerSecond : 4),
            Val(product ? classes[^1].UpperWindSpeedMetresPerSecond : 16),
            Val(D(x,"shape")), Val(D(x,"alpha")),
            product ? null : Val(D(x,"meanCoefficient")), null,
            classes, Array.Empty<En15316Part410AuxiliaryDevice>());
    }
    private static void Main()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "python_parity_402.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var fixtures = doc.RootElement.EnumerateArray().ToArray();
        foreach (var row in fixtures)
        {
            var x = row.GetProperty("input"); var reference = row.GetProperty("reference");
            int id = x.GetProperty("id").GetInt32();
            Run("python-parity-"+id, () =>
            {
                var contract=V.Freeze(Make(x));
                var month=S(x,"month");
                var receipt=new En15316Part410MonthlyWindReceipt(
                    "turbine-410","station-410","weather-parity",month,
                    En15316Part410WindDataOrigin.SiteMeasurement,
                    D(x,"referenceWind"),D(x,"referenceHeight"),D(x,"density"),
                    x.GetProperty("days").GetInt32(),"MEASUREMENT:fixture/"+month);
                double? ws=x.GetProperty("scale").ValueKind==JsonValueKind.Null ? null : D(x,"scale");
                var y=N.Calculate(contract,receipt,ws);
                Close(y.HubWindMetresPerSecond,D(reference,"hub"),"hub");
                Close(y.WeibullScaleMetresPerSecond,D(reference,"scale"),"scale");
                Check(y.WeibullScaleSource == S(reference,"scaleSource"),"source label");
                Close(y.GrossGeneratedKilowattHours,D(reference,"energy"),"month kWh");
                var output=reference.GetProperty("classes").EnumerateArray().ToArray();
                Check(y.Classes.Count==output.Length,"class count");
                for (int j=0;j<output.Length;j++)
                {
                    var c=output[j];var a=y.Classes[j];
                    Close(a.LowerMetresPerSecond,D(c,"lower"),"class lower");
                    Close(a.UpperMetresPerSecond,D(c,"upper"),"class upper");
                    Close(a.ProbabilityFraction,D(c,"fraction"),"class probability");
                    Close(a.OperatingHours,D(c,"hours"),"class hours");
                    Close(a.ElectricalCapacityWatts,D(c,"power"),"class power W");
                    Close(a.ElectricalEnergyKilowattHours,D(c,"energy"),"class energy kWh");
                }
                Close(y.Classes.Sum(c=>c.ElectricalEnergyKilowattHours),y.GrossGeneratedKilowattHours,"energy conservation");
                Check(y.GrossGeneratedKilowattHours >= 0 && y.Classes.All(c=>c.ProbabilityFraction>=0 && c.OperatingHours<=24*receipt.CalendarDays+1e-8),"physical domain");
            });
        }
        Run("scalar-Eq1",()=>Close(N.HubWindSpeed(8,10,30,.14),8*Math.Pow(3,.14),"Eq1"));
        Run("scalar-Eq2",()=>Close(N.WeibullDensity(5,10,2),.1*Math.Exp(-.25),"Eq2"));
        Run("scalar-Eq3",()=>Close(N.WindPowerWatts(1.225,38,5),.5*1.225*38*125,"Eq3"));
        Run("scalar-Eq4",()=>Close(N.ElectricalCapacityWatts(.2,1000),200,"Eq4"));
        Run("scalar-Eq5",()=>Close(N.MeanPowerCoefficient(16d/27,.8,.98,.97,.95),(16d/27)*.8*.98*.97*.95,"Eq5"));
        Run("scalar-Eq6",()=>Close(N.ClassOperatingHours(30,.25),180,"Eq6"));
        Run("scalar-Eq7",()=>Close(N.WeibullScale(8),16/Math.Sqrt(Math.PI),"Eq7"));
        Run("scalar-Eq8",()=>Close(N.MonthlyYieldKilowattHours(new[]{100d,200d},new[]{5d,10d}),2.5,"Eq8"));
        Reject("density singular",()=>N.WeibullDensity(0,10,.5));
        Reject("invalid Weibull shape",()=>N.WeibullClassFraction(3,4,5,0));
        Reject("negative air density",()=>N.WindPowerWatts(-1,20,6));
        Reject("invalid class bounds",()=>N.WeibullClassFraction(4,3,10,2));
        Reject("probability >1",()=>N.ClassOperatingHours(31,1.01));
        Reject("mismatched power/time",()=>N.MonthlyYieldKilowattHours(new[]{1d},new[]{1d,2d}));
        Reject("positive wind but impossible hub",()=>N.HubWindSpeed(8,10,60,.2));
        Run("year contiguous/owner",()=>{
            var x=fixtures[0].GetProperty("input");var frozen=V.Freeze(Make(x));
            var receipts=Enumerable.Range(1,12).Select(m=>new En15316Part410MonthlyWindReceipt("turbine-410","station-410","site-2026",$"2026-{m:00}",En15316Part410WindDataOrigin.SiteMeasurement,6,10,1.2,DateTime.DaysInMonth(2026,m),"MEASUREMENT:year")).ToArray();
            var result=N.CalculateYear(frozen,receipts);
            Check(result.Count==12 && result.All(c=>c.GenerationOwnerId=="owner-410"),"annual provenance");
        });
        Reject("year count 11",()=>N.CalculateYear(V.Freeze(Make(fixtures[0].GetProperty("input"))),Array.Empty<En15316Part410MonthlyWindReceipt>()));
        Console.WriteLine($"EN15316-4-10 Stage 6G.2: {pass} PASS, {fail} FAIL, {fixtures.Length} independently generated Python scenarios");
        if(fail>0)Environment.ExitCode=1;
    }
}
