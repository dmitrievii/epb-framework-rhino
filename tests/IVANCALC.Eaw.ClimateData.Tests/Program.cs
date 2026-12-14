using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;

var repository=new At2025ClimateDataRepository();
Assert(repository.Locations.RecordCount==7847,"location count");
Assert(repository.TemperatureRegression.Regions.Count==7,"temperature region count");
Assert(repository.IrradiationRegression.Regions.Count==7,"irradiation region count");
Assert(repository.TranspositionFactors.Bands.Count==7,"transposition band count");
Assert(repository.ReferenceClimate.SurfaceIrradiation.Count==6,"reference surface tilt count");
Assert(repository.UsageProfiles.Profiles.Count==12,"usage profile count");
Assert(repository.UsageProfiles.DatasetId=="B8110_5_USAGE_PROFILES_2025","usage profile dataset ID");
var aalfang=repository.GetLocationByCadastralCommunityNumber(7201);
Assert(aalfang.Name=="Aalfang","Aalfang name");
AssertClose(aalfang.NormalOutdoorTemperatureAtMinimumElevationCelsius,-18.5,1e-12,"Aalfang NAT");
AssertClose(aalfang.SummerOutdoorTemperatureAtMinimumElevationCelsius,21.196,1e-12,"Aalfang T13");
AssertClose(B8110_5ClimateCalculator.NormalOutdoorTemperatureCelsius(aalfang,531),-18.5,1e-12,"NAT at minimum elevation");
var schladming=repository.GetLocationByCadastralCommunityNumber(67612);
Assert(schladming.Name=="Schladming","Schladming name");
Assert(schladming.FederalStateCode=="ST","Schladming state");
Assert(schladming.ClimateRegionCode=="ZA","Schladming climate region");
Assert(schladming.ElevationMinimumMetres==731 && schladming.ElevationMaximumMetres==1027,"Schladming elevation range");
AssertClose(schladming.NormalOutdoorTemperatureAtMinimumElevationCelsius,-13.4,1e-12,"Schladming NAT at minimum elevation");
AssertClose(schladming.SummerOutdoorTemperatureAtMinimumElevationCelsius,20.2134,1e-12,"Schladming T13 at minimum elevation");
AssertClose(B8110_5ClimateCalculator.NormalOutdoorTemperatureCelsius(schladming,750),-13.438,1e-12,"Schladming NAT at 750 m");
var stateCounts=repository.Locations.Records.GroupBy(x=>x.FederalStateCode).ToDictionary(x=>x.Key,x=>x.Count());
Assert(stateCounts["B"]==328 && stateCounts["K"]==746 && stateCounts["N"]==3040 && stateCounts["O"]==1213 && stateCounts["S"]==381 && stateCounts["ST"]==1593 && stateCounts["T"]==350 && stateCounts["V"]==107 && stateCounts["W"]==89,"federal-state record counts");

AssertClose(B8110_5ClimateCalculator.ExactTranspositionFactor(repository.TranspositionFactors,200,Month.January,0,0),1.0,1e-12,"horizontal factor");
AssertClose(B8110_5ClimateCalculator.ExactTranspositionFactor(repository.TranspositionFactors,200,Month.January,90,0),1.33,1e-12,"200 m Jan south vertical factor");
AssertClose(B8110_5ClimateCalculator.DailyTemperatureAmplitudeKelvin(repository.ClimateAmplitudes,"N",Month.January),8.8,1e-12,"N daily amplitude January");
AssertClose(B8110_5ClimateCalculator.MonthlyTemperatureAmplitudeKelvin(repository.ClimateAmplitudes,"N",Month.January),3.1,1e-12,"N monthly amplitude January");
AssertClose(B8110_5ClimateCalculator.ExactReferenceSurfaceIrradiationKWhPerSquareMetre(repository.ReferenceClimate,Month.January,90,"S"),39.63,1e-12,"reference Jan south vertical irradiation");

var factory = new At2025ClimateResultFactory(repository);
var siteClimate = factory.CreateSiteClimate(7201, 531);
Assert(siteClimate.MonthlyOutdoorTemperatureCelsius.Count == 12, "site climate temperature vector");
Assert(siteClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.Count == 12, "site climate irradiation vector");
Assert(siteClimate.Provenance.DatasetIds.Any(x => x.Value == repository.Locations.DatasetId), "site location dataset identity");
AssertClose(siteClimate.NormalOutdoorTemperatureCelsius, -18.5, 1e-12, "site climate NAT");
var referenceClimate = factory.CreateReferenceClimate();
Assert(referenceClimate.ClimateRegionCode == "REFERENCE", "reference climate code");
AssertClose(referenceClimate.NormalOutdoorTemperatureCelsius, -13.0, 1e-12, "reference climate NAT");
Assert(referenceClimate.NormalSummerOutdoorTemperatureCelsius is null, "reference T13 not defined");

Console.WriteLine("Climate data contract tests PASS");
return 0;

static void Assert(bool condition,string name){if(!condition)throw new InvalidOperationException($"FAIL: {name}");}
static void AssertClose(double actual,double expected,double tolerance,string name){if(Math.Abs(actual-expected)>tolerance)throw new InvalidOperationException($"FAIL: {name}: {actual} != {expected}");}
