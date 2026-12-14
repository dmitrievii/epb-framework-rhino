using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R=IVANCALC.Eaw.Orchestration.PumpOwnershipClosure;

var count=0;var failed=0;
void Run(string label,Action fn) {count++;try {fn();}catch(Exception ex){failed++;Console.WriteLine("FAIL: "+label+" :: "+ex);}}
void Check(bool ok) {if(!ok)throw new InvalidOperationException("FAILED_TEST_ASSERTION");}
void Reject(string label,Action fn,string code)=>Run(label,()=>
{try{fn();}catch(InvalidOperationException ex) when(ex.Message.Contains(code,StringComparison.Ordinal)) {return;}
 throw new InvalidOperationException("Expected failure "+code);});
const int YEAR=2026,N=8760;
P.Plan Plan(ClimateBasis climate)
{
    var circuits=new List<P.Hour>(N*3);
    var pumps=new List<P.PhysicalPumpHour>(N*2);
    for(int h=0;h<N;h++)
    {
        circuits.Add(new(h,"heat",P.Service.Heating,"Z1","Z2","P-shared",2,1.8,.3,.2,0,.1,.05,"EN3:heat"));
        circuits.Add(new(h,"dhw",P.Service.Dhw,"TAP","Z2","P-shared",1,.9,.15,.1,0,.05,.04,"EN3:dhw"));
        circuits.Add(new(h,"cool",P.Service.Cooling,"Z2","Z1","P-cool",1.3,1,.2,.15,0,.1,.025,"EN3:cool"));
        pumps.Add(new(h,"P-shared",.3,.15,.09,"FROZEN:METER:SHARED"));
        pumps.Add(new(h,"P-cool",.2,.1,.025,"FROZEN:METER:COOL"));
    }
    return new(YEAR,climate,"FROZEN:SYSTEM:1",circuits)
    {PhysicalPumpHours=pumps};
}
P.Plan Change(P.Plan source,int circuitIndex,Func<P.Hour,P.Hour> f)
{
    var circuits=source.Circuits.ToArray();circuits[circuitIndex]=f(circuits[circuitIndex]);
    return source with {Circuits=circuits};
}
P.Plan ChangePump(P.Plan source,int index,Func<P.PhysicalPumpHour,P.PhysicalPumpHour> f)
{
    var pumps=source.PhysicalPumpHours!.ToArray();pumps[index]=f(pumps[index]);
    return source with {PhysicalPumpHours=pumps};
}
Run("one shared physical pump; 8760 receipts each; no service double posting",()=>
{
    var x=P.Audit(Plan(ClimateBasis.Site));
    Check(x.IndependentlyReceiptedPhysicalPumps&&x.PhysicalPumpMonths.Count==24);
    Check(Math.Abs(x.AnnualPhysicalPumpElectricKwh-.5*N)<1e-7);
    Check(x.PhysicalPumpMonths.Where(x=>x.PumpId=="P-shared").All(x=>x.SharedAcrossServices));
    Check(x.Months.Where(x=>x.Service==P.Service.Heating || x.Service==P.Service.Dhw)
        .All(x=>x.PumpElectricKwh==0));
    Check(Math.Abs(x.Months.Where(x=>x.Service==P.Service.Cooling).Sum(x=>x.PumpElectricKwh)-.2*N)<1e-7);
    Check(Math.Abs(x.PhysicalPumpMonths.Where(x=>x.PumpId=="P-shared")
        .Sum(x=>x.ElectricKwh)-.3*N)<1e-7);
    Check(!x.NationalH505xPosted);
});
Run("same physical topology for site/reference, climate-specific device energy",()=>
{
    var a=Plan(ClimateBasis.Site);var b=Plan(ClimateBasis.Reference);
    var pumps=b.PhysicalPumpHours!.Select(p=>p.PumpId=="P-shared"
        ?p with {ElectricKwh=.35}:p).ToArray();
    b=b with{PhysicalPumpHours=pumps};
    var result=IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),
        new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,a},{ClimateBasis.Reference,b}});
    Check(result.ThermalScenarios[ClimateBasis.Site].AnnualPhysicalPumpElectricKwh<
        result.ThermalScenarios[ClimateBasis.Reference].AnnualPhysicalPumpElectricKwh);
});
Reject("circuit cannot post electricity when physical device receipt exists",()=>
    P.Audit(Change(Plan(ClimateBasis.Site),0,x=>x with{PumpElectricKwh=.3})),"PUMP_CIRCUIT_DOUBLE_POSTING");
Reject("no duplicate meter for one device-hour",()=>
{var a=Plan(ClimateBasis.Site);P.Audit(a with{PhysicalPumpHours=a.PhysicalPumpHours!.Append(a.PhysicalPumpHours![0]).ToArray()});},
    "DUPLICATE_PHYSICAL_PUMP_HOUR");
Reject("physical device-hour cannot be fabricated if missing",()=>
{var a=Plan(ClimateBasis.Site);P.Audit(a with{PhysicalPumpHours=a.PhysicalPumpHours!.Skip(1).ToArray()});},
    "PUMP_RECEIPT_MISSING");
Reject("meter cannot be lower than heat transferred by pump",()=>
    P.Audit(ChangePump(Plan(ClimateBasis.Site),0,x=>x with{ElectricKwh=.1})),"PUMP_PHYSICAL_HEAT_CLOSURE");
Reject("no invented flow heat partition",()=>
    P.Audit(ChangePump(Plan(ClimateBasis.Site),0,x=>x with{HeatToFluidKwh=.14})),"PUMP_PHYSICAL_HEAT_CLOSURE");
Reject("source identity frozen across every device-hour",()=>
    P.Audit(ChangePump(Plan(ClimateBasis.Site),2,x=>x with{PhysicalEvidence="OTHER"})),"PUMP_MUTABLE_EVIDENCE");
Reject("no unreferenced physical electricity",()=>
{var a=Plan(ClimateBasis.Site);var p=a.PhysicalPumpHours![0] with{PumpId="UNKNOWN"};
 P.Audit(a with{PhysicalPumpHours=a.PhysicalPumpHours!.Append(p).ToArray()});},"PUMP_RECEIPT_UNREFERENCED");
Reject("no negative kWh",()=>
    P.Audit(ChangePump(Plan(ClimateBasis.Site),0,x=>x with{ElectricKwh=-1})),"PUMP_RECEIPT_INVALID");
Reject("no simultaneous chilled/hot use of one pump",()=>
{var a=Plan(ClimateBasis.Site);
 P.Audit(a with{Circuits=a.Circuits.Select(x=>x.CircuitId=="cool"
    ?x with{PumpId="P-shared"}:x).ToArray()});},"PUMP_INCOMPATIBLE_HOT_COLD");
Reject("frozen physical pump identity must match across climates",()=>
{
    var a=Plan(ClimateBasis.Site);var b=Plan(ClimateBasis.Reference);
    var pumps=b.PhysicalPumpHours!.Select(x=>x.PumpId=="P-shared"
        ?x with{PhysicalEvidence="DIFFERENT_SOURCE"}:x).ToArray();
    IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),
        new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,a},{ClimateBasis.Reference,b with{PhysicalPumpHours=pumps}}});
},"PUMP_FROZEN_PAIR");
Run("national posting absent -> explicit source blocker, never invented",()=>
{
    var paired=IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),
        new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,Plan(ClimateBasis.Site)},
            {ClimateBasis.Reference,Plan(ClimateBasis.Reference)}});
    var r=R.Audit(paired,null,Array.Empty<R.FrozenNativeBinding>());
    Check(!r.FullyReconciled&&r.VerifiedMonths.Count==0&&
        r.Blockers.Contains("NATIVE_H5050_SITE_REFERENCE_MISSING"));
});
// Construct source-native H5050 carrier components independently. These are
// already posted kWh; Stage R4 must never add them a second time.
MonthlyValues<EnergyKWh> Constant(double v) =>
    new(Enumerable.Repeat(v,12).Select((x,m)=>x*DateTime.DaysInMonth(YEAR,m+1)*24));
H5050ScenarioResult NativeScenario(H5050ScenarioKind kind,bool wrong=false,bool unverified=false)
{
    var heat=new H5050NativeAuxiliaryComponent("H5056/P-SHARED/PHYSICAL_PUMP","DISTRIBUTION",
        Constant(wrong?.31:.3),"H5056:verified-native",!unverified);
    var cool=new H5050NativeAuxiliaryComponent("H5058/P-COOL/PHYSICAL_PUMP","DISTRIBUTION",
        Constant(.2),"H5058:verified-native",true);
    var ledger=new H5050EnergyCarrierLedger(new[]{
        new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,
            heat.MonthlyKilowattHours,"H5056:source-native") {NativeAuxiliaryComponents=new[]{heat}},
        new H5050MonthlyEnergyFlow(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,
            cool.MonthlyKilowattHours,"H5058:source-native") {NativeAuxiliaryComponents=new[]{cool}}
    });
    var zero=MonthlyValues<EnergyKWh>.Zero;
    return new H5050ScenarioResult(Scenario:kind,HeatingEnergyDemand:zero,CoolingEnergyDemand:zero,
        LightingEnergyDemand:zero,HouseholdOrOperationalElectricity:zero,
        FinalEnergyDemand:zero,PrimaryEnergyDemand:zero,PrimaryEnergyNonRenewable:zero,
        PrimaryEnergyRenewable:zero,CarbonDioxideEquivalentKilograms:zero,
        GrossFloorAreaSquareMetres:100,HeatingDemandKilowattHoursPerSquareMetreYear:0,
        FinalEnergyKilowattHoursPerSquareMetreYear:0,PrimaryEnergyKilowattHoursPerSquareMetreYear:0,
        PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear:0,
        PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear:0,
        CarbonDioxideEquivalentKilogramsPerSquareMetreYear:0,
        PhotovoltaicExportKilowattHoursPerYear:0,Ledger:ledger,IsComplete:true,CompletenessNote:"source-matched");
}
H5050Result Native(bool wrong=false,bool unverified=false)=>new(
    BuildingCategory.SingleFamilyHouse,100,1,new[]{
        NativeScenario(H5050ScenarioKind.RealSiteClimate,wrong,unverified),
        NativeScenario(H5050ScenarioKind.RealReferenceClimate,wrong,unverified)},
    Array.Empty<H5050RequirementResult>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),true,false);
IntegratedPhysicalAuditResult Paired()=>IntegratedPhysicalClosureAudit.Audit(
    new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
    Array.Empty<HourlyDispatchResult>(),
    new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,Plan(ClimateBasis.Site)},
        {ClimateBasis.Reference,Plan(ClimateBasis.Reference)}});
R.FrozenNativeBinding[] Bindings()=>new[]{
    new R.FrozenNativeBinding(ClimateBasis.Site,"P-shared","H5056/P-SHARED/PHYSICAL_PUMP",
        "FROZEN:SYSTEM:1","METER-LINK:P-SHARED"),
    new R.FrozenNativeBinding(ClimateBasis.Site,"P-cool","H5058/P-COOL/PHYSICAL_PUMP",
        "FROZEN:SYSTEM:1","METER-LINK:P-COOL"),
    new R.FrozenNativeBinding(ClimateBasis.Reference,"P-shared","H5056/P-SHARED/PHYSICAL_PUMP",
        "FROZEN:SYSTEM:1","METER-LINK:P-SHARED"),
    new R.FrozenNativeBinding(ClimateBasis.Reference,"P-cool","H5058/P-COOL/PHYSICAL_PUMP",
        "FROZEN:SYSTEM:1","METER-LINK:P-COOL")};
Run("48 device-month H5050 components source-matched and unchanged",()=>
{
    var x=R.Audit(Paired(),Native(),Bindings());
    Check(x.VerifiedMonths.Count==48 && x.PhysicalPumpsMatchedToNativeComponents &&
        !x.FullyReconciled && Math.Abs(x.SiteAnnualReconciledElectricKwh-.5*N)<1e-7);
    Check(x.Blockers.Contains("OTHER_NATIVE_AUXILIARY_DEVICE_DISJOINTNESS_NOT_ESTABLISHED"));
});
Reject("different national pump kWh rejected",()=>R.Audit(Paired(),Native(wrong:true),Bindings()),
    "NATIVE_PUMP_KWH_DIFFERENCE");
Reject("native component identity must be independently verified",()=>
    R.Audit(Paired(),Native(unverified:true),Bindings()),"NATIVE_DEVICE_IDENTITY_UNVERIFIED");
Reject("duplicated canonical owner cannot be bound twice",()=>
    R.Audit(Paired(),Native(),Bindings().Append(Bindings()[0]).ToArray()),
    "DUPLICATE_NATIVE_PUMP_OWNER");
Reject("same physical pump cannot switch national source-path between climates",()=>
{
    var bs=Bindings();bs[2]=bs[2] with{IndependentDeviceIdentityEvidence="ANOTHER"};
    R.Audit(Paired(),Native(),bs);
},"NATIVE_PUMP_FROZEN_PAIR");
Run("missing one pump binding remains fail-closed",()=>
{
    var x=R.Audit(Paired(),Native(),Bindings().Skip(1).ToArray());
    Check(!x.FullyReconciled && x.Blockers.Contains("Site:UNMAPPED_PHYSICAL_PUMPS"));
});

Run("leap calendar 8784 device hours with exact physical kWh",()=>
{
    var a=Plan(ClimateBasis.Site);
    var circuits=a.Circuits.Concat(a.Circuits.Take(24*3).Select(x=>x with {HourIndex=x.HourIndex+N})).ToArray();
    var pumps=a.PhysicalPumpHours!.Concat(a.PhysicalPumpHours!.Take(24*2)
        .Select(x=>x with {HourIndex=x.HourIndex+N})).ToArray();
    var leap=P.Audit(a with {Year=2028,Circuits=circuits,PhysicalPumpHours=pumps});
    Check(Math.Abs(leap.AnnualPhysicalPumpElectricKwh-.5*8784)<1e-7 &&
        leap.PhysicalPumpMonths.Count==24);
});
Reject("REFERENCE pump consumption cannot borrow SITE H5050 kWh",()=>
{
    var site=Plan(ClimateBasis.Site);var reference=Plan(ClimateBasis.Reference);
    reference=reference with {PhysicalPumpHours=reference.PhysicalPumpHours!.Select(x=>
        x.PumpId=="P-shared"?x with{ElectricKwh=.35}:x).ToArray()};
    var paired=IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),
        new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,site},
            {ClimateBasis.Reference,reference}});
    R.Audit(paired,Native(),Bindings());
},"NATIVE_PUMP_KWH_DIFFERENCE");

Console.WriteLine($"Stage 7.2R4 physical pump tests {count-failed}/{count} PASS");
return failed==0?0:1;
