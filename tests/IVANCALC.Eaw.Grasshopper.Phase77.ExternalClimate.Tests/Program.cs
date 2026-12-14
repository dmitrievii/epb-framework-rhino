using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Iso52010;

int checks=0;
void Ok(bool c,string n){if(!c)throw new Exception("FAIL: "+n);checks++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} != {b:R}");checks++;}

var epw=Path.Combine(Path.GetTempPath(),"ivancalc_phase77_component.epw");
File.WriteAllLines(epw,new[]{
"LOCATION,Graz,Styria,AUT,TEST,0,46.983,15.45,1.0,342",
"DESIGN CONDITIONS,0","TYPICAL/EXTREME PERIODS,0","GROUND TEMPERATURES,0","HOLIDAYS/DAYLIGHT SAVINGS,No,0,0,0","COMMENTS 1,phase77","COMMENTS 2,phase77","DATA PERIODS,1,1,Data,Sunday,1/1,12/31",
"2026,6,21,12,60,0,25,10,50,101325,0,0,350,700,600,100,0,0,0,0,180,2,0,0,0,0,0,0,0,0,0,0,0,0,0",
"2026,6,21,13,60,0,26,11,52,101325,0,0,355,750,650,100,0,0,0,0,190,2.5,0,0,0,0,0,0,0,0,0,0,0,0,0"
});

var weatherDa=new GH_TestDataAccess().WithInput(0,epw).WithInput(1,"EPW");
new WeatherDataComponent().TestSolve(weatherDa);
var climate=(EpbClimateDataset)weatherDa.Data[0]!;
Ok(climate.Metadata?.SourceKind==EpbWeatherSourceKind.EpwExternal,"EPW remains external source");
Ok(climate.Metadata?.SourceKind!=EpbWeatherSourceKind.Iso15927_4Prepared,"no false ISO15927-4 claim");
Near(climate.LatitudeDeg,46.983,1e-12,"station latitude");
Near(climate.LongitudeDeg,15.45,1e-12,"station longitude");
Ok(climate.Samples.Count==2,"two EPW hours");
Ok(((string)weatherDa.Data[1]!).Contains("NOT CLAIMED",StringComparison.Ordinal),"weather report compliance qualification");

var externalDa=new GH_TestDataAccess()
    .WithInput(0,climate).WithInput(1,90d).WithInput(2,180d).WithInput(3,.20).WithInput(4,"NORMATIVE");
new ExternalClimateComponent().TestSolve(externalDa);
var result=(Iso52010ClimateResult)externalDa.Data[0]!;
Ok(result.Hourly.Count==2,"external climate hourly count");
Ok(result.Status==Iso52010CalculationStatus.Calculated,"normative calculation status");
Ok(result.AnnualTotalHemisphericalIrradiationKWhM2>0d,"annual irradiation positive");
Near((double)externalDa.Data[1]!,result.AnnualTotalHemisphericalIrradiationKWhM2,1e-12,"annual output");
Near(result.Surface.AzimuthFromSouthEastPositiveDeg,0d,0d,"North-clockwise South converts to ISO South=0");
Near(result.Hourly[0].TotalDirectIrradianceWm2+result.Hourly[0].TotalDiffuseIrradianceWm2,result.Hourly[0].TotalHemisphericalIrradianceWm2,1e-9,"direct+diffuse closure");
Ok(((string)externalDa.Data[2]!).Contains("EN ISO 52010-1",StringComparison.Ordinal),"ISO52010 report");
Ok(((string)externalDa.Data[2]!).Contains("ISO52010-SRC-001",StringComparison.Ordinal),"source issue visible");

var demoDa=new GH_TestDataAccess()
    .WithInput(0,climate).WithInput(1,90d).WithInput(2,180d).WithInput(3,.20).WithInput(4,"DEMO_XLS");
new ExternalClimateComponent().TestSolve(demoDa);
var demo=(Iso52010ClimateResult)demoDa.Data[0]!;
Ok(demo.Status==Iso52010CalculationStatus.CalculatedWithWarnings,"demo spreadsheet K cannot be normative status");
Ok(demo.Diagnostics.Any(x=>x.Contains("1.104",StringComparison.Ordinal)),"demo spreadsheet K provenance warning");

File.Delete(epw);
Console.WriteLine($"GRASSHOPPER PHASE 7.7 EXTERNAL CLIMATE TESTS PASS: {checks} checks");
