using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f11ControlProbe {
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases) {
  int checks=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F11 "+s);checks++;} void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-8,s+" "+a+" != "+b);
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;
   var d=H5056PhysicalPipeLengths.MaterializeSingleUnit(Ref8f5StoredBoilerProbe.Materialize(project.UseZones.Single().Id,preset,bf),bgf,bf);
   var nat=new EawSiteDesignTemperature(-13.4,project.Location.CadastralCommunityNumber!.Value,project.Location.ElevationMetres,"H5056-2 Table 19 NAT");
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault)){SiteDesignTemperature=nat};
   var row=H5056HeatingDistributionCatalog.Resolve(preset);var authored=d.HeatingDistributionAuthoring!;
   Check(row.CircuitControlMode==H5056HeatingCircuitControlMode.Sliding,"Table 19 source row");
   var explicitSliding=authored with {CircuitControlMode=H5056HeatingCircuitControlMode.Sliding,SourceId="H5056-2:2025 Table 19 sliding circuit"};
   var explicitConstant=authored with {CircuitControlMode=H5056HeatingCircuitControlMode.Constant,SourceId="Synthetic control sensitivity; not validation input"};
   Check(explicitSliding.Apply(row with {CircuitControlMode=H5056HeatingCircuitControlMode.Constant}).CircuitControlMode==H5056HeatingCircuitControlMode.Sliding,"explicit sliding overrides conflicting catalog");
   Check(explicitConstant.Apply(row).CircuitControlMode==H5056HeatingCircuitControlMode.Constant,"explicit constant overrides catalog");
   bool invalid=false;try{(authored with{CircuitControlMode=(H5056HeatingCircuitControlMode)999}).Validate();}catch(ArgumentOutOfRangeException){invalid=true;}Check(invalid,"invalid mode rejected");
   double[]? baseline=null;double[]? baseLoss=null;double[]? baseTemp=null;
   foreach(var (label,a) in new[]{("Inherited",authored),("ExplicitSliding",explicitSliding),("SyntheticConstant",explicitConstant)}){
    var def=d with{HeatingDistributionAuthoring=a};var run=new At2025EawCalculationOrchestrator().Calculate(req with{HeatingDhwDefinitions=new[]{def}});
    if(run.Exception is not null||run.H5056HeatingDhw is null)throw new InvalidOperationException(id+" "+label,run.Exception);
    var z=run.H5056HeatingDhw.Zones.Single(); var months=z.HeatingDistribution!.Months;var heb=z.HeatingEnergyDemandKilowattHours.ToArray();var loss=z.Ledger.HeatingDistributionLosses.ToArray();
    Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"ordinary Production");Check(z.RuntimeSourceEvidence?.LocalGateSatisfied==false&&!z.Readiness.NormativelyClosed,"no gate promotion");Check(run.H5050FinalEnergy?.SourceSurfaceClosed!=true,"national gate closed");
    for(int m=0;m<12;m++){
     var t=months[m];Check(t.CircuitControlMode==(label=="SyntheticConstant"?"Constant":"Sliding"),"effective mode");
     if(label=="SyntheticConstant") Near(t.MeanHeatingCircuitTemperatureCelsius,35,"Eq7 constant");
     if(label=="ExplicitSliding"){Near(heb[m],baseline![m],"HEB parity");Near(loss[m],baseLoss![m],"distribution parity");Near(t.MeanHeatingCircuitTemperatureCelsius,baseTemp![m],"temperature parity");}
    }
    if(label=="Inherited"){baseline=heb;baseLoss=loss;baseTemp=months.Select(m=>m.MeanHeatingCircuitTemperatureCelsius).ToArray();}
    if(label=="SyntheticConstant")Check(loss.Where((x,i)=>Math.Abs(x-baseLoss![i])>1e-6).Any(),"physical sensitivity");
    Ref8f12VendorTraceProbe.Emit(id,label,bgf,z);
    Console.WriteLine("REF8F11_RESULT,"+JsonSerializer.Serialize(new{id,label,basis=basis.ToString(),bgf,heb,loss,months,z.RuntimeSourceEvidence,z.Readiness,nationalClosed=run.H5050FinalEnergy?.SourceSurfaceClosed}));
   }
  }
  Console.WriteLine($"REF8F11 checks {checks}/{checks}");
 }
}
