using System.Text.Json;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NationalAdmissionDiagnostic;
using E=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NationalAdmissionDiagnostic.EvidenceState;
if(args.Length!=3)throw new ArgumentException("fresh census, parent B5 evidence, output directory");
int checks=0;
void Check(bool ok,string name){checks++;if(!ok)throw new InvalidOperationException(name);}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),name);
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("invalid input accepted");}
var states=Enum.GetValues<E>();
// All four-valued combinations: NotApplicable accepted only for capacity.
foreach(var s in states)foreach(var f in states)foreach(var n in states)foreach(var o in states)foreach(var c in states)foreach(var i in states)foreach(var x in states){
 var r=D.Review("synthetic",s,f,n,o,c,i,x);
 bool expected=s==E.Verified&&f==E.Verified&&n==E.Verified&&o==E.Verified&&(c==E.Verified||c==E.NotApplicable)&&i==E.Verified&&x==E.Verified;
 Check(r.EligibleForReview==expected,"review truth table");Check(!r.StatutoryPostingAuthorized,"no posting");
 Check((r.Blockers.Length==0)==expected,"blocker completeness");
}
Reject(()=>D.Review("",E.Verified,E.Verified,E.Verified,E.Verified,E.Verified,E.Verified,E.Verified));
Reject(()=>D.Review("test",(E)99,E.Verified,E.Verified,E.Verified,E.Verified,E.Verified,E.Verified));
Reject(()=>D.ElectricStorage(0,31,20,1,1,1));Reject(()=>D.ElectricStorage(100,32,20,1,1,1));Reject(()=>D.SecondaryExchanger(100,1,0));
using var census=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"H5056_2_FINAL_RECERTIFICATION_113.json")));
var rows=census.RootElement.GetProperty("cases").EnumerateArray().ToArray();Check(rows.Length==113,"case count");
var caseReceipts=new List<object>();
foreach(var r in rows){
 string id=r.GetProperty("id").GetString()!;string status=r.GetProperty("classification").GetString()!;
 string execution=r.GetProperty("executionState").GetString()!;
 bool executed=execution.StartsWith("EXECUTED_",StringComparison.Ordinal);
 bool monthlyPass=r.GetProperty("monthlyPass").ValueKind==JsonValueKind.True;
 // Source classification from the inherited census, not an independent corpus certificate.
 var source=status=="SOURCE_CONFLICT"?E.Conflict:status=="SOURCE_GAP"?E.Missing:E.Verified;
 var numerical=executed?(monthlyPass?E.Verified:E.Conflict):E.Missing;
 // A completed execution or arithmetic receipt does not establish complete ownership/fixture admission.
 var gate=D.Review(id,source,E.Missing,numerical,E.Missing,E.Missing,E.Missing,execution=="EXECUTED_PRODUCTION"?E.Verified:E.Missing);
 Check(!gate.EligibleForReview&&!gate.StatutoryPostingAuthorized,"case fail closed");
 caseReceipts.Add(new{id,status,execution,monthlyPass,sourceOpenFindings=r.GetProperty("sourceOpenFindings").Clone(),runtimeOpenFindings=r.GetProperty("runtimeOpenFindings").Clone(),gate});
}
using var hp=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[1],"final-b4-hp-double-both","service-balance-trace.json")));
var hpReceipts=new List<object>();
foreach(var r in hp.RootElement.EnumerateArray().Where(x=>x.GetProperty("table").GetInt32()==46)){
 string id=r.GetProperty("id").GetString()!;foreach(var m in r.GetProperty("data").GetProperty("months").EnumerateArray()){
  var b=m.GetProperty("balance");double Get(string k)=>m.GetProperty(k).GetDouble();int days=m.GetProperty("period").GetProperty("calendarDays").GetInt32();
  var rec=D.ElectricStorage(153.6,days,20,b.GetProperty("usefulDhw").GetDouble(),Get("dhwEmission"),Get("dhwDistribution"));
  Near(rec.StorageKWh,Get("dhwStorage"),"Eq35 stored loss");Near(rec.RequiredDhwKWh,b.GetProperty("requiredDhw").GetDouble(),"DHW thermal inlet");Near(rec.ElectricInputKWh,Get("dhwComponent"),"Eq54 separate direct electric");
  Near(rec.ElectricInputKWh-rec.WithoutCartridgeKWh,1.005*rec.CartridgeConnectionKWh,"cartridge negative control");
  Near(rec.ElectricInputKWh-rec.WithoutConnectionsKWh,1.005*(rec.BaseConnectionKWh+rec.CartridgeConnectionKWh),"connection negative control");
  Near(rec.ElectricInputKWh-rec.WithoutEq54KWh,.005*rec.RequiredDhwKWh,"Eq54 negative control");
  var active=b.GetProperty("heatingDays").GetDouble()>0;hpReceipts.Add(new{id,month=b.GetProperty("month").GetInt32(),days,active,heb=Get("heb"),rec});
 }}
Check(hpReceipts.Count==24,"HP coverage");
var fw=new List<object>();using var fwd=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[1],"final-calendar-fw-both-pipes-full-fraction","b5-boundary-trace.json")));
foreach(var r in fwd.RootElement.EnumerateArray().Where(x=>x.GetProperty("table").GetInt32() is 43 or 44)){
 foreach(var m in r.GetProperty("data").GetProperty("months").EnumerateArray()){
 var input=m.GetProperty("input");var old=m.GetProperty("receipts").GetProperty("Eq44_DHW");
 var rec=D.SecondaryExchanger(input.GetProperty("referenceAreaM2").GetDouble(),input.GetProperty("usefulDhwKWh").GetDouble(),old.GetProperty("exchangerPowerKW").GetDouble());
 Near(rec.RuntimeHours,old.GetProperty("exchangerRuntimeHours").GetDouble(),"Eq230");Near(rec.ElectricityKWh,old.GetProperty("exchangerAuxKWh").GetDouble(),"Eq229");Near(rec.NetHebIncrementKWh,rec.ElectricityKWh-rec.RecoveryKWh-rec.SecondaryLossReductionKWh,"net auxiliary ownership");fw.Add(rec);
 }}
Check(fw.Count==48,"office coverage");
File.WriteAllText(Path.Combine(args[2],"b6-compiled-receipts.json"),JsonSerializer.Serialize(new{checks,caseReceipts,hpReceipts,fw},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"E5D5B6: {checks} compiled assertions PASS; 113 case decisions, 24 storage receipts, 48 exchanger receipts");
