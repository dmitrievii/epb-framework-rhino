using System.Text.Json;
using B=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using K=IVANCALC.Eaw.BuildingIntegration.En16798Part7NativeAirflowKernel;
using A=IVANCALC.Eaw.BuildingIntegration.En16798Part7AuxiliaryOperators;
var file=Path.Combine(AppContext.BaseDirectory,"PYTHON_INDEPENDENT_NUMERIC_ORACLE.json");
using var doc=JsonDocument.Parse(File.ReadAllText(file));
int count=0;var eqIds=new HashSet<string>(StringComparer.Ordinal);
foreach(var row in doc.RootElement.EnumerateArray())
{
    string eq=row.GetProperty("equation").GetString()!;
    eqIds.Add(eq);
    var a=row.GetProperty("inputs").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
    double expected=row.GetProperty("python_expected").GetDouble();
    double actual=eq switch
    {
        "1"=>B.AirDensity(a[0],a[1],a[2]),
        "2"=>B.CorrectWind(a[0],a[1],a[2],a[3],a[4]),
        "4"=>A.PathPressureDifferencePa(a[0],a[1]),
        "5"=>B.ExternalPressure(a[0],a[1],a[2],a[3],a[4],a[5]),
        "6"=>B.InternalPressure(a[0],a[1],a[2],a[3],a[4]),
        "54"=>B.WindowFlowCoefficient(a[0],a[1],a[2],a[3]),
        "55"=>B.WindowSegmentHeight(a[0],a[1],(int)a[2],(int)a[3]),
        "58"=>K.LeakageVolumeFlowM3PerHour(a[0],a[1],a[2]),
        "59"=>B.OpeningFlowCoefficient(a[0],a[1],a[2],a[3],a[4]),
        "62"=>K.LeakageVolumeFlowM3PerHour(a[0],a[1],a[2]),
        "65"=>K.SignedMassFlowKgPerHour(a[0],a[1],1.17),
        "66"=>K.SignedMassFlowKgPerHour(a[0],1.25,a[1]),
        "68"=>A.TotalIncomingM3H(a[0],a[1]),
        "69"=>A.TotalOutgoingM3H(a[0],a[1]),
        _=>throw new InvalidOperationException("Unexpected equation " + eq)
    };
    if(Math.Abs(actual-expected)>1e-10*Math.Max(1,Math.Abs(expected)))
        throw new Exception($"PYTHON-C# NUMERICAL DIFF Eq {eq}: C# {actual:G17}, Python {expected:G17}");
    count++;
}
Console.WriteLine($"EN16798-7 independent Python->C# oracle PASS: {count}/{count} cases across {eqIds.Count} equation IDs.");
