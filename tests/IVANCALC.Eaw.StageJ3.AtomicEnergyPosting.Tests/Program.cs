using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using static IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAhuAtomicPosting;

static class Checks
{
    private static int _checks;
    private static void Check(bool yes,string message)
    {
        if(!yes)throw new Exception("FAILED: "+message);
        _checks++;
    }
    private static void ExpectHold(Action action,string reason)
    {
        try{action();}
        catch(InvalidOperationException e) when(e.Message.Contains("STAGEJ3-H5050-POSTING-HOLD",StringComparison.Ordinal))
        { _checks++;return; }
        throw new Exception("EXPECTED HOLD: "+reason);
    }
    static MonthlyValues<EnergyKWh> Constant(double kwh)=>new(Enumerable.Repeat(kwh,12));
    static H5050NativeAuxiliaryComponent Component(string path,string id,double value)=>
        new(path,"VENTILATION",Constant(value),"H5057:VAV",true)
        {PhysicalDeviceId=id,FrozenDeviceEvidence="MODEL:ZONE-MANAGER:"+id};
    static H5050ScenarioInput Input()=>new(H5050ScenarioKind.RealSiteClimate,
        new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,Constant(120),"H5057:S1")
            {NativeAuxiliaryComponents=new[]{Component("H5057:S1:FAN-A","FAN-A",60),
              Component("H5057:S1:FAN-B","FAN-B",40),
              new H5050NativeAuxiliaryComponent("H5057:S1:OTHER","VENTILATION",Constant(20),"H5057:OTHER")}},
            new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,Constant(10),"LIGHT")
        }),Constant(0),Constant(0),Constant(10),Constant(0),100,true,"MODEL:TEST");
    static ElectricalDeviceMonth Phys(string id,double kwh)=>new(id,Constant(kwh),"MODEL:STAGEJ:"+id);
    static FrozenNationalBinding Bind(string id)=>new(id,"H5057:S1","H5057:S1:"+id,
        H5050EnergyUse.Ventilation,"MODEL:ZONE-MANAGER:"+id);
    static void Main()
    {
        var original=Input();
        var q=Commit(original,new[]{Phys("FAN-A",70),Phys("FAN-B",30)},new[]{Bind("FAN-A"),Bind("FAN-B")});
        Check(q.Status.StartsWith("POSTED_ONCE",StringComparison.Ordinal),"posting status");
        Check(q.Devices.Count==2,"both independently identified fan devices posted");
        Check(Math.Abs(q.UpdatedImportedKwh-q.PriorImportedKwh)<1e-7,"no additional national electricity for equal total");
        Check(Math.Abs(q.Input.Ledger.Flows[0].EnergyKilowattHours.AnnualSum-1440)<1e-7,"original aggregate remains closed");
        Check(q.Input.Ledger.Flows[0].NativeAuxiliaryComponents[0].MonthlyKilowattHours[0]==70,"native source fan A replaced");
        Check(q.Input.Ledger.Flows[0].NativeAuxiliaryComponents[1].MonthlyKilowattHours[0]==30,"native source fan B replaced");
        Check(q.Input.Ledger.Flows[0].NativeAuxiliaryComponents[2].MonthlyKilowattHours[0]==20,"unrelated equipment untouched");
        Check(q.Input.Ledger.Flows[1].EnergyKilowattHours[0]==10,"other use untouched");
        Check(original.Ledger.Flows[0].NativeAuxiliaryComponents[0].MonthlyKilowattHours[0]==60,"original input immutable");
        var q2=Commit(q.Input,new[]{Phys("FAN-A",70),Phys("FAN-B",30)},new[]{Bind("FAN-A"),Bind("FAN-B")});
        Check(Math.Abs(q2.UpdatedImportedKwh-q.UpdatedImportedKwh)<1e-7,"idempotent re-run, no duplicate posting");
        var change=Commit(original,new[]{Phys("FAN-A",90)},new[]{Bind("FAN-A")});
        Check(Math.Abs(change.UpdatedImportedKwh-original.Ledger.AnnualImportedKilowattHours-360)<1e-7,
            "only physical-to-national 30kWh/month delta, no extra ledger");
        Check(change.Input.Ledger.Flows[0].NativeAuxiliaryComponents[1].MonthlyKilowattHours[0]==40,
            "unreplaced fan stays normative");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",40)},new[]{Bind("FAN-B")}),"roster mismatch");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",70),Phys("FAN-A",70)},new[]{Bind("FAN-A"),Bind("FAN-A")}),"duplicate device");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",70)},new[]{Bind("FAN-A") with {NationalComponentPath="UNKNOWN"}}),"not an exact component");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",70)},new[]{Bind("FAN-A") with {FrozenIdentityEvidence="MODEL:NOT_VERIFIED"}}),"source mismatch");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",70)},new[]{Bind("FAN-A") with {NationalUse=H5050EnergyUse.Lighting}}),"forbidden carrier use");
        ExpectHold(()=>Commit(original with {SourceInputsClosed=false},new[]{Phys("FAN-A",70)},new[]{Bind("FAN-A")}),"upstream source closure");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",-1)},new[]{Bind("FAN-A")}),"negative physical energy");
        ExpectHold(()=>Commit(original,new[]{Phys("FAN-A",70)},new[]{Bind("FAN-A") with {NationalComponentPath=null}}),"attempt to overwrite aggregate");
        var whole=new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate,
            new H5050EnergyCarrierLedger(new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,
                H5050EnergyCarrier.Electricity,Constant(50),"DEVICE:FAN-C")}),
            Constant(0),Constant(0),Constant(0),Constant(0),100,true,"MODEL:WHOLE");
        var w=Commit(whole,new[]{Phys("FAN-C",32)},new[]{new FrozenNationalBinding("FAN-C","DEVICE:FAN-C",null,
            H5050EnergyUse.Ventilation,"MODEL:ZONE-MANAGER:FAN-C")});
        Check(w.Input.Ledger.Flows[0].EnergyKilowattHours[0]==32,"exclusive verified device replaces whole row");
        ExpectHold(()=>Commit(whole,new[]{Phys("FAN-C",32)},new[]{new FrozenNationalBinding("FAN-C","WRONG",null,
            H5050EnergyUse.Ventilation,"MODEL:ZONE-MANAGER:FAN-C")}),"no creation of second row");
        // Cross-check: using the canonical H5050 conversion calculator is an actual recomputation,
        // never a manually fabricated EEB/PEB/CO2 field.
        var result=CalculateCommitted(w);
        var before=new H5050ScenarioCalculator().Calculate(whole);
        Check(Math.Abs(result.FinalEnergyDemand.AnnualSum-before.FinalEnergyDemand.AnnualSum+18*12)<1e-7,
            "final energy EEB recomputed by original H5050 for replaced fan electricity");
        Check(result.PrimaryEnergyDemand.AnnualSum<before.PrimaryEnergyDemand.AnnualSum,
            "original H5050 primary energy changes with replaced electricity");
        Check(result.CarbonDioxideEquivalentKilograms.AnnualSum<before.CarbonDioxideEquivalentKilograms.AnnualSum,
            "original H5050 CO2 equivalent changes with replaced electricity");
        Check(double.IsFinite(result.FinalEnergyDemand.AnnualSum),"canonical H5050 recomputed");
        Console.WriteLine($"STAGE J3 ATOMIC H5050: {_checks}/{_checks} PASS");
    }
}
