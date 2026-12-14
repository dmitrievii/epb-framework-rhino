using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using static IVANCALC.Eaw.Normative.At2025.H5050_1.H5050UnifiedVentilationEnergy;

static class Test
{
    static int checks;
    static void Yes(bool ok,string why){if(!ok)throw new Exception("STAGEJ4 TEST FAILED: "+why); checks++;}
    static void Hold(Action action,string why)
    {
        try{action();}
        catch(InvalidOperationException e) when(e.Message.StartsWith("STAGEJ4-UNIFIED-VENTILATION-HOLD:",StringComparison.Ordinal))
        {checks++;return;}
        throw new Exception("STAGEJ4 expected HOLD: "+why);
    }
    static MonthlyValues<EnergyKWh> V(double x)=>new(Enumerable.Repeat(x,12));
    static H5050MonthlyEnergyFlow National(string zone,double kwh)=>new(
        H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,V(kwh),"H5057-ZONE-LEGACY")
        {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
            "H5057/"+zone+"/AIR_TRANSPORT_FAN_TRANSFER","VENTILATION",V(kwh),
            "H5057-1:2025-10 national zone aggregate")} };
    static H5050ScenarioInput Original()=>new(H5050ScenarioKind.RealSiteClimate,
        new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]{
            National("ZONE-1",70),National("ZONE-2",30),
            new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,V(20),"LIGHT-1"),
            new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,V(200),"HEAT-1")}),
        V(0),V(0),V(0),V(0),100,true,"MODEL:ORIGINAL");
    static Fan FanA(double kwh=40)=>new("SUPPLY-FAN",V(kwh),"MODEL:EN16798-5-1/EXECUTED:AHU/SUPPLY","MODEL:ZONE-MANAGER:AHU/SUPPLY");
    static Fan FanB(double kwh=20)=>new("EXTRACT-FAN",V(kwh),"MODEL:EN16798-5-1/EXECUTED:AHU/EXTRACT","MODEL:ZONE-MANAGER:AHU/EXTRACT");
    static void Main()
    {
        var baseline=Original();
        var physical=new[]{FanA(),FanB()};
        var committed=Commit(baseline,physical);
        Yes(committed.Status.StartsWith("PHYSICAL_AHU_FANS_POSTED_ONCE",StringComparison.Ordinal),"atomic one-ledger ownership");
        Yes(committed.ReplacedH5057AggregatePaths.Count==2,"both national zone aggregates removed");
        Yes(committed.PhysicalDevices.Count==2,"two physical devices counted");
        Yes(committed.Input.Ledger.Flows.Count==4,"two replaced with two physical rows; other rows untouched");
        Yes(committed.Input.Ledger.Flows.Count(r=>r.Use==H5050EnergyUse.Ventilation)==2,"no physical fan + aggregate duplicate");
        Yes(!committed.Input.Ledger.Flows.Any(r=>r.NativeAuxiliaryComponents.Any(c=>c.SourceComponentPath.EndsWith("AIR_TRANSPORT_FAN_TRANSFER"))),"no old fan aggregates survive");
        Yes(committed.Input.Ledger.Flows.Where(r=>r.Use==H5050EnergyUse.Ventilation).Sum(r=>r.EnergyKilowattHours.AnnualSum)==720,"monthly physical totals sum without allocation");
        Yes(committed.Input.Ledger.Flows.All(r=>r.Use!=H5050EnergyUse.Lighting||r.EnergyKilowattHours[0]==20),"lighting untouched");
        Yes(committed.Input.Ledger.Flows.All(r=>r.Use!=H5050EnergyUse.SpaceHeating||r.EnergyKilowattHours[0]==200),"heating generation untouched");
        Yes(committed.NationalFanKilowattHours==1200&&committed.PhysicalFanKilowattHours==720,"old and new fan totals evidence");
        Yes(Math.Abs(committed.Input.Ledger.AnnualImportedKilowattHours-baseline.Ledger.AnnualImportedKilowattHours+480)<1e-6,"only net physically replaced energy");
        Yes(baseline.Ledger.Flows.Count==4&&baseline.Ledger.Flows.Count(r=>r.Use==H5050EnergyUse.Ventilation)==2,"original immutable");
        var fans=committed.Input.Ledger.Flows.Where(r=>r.Use==H5050EnergyUse.Ventilation).ToArray();
        Yes(fans.All(r=>r.NativeAuxiliaryComponents.Count==1 && r.NativeAuxiliaryComponents[0].IsSingleDeviceVerified),"native physical identities persisted");
        Yes(fans.Select(r=>r.NativeAuxiliaryComponents[0].PhysicalDeviceId).ToHashSet().SetEquals(new[]{"SUPPLY-FAN","EXTRACT-FAN"}),"device ids unchanged");
        Yes(fans.All(r=>r.NativeAuxiliaryComponents[0].FrozenDeviceEvidence.StartsWith("MODEL:")),"equipment provenance survived");
        var repeated=Commit(committed.Input,physical);
        Yes(repeated.Status.StartsWith("IDEMPOTENT",StringComparison.Ordinal),"second equal commit no-op");
        Yes(Math.Abs(repeated.Input.Ledger.AnnualImportedKilowattHours-committed.Input.Ledger.AnnualImportedKilowattHours)<1e-9,"same year not double posted");
        Hold(()=>Commit(committed.Input,new[]{FanA(80),FanB()}),"conflicting duplicate year");
        Hold(()=>Commit(baseline,Array.Empty<Fan>()),"empty physical fans");
        Hold(()=>Commit(baseline,new[]{FanA(),FanA()}),"physical id duplicate");
        Hold(()=>Commit(baseline,new[]{FanA() with {IndependentPhysicalSource="UNKNOWN"},FanB()}),"no physical provenance");
        Hold(()=>Commit(baseline,new[]{FanA() with {FrozenEquipmentEvidence=""},FanB()}),"no equipment identity provenance");
        Hold(()=>Commit(baseline with {SourceInputsClosed=false},physical),"upstream national source not closed");
        Hold(()=>Commit(baseline with {Scenario=H5050ScenarioKind.AllowableReferenceClimate},physical),"reference requirement cannot inherit physical energy");
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(new[]{National("ZONE-1",70),National("ZONE-1",70)})},physical),"duplicate national zone aggregate");
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]{
            National("ZONE-1",70),new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,V(10),"OTHER_AHU")})},physical),"another ventilation system cannot be erased");
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]{
            National("ZONE-1",70),new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.GaseousFossil,V(10),"OTHER_CARRIER")})},physical),"non-electric ventilation source cannot be erased");
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(new[]{
            new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,V(20),"LIGHT")})},physical),"missing H5057 national fan boundary");
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(new[]{
            National("ZONE-1",70) with {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
                "H5057/ZONE-1/AIR_TRANSPORT_FAN_TRANSFER","VENTILATION",V(30),"H5057")}}})},physical),"H5057 national component sum inconsistent");
        var overlaps=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,V(1),"AUX"){
            NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent("H5056/AUX","GENERATION",V(1),"MODEL",true){PhysicalDeviceId="SUPPLY-FAN"}}};
        Hold(()=>Commit(baseline with {Ledger=new H5050EnergyCarrierLedger(baseline.Ledger.Flows.Append(overlaps).ToArray())},physical),
            "same fan already in heating auxiliary");
        var result=new H5050ScenarioCalculator().Calculate(committed.Input);
        var before=new H5050ScenarioCalculator().Calculate(baseline);
        Yes(Math.Abs(result.FinalEnergyDemand.AnnualSum-before.FinalEnergyDemand.AnnualSum+480)<1e-6,"original H5050 EEB recalculated");
        Yes(result.PrimaryEnergyDemand.AnnualSum<before.PrimaryEnergyDemand.AnnualSum,"original H5050 PEB recalculated");
        Yes(result.CarbonDioxideEquivalentKilograms.AnnualSum<before.CarbonDioxideEquivalentKilograms.AnnualSum,"original H5050 CO2 recalculated");
        Console.WriteLine($"STAGE J4 UNIFIED EN16798-5-1 / H5057 / H5050: {checks}/{checks} PASS");
    }
}
