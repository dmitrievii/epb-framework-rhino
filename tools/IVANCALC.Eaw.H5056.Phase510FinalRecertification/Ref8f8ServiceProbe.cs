using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f8ServiceProbe {
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases) {
  int checks=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F8 "+s);checks++;}void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),s+" "+a+" != "+b);
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;var original=Ref8f5StoredBoilerProbe.Materialize(project.UseZones.Single().Id,preset,bf);
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{original},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault)) {SiteDesignTemperature=new EawSiteDesignTemperature(-13.4,project.Location.CadastralCommunityNumber!.Value,project.Location.ElevationMetres,"H5056-2 Table 19 NAT")};
   var baseline=new At2025EawCalculationOrchestrator().Calculate(req);if(baseline.Exception is not null||baseline.H5056HeatingDhw is null)throw new InvalidOperationException(id,baseline.Exception);
   var baseZone=baseline.H5056HeatingDhw.Zones.Single();
   foreach(var (label,rating) in new[]{("Inherited",(double?)null),("EqualSynthetic",(double?)220),("Heating180Synthetic",(double?)180),("Heating150Synthetic",(double?)150)}){
    var d=original with {ActualHeatingServiceRating=rating.HasValue?new H5056ActualHeatingServiceRating("INSTALLED-BOILER",rating.Value,"SYNTHETIC ownership witness; NOT vendor or normative fixture evidence"):null};
    var run=new At2025EawCalculationOrchestrator().Calculate(req with {HeatingDhwDefinitions=new[]{d}});Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"ordinary request");if(run.Exception is not null||run.H5056HeatingDhw is null)throw new InvalidOperationException(id+" "+label,run.Exception);
    var z=run.H5056HeatingDhw.Zones.Single();var gen=z.HeatingGeneration!.Months;var aux=z.AuxiliaryEnergy!.Months;var p=rating??220;var totalH=gen.Sum(g=>g.RequiredHeatingKilowattHours);var days=z.HeatingPeriod!.Months.Sum(m=>m.HeatingDays!.Value);
    for(int m=0;m<12;m++){var g=gen[m];var a=aux[m];var h=z.HeatingPeriod.Months[m].HeatingDays!.Value;
     var tSd=g.DhwCyclingStorageVolumePerSystemLitres*7*60/(g.DhwNominalPowerPerSystemKilowatts*860);var fTw=Math.Min(.8,5/Math.Pow(1.25*bf,.35)*(tSd>20?0:tSd>=5?(20-tSd)/15:1));var fH=Math.Min(.5,150/Math.Pow(1.25*bf,.90));
     Near(g.DhwStorageBridgeMinutes,tSd,"Eq53");Near(g.DhwCyclingFactor,fTw,"Table19");Near(g.HeatingCyclingFactor,fH,"Table35 no heating buffer limiting convention");Near(g.DhwCyclingLossKilowattHours,.25*.5*fTw*g.RequiredDhwKilowattHours,"Eq52");Near(g.HeatingCyclingLossKilowattHours,days>0?.25*.5*fH*h/days*totalH:0,"Eq92");Near(g.CombinedCyclingLossKilowattHours,.6*(g.DhwCyclingLossKilowattHours+g.HeatingCyclingLossKilowattHours),"Eq118");Near(g.NominalPowerPerSystemKilowatts,220,"combined rating preserved");Near(a.HeatingRuntimePowerTotalKilowatts,p,"heating rating");Near(g.RuntimeHours,(g.RequiredHeatingKilowattHours+g.RequiredDhwKilowattHours)/220,"Eq107");Near(a.CombinedGeneratorRuntimeHours,g.RuntimeHours,"combined runtime identity");Near(a.HeatingRuntimeHours,g.RequiredHeatingKilowattHours/p,"Eq79");Near(a.DhwRuntimeHours,g.RequiredDhwKilowattHours/g.DhwNominalPowerPerSystemKilowatts,"Eq42");Near(a.HydronicDistributionRuntimeHours,a.HeatingRuntimeHours,"Eq243 owner");Check(a.HydronicDistributionRuntimeExceedsCalendar==(a.HeatingRuntimeHours>a.HydronicDistributionCalendarHours+1e-8),"calendar exceedance preserved, not capped");Near(a.HeatingHydronicDistributionAuxiliaryKilowattHours,.001*(45+.110*bf)*a.HeatingRuntimeHours,"Table56 Eq243");Near(a.HeatingBoilerAuxiliaryKilowattHours,.0025*p*1.5*a.HeatingRuntimeHours,"Table57 Eq249");Near(a.DhwBoilerAuxiliaryKilowattHours,.0025*g.DhwNominalPowerPerSystemKilowatts*1.5*a.DhwRuntimeHours,"Table55 Eq233");Near(a.DhwStorageAuxiliaryKilowattHours,.001*(44+.076*bf)*2.5*z.UsefulDhwHeatDemandKilowattHours[m]/g.DhwNominalPowerPerSystemKilowatts,"Eq227/228");
     if(label=="EqualSynthetic")Near(z.HeatingEnergyDemandKilowattHours[m],baseZone.HeatingEnergyDemandKilowattHours[m],"unchanged when P_H equals inherited rating");
     Console.WriteLine("REF8F8_MONTH,"+JsonSerializer.Serialize(new{id,label,month=m+1,bgf,bf,p,totalH,days,h,gen=g,aux=a,dhw=z.UsefulDhwHeatDemandKilowattHours[m],heb=z.HeatingEnergyDemandKilowattHours[m]}));
    }
    Check(run.H5050FinalEnergy?.SourceSurfaceClosed!=true,"no statutory admission");if(run.H5050FinalEnergy is {} national){Check(national.Scenarios.Count==6,"six states");foreach(var state in national.Scenarios.Where(x=>x.Scenario.ToString().StartsWith("Allowable"))){var old=baseline.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==state.Scenario);for(int m=0;m<12;m++)Near(state.HeatingEnergyDemand[m],old.HeatingEnergyDemand[m],"allowable state invariant");}}
   }
   foreach(var bad in new[]{new H5056ActualHeatingServiceRating("OTHER",150,"synthetic"),new H5056ActualHeatingServiceRating("INSTALLED-BOILER",221,"synthetic"),new H5056ActualHeatingServiceRating("INSTALLED-BOILER",0,"synthetic"),new H5056ActualHeatingServiceRating("INSTALLED-BOILER",double.NaN,"synthetic"),new H5056ActualHeatingServiceRating("INSTALLED-BOILER",150,"")}){
    var run=new At2025EawCalculationOrchestrator().Calculate(req with {HeatingDhwDefinitions=new[]{original with {ActualHeatingServiceRating=bad}}});Check(run.Exception is not null&&run.H5050FinalEnergy is null,"invalid rating rejected");Console.WriteLine("REF8F8_INVALID,"+id+","+run.Exception!.Message);}
  }Console.WriteLine($"REF8F8 checks {checks}/{checks}");
 }
}
