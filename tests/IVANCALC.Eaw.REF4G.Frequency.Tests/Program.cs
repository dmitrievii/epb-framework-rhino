using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Serialization;
using System.Globalization;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
int checks=0;
void Check(bool c,string name){checks++;if(!c)throw new Exception(name);}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&Math.Abs(a-b)<1e-8,name+": "+a+" != "+b);
var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(args[0],"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2/heating-4.json")));
var repository=new At2025ClimateDataRepository();
var loc=repository.FindLocationsByName(project.Location.Municipality).Single(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres&&project.Location.ElevationMetres<=x.ElevationMaximumMetres);
project=project with{Location=project.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber}};
var service=new At2025ClimateService(repository);
ClimateResult Resolve(ClimateBasis basis)=>service.Resolve(new ClimateServiceRequest(basis,project.Location.CadastralCommunityNumber,project.Location.ElevationMetres,Array.Empty<SurfaceOrientation>()));
var site=Resolve(ClimateBasis.Site);var reference=Resolve(ClimateBasis.Reference);
Console.WriteLine("building_basis,use_site_means,mean_centered,month,building_mean_C,frequency_mean_C,materialized_mean_C,calendar_hours,heating_degree_days_all_days,boiler_degree_days_HP_inclusive");
foreach(var climate in new[]{reference,site})foreach(var useSite in new[]{false,true})foreach(var centered in new[]{false,true}){
 var input=H5056HeatingDhwCalculator.ResolveHeatPumpTemperatureFrequency(project,climate,useSite,true,centered);
 Check(input.DiagnosticMeanCentered==centered,"explicit diagnostic anchor must survive both climate branches");
 Check(input.UsesReferenceMonthlyClimateWithSiteAnnexCFrequency==(climate.Basis==ClimateBasis.Reference&&!useSite),"mixed provenance flag");
 var means=(input.DiagnosticFrequencyMonthlyMeans??climate.MonthlyOutdoorTemperatureCelsius).ToArray();
 var expected=climate.Basis==ClimateBasis.Site||useSite?site:reference;
 var da=input.MonthlyDailyTemperatureAmplitudeKelvin.ToArray();var ma=input.MonthlyTemperatureAmplitudeKelvin.ToArray();
 var year=input.DiagnosticMeanCentered?B8110_5SemiSyntheticTemperatureCalculator.MaterializeMeanCenteredDiagnostic(means,da,ma):B8110_5SemiSyntheticTemperatureCalculator.Materialize(means,da,ma);
 for(int i=0;i<12;i++){
  Near(means[i],expected.MonthlyOutdoorTemperatureCelsius[i],"frequency means provenance");
  Near(da[i],site.MonthlyDailyTemperatureAmplitudeKelvin![i],"daily amplitude authority");
  Near(ma[i],site.MonthlyTemperatureAmplitudeKelvin![i],"monthly amplitude authority");
  var m=year.Months[i];var days=m.DailyMeanOutdoorTemperatureCelsius;Near(days.Count,B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[i],"calendar");
  if(centered)Near(days.Average(),means[i],"mean-centered diagnostic");
  var classes=days.GroupBy(t=>(int)Math.Round(t,MidpointRounding.AwayFromZero)).ToDictionary(g=>g.Key,g=>(double)g.Count());
  var split=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(classes,20,-2);
  Near(split.TotalHeatingDegreeDays,split.HeatPumpHeatingDegreeDays+split.AdditionalGeneratorHeatingDegreeDays,"one class owner");
  Check(!split.SourceClosed,"no admission");
  Console.WriteLine(FormattableString.Invariant($"{climate.Basis},{useSite},{centered},{i+1},{climate.MonthlyOutdoorTemperatureCelsius[i]:R},{means[i]:R},{days.Average():R},{days.Count*24},{split.TotalHeatingDegreeDays:R},{split.AdditionalGeneratorHeatingDegreeDays:R}"));
 }
}
try{(H5056ExecutionContext.Production with{DiagnosticReferenceHeatPumpMeanCentered=true}).Validate();throw new Exception("production diagnostic admitted");}catch(InvalidOperationException){checks++;}
Console.Error.WriteLine($"{checks}/{checks} checks passed, diagnostic anchor and climate authority; no statutory admission.");
