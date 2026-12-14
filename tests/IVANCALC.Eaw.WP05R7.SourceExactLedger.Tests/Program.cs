using IVANCALC.Eaw.BuildingIntegration;
using E=IVANCALC.Eaw.BuildingIntegration.EawSourceExactEnergyClosure;
static void Require(bool ok,string reason){if(!ok)throw new Exception("FAIL "+reason);}
static void MustHold(Action run,string code){try{run();throw new Exception("Not held "+code);}catch(InvalidOperationException ex) when(ex.Message.Contains(code,StringComparison.Ordinal)){}}
var months=Enumerable.Range(0,8760).Select(h=>DateTime.UnixEpoch.AddHours(h).Month).ToArray(); // 1970 calendar, nonleap
var roster=new[]{new E.Device("HP-A","ELECTRICITY","HEATING","MODEL:HP_A_EXECUTED"),
    new E.Device("FAN-B","ELECTRICITY","VENTILATION","MODEL:AHU_B_EXECUTED")};
var hourly=roster.SelectMany(d=>Enumerable.Range(0,8760).Select(h=>new E.AcceptedHour(
    d.Id+":"+h,d.Id,d.Carrier,d.Service,d.ProducerOwner,h,d.Id=="HP-A"?1d:0.25d))).ToArray();
var hash=E.Fingerprint(hourly);
var monthly=roster.SelectMany(d=>Enumerable.Range(1,12).Select(m=>new E.PostedMonth(
    d.Id,d.Carrier,d.Service,m,hourly.Where(x=>x.DeviceId==d.Id && months[x.AnnualHour]==m).Sum(x=>x.InputKwh),hash))).ToArray();
var ac=Enumerable.Range(1,12).Select(m=>monthly.Where(x=>x.MonthOneBased==m).Sum(x=>x.InputKwh)).ToArray();
var r=E.Reconcile(roster,hourly,monthly,months,ac);
Require(Math.Abs(r.PhysicalElectricityKwh-10950)<1e-8,"whole annual AC");
MustHold(()=>E.Reconcile(roster,hourly,monthly.Where(x=>x.DeviceId!="HP-A").ToArray(),months,ac),"INCOMPLETE_H5050_POSTINGS");
var missing=hourly.Where(x=>x.FlowId!="HP-A:531").ToArray();
MustHold(()=>E.Reconcile(roster,missing,monthly,months,ac),"INCOMPLETE_HOURLY_SOURCE");
var duplicate=hourly.Append(hourly[0]).ToArray();
MustHold(()=>E.Reconcile(roster,duplicate,monthly,months,ac),"INCOMPLETE_HOURLY_SOURCE");
var badPost=monthly.Select((p,i)=>i==0?p with{InputKwh=p.InputKwh+12}:p).ToArray();
MustHold(()=>E.Reconcile(roster,hourly,badPost,months,ac),"MONTHLY_CARRIER_LOSS_OR_DUPLICATION");
var badHash=monthly.Select((p,i)=>i==0?p with{AcceptedSourceSha256="OLD_SNAPSHOT"}:p).ToArray();
MustHold(()=>E.Reconcile(roster,hourly,badHash,months,ac),"POSTED_OWNER_OR_FINGERPRINT");
var bus=ac.ToArray();bus[7]-=3;
MustHold(()=>E.Reconcile(roster,hourly,monthly,months,bus),"AC_BUS_MISSING_OR_EXTRA_DEVICE");
var foreign=monthly.Select((p,i)=>i==0?p with{DeviceId="FOREIGN"}:p).ToArray();
MustHold(()=>E.Reconcile(roster,hourly,foreign,months,ac),"POSTED_OWNER_OR_FINGERPRINT");
var reversed=hourly.Reverse().ToArray();Require(E.Fingerprint(reversed)==hash,"deterministic fingerprint");
var missingMonth=months.ToArray(); missingMonth[0]=13;
MustHold(()=>E.Reconcile(roster,hourly,monthly,missingMonth,ac),"SOURCE_MONTH_AXIS");
var zeroHp=hourly.Select(x=>x.DeviceId=="HP-A"?x with{InputKwh=0}:x).ToArray();
MustHold(()=>E.Reconcile(roster,zeroHp,monthly,months,ac),"POSTED_OWNER_OR_FINGERPRINT");
Console.WriteLine("WP05 R7 SOURCE-EXACT ENERGY PASS: 11 checks; AC=10950kWh; missing HP/foreign/duplicate/month-loss/sha/AC-bus all HOLD");
