using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Primitives;
using E=IVANCALC.Eaw.BuildingIntegration.EawSourceExactEnergyClosure;
using V=IVANCALC.Eaw.Grasshopper.Runtime.LiveSourceExactOwnership;

var passed=0;
void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;}
void MustHold(Action action,string code){try {action();throw new Exception("NO HOLD: "+code);}catch(InvalidOperationException e) when(e.Message.Contains(code,StringComparison.Ordinal)){passed++;}}
var month=Enumerable.Range(0,8760).Select(i=>DateTime.UnixEpoch.AddHours(i).Month).ToArray();
var roster=new[]{new E.Device("SUP-FAN","ELECTRICITY","VENTILATION","MODEL:EN16798-5-1/EXECUTED:AHU/SUP"),
    new E.Device("EX-FAN","ELECTRICITY","VENTILATION","MODEL:EN16798-5-1/EXECUTED:AHU/EX")};
var accepted=roster.SelectMany(d=>Enumerable.Range(0,8760).Select(h=>new E.AcceptedHour(
    d.Id+":"+h,d.Id,d.Carrier,d.Service,d.ProducerOwner,h,d.Id=="SUP-FAN"?.33:.17))).ToArray();
EawCarrierLedgerRowData Fan(string id)=>new("H5050/FAN/"+id,H5050EnergyCarrier.Electricity,H5050EnergyUse.Ventilation,false,
    "EN16798-5-1/DEVICE:"+id,
    Enumerable.Range(1,12).Select(m=>accepted.Where(a=>a.DeviceId==id&&month[a.AnnualHour]==m).Sum(a=>a.InputKwh)).ToArray())
{NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
    "EN16798-5-1/DEVICE:"+id,"VENTILATION",new MonthlyValues<EnergyKWh>(
    Enumerable.Range(1,12).Select(m=>accepted.Where(a=>a.DeviceId==id&&month[a.AnnualHour]==m).Sum(a=>a.InputKwh))),
    "MODEL:EN16798-5-1/EXECUTED",true)
    {PhysicalDeviceId=id,FrozenDeviceEvidence="MODEL:ZONE-MANAGER:"+id}}};
var rows=new EawCarrierLedgerRowData[]{Fan("SUP-FAN"),Fan("EX-FAN"),
    new("H5050/LIGHT",H5050EnergyCarrier.Electricity,H5050EnergyUse.Lighting,
        false,"H5059/NORMATIVE",Enumerable.Repeat(100d,12).ToArray())};
V.Proof Run(IReadOnlyList<E.Device>? d=null,IReadOnlyList<E.AcceptedHour>? h=null,
    IReadOnlyList<EawCarrierLedgerRowData>? r=null,IReadOnlyList<int>? calendar=null,
    H5050ScenarioKind scenario=H5050ScenarioKind.RealSiteClimate)=>
    V.VerifyFanPartition(scenario,d??roster,h??accepted,calendar??month,r??rows);
var verified=Run();
Assert(verified.VerifiedFanDevices==2 && verified.AnnualHours==8760,"actual source roster and annual axis");
Assert(Math.Abs(verified.PhysicalFanElectricityKwh-4380)<1e-6 &&
    Math.Abs(verified.ReadBackH5050FanElectricityKwh-4380)<1e-6,"readback exact");
Assert(!verified.AllAcDevicesCertified && Math.Abs(verified.OtherH5050ElectricityKwh-1200)<1e-6,
    "no national overcertification of lighting and other AC owners");
Assert(verified.SourceSha256==E.Fingerprint(accepted),"source exact deterministic hash");
MustHold(()=>Run(r:rows.Skip(1).ToArray()),"INCOMPLETE_COMMITTED_FAN_ROSTER");
MustHold(()=>Run(r:rows.Append(rows[0]).ToArray()),"INCOMPLETE_COMMITTED_FAN_ROSTER");
MustHold(()=>Run(r:rows.Select((r,i)=>i==0?r with{Values=r.Values.Select((v,m)=>m==0?v+1:v).ToArray()}:r).ToArray()),
    "POST_COMMIT_DEVICE_OR_CARRIER_MISMATCH");
MustHold(()=>Run(r:rows.Select((r,i)=>i==0?r with{NativeAuxiliaryComponents=Array.Empty<H5050NativeAuxiliaryComponent>()}:r).ToArray()),
    "POST_COMMIT_DEVICE_OR_CARRIER_MISMATCH");
MustHold(()=>Run(r:rows.Select((r,i)=>i==0?r with{NativeAuxiliaryComponents=new[]{
    r.NativeAuxiliaryComponents[0] with {MonthlyKilowattHours=new MonthlyValues<EnergyKWh>(
        Enumerable.Repeat(1d,12))}}}:r).ToArray()),
    "POST_COMMIT_DEVICE_OR_CARRIER_MISMATCH");
MustHold(()=>Run(h:accepted.Where(x=>x.FlowId!="SUP-FAN:4").ToArray()),"INCOMPLETE_HOURLY_SOURCE");
MustHold(()=>Run(h:accepted.Append(accepted[0]).ToArray()),"INCOMPLETE_HOURLY_SOURCE");
MustHold(()=>Run(h:accepted.Select((x,i)=>i==10?x with{InputKwh=2}:x).ToArray()),
    "MONTHLY_CARRIER_LOSS_OR_DUPLICATION");
MustHold(()=>Run(calendar:month.Select((x,i)=>i==0?13:x).ToArray()),"SOURCE_MONTH_AXIS");
var cross=new EawCarrierLedgerRowData("H5050/UNKNOWN",H5050EnergyCarrier.Electricity,H5050EnergyUse.HeatingAuxiliary,
    false,"H5056/AUX",Enumerable.Repeat(.3,12).ToArray()){
    NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent("H5056/AUX","HEATING",
        new MonthlyValues<EnergyKWh>(Enumerable.Repeat(.3,12)),"MODEL",true){PhysicalDeviceId="SUP-FAN"}}};
MustHold(()=>Run(r:rows.Append(cross).ToArray()),"FAN_REPOSTED_IN_ANOTHER_NATIONAL_SERVICE");
MustHold(()=>Run(r:rows.Append(rows[0] with{Use=H5050EnergyUse.Ventilation,SourceId="FOREIGN",NativeAuxiliaryComponents=Array.Empty<H5050NativeAuxiliaryComponent>()}).ToArray()),
    "UNOWNED_ADDITIONAL_VENTILATION_ELECTRICITY");
MustHold(()=>Run(scenario:H5050ScenarioKind.AllowableSiteClimate),"NOT_REAL_CLIMATE");

// Independent H5050 physical-commit path: read back ACTUAL H5050 calculation rows,
// rather than fabricating the posted carrier rows from R7's expected months.
var nativeMonths=roster.Select(d=>new H5050UnifiedVentilationEnergy.Fan(d.Id,
    new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(m=>accepted.Where(h=>h.DeviceId==d.Id&&month[h.AnnualHour]==m).Sum(h=>h.InputKwh))),
    d.ProducerOwner,"MODEL:ZONE-MANAGER:"+d.Id)).ToArray();
var nationalBefore=new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate,
    new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]{
        new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,
            new MonthlyValues<EnergyKWh>(Enumerable.Repeat(75d,12)),"H5057:ORIGINAL"){
                NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
                    "H5057/ZONE-1/AIR_TRANSPORT_FAN_TRANSFER","VENTILATION",
                    new MonthlyValues<EnergyKWh>(Enumerable.Repeat(75d,12)),"H5057-1:2025")}},
        new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,
            new MonthlyValues<EnergyKWh>(Enumerable.Repeat(100d,12)),"H5059/NORMATIVE")}),
    MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,
    MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,
    100,true,"MODEL:WP21_R1");
var coreCommit=H5050UnifiedVentilationEnergy.Commit(nationalBefore,nativeMonths);
var coreCalculated=new H5050ScenarioCalculator().Calculate(coreCommit.Input);
var actualOriginalH5050Rows=coreCalculated.Ledger.Flows.Select((r,i)=>new EawCarrierLedgerRowData(
    "H5050/NATIVE/"+i,r.Carrier,r.Use,r.IsExport,r.SourceId,r.EnergyKilowattHours.ToArray())
{NativeAuxiliaryComponents=r.NativeAuxiliaryComponents,NativeGeneratorComponents=r.NativeGeneratorComponents}).ToArray();
Assert(Run(r:actualOriginalH5050Rows).VerifiedFanDevices==2,
    "readback independent original H5050 scenario calculation after physical fan commit");

var  leapMonths=Enumerable.Range(0,8784).Select(h=>new DateTime(1972,1,1).AddHours(h).Month).ToArray();
var leapHours=roster.SelectMany(d=>Enumerable.Range(0,8784).Select(h=>new E.AcceptedHour(
    d.Id+":"+h,d.Id,d.Carrier,d.Service,d.ProducerOwner,h,d.Id=="SUP-FAN"?.33:.17))).ToArray();
var leapRows=roster.Select(d=>{
    var values=Enumerable.Range(1,12).Select(m=>leapHours.Where(a=>a.DeviceId==d.Id&&leapMonths[a.AnnualHour]==m).Sum(x=>x.InputKwh)).ToArray();
    var row=Fan(d.Id);
    return row with {Values=values, NativeAuxiliaryComponents=new[]{row.NativeAuxiliaryComponents[0]
        with {MonthlyKilowattHours=new MonthlyValues<EnergyKWh>(values)}}};
}).ToArray();
Assert(Run(h:leapHours,calendar:leapMonths,r:leapRows).AnnualHours==8784,
    "leap year 8784 chronology and month axis");
Console.WriteLine($"WP21 R1 SOURCE-EXACT POST-COMMIT GATE: {passed}/{passed} PASS (fan partition only; global AC remains HOLD)");

// WP21 Stage B independent real H5050 native-generator monthly readback primitive.
// This is an exact-hour test with fault injection, not fabricated national closure.
var generatorMonths=Enumerable.Range(0,8760).Select(i=>new DateTime(2025,1,1).AddHours(i).Month).ToArray();
var acceptedHp=Enumerable.Range(0,8760).Select(h=>(h%24<8)?0.25:0.5).ToArray();
var actualHpMonths=Enumerable.Range(1,12).Select(m=>acceptedHp.Where((_,h)=>generatorMonths[h]==m).Sum()).ToArray();
var hpPart=new H5050NativeGeneratorComponent("H5056/Z1/HEATING/HP1","HeatingSystem-1","HP1","Z1",
    H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,new MonthlyValues<EnergyKWh>(actualHpMonths),
    "EN15316-4-2:PHYSICAL_VERIFIED",true,true);
var hpRow=new EawCarrierLedgerRowData("H5050/GENERATORS/HP1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,false,"H5056; EN15316-4-2:PHYSICAL_VERIFIED:HeatingSystem-1/HP1",
    actualHpMonths){NativeGeneratorComponents=new[]{hpPart}};
var hpReadback=NationalReadback.VerifyGeneratorHourToNationalRow("HP_COMPRESSOR",
    "RealSiteClimate","HeatingSystem-1","HP1","Z1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,generatorMonths,acceptedHp,hpRow);
Assert(Math.Abs(hpReadback.PhysicalAnnualKwh-actualHpMonths.Sum())<1e-8,"HP 8760 source and actual national row matched");
MustHold(()=>NationalReadback.VerifyGeneratorHourToNationalRow("HP_COMPRESSOR",
    "RealSiteClimate","HeatingSystem-1","HP1","Z1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,generatorMonths,acceptedHp.Select((v,i)=>i==33?v+.5:v).ToArray(),hpRow),
    "GENERATOR_MONTHLY_OR_IDENTITY_MISMATCH");
MustHold(()=>NationalReadback.VerifyGeneratorHourToNationalRow("HP_COMPRESSOR",
    "RealSiteClimate","HeatingSystem-1","HP1","Z1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,generatorMonths,acceptedHp,hpRow with{Values=hpRow.Values.Select((v,m)=>m==5?v+2:v).ToArray()}),
    "GENERATOR_MONTHLY_OR_IDENTITY_MISMATCH");
MustHold(()=>NationalReadback.VerifyGeneratorHourToNationalRow("HP_COMPRESSOR",
    "RealSiteClimate","HeatingSystem-1","HP1","Z1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,generatorMonths,acceptedHp,hpRow with{NativeGeneratorComponents=new[]{hpPart with{GeneratorId="OTHER"}}}),
    "GENERATOR_MONTHLY_OR_IDENTITY_MISMATCH");
MustHold(()=>NationalReadback.VerifyGeneratorHourToNationalRow("HP_COMPRESSOR",
    "RealSiteClimate","HeatingSystem-1","HP1","Z1",H5050EnergyCarrier.Electricity,
    H5050EnergyUse.SpaceHeating,generatorMonths,acceptedHp.Take(8759).ToArray(),hpRow),
    "SOURCE_HOUR_COUNT");
var fuelInput=Enumerable.Repeat(0.65,8760).ToArray();
var fuelMonths=Enumerable.Range(1,12).Select(m=>fuelInput.Where((_,h)=>generatorMonths[h]==m).Sum()).ToArray();
var boilerPart=hpPart with{GeneratorId="BOILER1",Carrier=H5050EnergyCarrier.GaseousFossil,
    MonthlyKilowattHours=new MonthlyValues<EnergyKWh>(fuelMonths)};
var fuelRow=new EawCarrierLedgerRowData("H5050/GENERATORS/BOILER1",H5050EnergyCarrier.GaseousFossil,
    H5050EnergyUse.SpaceHeating,false,"H5056; EN15316-4-1:PHYSICAL_VERIFIED:HeatingSystem-1/BOILER1",
    fuelMonths){NativeGeneratorComponents=new[]{boilerPart}};
Assert(Math.Abs(NationalReadback.VerifyGeneratorHourToNationalRow("BOILER_FUEL",
    "RealSiteClimate","HeatingSystem-1","BOILER1","Z1",H5050EnergyCarrier.GaseousFossil,
    H5050EnergyUse.SpaceHeating,generatorMonths,fuelInput,fuelRow).NationalAnnualKwh-fuelMonths.Sum())<1e-8,
    "boiler 8760 fuel source and actual national row matched");
MustHold(()=>NationalReadback.VerifyGeneratorHourToNationalRow("BOILER_FUEL",
    "RealSiteClimate","HeatingSystem-1","BOILER1","Z1",H5050EnergyCarrier.GaseousFossil,
    H5050EnergyUse.SpaceHeating,generatorMonths,fuelInput,fuelRow with{NativeGeneratorComponents=Array.Empty<H5050NativeGeneratorComponent>()}),
    "GENERATOR_MONTHLY_OR_IDENTITY_MISMATCH");
Console.WriteLine($"WP21 R1 STAGE A+B SOURCE READBACK TESTS: {passed}/{passed} PASS");
