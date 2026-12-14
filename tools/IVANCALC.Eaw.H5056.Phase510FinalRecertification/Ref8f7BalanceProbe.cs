using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f7BalanceProbe {
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases) {
  int checks=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F7 "+s);checks++;}void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-8,s+" "+a+" != "+b);
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;var d=Ref8f5StoredBoilerProbe.Materialize(project.UseZones.Single().Id,preset,bf);
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
   var baseline=new At2025EawCalculationOrchestrator().Calculate(req);
   if(baseline.Exception is not null || baseline.H5056HeatingDhw is null)throw new InvalidOperationException(id,baseline.Exception);
   var targeted=id.StartsWith("T26-")||id.StartsWith("T31-");
   var declared=new EawSiteDesignTemperature(-13.40,project.Location.CadastralCommunityNumber!.Value,project.Location.ElevationMetres,"ÖNORM H 5056-2:2025 Table 19, Schladming 750 m, -13.40 C");
   var variants=targeted?new[]{("Default",baseline),("DeclaredSiteNAT",new At2025EawCalculationOrchestrator().Calculate(req with {SiteDesignTemperature=declared}))}:new[]{("Default",baseline)};
   foreach(var (label,run) in variants){
   Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null && run.Request.ClimateOverride is null,"ordinary request");if(run.Exception is not null || run.H5056HeatingDhw is null)throw new InvalidOperationException(id,run.Exception);
   if(label=="DeclaredSiteNAT"){
    Near(run.Climate!.NormalOutdoorTemperatureCelsius,basis==ClimateBasis.Site?-13.40:baseline.Climate!.NormalOutdoorTemperatureCelsius,"site-only NAT");
    for(int m=0;m<12;m++){Near(run.Climate.MonthlyOutdoorTemperatureCelsius[m],baseline.Climate!.MonthlyOutdoorTemperatureCelsius[m],"unchanged weather");if(basis==ClimateBasis.Reference)Near(run.H5056HeatingDhw.Zones.Single().HeatingEnergyDemandKilowattHours[m],baseline.H5056HeatingDhw.Zones.Single().HeatingEnergyDemandKilowattHours[m],"RK invariant");}
    if(basis==ClimateBasis.Site){bool rejected=false;try{(declared with {CadastralCommunityNumber=declared.CadastralCommunityNumber+1}).Apply(baseline.Climate!);}catch(InvalidOperationException){rejected=true;}Check(rejected,"wrong site rejected");}
    Check(run.H5050FinalEnergy?.SourceSurfaceClosed != true,"no statutory admission");
    Check(run.H5050FinalEnergy?.Scenarios.Count==6 && baseline.H5050FinalEnergy?.Scenarios.Count==6,"six national states materialized");
    foreach(var state in run.H5050FinalEnergy!.Scenarios){var old=baseline.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==state.Scenario);if(state.Scenario.ToString().EndsWith("ReferenceClimate"))for(int m=0;m<12;m++){Near(state.HeatingEnergyDemand[m],old.HeatingEnergyDemand[m],"national RK HEB invariant");Near(state.FinalEnergyDemand[m],old.FinalEnergyDemand[m],"national RK EEB invariant");}}
    foreach(var invalid in new[]{declared with {Celsius=double.NaN},declared with {SourceId=""}}){bool rejected=false;try{invalid.Validate();}catch(ArgumentException){rejected=true;}Check(rejected,"invalid declaration rejected");}
   }
   if(targeted && run.H5050FinalEnergy is {} national)Console.WriteLine("REF8F7_NATIONAL,"+JsonSerializer.Serialize(new{id,label,national.SourceSurfaceClosed,national.H5050_2NumericallyAccepted,states=national.Scenarios.Select(x=>new{scenario=x.Scenario.ToString(),heb=x.HeatingEnergyDemand.ToArray(),eeb=x.FinalEnergyDemand.ToArray()})}));
   var z=run.H5056HeatingDhw.Zones.Single();var f=z.FinalBalance!;var b=f.ServiceBalanceMonths!;var p=z.HeatingPeriod!.Months;var gen=z.HeatingGeneration!.Months;var aux=z.AuxiliaryEnergy!.Months;var dist=z.HeatingDistribution!.Months;
   for(int m=0;m<12;m++){
    var t=b[m];var pp=p[m];var g=gen[m];var a=aux[m];var recH=f.RecoverableHeatingLossesKilowattHours[m];var recS=f.RecoverableSolarPipeLossesKilowattHours[m];var recA=f.RecoverableAirHeatingLossesKilowattHours[m];var ql=Math.Max(0,t.SignedHeatTransfer*t.HeatingFraction);var qg=Math.Max(0,t.BaseGains*t.HeatingFraction);var gains=qg+recH+t.FinalDhwRecovery+recS+recA;
    var ratio=ql==0?(gains==0?0:double.PositiveInfinity):gains/ql;var eta=double.IsPositiveInfinity(ratio)?0:Math.Abs(ratio-1)<=1e-12?t.NumericalParameter/(1+t.NumericalParameter):(1-Math.Pow(ratio,t.NumericalParameter))/(1-Math.Pow(ratio,t.NumericalParameter+1));
    Near(t.Utilization,eta,"Eq17-19");Near(t.HeatingFraction,pp.HeatingFraction!.Value,"period handoff");Near(t.HeatingDays,pp.HeatingDays!.Value,"calendar handoff");Near(pp.RawGammaH,(pp.BaseHeatGainsHeatingKilowattHours+pp.RecoverableDhwLossesKilowattHours)/pp.HeatTransferHeatingKilowattHours,"Eq61");
    var expectedH=Math.Max(0,ql+z.Ledger.HeatingEmissionLosses[m]+z.Ledger.HeatingDistributionLosses[m]+z.Ledger.HeatingStorageLosses[m]+f.AirHeatingLossesKilowattHours[m]-eta*gains-t.DirectAirHeatingSupply);Near(t.RequiredHeating,expectedH,"Eq74");
    Near(g.RuntimeHours,(g.RequiredHeatingKilowattHours+g.RequiredDhwKilowattHours)/g.NominalPowerPerSystemKilowatts,"Eq107");Near(a.CombinedGeneratorRuntimeHours,g.RuntimeHours,"combined runtime identity");Near(a.HeatingRuntimeHours,g.RequiredHeatingKilowattHours/a.HeatingRuntimePowerTotalKilowatts,"Eq79 heating-equivalent");Near(a.DhwRuntimeHours,g.RequiredDhwKilowattHours/a.DhwRuntimePowerTotalKilowatts,"Eq42 DHW-equivalent");Near(a.HydronicDistributionRuntimeHours,a.HeatingRuntimeHours,"Eq243 service runtime");Near(a.HeatingHydronicDistributionAuxiliaryKilowattHours,a.HeatingPumpPowerKilowatts*a.HydronicDistributionRuntimeHours,"Eq243 energy");Near(t.PreBalanceDhwRecovery,t.FinalDhwRecovery,"DHW recovery once");
    Console.WriteLine("REF8F7_MONTH,"+JsonSerializer.Serialize(new{id,label,month=m+1,bgf,bf,balance=t,period=pp,circuit=dist[m],recH,recS,recA,emission=z.Ledger.HeatingEmissionLosses[m],distribution=z.Ledger.HeatingDistributionLosses[m],storage=z.Ledger.HeatingStorageLosses[m],airLoss=f.AirHeatingLossesKilowattHours[m],gen=g,aux=a,heb=z.HeatingEnergyDemandKilowattHours[m]}));
   }
   }
  }Console.WriteLine($"REF8F7 checks {checks}/{checks}");
 }
}
