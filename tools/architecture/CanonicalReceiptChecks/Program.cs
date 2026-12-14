using System.Reflection;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

var method=typeof(H5050SixStateProductionReceipt).GetMethod("FromComparativeStates",BindingFlags.Static|BindingFlags.NonPublic)
    ??throw new InvalidOperationException("Canonical comparative receipt missing.");
int checks=0;
void Need(bool value,string label){if(!value)throw new InvalidOperationException(label);checks++;}
var roster=Enum.GetValues<H5050ScenarioKind>();
H5050ScenarioResult Energy(H5050ScenarioKind kind)
{
    var z=MonthlyValues<EnergyKWh>.Zero;
    return new H5050ScenarioCalculator().Calculate(new(kind,new H5050EnergyCarrierLedger(Array.Empty<H5050MonthlyEnergyFlow>()),z,z,z,z,100,false,"test comparative"));
}
H5050SixStateProductionReceipt Make(Dictionary<H5050ScenarioKind,H5050ScenarioResult> energies)
    => (H5050SixStateProductionReceipt)method.Invoke(null,new object[]{
        "Test",energies,(Func<H5050ScenarioKind,H5050ScenarioResult?,string?>)((kind,e)=>"owner:"+kind),
        (Func<H5050ScenarioKind,H5050ScenarioResult?,string>)((kind,e)=>e?.CompletenessNote??"explicit HOLD"),"invalid comparative state"})!;
var empty=Make(new());
Need(empty.States.Count==6&&!empty.AllSixPublished&&!empty.AllSixSourceClosed,"empty state roster");
Need(empty.States.All(s=>s.Status=="HOLD"&&s.PublishedEnergy is null&&s.Holds.Single()=="explicit HOLD"),"no invented ledger");
var one=Energy(roster[0]);
var partial=Make(new(){{roster[0],one}});
Need(partial.States.Count(s=>s.MonthlyResultAdmitted)==1&&!partial.AllSixPublished,"partial coverage");
Need(ReferenceEquals(one,partial.States.Single(s=>s.Scenario==roster[0]).PublishedEnergy),"original ledger identity");
var all=roster.ToDictionary(k=>k,Energy);
var complete=Make(all);
Need(complete.AllSixPublished&&!complete.AllSixSourceClosed,"comparative admission not statutory");
foreach(var s in complete.States){
    Need(ReferenceEquals(s.PublishedEnergy,all[s.Scenario]),"no ledger copy or cross-state substitution");
    Need(s.Status=="COMPARATIVE_ENERGY"&&s.PlantAuthority=="owner:"+s.Scenario,"authority and status");
}
void Reject(Dictionary<H5050ScenarioKind,H5050ScenarioResult> values){
    try{_ = Make(values);throw new Exception("Invalid state admitted.");}
    catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){checks++;}
}
Reject(new(){{roster[1],one}});
Reject(new(){{(H5050ScenarioKind)999,one}});
Reject(new(){{roster[0],one with{IsComplete=true}}});
Console.WriteLine($"PASS canonical comparative receipt: {checks} checks");
