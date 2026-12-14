using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int checks=0;
void Pass(bool ok,string name){checks++;if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
void Near(double a,double b,string name){Pass(Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(b)),name);}
void Reject(Action f,string code,string name){bool ok=false;try{f();}catch(InvalidOperationException e){ok=e.Message.Contains(code,StringComparison.Ordinal);}Pass(ok,name);}
MonthlyValues<EnergyKWh> M(double v)=>new(Enumerable.Repeat(v,12));
var zoneId=new ZoneId("Z1");
var identity=new H5056NativeGeneratorIdentity("HeatingSystem-1","G1",zoneId,
    H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,true,false,"ZONE_MANAGER:fixture");
identity.Validate();Pass(identity.SystemId=="HeatingSystem-1","canonical identity preserves actual system");
Reject(()=>(identity with{Source="CALCULATE:guessed"}).Validate(),"EN4-6A4-100","reject fabricated generator authoring");
var generation=new H5056HeatingGenerationDiagnostics(default,1,"source","a","b","c","d",null,M(8),M(0),Array.Empty<H5056HeatingGenerationMonthDiagnostic>());
var zone=new H5056ZoneHeatingDhwSystemResult(zoneId,H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
    M(8),M(0),M(0),M(12),M(12),null!,true,true,"fixture") {
    NativeGeneratorIdentity=identity,
    HeatingGeneration=generation,
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"FIXTURE",Array.Empty<string>(),"source closed")
};
var fuel=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,M(10),"H5056:ZONE:Z1");
var aux=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,M(2),"H5056:AUX:Z1") {
    NativeAuxiliaryComponents=new[] {
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_GENERATION","GENERATION",M(.5),"H5056 §13"),
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_HYDRONIC_DISTRIBUTION","DISTRIBUTION",M(1.5),"H5056 §13")
    }
};
var flowList=new List<H5050MonthlyEnergyFlow>{fuel,aux};
H5050NativeGenerationLineage.Attach(flowList,0,zone);
Pass(flowList[0].NativeGeneratorComponents.Count==1,"H5056 generated one native source row");
Pass(flowList[0].NativeGeneratorComponents[0].GeneratorId=="G1","H5056 native row retains physical GeneratorId");
Pass(flowList[0].NativeGeneratorComponents[0].H5056NormativeSourceClosed,"H5056 source validity preserved");
Near(flowList[0].EnergyKilowattHours[0],10,"native labeling never changes energy");
Pass(flowList[1].NativeGeneratorComponents.Count==0,"auxiliary aggregate does not pretend unique generator");
var ledger=new H5050EnergyCarrierLedger(flowList);
var candidate=new H5050NativeBoilerCandidate(H5050ScenarioKind.RealSiteClimate,"HeatingSystem-1","G1","Z1",
    H5050EnergyCarrier.GaseousFossil,M(8),M(9),M(.75),"EN15316-4-1:PHYSICAL_VERIFIED:measured");
var unchanged=H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate},H5050ScenarioKind.RealReferenceClimate);
Pass(ReferenceEquals(unchanged,ledger),"source exists only for matching H5050 scenario");
var posted=H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate},H5050ScenarioKind.RealSiteClimate);
Pass(posted.Flows.Count==2,"replacement does not create fuel or auxiliary rows");
Near(posted.Flows[0].EnergyKilowattHours[0],9,"physical boiler fuel replaces native H5056 generator component");
Near(posted.Flows[1].EnergyKilowattHours[0],2.25,"only generator auxiliary is replaced; distribution stays original");
Near(posted.Flows[1].NativeAuxiliaryComponents[0].MonthlyKilowattHours[0],.75,"boiler auxiliary component source unchanged");
Near(posted.Flows[1].NativeAuxiliaryComponents[1].MonthlyKilowattHours[0],1.5,"distribution electricity not claimed by boiler");
H5050NativeAuxiliaryProvenance.Validate(posted.Flows[1].EnergyKilowattHours,posted.Flows[1].NativeAuxiliaryComponents);
Pass(posted.Flows[0].SourceId.Contains("PHYSICAL_VERIFIED"),"fuel replacement marked as physical/normative bridge");
var originalResult=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,ledger,M(8),M(0),M(0),M(0),100,true,"fixture"));
var postedResult=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,posted,M(8),M(0),M(0),M(0),100,true,"fixture"));
Near(originalResult.FinalEnergyDemand[0],12,"baseline H5050 final energy calculated natively");
Near(postedResult.FinalEnergyDemand[0],11.25,"H5050 EEB recalculated from replaced carrier energy");
Pass(postedResult.PrimaryEnergyDemand[0]!=originalResult.PrimaryEnergyDemand[0],"H5050 PEB genuinely recomputed");
Pass(postedResult.CarbonDioxideEquivalentKilograms[0]!=originalResult.CarbonDioxideEquivalentKilograms[0],"H5050 CO2 genuinely recomputed");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate,candidate},candidate.Scenario),"EN4-6A4-300","same generator cannot be posted twice");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate with{GeneratorId="FAKE"}},candidate.Scenario),"EN4-6A4-303","different frozen GeneratorId blocked");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate with{GeneratorUsefulKilowattHours=M(7)}},candidate.Scenario),"EN4-6A4-304","generation inlet heat mismatch blocked");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate with{Source="ZONE_MANAGER:NOT_PHYSICAL"}},candidate.Scenario),"EN4-6A4-301","candidate cannot be authored as a thermal input");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone with{Readiness=zone.Readiness with{Level=H5056ClosureLevel.TypedContractComplete}}},new[]{candidate},candidate.Scenario),"EN4-6A4-303","source open H5056 denied");
bool nanRejected=false;try{_ = M(double.NaN);}catch(ArgumentOutOfRangeException){nanRejected=true;}Pass(nanRejected,"nonfinite fuel blocked by MonthlyValues at source");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone},new[]{candidate with{Carrier=H5050EnergyCarrier.Electricity}},candidate.Scenario),"EN4-6A4-301","electricity cannot be declared boiler fuel");
Reject(()=>H5050NativeBoilerReplacement.Apply(new H5050EnergyCarrierLedger(new[]{flowList[0]}),new[]{zone},new[]{candidate},candidate.Scenario),"EN4-6A4-308","cannot add boiler auxiliary without a source component");
Reject(()=>H5050NativeBoilerReplacement.Apply(ledger,new[]{zone,zone with{ZoneId=new ZoneId("Z2"),NativeGeneratorIdentity=identity with{ZoneId=new ZoneId("Z2")}}},new[]{candidate},candidate.Scenario),"EN4-6A4-309","shared multi-zone generator cannot be replaced as one zone");
// Real Zone Manager -> Phase44 binder: no author-supplied fake GeneratorId enters H5056.
var author=new EawEn15316Part4BoilerAuthoring(EawEn15316Part4BoilerDataRoute.ProductValues,
    "NaturalGas","BOILER","BURNER","CTRL","HEATING","ROOM",
    "PRODUCT:TEST",false,Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:TEST");
// Source-exact regression: the H5056 preset is a condensing boiler, not a plain boiler.
var source=new EawHeatGeneratorData(H5056GeneratorKind.CondensingBoiler,H5056EnergyCarrier.NaturalGas,15,false,
    "GAS_BOILER",null,"ROOM",null,null,null,null,null,null,new H5056SystemOverrides(),true,
    "ZONE_MANAGER:TEST") {En15316Part4BoilerAuthoring=author};
var plant=UniversalGenerationRuntime.Resolve(source);
var data=new EawHeatingSystemData(new[]{zoneId},null,null,null,source,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,"test")
    {ResolvedGenerationPlant=plant};
var systems=new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {IsPlaceholder=false,Data=data}}};
var definition=new H5056HeatingDhwDefinition(zoneId,data.ResolvedPreset,"ZONE_MANAGER:TEST");
var binding=En15316Part4NativeH5056Runtime.Bind(systems,new[]{definition});
Pass(binding.VerifiedRows==1 && binding.AggregatedRows==0,"Zone Manager frozen single condensing boiler binds to its matching H5056 preset");
var wrongPreset=new H5056HeatingDhwDefinition(zoneId,H5056HeatingDhwPreset.EfhGasCombination70_55,"ZONE_MANAGER:TEST");
Pass(En15316Part4NativeH5056Runtime.Bind(systems,new[]{wrongPreset}).AggregatedRows==1,
    "same carrier cannot assert a different boiler technology preset");
Pass(binding.Definitions.Single().NativeGeneratorIdentity?.GeneratorId==plant.Generators[0].Id,
    "H5056 canonical generator ID comes from real frozen generator");
Pass(En15316Part4NativeH5056Runtime.Bind(null,new[]{definition}).VerifiedRows==0,
    "no Zone Manager graph means no invented identity");
Reject(()=>En15316Part4NativeH5056Runtime.Bind(systems,new[]{definition with{NativeGeneratorIdentity=identity}}),
    "EN4-6A4-200","caller cannot bypass frozen graph identity");
var multi=systems with{Heating=new[]{new EawHeatingSystem {IsPlaceholder=false,Data=data},
    new EawHeatingSystem {IsPlaceholder=false,Data=data}}};
Pass(En15316Part4NativeH5056Runtime.Bind(multi,new[]{definition}).AggregatedRows==1,
    "duplicate zone owners cannot assert one boiler");
var twoGenPlant=plant with{Generators=new[]{plant.Generators[0],plant.Generators[0] with{Id="G2"}}};
Pass(En15316Part4NativeH5056Runtime.Bind(systems with {Heating=new[]{new EawHeatingSystem{
    IsPlaceholder=false,Data=data with {ResolvedGenerationPlant=twoGenPlant}}}},new[]{definition}).AggregatedRows==1,
    "bivalent or two-boiler system remains native aggregate");
var fullMonths=Enumerable.Range(1,12).Select(m=>new En15316Part4BoilerMonthlyRuntime.Month(m,true,8,0,0,0,9,0,0,0,0)).ToArray();
var physicalMonthly=new En15316Part4BoilerMonthlyRuntime.Result(
    "PHYSICAL_12_MONTHS_ONLY_NO_H505X_POSTING",new[]{
      new En15316Part4BoilerMonthlyRuntime.Generator("HeatingSystem-1",plant.Generators[0].Id,
      "ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING",fullMonths,"PRODUCT:TEST")},
      Array.Empty<En15316Part4BoilerMonthlyRuntime.NativeComparison>(),"test");
var proposed=En15316Part4NativePostingRuntime.Propose(systems,physicalMonthly,true);
Pass(proposed.Candidates.Count==1,"Calculate prepares site-specific physical generator candidate");
Pass(proposed.Candidates[0].Scenario==H5050ScenarioKind.RealSiteClimate,"candidate cannot change five other normative scenario variants");
Pass(En15316Part4NativePostingRuntime.Propose(systems,physicalMonthly,false).Candidates.Count==0,
    "unreconciled ISO/H505x heat basis prohibits national posting");
Pass(En15316Part4NativeH5056Runtime.Bind(multi,new[]{definition}).VerifiedRows==0,
    "multi-system owner is blocked at H5056 source, even if one hourly generator has energy");
Console.WriteLine($"Stage6A4 native source and posting: {checks}/{checks} PASS");
