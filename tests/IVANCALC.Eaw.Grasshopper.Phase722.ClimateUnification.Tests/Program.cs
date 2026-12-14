using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;

var checks=0;
void Check(bool ok,string name,string detail="") { checks++; if(!ok) throw new Exception($"FAIL {name}: {detail}"); Console.WriteLine("PASS "+name); }
static double[] Values(object? value)=>value is System.Collections.IEnumerable e ? e.Cast<object>().Select(Convert.ToDouble).ToArray() : Array.Empty<double>();

var component=new ClimateComponent();
Check(component.Exposure==GH_Exposure.primary,"Climate public");
Check(component.SubCategory=="01 Climate","Climate palette");
Check(component.Params.Input.Select(x=>x.Name).SequenceEqual(new[]{"Mode","Place","Cadastral Community","Elevation","EPW","Design outdoor temperature"}),"stub union contract",string.Join(",",component.Params.Input.Select(x=>x.Name)));
Check(ClimateComponent.InputNamesForMode("AT_NORMATIVE").SequenceEqual(new[]{"Mode","Place","Cadastral Community","Elevation","Design outdoor temperature"}),"AT physically excludes EPW");
Check(ClimateComponent.InputNamesForMode("HOURLY_EPW").SequenceEqual(new[]{"Mode","EPW"}),"EPW physically excludes normative inputs");
Check(!component.Params.Input.Any(x=>x.Name.Contains("Basis",StringComparison.OrdinalIgnoreCase)),"no Climate Basis selector");
Check(component.Params.Output.Select(x=>x.Name).SequenceEqual(new[]{"Climate","Report"}),"Climate outputs are simplified to Climate + Report",string.Join(",",component.Params.Output.Select(x=>x.Name)));
Check(new EawProjectLocationComponent().Exposure==GH_Exposure.hidden,"old Location removed from public palette");
Check(new EawProjectMetadataComponent().SubCategory=="00 Workflow","Project Metadata moved to 00 Workflow");

var atDa=new GH_TestDataAccess()
    .WithInput(0,"AT_NORMATIVE")
    .WithInput(2,67612)
    .WithInput(3,750.0);
component.TestSolve(atDa);
var at=atDa.Data[0] as EawClimateContextDefinition ?? throw new Exception("Climate did not emit EawClimateContextDefinition");
Check(at.Mode==EawClimateModeKind.AtNormative,"AT mode");
Check(at.TemporalResolution==EawClimateTemporalResolution.Monthly && at.NativeCount==12,"AT monthly native resolution");
Check(at.HasNormativeComparisonPair,"AT pair resolved");
Check(at.ReferenceMonthlyAt2025?.Basis==ClimateBasis.Reference,"reference dataset retained");
Check(at.SiteMonthlyAt2025?.Basis==ClimateBasis.Site,"site dataset retained");
Check(at.CadastralCommunityNumber==67612 && Math.Abs((at.ElevationMetres??0)-750.0)<1e-12,"site identity retained");
Check(at.Diagnostics.Any(x=>x.Contains("REFERENCE and SITE together",StringComparison.Ordinal)),"pair diagnostic");
var natDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0).WithInput(5,-13.40);
new ClimateComponent().TestSolve(natDa);
var natContext=(EawClimateContextDefinition)natDa.Data[0]!;
Check(natContext.DeclaredSiteDesignTemperatureCelsius==-13.4 && natContext.SiteMonthlyAt2025!.NormalOutdoorTemperatureCelsius==-13.4,"declared site NAT");
Check(natContext.ReferenceMonthlyAt2025!.NormalOutdoorTemperatureCelsius==at.ReferenceMonthlyAt2025!.NormalOutdoorTemperatureCelsius&&natContext.SiteMonthlyAt2025!.MonthlyOutdoorTemperatureCelsius.ToArray().SequenceEqual(at.SiteMonthlyAt2025!.MonthlyOutdoorTemperatureCelsius.ToArray()),"NAT does not change weather or RK");


var suggestion=false;
try { new ClimateComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(1,"Grazz")); }
catch(InvalidOperationException ex) { suggestion=ex.Message.Contains("Did you mean",StringComparison.OrdinalIgnoreCase); }
Check(suggestion,"nearest location suggestion restored");

var reader=new ClimateReaderComponent();
Check(reader.Params.Output.Select(x=>x.Name).SequenceEqual(new[]{"Values","Report"}),"reader outputs are Values + Report");
Check(ClimateReaderComponent.InputNamesForMode("AT_NORMATIVE").Contains("Aggregation"),"reader AT aggregation selector");
Check(ClimateReaderComponent.InputNamesForMode("HOURLY_EPW").Contains("Aggregation"),"reader EPW aggregation selector");
Check(ClimateReaderComponent.InputNamesForMode("AT_NORMATIVE").Contains("Normative Dataset"),"reader AT dataset selector");
Check(!ClimateReaderComponent.InputNamesForMode("HOURLY_EPW").Contains("Normative Dataset"),"reader EPW removes normative dataset selector");
var readDa=new GH_TestDataAccess()
    .WithInput(0,at)
    .WithInput(1,"MONTHLY")
    .WithInput(2,"SURFACE_IRRADIATION")
    .WithInput(3,"REFERENCE")
    .WithInput(5,180.0)
    .WithInput(6,90.0);
reader.TestSolve(readDa);
var monthlyValues=Values(readDa.Data[0]);
Check(monthlyValues.Length==12 && monthlyValues.All(double.IsFinite),"reader exposes 12 monthly values as list");
Check(readDa.Data[1]?.ToString()?.Contains("Dataset: REFERENCE",StringComparison.Ordinal)==true,"reader reports selected normative dataset");
Check(readDa.Data[1]?.ToString()?.Contains("Azimuth: 180",StringComparison.Ordinal)==true && readDa.Data[1]?.ToString()?.Contains("Tilt: 90",StringComparison.Ordinal)==true,"reader reports manual orientation");

// Same component, three consecutive solves: geometry #1 -> geometry #2 -> no geometry/manual.
var g1=new SurfaceGeometryProxy(1,0,-1,0,"G1");
var g2=new SurfaceGeometryProxy(1,1,0,0,"G2");
var g1Da=new GH_TestDataAccess().WithInput(0,at).WithInput(1,"MONTHLY").WithInput(2,"SURFACE_IRRADIATION").WithInput(3,"SITE").WithInput(4,g1).WithInput(5,15.0).WithInput(6,10.0);
reader.TestSolve(g1Da);
Check(g1Da.Data[1]?.ToString()?.Contains("Geometry signature: G1",StringComparison.Ordinal)==true && g1Da.Data[1]?.ToString()?.Contains("Orientation source: GEOMETRY",StringComparison.Ordinal)==true,"geometry #1 has priority");
var g2Da=new GH_TestDataAccess().WithInput(0,at).WithInput(1,"MONTHLY").WithInput(2,"SURFACE_IRRADIATION").WithInput(3,"SITE").WithInput(4,g2).WithInput(5,15.0).WithInput(6,10.0);
reader.TestSolve(g2Da);
Check(g2Da.Data[1]?.ToString()?.Contains("Geometry signature: G2",StringComparison.Ordinal)==true,"replacement geometry is re-read");
var manualAgain=new GH_TestDataAccess().WithInput(0,at).WithInput(1,"MONTHLY").WithInput(2,"SURFACE_IRRADIATION").WithInput(3,"SITE").WithInput(5,15.0).WithInput(6,10.0);
reader.TestSolve(manualAgain);
Check(manualAgain.Data[1]?.ToString()?.Contains("Orientation source: MANUAL",StringComparison.Ordinal)==true && manualAgain.Data[1]?.ToString()?.Contains("Azimuth: 15",StringComparison.Ordinal)==true && manualAgain.Data[1]?.ToString()?.Contains("Tilt: 10",StringComparison.Ordinal)==true,"disconnect geometry immediately restores manual orientation");
Check(manualAgain.Data[1]?.ToString()?.Contains("Geometry signature: N/A",StringComparison.Ordinal)==true,"no stale geometry signature");

var annualDa=new GH_TestDataAccess().WithInput(0,at).WithInput(1,"ANNUAL").WithInput(2,"OUTDOOR_TEMPERATURE").WithInput(3,"SITE");
new ClimateReaderComponent().TestSolve(annualDa);
var annualValues=Values(annualDa.Data[0]);
Check(annualValues.Length==1&&double.IsFinite(annualValues[0]),"reader aggregates AT monthly climate to one annual value");
Check(annualDa.Data[1]?.ToString()?.Contains("Selected aggregation: ANNUAL",StringComparison.Ordinal)==true,"reader reports annual aggregation");

var epw=Path.Combine(Path.GetTempPath(),"ivancalc_climate_unification_test.epw");
File.WriteAllLines(epw,new[]{
    "LOCATION,Graz,ST,AUT,TMY,112900,47.07,15.44,1.0,353.0",
    "DESIGN CONDITIONS,0",
    "TYPICAL/EXTREME PERIODS,0",
    "GROUND TEMPERATURES,0",
    "HOLIDAYS/DAYLIGHT SAVINGS,No,0,0,0",
    "COMMENTS 1,test",
    "COMMENTS 2,test",
    "DATA PERIODS,1,1,Data,Sunday,1/1,12/31",
    "2026,1,1,1,60,0,2.0,0.0,80,101325,0,0,300,0,0,0,0,0,0,0,180,3.0"
});
try
{
    var epwDa=new GH_TestDataAccess().WithInput(0,"HOURLY_EPW").WithInput(4,epw);
    new ClimateComponent().TestSolve(epwDa);
    var hourly=epwDa.Data[0] as EawClimateContextDefinition ?? throw new Exception("Hourly Climate missing");
    Check(hourly.Mode==EawClimateModeKind.HourlyEpw && hourly.TemporalResolution==EawClimateTemporalResolution.Hourly,"hourly mode");
    Check(hourly.NativeCount==1 && hourly.HourlyDataset?.Samples.Count==1,"EPW native chronology retained");
    Check(hourly.ReferenceMonthlyAt2025 is null && hourly.SiteMonthlyAt2025 is null,"hourly has no fake normative datasets");
    Check(Math.Abs((hourly.HourlyDataset?.LatitudeDeg??0)-47.07)<1e-12,"EPW location read from header");

    var hourlyRead=new GH_TestDataAccess().WithInput(0,hourly).WithInput(1,"HOURLY").WithInput(2,"DRY_BULB_TEMPERATURE").WithInput(5,180.0).WithInput(6,90.0);
    new ClimateReaderComponent().TestSolve(hourlyRead);
    var hourlyValues=Values(hourlyRead.Data[0]);
    Check(hourlyValues.Length==1 && Math.Abs(hourlyValues[0]-2.0)<1e-12,"reader exposes native EPW values as list");
    Check(hourlyRead.Data[1]?.ToString()?.Contains("Output values: 1",StringComparison.Ordinal)==true&&hourlyRead.Data[1]?.ToString()?.Contains("Selected aggregation: HOURLY",StringComparison.Ordinal)==true,"reader hourly count and aggregation in report");
}
finally { if(File.Exists(epw)) File.Delete(epw); }

Console.WriteLine($"STAGE F CLIMATE UNIFICATION TESTS PASS: {checks} checks");

sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared,double NormalX,double NormalY,double NormalZ,string GeometrySignature):IEawSurfaceGeometryProxy;
