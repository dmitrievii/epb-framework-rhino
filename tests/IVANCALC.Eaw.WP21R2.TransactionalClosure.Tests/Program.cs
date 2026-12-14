using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Primitives;
using G=IVANCALC.Eaw.Grasshopper.Runtime.UnifiedNationalTransaction;
using R=IVANCALC.Eaw.Grasshopper.Runtime.NationalReadback.Receipt;

var checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("WP21R2 FAILED: "+label);checks++;}
void Hold(Action f,string text)
{
    try{f();throw new Exception("MISSING HOLD: "+text);}
    catch(InvalidOperationException e) when(e.Message.Contains(text,StringComparison.Ordinal))
    {checks++;}
}
double[] M(double x)=>Enumerable.Repeat(x,12).ToArray();
EawCarrierLedgerRowData Fan(string id,double kwh)=>
    new("H5050/FAN/"+id,H5050EnergyCarrier.Electricity,H5050EnergyUse.Ventilation,
        false,"EN16798-5-1/DEVICE:"+id,M(kwh))
    {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
        "EN16798-5-1/DEVICE:"+id,"VENTILATION",new MonthlyValues<EnergyKWh>(M(kwh)),
        "MODEL:EN16798-5-1",true){PhysicalDeviceId=id,FrozenDeviceEvidence="MODEL:ZONE-MANAGER:"+id}}};
EawCarrierLedgerRowData HP(string id,double kwh)=>
    new("H5050/HP/"+id,H5050EnergyCarrier.Electricity,H5050EnergyUse.SpaceHeating,
        false,"EN15316-4-2:PHYSICAL_VERIFIED:"+id,M(kwh))
    {NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
        "H5056/Z1/HEATING/"+id,"HeatingSystem-1",id,"Z1",
        H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,
        new MonthlyValues<EnergyKWh>(M(kwh)),"EN15316-4-2:PHYSICAL_VERIFIED",true,true)}};
EawCarrierLedgerRowData Boiler(string id,double kwh)=>
    new("H5050/BOILER/"+id,H5050EnergyCarrier.GaseousFossil,H5050EnergyUse.SpaceHeating,
        false,"EN15316-4-1:PHYSICAL_VERIFIED:"+id,M(kwh))
    {NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
        "H5056/Z2/HEATING/"+id,"HeatingSystem-2",id,"Z2",
        H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,
        new MonthlyValues<EnergyKWh>(M(kwh)),"EN15316-4-1:PHYSICAL_VERIFIED",true,true)}};
var fan=Fan("F1",10);var hp=HP("HP1",20);var boiler=Boiler("B1",30);
var lighting=new EawCarrierLedgerRowData("H5050/LIGHT",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.Lighting,false,"H5059",M(4));
EawScenarioResultData National(params EawCarrierLedgerRowData[] rows)=>new(
    "RealSiteClimate",H5050ScenarioKind.RealSiteClimate,true,"",200,
    new Dictionary<string,EawMetricSeriesData>(),rows,
    Array.Empty<EawRequirementCheckData>(),false,"test");
R Receipt(string family,EawCarrierLedgerRowData row,string id)=>new(
    family,id,"RealSiteClimate",row.Carrier,row.Use,row.Annual,row.Annual,row.Path);
var receipts=new[]{Receipt("VENTILATION_FAN",fan,"F1"),
    Receipt("HP_COMPRESSOR",hp,"HP1"),Receipt("BOILER_FUEL",boiler,"B1")};
var national=new[]{National(fan,hp,boiler,lighting)};
G.Gate Run(IReadOnlyList<R>? r=null,IReadOnlyList<EawScenarioResultData>? n=null,
    IReadOnlyList<string>? holds=null)=>G.Verify(r??receipts,holds??Array.Empty<string>(),n??national);
var ok=Run();
Check(ok.VerifiedDeviceReceipts==3,"3 distinct sources verified");
Check(ok.VerifiedElectricalKilowattHours==360,"fan and HP physical electricity only");
Check(ok.VerifiedFuelKilowattHours==360,"boiler fuel only");
Check(!ok.FullAcCertified&&ok.Holds.Any(x=>x.StartsWith("AC:")),"partial not national AC");
Check(ok.SourceSha256.Length==64,"stable SHA256 source manifest");
Check(ok.SourceSha256==Run(r:receipts.Reverse().ToArray()).SourceSha256,"receipt permutation invariant");
Check(Run(holds:new[]{"PUMPS:NO_ACCEPTED_PHYSICAL_DEVICE_ROSTER"}).Holds.Any(x=>x.StartsWith("PUMPS:")),"pump source hold preserved");
Check(Run(r:receipts.Concat(new[]{Receipt("LIGHTING_ZONE_AGGREGATE_NOT_DEVICE_CERTIFIED",lighting,"GLOBAL_DESK_LUX")}).ToArray())
    .Holds.Any(x=>x=="LIGHTING:NO_SINGLE_LUMINAIRE_SOURCE_ID"),"lighting aggregate never certified");
Hold(()=>Run(r:receipts.Concat(new[]{receipts[0]}).ToArray()),"DEVICE_CLAIMED_BY_MULTIPLE_SERVICES");
Hold(()=>Run(r:receipts.Concat(new[]{receipts[0] with {PhysicalDeviceId="EXTRA",Family="OTHER"}}).ToArray()),"DUPLICATE_OR_REUSED_NATIONAL_ROW");
Hold(()=>Run(n:new[]{National(fan with {Values=M(11)},hp,boiler,lighting)}),"POST_COMMIT_ROW_MISMATCH");
Hold(()=>Run(n:new[]{National(fan with {Use=H5050EnergyUse.HeatingAuxiliary},hp,boiler,lighting)}),"POST_COMMIT_ROW_MISMATCH");
Hold(()=>Run(r:receipts.Select((r,i)=>i==1?r with{PhysicalAnnualKwh=r.PhysicalAnnualKwh+1}:r).ToArray()),"INVALID_DEVICE_RECEIPT");
Hold(()=>Run(n:new[]{National(fan,hp with{NativeGeneratorComponents=Array.Empty<H5050NativeGeneratorComponent>()},boiler,lighting)}),
    "NATIONAL_ROW_HAS_NO_PHYSICAL_DEVICE_OWNER");
Hold(()=>Run(n:new[]{National(fan,hp,boiler,lighting,fan with{Path="H5050/WRONG/FAN"})}),"CROSS_SERVICE_DOUBLE_POSTING");
Hold(()=>Run(n:new[]{National(fan,hp,boiler,lighting),National(fan,hp,boiler,lighting)}),"DUPLICATE_NATIONAL_SCENARIO");
Hold(()=>Run(n:Array.Empty<EawScenarioResultData>()),"REAL_SITE_SCENARIO_NOT_UNIQUE");
Check(Run(r:receipts.Skip(1).ToArray()).Holds.Any(x=>x=="NATIONAL_DEVICE_WITHOUT_ACCEPTED_HOUR_RECEIPT:F1"),
    "unclaimed physical fan in original H5050 is held");
Check(Run(r:receipts.Take(1).ToArray()).Holds.Any(x=>x=="NATIONAL_DEVICE_WITHOUT_ACCEPTED_HOUR_RECEIPT:HP1"),
    "unclaimed physical HP in original H5050 is held");
Check(Run(r:receipts.Take(1).ToArray()).Holds.Any(x=>x=="NATIONAL_DEVICE_WITHOUT_ACCEPTED_HOUR_RECEIPT:B1"),
    "unclaimed physical boiler in original H5050 is held");
Console.WriteLine($"WP21-R2 TRANSACTIONAL DEVICE SOURCE GATE: {checks}/{checks} PASS; FULL AC HOLD");
