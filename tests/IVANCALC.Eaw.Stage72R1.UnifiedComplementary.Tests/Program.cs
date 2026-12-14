using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Primitives;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using U = IVANCALC.Eaw.Orchestration.UnifiedComplementaryCalculation;

int passed=0,failed=0;
void Check(string name,Action a){try{a();passed++;}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+" "+e);}}
void Expect(bool ok){if(!ok)throw new Exception("assert");}
void Reject(string name,Action a,string code)=>Check(name,()=>{
    try{a();}catch(InvalidOperationException e) when(e.Message.Contains(code,StringComparison.Ordinal)){return;}
    throw new Exception("Expected "+code);
});
P.Plan Make(ClimateBasis b)
{
    var rows=new List<P.Hour>(8760*3);
    var iso=new List<P.IsoZoneHour>(8760*3);
    for(int h=0;h<8760;h++)
    {
        rows.Add(new(h,"H",P.Service.Heating,"Z1","ZX","P-H",2,1.9,.1,0,0,0,0,"EN3:trace"));
        rows.Add(new(h,"C",P.Service.Cooling,"Z2","ZX","P-C",1.5,1.2,.3,0,0,0,0,"EN3:trace"));
        rows.Add(new(h,"D",P.Service.Dhw,"Z3","ZX","P-D",.8,.75,.05,0,0,0,0,"EN3:trace"));
        iso.Add(new(h,"Z1",1.9,"ISO52016:trace"));
        iso.Add(new(h,"Z2",-1.2,"ISO52016:trace"));
        iso.Add(new(h,"ZX",0,"ISO52016:trace"));
    }
    return new(2026,b,"ZONE_MANAGER:frozen-1",rows,iso);
}
var plans=new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,Make(ClimateBasis.Site)},{ClimateBasis.Reference,Make(ClimateBasis.Reference)}};
var audit=IntegratedPhysicalClosureAudit.Audit(
    new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
    Array.Empty<HourlyDispatchResult>(),plans);
var merged=U.Bind(audit,plans,null,null,null,ClimateBasis.Site);
Check("single ledger physical count",()=>Expect(merged.Months.Count==72&&merged.SinglePhysicalLedger));
Check("no duplicate EN/National energy",()=>Expect(Math.Abs(merged.AnnualPhysicalUsefulKwh(P.Service.Heating,ClimateBasis.Site)-8760*1.9)<1e-7));
Check("cooling counted once",()=>Expect(Math.Abs(merged.AnnualPhysicalUsefulKwh(P.Service.Cooling,ClimateBasis.Site)-8760*1.2)<1e-7));
Check("dhw counted once",()=>Expect(merged.AnnualPhysicalUsefulKwh(P.Service.Dhw,ClimateBasis.Site)==8760*.75));
Check("all receipts native missing",()=>Expect(merged.Months.All(x=>x.Status==U.Reconciliation.NoNativeSource)));
Check("not claim complete national calculation",()=>Expect(!merged.NormativeFormulaPriorityFullyAdjudicated&&!merged.NativeH5050Present));
Check("blocking native source",()=>Expect(merged.Blockers.Contains("UNMAPPED_NATIVE_USEFUL_BOUNDARY")));
Check("blocking national formula priority",()=>Expect(merged.Blockers.Contains("NATIONAL_FORMULA_PRIORITY_NOT_FULLY_ADJUDICATED")));
Check("blocking H5050 complete pair",()=>Expect(merged.Blockers.Contains("NATIVE_H5050_NOT_VERIFIED_FOR_SITE_REFERENCE")));
Check("static effective rule mapping",()=>Expect(merged.Rules.Count==5&&merged.Rules.Select(x=>x.OperationId).Distinct().Count()==5));
Check("no arbitrary declared national coefficient",()=>Expect(merged.Rules.All(x=>!x.IsNumericalReplacementVerified)));
Check("legacy profile selector removed",()=>Expect(!typeof(P).GetMethods().Any(x=>x.Name=="View")));
Check("one physical audited source reused",()=>Expect(audit.ThermalScenarios.Count==2&&audit.ThermalScenarios[ClimateBasis.Site].IndependentlyVerifiedIsoFeedback));
Check("exact same useful boundary can be reconciled",()=>Expect(U.CompareUseful(20,20)==U.Reconciliation.Aligned));
Check("different physical boundaries are not falsified",()=>Expect(U.CompareUseful(20,21)==U.Reconciliation.DifferentBoundaryOrRule));
Check("native missing cannot masquerade as zero",()=>Expect(U.CompareUseful(20,null)==U.Reconciliation.NoNativeSource));
Check("zero physical and national is valid",()=>Expect(U.CompareUseful(0,0)==U.Reconciliation.Aligned));
Reject("reject negative amount",()=>U.CompareUseful(-1,2),"NONFINITE_OR_NEGATIVE");
Reject("reject nonfinite native",()=>U.CompareUseful(2,double.NaN),"NONFINITE_OR_NEGATIVE");
Reject("reject unexecuted physical plan",()=>U.Bind(audit,new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,plans[ClimateBasis.Site]}},null,null,null,ClimateBasis.Site),"PHYSICAL_AUDIT_REQUIRED");
Reject("reject mutated evidence identity",()=>U.Bind(audit,new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,plans[ClimateBasis.Site] with{FrozenTopologyEvidence="changed"}},{ClimateBasis.Reference,plans[ClimateBasis.Reference]}},null,null,null,ClimateBasis.Site),"PHYSICAL_IDENTITY_MISMATCH");
Reject("reject unknown native climate",()=>U.Bind(audit,plans,null,null,null,(ClimateBasis)99),"NATIVE_CLIMATE");
Check("the second climate cannot inherit current national data",()=>Expect(merged.Months.Where(x=>x.Climate==ClimateBasis.Reference).All(x=>x.NationalUsefulKwh is null)));
Check("no separate H505x calculation owner",()=>Expect(merged.Months.All(m=>m.PhysicalSource.StartsWith("EN15316:",StringComparison.Ordinal))));
Console.WriteLine($"Stage7.2R1 unified complementary engine {passed}/{passed+failed} PASS");return failed==0?0:1;
