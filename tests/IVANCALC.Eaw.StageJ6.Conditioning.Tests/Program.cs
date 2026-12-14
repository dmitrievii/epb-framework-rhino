using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using C=IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

int passed=0;
void Ok(bool yes,string name){if(!yes)throw new Exception("J6 FAILED: "+name);passed++;}
void Hold(Action work,string label)
{try{work();}catch(InvalidOperationException e)when(e.Message.StartsWith("STAGEJ6-SOURCE-HOLD:",StringComparison.Ordinal)){passed++;return;}throw new Exception("MISSING J6 HOLD: "+label);}
const int year=8760;
const string ahu="AHU-01",source="CH-01",circuit="CH-COIL-01",row="H5058:ELECTRIC:CH-01";
var months=Enumerable.Range(0,year).Select(i=>new DateTime(2025,1,1).AddHours(i).Month).ToArray();
var ops=Enumerable.Range(0,year).Select(i=>new J2.ThermalOperation(ahu,"SITE",i,0,2,.2,0,0,0,0,0,0,"MODEL:EXECUTED:AHU")).ToArray();
var supply=new J2.SupplyState(ahu,0,20,.006,20,.006,420,false,.25,.4,2,0,0,0,0,0,"MODEL:EXECUTED:AHU");
var hr=Enumerable.Range(0,year).Select(i=>new J2.HourReceipt(i,i,
    new Dictionary<string,J2.SupplyState>{{ahu,supply with{YearHour=i}}},
    new Dictionary<string,double>(),new Dictionary<string,double>(),0,0,2,0,0,0,"MODEL:EXECUTED") ).ToArray();
var claim=new C.FrozenClaim(ahu,C.Service.Cooling,source,circuit,row,"ZONE_MANAGER:COOLING_SOURCE");
var frozen=new[]{claim};
var native=Enumerable.Range(0,year).Select(i=>new C.ExistingSourceHour(ahu,C.Service.Cooling,"SITE",i,source,circuit,row,2,.2,.5,"MODEL:EXECUTED:H5058:CHILLER")).ToArray();
var national=Enumerable.Range(1,12).Select(m=>new C.ExistingCarrierMonth(row,C.Service.Cooling,source,circuit,m,.5*months.Count(x=>x==m),"MODEL:EXECUTED:H5050:ORIGINAL_ROW")).ToArray();
C.Closure Run(IReadOnlyList<J2.ThermalOperation>? o=null,IReadOnlyList<J2.HourReceipt>? h=null,
    IReadOnlyList<C.FrozenClaim>? f=null,IReadOnlyList<C.ExistingSourceHour>? n=null,
    IReadOnlyList<C.ExistingCarrierMonth>? c=null,IReadOnlyList<int>? m=null)=>(C.Reconcile(o??ops,h??hr,f??frozen,n??native,c??national,m??months,"SITE",year));
var result=Run();
Ok(result.AnnualHours==year&&result.SourceCount==year,"complete native source calendar");
Ok(Math.Abs(result.CoolingUsefulKwh-17520)<1e-8,"cooling useful demand is NOT final electric input");
Ok(Math.Abs(result.CondensateKg-1752)<1e-8,"condensate tracked without second energy");
Ok(Math.Abs(result.ReconciledCarrierInputKwh-4380)<1e-8,"existing H5050 carrier is read only");
Ok(result.Status.Contains("READ_ONLY"),"no new H5050 posting");
Hold(()=>Run(n:native.Take(year-1).ToArray()),"missing source hour");
Hold(()=>Run(n:native.Select((x,i)=>i==100?x with{UsefulKwh=2.01}:x).ToArray()),"coil heat mismatch");
Hold(()=>Run(n:native.Select((x,i)=>i==100?x with{WaterKg=.25}:x).ToArray()),"condensate mismatch");
Hold(()=>Run(n:native.Select((x,i)=>i==100?x with{SourceId="OTHER"}:x).ToArray()),"wrong cooling generator");
Hold(()=>Run(n:native.Select((x,i)=>i==100?x with{FinalInputKwh=.6}:x).ToArray()),"national input total mismatch");
Hold(()=>Run(c:national.Take(11).ToArray()),"missing national month");
Hold(()=>Run(c:national.Select((x,i)=>i==2?x with{FinalInputKwh=x.FinalInputKwh+1}:x).ToArray()),"national month mismatch");
Hold(()=>Run(f:Array.Empty<C.FrozenClaim>()),"AHU cooling unowned");
Hold(()=>Run(f:new[]{claim,claim}),"duplicate device owner");
Hold(()=>Run(f:new[]{claim with{ZoneManagerEvidence="FAKE"}}),"frozen source not authored");
Hold(()=>Run(m:months.Take(year-1).ToArray()),"calendar missing");
Hold(()=>Run(h:hr.Skip(1).ToArray()),"executed hours missing");
Hold(()=>Run(o:ops.Select((x,i)=>i==23?x with{YearHour=22}:x).ToArray()),"duplicate AHU hour");
// Air-side latent transport does not become a second generator electric load.
var steamOps=ops.Select(x=>x with{CoolingUsefulKwh=0,CoolingCondensateKg=0,
    HumidifierWaterKg=.1,SteamHumidificationUsefulKwh=.07}).ToArray();
var steamClaim=new C.FrozenClaim(ahu,C.Service.SteamHumidifier,"STEAM-GEN","STEAM-COIL","H5056:STEAM","ZONE_MANAGER:HUMIDIFIER");
var steamNative=Enumerable.Range(0,year).Select(i=>new C.ExistingSourceHour(ahu,C.Service.SteamHumidifier,"SITE",i,"STEAM-GEN","STEAM-COIL","H5056:STEAM",.07,.1,.09,"MODEL:EXECUTED:H5056:STEAM")).ToArray();
var steamMonth=Enumerable.Range(1,12).Select(m=>new C.ExistingCarrierMonth("H5056:STEAM",C.Service.SteamHumidifier,"STEAM-GEN","STEAM-COIL",m,.09*months.Count(x=>x==m),"MODEL:EXECUTED:H5050:STEAM")).ToArray();
Ok(Math.Abs(Run(o:steamOps,f:new[]{steamClaim},n:steamNative,c:steamMonth).SteamUsefulKwh-year*.07)<1e-8,"humidifier existing carrier and water ownership");
Hold(()=>Run(o:steamOps,f:new[]{steamClaim},n:steamNative.Select((x,i)=>i==6?x with{FinalInputKwh=0}:x).ToArray(),c:steamMonth),"steam useful energy without source input");
Console.WriteLine($"STAGE J6 SOURCE AND CARRIER CROSS-LEDGER: {passed}/{passed} PASS");
