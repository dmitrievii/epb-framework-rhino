using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R=IVANCALC.Eaw.Orchestration.PumpOwnershipClosure;
using R5=IVANCALC.Eaw.Orchestration.CompleteElectricalDeviceOwnership;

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


// R5 extends R4 by proving an exact native-to-device roster for the ENTIRE
// imported-electricity H5050 boundary; nothing is re-posted or inferred.
H5050Result DeviceNative(bool fan=true, bool identity=true, bool unclassified=false)
{
    var original=Native();
    return original with { Scenarios=original.Scenarios.Select(s=>
    {
        var electrical=s.Ledger.Flows.Select(f=>f with
        {
            NativeAuxiliaryComponents=f.NativeAuxiliaryComponents.Select(c=>c with
            {
                PhysicalDeviceId=identity?(c.SourceComponentPath.Contains("P-SHARED",StringComparison.Ordinal)?"P-shared":"P-cool"):string.Empty,
                FrozenDeviceEvidence=identity?(c.SourceComponentPath.Contains("P-SHARED",StringComparison.Ordinal)?"METER-LINK:P-SHARED":"METER-LINK:P-COOL"):string.Empty
            }).ToArray()
        }).ToList();
        if(fan)
        {
            var amount=Constant(.05);
            electrical.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,
                H5050EnergyCarrier.Electricity,amount,"H5057:independently-sourced")
            {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
                "H5057/F1/PHYSICAL_FAN","VENTILATION",amount,"H5057:source-verified",true)
            {PhysicalDeviceId="F1",FrozenDeviceEvidence="FROZEN:FAN:1"}}});
        }
        if(unclassified)
            electrical.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.OperationalElectricity,
                H5050EnergyCarrier.Electricity,Constant(.07),"UNRESOLVED:ELECTRICITY"));
        return s with{Ledger=new H5050EnergyCarrierLedger(electrical)};
    }).ToArray()};
}
R5.FrozenDeviceBinding[] DeviceBindings(bool fan=true)=>
    new[]{ClimateBasis.Site,ClimateBasis.Reference}.SelectMany(climate=>
    {
        var list=new List<R5.FrozenDeviceBinding>{
            new(climate,"P-shared",R5.ElectricalDeviceKind.Pump,
                "H5056/P-SHARED/PHYSICAL_PUMP","FROZEN:SYSTEM:1","METER-LINK:P-SHARED"),
            new(climate,"P-cool",R5.ElectricalDeviceKind.Pump,
                "H5058/P-COOL/PHYSICAL_PUMP","FROZEN:SYSTEM:1","METER-LINK:P-COOL")};
        if(fan) list.Add(new(climate,"F1",R5.ElectricalDeviceKind.Fan,
            "H5057/F1/PHYSICAL_FAN","FROZEN:SYSTEM:1","FROZEN:FAN:1"));
        return list;
    }).ToArray();
Run("R5 full imported electrical device boundary including independent fan",()=>
{
    var physical=Paired(); var pump=R.Audit(physical,Native(),Bindings());
    var owned=R5.Audit(physical,pump,DeviceNative(),DeviceBindings());
    Check(owned.AllImportedElectricityDeviceOwned && owned.Blockers.Count==0 &&
        owned.VerifiedDeviceMonths.Count==72 &&
        Math.Abs(owned.SiteAnnualVerifiedElectricityKwh-.55*N)<1e-7);
});
Run("R5 no-other-device case also closes when entire boundary is covered",()=>
{
    var physical=Paired();var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        DeviceNative(fan:false),DeviceBindings(fan:false));
    Check(a.AllImportedElectricityDeviceOwned && a.VerifiedDeviceMonths.Count==48);
});
Run("R5 real native aggregates are NOT a device-level proof",()=>
{
    var physical=Paired();var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        Native(),DeviceBindings(fan:false));
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Any(x=>x.Contains("INDEPENDENT_NATIVE_DEVICE_IDENTITY_NOT_PROVEN")));
});
Run("R5 orphan fan native component blocks full closure",()=>
{
    var physical=Paired();var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        DeviceNative(),DeviceBindings(fan:false));
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Any(x=>x.Contains("UNMAPPED_NATIVE_ELECTRICAL_COMPONENT")));
});
Run("R5 unclassified operational electricity blocks full closure",()=>
{
    var physical=Paired();var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        DeviceNative(unclassified:true),DeviceBindings());
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Any(x=>x.Contains("UNDECOMPOSED_ELECTRICAL_FLOW")));
});
Run("R5 missing native independent device evidence blocks closure",()=>
{
    var physical=Paired();var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        DeviceNative(identity:false),DeviceBindings());
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Any(x=>x.Contains("INDEPENDENT_NATIVE_DEVICE_IDENTITY_NOT_PROVEN")));
});
Reject("R5 duplicated source owner forbidden",()=>
{
    var physical=Paired();var binding=DeviceBindings();
    R5.Audit(physical,R.Audit(physical,Native(),Bindings()),
        DeviceNative(),binding.Append(binding[0]).ToArray());
},"DUPLICATE_DEVICE_OR_SOURCE_OWNER");
Reject("R5 contradictory canonical physical role reuse forbidden",()=>
{
    var physical=Paired();var bind=DeviceBindings();
    bind[2]=bind[2] with{DeviceId="P-shared"};
    R5.Audit(physical,R.Audit(physical,Native(),Bindings()),DeviceNative(),bind);
},"DUPLICATE_DEVICE_OR_SOURCE_OWNER");
Reject("R5 incorrect immutable topology rejected",()=>
{
    var physical=Paired();var bind=DeviceBindings();
    bind[0]=bind[0] with{FrozenTopologyEvidence="NEW_TOPOLOGY"};
    R5.Audit(physical,R.Audit(physical,Native(),Bindings()),DeviceNative(),bind);
},"FROZEN_TOPOLOGY_MISMATCH");
Run("R5 frozen device identity cannot change between SITE and REFERENCE",()=>
{
    var physical=Paired();var bind=DeviceBindings();
    bind[5]=bind[5] with{IndependentDeviceEvidence="REPLACED_FAN"};
    var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),DeviceNative(),bind);
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Contains("SITE_REFERENCE_FROZEN_DEVICE_IDENTITY_DIFFERENT"));
});
Run("R5 cannot claim closure without valid R4 pump matching",()=>
{
    var a=R5.Audit(Paired(),null,DeviceNative(),DeviceBindings());
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Contains("R4_CANONICAL_PUMP_TO_NATIVE_MATCH_MISSING"));
});
Run("R5 omitted frozen device still blocks",()=>
{
    var physical=Paired();var bind=DeviceBindings().Where(x=>x.Climate==ClimateBasis.Site || x.DeviceId!="F1").ToArray();
    var a=R5.Audit(physical,R.Audit(physical,Native(),Bindings()),DeviceNative(),bind);
    Check(!a.AllImportedElectricityDeviceOwned &&
        a.Blockers.Contains("SITE_REFERENCE_DEVICE_ROSTER_DIFFERENT"));
});

Console.WriteLine($"Stage 7.2R5/R4 integrated electrical-device tests {count-failed}/{count} PASS");
return failed==0?0:1;
