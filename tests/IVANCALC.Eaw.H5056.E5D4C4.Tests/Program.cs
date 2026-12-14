using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using R=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056RenewableAllocationDiagnostic;
using H=IVANCALC.Eaw.Orchestration.HourlyElectricalDispatch;
using T=IVANCALC.Eaw.Orchestration.ElectricalBusTechnology;
int checks=0;
void Check(bool x,string n){if(!x)throw new Exception(n);checks++;}
void Near(double a,double b,string n){Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),$"{n}: {a:R} != {b:R}");}
void Reject(Action a,string reason){try{a();}catch(InvalidOperationException e)when(e.Message.Contains(reason)){checks++;return;}throw new Exception("Expected rejection: "+reason);}
var solar = new List<object>(); var pv = new List<object>(); var legal = new List<object>(); var dispatch = new List<object>();
var months=Enumerable.Range(1,12).Select(m=>new R.SolarMonth(m,m<=4||m>=10, m is >=5 and <=9?170:100, .9,R.IrradiationBasis.UnshadedPlane,m<=4||m>=10?300:0,100,10)).ToArray();
foreach(var col in Enum.GetValues<R.Collector>()) foreach(var service in Enum.GetValues<R.SolarService>()) foreach(var building in Enum.GetValues<R.SolarBuilding>()) foreach(var tank in Enum.GetValues<R.SolarTank>()) foreach(var litres in new[]{150d,800d}) foreach(var coverage in new[]{20,30,40,50})
{
    var plant=new R.SolarPlant("collector","tank","fixture",col,10,litres,service,building,tank,10,2,coverage);
    var r=R.Solar(plant,months);
    foreach(var m in r.Months){var input=months[m.Month-1];Near(m.Gross,m.ControlLoss+m.AppliedPipeLoss+m.Net,"collector closure");Near(m.Net,m.Heating+m.Dhw+m.Unused+m.CapCurtailment,"service closure");Check(m.Heating<=input.HeatingNeed+1e-8&&m.Dhw<=input.DhwNeed+1e-8,"demand bound");Check(m.AreaM2<=10,"area bound");if(service==R.SolarService.DhwOnly)Near(m.Heating,0,"DHW only");if(service==R.SolarService.HeatingOnly)Near(m.Dhw,0,"H only");}
    if(r.HeatingPeriodCap.HasValue)Check(r.Months.Where(x=>months[x.Month-1].InHeatingPeriod).Sum(x=>x.Heating+x.Dhw)<=r.HeatingPeriodCap.Value+1e-8,"period cap");
    solar.Add(new{plant,months,result=r});
}
var basePlant=new R.SolarPlant("collector","tank","fixture",R.Collector.Vacuum,10,350,R.SolarService.DhwFirst,R.SolarBuilding.SmallOrDecentralizedRow,R.SolarTank.Stratified,10,2,20);
Reject(()=>R.Solar(basePlant with{SiteHwbKWhM2=null},months),"STRATIFIED_EVIDENCE");
Reject(()=>R.Solar(basePlant with{SiteHwbKWhM2=1000},months),"STRATIFIED_HWB_LIMIT");
Reject(()=>R.Solar(basePlant with{StorageId="collector"},months),"SOLAR_OWNERSHIP");
Reject(()=>R.Solar(basePlant,months.Take(11).ToArray()),"CALENDAR");
Reject(()=>R.Solar(basePlant,months.Select(x=>x with{Basis=R.IrradiationBasis.AlreadyShadedPlane}).ToArray()),"DOUBLE_SHADING");
foreach(var mount in Enum.GetValues<R.PvMounting>()) foreach(var irrad in new[]{0d,30,125,200}) foreach(var h in new[]{0d,.6,1}) foreach(var basis in Enum.GetValues<R.IrradiationBasis>())
{
    if(basis==R.IrradiationBasis.AlreadyShadedPlane&&h!=1)continue;
    var a=new R.PvArray("p1","fixture",1,3,2,mount,irrad,h,basis);var b=a with{DeviceId="p2",Mounting=R.PvMounting.Ventilated,PeakSolG=0,PeakKomp=0,PeakOpt=4,PlaneKWhM2=irrad*.5};
    var result=R.Pv(new[]{a,b});foreach(var row in result)Check(row.Gross>=0,"PV gross");pv.Add(new{arrays=new[]{a,b},result});
    Reject(()=>R.Pv(new[]{a,a}),"PV_OWNERSHIP");
}
MonthlyValues<EnergyKWh> MV(double x)=>new(Enumerable.Repeat(x,12));
foreach(var usage in Enum.GetValues<R.LegalUsage>()) foreach(var battery in new[]{false,true}) foreach(var demand in new[]{0d,100,300,1000}) foreach(var sol in new[]{0d,50,200}) foreach(var komp in new[]{0d,70,250}) foreach(var opt in new[]{0d,30,300})
{
    double xmax=R.MaximumCoverage(usage,battery);var r=R.Legal(demand,sol,komp,opt,xmax);
    // Execute the unchanged H5050 carrier allocator with mixed fuel/electric demand.
    var flows=new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,MV(demand*.6),"gas"),new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,MV(demand*.4),"load"),new(H5050EnergyUse.PhotovoltaicSolargebotGeneration,H5050EnergyCarrier.Electricity,MV(sol),"sol",true),new(H5050EnergyUse.PhotovoltaicCompensationGeneration,H5050EnergyCarrier.Electricity,MV(komp),"komp",true),new(H5050EnergyUse.PhotovoltaicOptimizationGeneration,H5050EnergyCarrier.Electricity,MV(opt),"opt",true)};
    var ledger=new H5050EnergyCarrierLedger(flows){PhotovoltaicMaximumCoverageFraction=xmax,PhotovoltaicElectricalStoragePresent=battery};
    var national=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,ledger,MV(demand*.6),MV(0),MV(0),MV(demand*.4),100,false,"fixture"));
    var a=national.PhotovoltaicAllocation!;Near(a.NetPhotovoltaicTotal[0],r.TotalNet,"H5050 total");Near(a.NetPhotovoltaicCompensation[0],r.CompensationNet,"H5050 compensation");Near(a.Export[0],r.LegalExport,"H5050 export");Near(national.FinalEnergyDemand[0],r.DemandAfterTotal,"H5050 EEB");Near(national.CompensationOnlyFinalEnergyDemand[0],r.DemandAfterCompensation,"H5050 komp EEB");Near(national.TechnicalGridElectricityImport[0],Math.Max(0,demand*.4-sol-komp-opt),"monthly technical balance");
    legal.Add(new{usage,battery,demand,sol,komp,opt,xmax,result=r,technicalImport=national.TechnicalGridElectricityImport[0]});
}
Reject(()=>R.Legal(10,1,1,1,1.1),"LEGAL_INPUT");
Reject(()=>R.Pv(new[]{new R.PvArray("pv","fixture",1,0,0,R.PvMounting.Integrated,100,.7,R.IrradiationBasis.AlreadyShadedPlane)}),"DOUBLE_SHADING");
DeviceHourlyReceipt Device(string id,T t,double[] series)=>new(id,t,"key:"+id,"fixture",H.Digest(series),series);
foreach(var year in new[]{2025,2028}) foreach(var battery in new[]{false,true}) foreach(var chpOn in new[]{false,true}) foreach(var timing in new[]{0,1})
{
    int n=DateTime.IsLeapYear(year)?8784:8760;
    // Complementary/synchronous timing has identical monthly demand and generation magnitudes.
    var demand=Enumerable.Range(0,n).Select(i=>(i%24>= (timing==0?8:16) && i%24<(timing==0?16:24))?2d:0d).ToArray();
    var p=Enumerable.Range(0,n).Select(i=>i%24>=8&&i%24<16?2d:0d).ToArray();
    var c=Enumerable.Range(0,n).Select(i=>chpOn && i%24>=10&&i%24<14?1d:0d).ToArray();
    // Cross-month SOC explicitly retained; initial energy has unknown source.
    var devices=new[]{Device("pv",T.Photovoltaic,p),Device("chp",T.Chp,c)};
    var bat=battery?new BatteryContract("battery","owner",10,3,3,3,.9,.85,"fixture"):null;
    var input=new HourlyBusInput(H5050ScenarioKind.RealSiteClimate,"bus",year,demand,"fixture",H.Digest(demand),devices,bat,H.Policy,"fixture");
    var roster=new PhysicalRoster(input.Scenario,input.BusId,Array.Empty<string>(),new[]{"pv"},new[]{"chp"},"fixture");
    var result=H.CalculatePhysical(roster,input);var storage=H.ReconcileStorageMonths(result);
    Check(!result.DeviceMonthlyLedgerReconciled&&!result.H5050WindCreditAuthorized,"no national equality or credit");
    foreach(var row in storage){Near(row.Residual,0,"monthly bus closure");Near(row.OpeningSoc+row.Charge,row.ClosingSoc+row.Discharge+row.Loss,"monthly SOC");Check(row.PvExportLower<=row.PvExportUpper+1e-8&&row.PvExportUpper<=row.GridExport+1e-8,"export bounds");}
    for(int i=0;i<n;i++){var h=result.Hours[i];Near(h.PvKilowattHours+h.ChpKilowattHours+h.GridImportKilowattHours+h.BatteryDischargeAcKilowattHours,h.DemandKilowattHours+h.GridExportKilowattHours+h.BatteryChargeAcKilowattHours,"AC closure");Check(h.StoredKilowattHours>=0&&h.StoredKilowattHours<=(bat?.CapacityKilowattHours??0)+1e-8,"SOC bounds");Check(h.GridImportKilowattHours==0||h.GridExportKilowattHours==0,"no simultaneous grid flows");}
    if(!battery)Near(storage.Sum(x=>x.GridImport),timing==0?0:16*(n/24),"chronology discriminator");
    Reject(()=>H.CalculatePhysical(roster with{PvIds=new[]{"wrong"}},input),"DEVICE_IDENTITY");
    Reject(()=>H.CalculatePhysical(roster,input with{Devices=new[]{devices[0],devices[0]}}),"DEVICE_IDENTITY");
    Reject(()=>H.CalculatePhysical(roster,input with{DemandSeriesSha256="wrong"}),"DEMAND_PROVENANCE");
    dispatch.Add(new{year,battery,chpOn,timing,storage,result.InitialBatteryKilowattHours,result.FinalBatteryKilowattHours});
}
Console.WriteLine($"E5D4C4: {checks} assertions PASS; solar={solar.Count}; pv={pv.Count}; legal={legal.Count}; dispatch={dispatch.Count}");
File.WriteAllText(args[0],JsonSerializer.Serialize(new{checks,solar,pv,legal,dispatch}));
