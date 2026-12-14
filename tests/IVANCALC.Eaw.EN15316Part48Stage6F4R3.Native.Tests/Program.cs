using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.TechnicalSystems;

int pass=0;
void Yes(bool ok,string message){if(!ok)throw new Exception("FAILED "+message);pass++;}
void Refuse(Action a,string code){try{a();throw new Exception("NOT REJECTED "+code);}catch(InvalidOperationException ex){if(ex.Message.StartsWith("NOT REJECTED",StringComparison.Ordinal))throw;Yes(ex.Message.Contains(code,StringComparison.Ordinal),code);}}
string relative="validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json";
var d=new DirectoryInfo(AppContext.BaseDirectory);
while(d!=null && !File.Exists(Path.Combine(d.FullName,relative)))d=d.Parent;
if(d is null)throw new FileNotFoundException(relative);
var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(d.FullName,relative)));
var zone=project.UseZones.Single();
var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
var id=new H5056NativeGeneratorIdentity("SYS","HEATER",zone.Id,H5056GeneratorKind.RoomHeater,H5056EnergyCarrier.NaturalGas,true,false,"ZONE_MANAGER:R3");
var def=new H5056HeatingDhwDefinition(zone.Id,H5056HeatingDhwPreset.EfhWorstCase,"R3") {NativeGeneratorIdentity=id};
var pre=new H5056HeatingDhwCalculator().CalculatePreBalance(project,new[]{def},profiles);
var zeroDhw=pre with {Zones=pre.Zones.Select(z=>z with {
    UsefulDhwHeatDemandKilowattHours=MonthlyValues<EnergyKWh>.Zero,
    RecoverableDhwLossesKilowattHours=MonthlyValues<EnergyKWh>.Zero
}).ToArray()};
var req=new EawCalculationRequest(project,ClimateBasis.Reference,null,null,null,new[]{def},
   EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
var outcome=new At2025EawCalculationOrchestrator().Calculate(req);
Yes(outcome.MonthlyDemand!=null && outcome.Climate!=null,"real B8110 climate/demand fixture");
var baseline=new H5056HeatingDhwCalculator().CompleteSystemCalculation(project,new[]{def},zeroDhw,
    outcome.MonthlyDemand!,outcome.Climate!,profiles,outcome.H5056HeatingPeriods,
    outcome.Transmission,outcome.Ventilation);
var required=baseline.Zones.Single().RequiredHeatingGeneratorInletKilowattHours!;
Yes(required.AnnualSum>0,"independent H5056 numerical demand is positive");
var fuel=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>1.2*required[m]));
var aux=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>0.02*required[m]));
En48NativeHourlyGenerationLedger Ledger(string scenario)
{
    var dates=Enumerable.Range(0,8760).Select(i=>new DateTime(2025,1,1).AddHours(i)).ToArray();
    var first=Enumerable.Range(1,12).Select(month=>Array.FindIndex(dates,x=>x.Month==month)).ToArray();
    var hours=Enumerable.Range(0,8760).Select(h=>{
        int m=dates[h].Month-1;bool selected=first[m]==h;
        return new En48HourlyGeneratorStep(h,m+1,"HEATER",zone.Id.Value,
            selected?required[m]:0,selected?required[m]:0,
            selected?required[m]:0,0,0,selected?fuel[m]:0,selected?aux[m]:0,
            0,false,"ISO52016:R3:"+h,"CONTROLLER:R3:"+h);
    }).ToArray();
    return new En48NativeHourlyGenerationLedger(scenario,2025,"SYS",zone.Id.Value,hours,
        required.ToArray(),required.ToArray(),new double[12],fuel.ToArray(),aux.ToArray(),
        new double[12],En15316Part48NativeHourlyCoupling.EvidenceBoundary);
}
var site=new H5050NativeEn48HeatingCandidate(H5050ScenarioKind.RealSiteClimate,
    "SYS","HEATER",zone.Id.Value,H5050EnergyCarrier.GaseousFossil,Ledger("SITE"),required,fuel,aux,"ZONE_MANAGER:R3");
var reference=site with{Scenario=H5050ScenarioKind.RealReferenceClimate,Hourly=Ledger("REFERENCE")};
var pair=new[]{site,reference};
H5050NativeEn48HeatingCoupling.ValidateClimatePair(pair);
Yes(true,"both hourly climates verified");
var active=req with {NativeEn48HeatingCandidates=pair,ActivateNativeEn48InNationalCalculate=true};
var resolved=H5056En48Activation.Resolve(true,pair,H5050ScenarioKind.RealReferenceClimate,
    new[]{def},zeroDhw,active,null);
Yes(resolved is {Count:1} && resolved[zone.Id].FuelInput.AnnualSum>required.AnnualSum,"typed active H5056 source");
Yes(H5056En48Activation.Resolve(false,pair,H5050ScenarioKind.RealSiteClimate,
    new[]{def},zeroDhw,active,null)==null,"legacy inactive unchanged");
Yes(H5056En48Activation.Resolve(true,pair,H5050ScenarioKind.AllowableReferenceClimate,
    new[]{def},zeroDhw,active,null)==null,"benchmark does not inherit generator");
Refuse(()=>H5056En48Activation.Resolve(true,pair,H5050ScenarioKind.RealSiteClimate,
    new[]{def},pre,active,null),"HEATING_ONLY_IDENTITY");
Refuse(()=>H5056En48Activation.Resolve(true,pair,H5050ScenarioKind.RealSiteClimate,
    new[]{def with{NativeGeneratorIdentity=id with{GeneratorId="OTHER"}}},zeroDhw,active,null),"HEATING_ONLY_IDENTITY");
var badPair=new[]{site with{Hourly=site.Hourly with{MonthlyFuelInputKwh=new double[12]}},reference};
Refuse(()=>H5056En48Activation.Resolve(true,badPair,H5050ScenarioKind.RealSiteClimate,
    new[]{def},zeroDhw,active,null),"HOURLY_MONTHLY_BALANCE");
var wrongMonth=site with{Hourly=site.Hourly with{Hours=site.Hourly.Hours.Select((h,i)=>i==0?h with{Month=2}:h).ToArray()}};
Refuse(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{wrongMonth,reference}),"CALENDAR_MONTH");
var source=resolved![zone.Id];
var native=new H5056HeatingDhwCalculator().CompleteSystemCalculation(project,new[]{def},zeroDhw,
    outcome.MonthlyDemand!,outcome.Climate!,profiles,outcome.H5056HeatingPeriods,
    outcome.Transmission,outcome.Ventilation,en48GenerationSources:resolved);
Console.WriteLine($"NATIVE ZONES {native.Zones.Count}; DIAGNOSTICS: "+string.Join(" | ",native.Diagnostics.Select(d=>d.Code+":"+d.Message)));
var nzone=native.Zones.Single();
Yes(nzone.En48NativeGenerationSource?.GeneratorId=="HEATER","H5056 executed typed EN48 generator");
Yes(Enumerable.Range(0,12).All(m=>Math.Abs(nzone.Ledger.GenerationFinalEnergyGaseousHeating[m]-fuel[m])<1e-6),"12 months H5056 fuel positive reconciliation");
Yes(Enumerable.Range(0,12).All(m=>Math.Abs(nzone.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m]-aux[m])<1e-6),"12 months generator auxiliary reconciled");
Console.WriteLine($"H5056 normative readiness={nzone.Readiness.NormativelyClosed}; source={nzone.En48NativeGenerationSource?.GeneratorId}; annual fuel={fuel.AnnualSum:R}; direct room={required.AnnualSum:R}");
// This source fixture has independently unresolved normative service defaults.
// No H5050 certified publication is asserted from a numerically matched H5056 ledger.
if(!nzone.Readiness.NormativelyClosed)
    Refuse(()=>H5056En48Activation.VerifyH5056(native,resolved),"H5056_NATIVE_RECEIPT");
else {
    H5056En48Activation.VerifyH5056(native,resolved);
    Yes(true,"H5056 full national readiness");
}
var diag=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
var ledger=H5050EnergyFlowFactory.Build(project,native,null,new H5050ExternalSystemEnergy(),
    profiles.Resolve(zone.UsageProfileId).MonthlyUsageDays.ToArray(),diag);
Console.WriteLine($"H5050 factory: {ledger.Flows.Count} flows; diagnostics="+string.Join("|",diag.Select(x=>x.Code)));
Console.WriteLine($"National zone status: id={nzone.NativeGeneratorIdentity?.GeneratorId}; readiness={nzone.Readiness.NormativelyClosed}; legacyComplete={nzone.CompleteHeatingEnergyDemandCalculated}; gen={nzone.HeatingGeneration!=null}; physical={nzone.PhysicalHeatingGeneration!=null}; receipt={nzone.En48NativeGenerationSource!=null}");
ledger=H5050NativeEn48HeatingCoupling.Apply(ledger,native.Zones,pair,H5050ScenarioKind.RealReferenceClimate);
H5056En48Activation.VerifyH5050(ledger,native,pair,H5050ScenarioKind.RealReferenceClimate);
Yes(true,"H5050 source-exact carrier and auxiliary ownership");
var natFuel=ledger.Flows.Single(x=>x.Carrier==H5050EnergyCarrier.GaseousFossil && x.Use==H5050EnergyUse.SpaceHeating);
Yes(Enumerable.Range(0,12).All(m=>Math.Abs(natFuel.EnergyKilowattHours[m]-fuel[m])<1e-6),"H5050 12-month gas flow");
var h5050Input=new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate,ledger,
    nzone.HeatingEnergyDemandKilowattHours,MonthlyValues<EnergyKWh>.Zero,
    MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,
    project.Building.ConditionedGrossFloorAreaSquareMetres,true,"EN48-6F4R3 E2E controlled fixture");
var national=new H5050ScenarioCalculator().Calculate(h5050Input);
Yes(national.PrimaryEnergyDemand.ToArray().All(double.IsFinite),"H5050 12-month PEB computed");
Yes(national.CarbonDioxideEquivalentKilograms.ToArray().All(double.IsFinite),"H5050 12-month CO2 computed");
Console.WriteLine($"H5050 primary={national.PrimaryEnergyDemand.AnnualSum:R}; CO2={national.CarbonDioxideEquivalentKilograms.AnnualSum:R}; gas={fuel.AnnualSum:R}");
Console.WriteLine($"Stage6F4R3 H5056 -> H5050 positive numerical fixture {pass}/{pass} PASS");
