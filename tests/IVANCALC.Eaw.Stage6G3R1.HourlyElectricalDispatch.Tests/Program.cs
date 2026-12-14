using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Epb.Core.TechnicalSystems;
using H = IVANCALC.Eaw.Orchestration.HourlyElectricalDispatch;
using T = IVANCALC.Eaw.Orchestration.ElectricalBusTechnology;

static class Test
{
    static int pass, fail;
    static void Run(string n, Action a){try{a();pass++;}catch(Exception e){fail++;Console.WriteLine($"FAIL {n}: {e}");}}
    static void Reject(string n, Action a, string error) => Run(n, ()=>{
        try {a();} catch(InvalidOperationException ex) when((ex.Message.StartsWith("EN410-6G3R1-"+error, StringComparison.Ordinal) || ex.Message.StartsWith("EN410-6G3-"+error, StringComparison.Ordinal))){return;}
        throw new Exception("Expected specific rejection "+error);
    });
    static void True(bool good, string why="expected true") {if(!good)throw new Exception(why);}
    static void Equal(double a, double b){if(Math.Abs(a-b)>1e-5*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))))throw new Exception($"{a:R} != {b:R}");}
    static double[] Demand(int year) => Enumerable.Range(0,DateTime.IsLeapYear(year)?8784:8760).Select(i=>1.2+(i%24 is >= 18 and <= 21 ? 0.6 : 0)).ToArray();
    static double[] Wind(int year) => Enumerable.Range(0,DateTime.IsLeapYear(year)?8784:8760).Select(i=>0.3+(i%24<6?0.2:0)).ToArray();
    static double[] Pv(int year) => Enumerable.Range(0,DateTime.IsLeapYear(year)?8784:8760).Select(i=>i%24 is >= 9 and < 16 ? 2.4 : 0).ToArray();
    static double[] Chp(int year) => Enumerable.Range(0,DateTime.IsLeapYear(year)?8784:8760).Select(i=>i%24<12?0.4:0.8).ToArray();
    static DeviceHourlyReceipt D(string id,T kind,double[] values) => new(id,kind,"H5056:"+id,"TEST-FIXTURE:"+id,H.Digest(values),values);
    static BatteryContract Battery() => new("battery-1","owner-bat",15,4,3,4,0.9,0.85,"FROZEN:fixture");
    static HourlyBusInput Input(int year=2026,bool battery=false){var d=Demand(year);return new(
        H5050ScenarioKind.RealSiteClimate,"bus-1",year,d,"TEST-FIXTURE:load",H.Digest(d),
        new[]{D("wind-1",T.Wind,Wind(year)),D("pv-1",T.Photovoltaic,Pv(year)),D("chp-1",T.Chp,Chp(year))},
        battery?Battery():null,H.Policy,"FIXTURE-PROVENANCE:full-year");}
    static H5050UnifiedPhysicalBusResult Monthly(HourlyBusInput v)
    {
        var d=v.DemandKilowattHours;var wind=v.Devices[0].GeneratedKilowattHours;var pv=v.Devices[1].GeneratedKilowattHours;var chp=v.Devices[2].GeneratedKilowattHours;
        var x=Enumerable.Range(0,d.Count).Select(i=>new {Date=new DateTime(v.CalendarYear,1,1).AddHours(i),D=d[i],W=wind[i],P=pv[i],C=chp[i]});
        var months=x.GroupBy(a=>a.Date.ToString("yyyy-MM")).Select(g=>{
            var dem=g.Sum(a=>a.D);var w=g.Sum(a=>a.W);var p=g.Sum(a=>a.P);var c=g.Sum(a=>a.C);var gross=w+p+c;
            return new H5050UnifiedPhysicalBusMonth(g.Key,dem,w,p,c,gross,null,null,null,
                Math.Min(dem,gross),Math.Max(0,dem-gross),Math.Max(0,gross-dem));
        }).ToArray();
        return new("bus-1",v.Scenario,new[]{"wind-1"},new[]{"pv-1"},new[]{"chp-1"},months,false,false,"STAGE6G3:fixture");
    }
    static (H5050UnifiedPhysicalBusResult b,HourlyBusInput v) Setup(bool battery=false,int year=2026)
    {var v=Input(year,battery);return (Monthly(v),v);}
    static void Conservation(HourlyDispatchResult result){
        foreach(var h in result.Hours){
            Equal(h.WindKilowattHours+h.PvKilowattHours+h.ChpKilowattHours+h.GridImportKilowattHours+h.BatteryDischargeAcKilowattHours,
                h.DemandKilowattHours+h.GridExportKilowattHours+h.BatteryChargeAcKilowattHours);
            True(h.StoredKilowattHours>=-1e-6,"SOC");
            True(!(h.BatteryChargeAcKilowattHours>1e-6&&h.BatteryDischargeAcKilowattHours>1e-6),"simultaneous battery");
            True(!(h.GridImportKilowattHours>1e-6&&h.GridExportKilowattHours>1e-6),"simultaneous import/export");
        }
        Equal(result.Hours.Sum(x=>x.WindKilowattHours+x.PvKilowattHours+x.ChpKilowattHours+x.GridImportKilowattHours)+result.InitialBatteryKilowattHours,
            result.Hours.Sum(x=>x.DemandKilowattHours+x.GridExportKilowattHours+x.BatteryLossKilowattHours)+result.FinalBatteryKilowattHours);
    }
    static MonthlyValues<EnergyKWh> MV(double x) => new(Enumerable.Repeat(x,12));
    static H5050ScenarioResult NationalScenario(H5050ScenarioKind kind)
    {
        var alloc = new H5050OnSiteElectricityAllocationResult(MV(1200),MV(350),MV(250),MV(600),MV(600),MV(0),null,null,false,"H5056/16","TEST:fixture");
        return new(kind,MV(100),MV(0),MV(10),MV(100),MV(1400),MV(1500),MV(1000),MV(500),MV(250),
            200,6,84,90,60,30,15,0,H5050EnergyCarrierLedger.Empty,true,"NATIONAL:fixture")
            {OnSiteElectricityAllocation=alloc};
    }
    static WindElectricalCandidate NativeCandidate(H5050ScenarioKind kind)
    {
        En15316Part410SourcedValue P(double x)=>new(x,"PRODUCT:fixture");
        var f = En15316Part410FrozenWindValidator.Freeze(new(
            "system-1","wind-1","bus-1","wind-owner","station-1",
            En15316Part410TurbineCategory.XS,En15316Part410PowerRoute.Clauses5_5To5_8Simplified,
            En15316Part410EvidenceKind.ProductDeclaration,"ZONE_MANAGER:fixture",
            "STANDARD:EN15316-4-10:2017/ANNEX_A/PROJECT",P(15),P(4),P(18),P(4),P(16),P(2),P(.14),P(.2),P(5000),
            Array.Empty<En15316Part410ProductPowerClass>(),Array.Empty<En15316Part410AuxiliaryDevice>()));
        var weather=Enumerable.Range(1,12).Select(m=>new En15316Part410MonthlyWindReceipt(
            "wind-1","station-1",kind+"-2026",$"2026-{m:00}",
            En15316Part410WindDataOrigin.SiteMeasurement,6,10,1.225,DateTime.DaysInMonth(2026,m),"MEASUREMENT:fixture")).ToArray();
        return new(kind,f,new("wind-1","bus-1","wind-owner",new[]{"pv-1","chp-1"},"LEDGER:fixture"),weather,"SOURCE:fixture");
    }
    static ElectricalBusEvidence NativeBus(H5050ScenarioKind kind) => new(kind,"bus-1",new[]{"pv-1"},new[]{"chp-1"},null,"LEDGER:fixture");
    static HourlyBusInput NativeHourly(H5050ScenarioKind kind, bool battery=false)
    {
        var c=NativeCandidate(kind);
        var monthly=En15316Part410NumericalWind.CalculateYear(c.FrozenTurbine,c.Weather);
        var a=new double[8760];var w=new double[8760];var pv=new double[8760];var chp=new double[8760];
        for(int i=0;i<8760;i++){
            var m=new DateTime(2026,1,1).AddHours(i).Month;
            var hours=DateTime.DaysInMonth(2026,m)*24;
            a[i]=1200.0/hours; pv[i]=250.0/hours;chp[i]=350.0/hours;
            w[i]=monthly[m-1].GrossGeneratedKilowattHours/hours;
        }
        return new(kind,"bus-1",2026,a,"TEST-FIXTURE:load",H.Digest(a),
            new[]{D("wind-1",T.Wind,w),D("pv-1",T.Photovoltaic,pv),D("chp-1",T.Chp,chp)},
            battery?Battery():null,H.Policy,"TEST-FIXTURE:hourly");
    }
    static H5050Result NativeResult()
    {
        var kind=Enum.GetValues<H5050ScenarioKind>();
        return new(IVANCALC.Eaw.Core.Model.BuildingCategory.SingleFamilyHouse,200,1,
            kind.Select(NationalScenario).ToArray(),Array.Empty<H5050RequirementResult>(),Array.Empty<Diagnostic>(),true,true);
    }
    public static int Main()
    {
        var (m,v)=Setup();
        Run("8760 hours no battery",()=>{var r=H.Calculate(m,v);True(r.Hours.Count==8760 && r.Months.Count==12);Conservation(r);True(r.H5050WindCreditAuthorized==false);});
        Run("8784 leap year",()=>{var (mm,vv)=Setup(year:2028);var r=H.Calculate(mm,vv);True(r.Hours.Count==8784);Conservation(r);});
        Run("battery physical storage",()=>{var(mm,vv)=Setup(battery:true);var r=H.Calculate(mm,vv);Conservation(r);True(r.Hours.Any(x=>x.BatteryChargeAcKilowattHours>0));True(r.Hours.Any(x=>x.BatteryDischargeAcKilowattHours>0));True(r.Hours.Sum(x=>x.BatteryLossKilowattHours)>0);True(r.InitialBatteryKilowattHours==4);});
        Run("battery affects electricity import",()=>{var(mm,vv)=Setup(battery:true);var a=H.Calculate(mm,vv);var b=H.Calculate(mm,vv with{Battery=null});True(a.Hours.Sum(x=>x.GridImportKilowattHours)<b.Hours.Sum(x=>x.GridImportKilowattHours));});
        Run("meter reconciliation exact",()=>{var r=H.Calculate(m,v);var meters=r.Months.Select(x=>new MeterMonth(x.YearMonth,"bus-1",x.GridImport,x.GridExport,"METER:fixture")).ToArray();H.Calculate(m,v,meters);});
        Run("device sum exactly matches source ledger",()=>{var r=H.Calculate(m,v);for(int i=0;i<12;i++){Equal(r.Months[i].Wind,m.Months[i].WindGrossKilowattHours);Equal(r.Months[i].Pv,m.Months[i].PvGrossKilowattHours);Equal(r.Months[i].Chp,m.Months[i].ChpGrossKilowattHours);}});
        Run("no battery energy loss",()=>{var r=H.Calculate(m,v);True(r.Hours.All(x=>x.BatteryLossKilowattHours==0 && x.BatteryChargeAcKilowattHours==0));});
        Run("all hours UTC continuous",()=>{var r=H.Calculate(m,v);True(r.Hours[0].UtcHourStart==new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc));True(r.Hours[^1].UtcHourStart==new DateTime(2026,12,31,23,0,0,DateTimeKind.Utc));});
        Run("zero load energy closure",()=>{var vv=v with{DemandKilowattHours=new double[8760],DemandSeriesSha256=H.Digest(new double[8760])};Conservation(H.Calculate(Monthly(vv),vv));});
        Run("zero generation imported",()=>{var ds=v.Devices.Select(x=>x with{GeneratedKilowattHours=new double[8760],SeriesSha256=H.Digest(new double[8760])}).ToArray();var vv=v with{Devices=ds};var r=H.Calculate(Monthly(vv),vv);Equal(r.Hours.Sum(x=>x.GridImportKilowattHours),r.Hours.Sum(x=>x.DemandKilowattHours));});
        Reject("wrong bus",()=>H.Calculate(m,v with{BusId="WRONG"}),"BUS_OWNERSHIP");
        Reject("wrong climate",()=>H.Calculate(m,v with{Scenario=H5050ScenarioKind.RealReferenceClimate}),"BUS_OWNERSHIP");
        Reject("unrecognized policy",()=>H.Calculate(m,v with{DispatchPolicy="GRID_FIRST"}),"POLICY_NOT_FROZEN");
        Reject("wrong demand checksum",()=>H.Calculate(m,v with{DemandSeriesSha256="bad"}),"DEMAND_PROVENANCE");
        Reject("short demand",()=>H.Calculate(m,v with{DemandKilowattHours=v.DemandKilowattHours.Take(8759).ToArray()}),"DEMAND_PROVENANCE");
        Reject("negative demand",()=>{var d=v.DemandKilowattHours.ToArray();d[3]=-1;H.Calculate(m,v with{DemandKilowattHours=d,DemandSeriesSha256=H.Digest(d)});},"DEMAND_INVALID");
        Reject("NaN demand",()=>{var d=v.DemandKilowattHours.ToArray();d[3]=double.NaN;H.Calculate(m,v with{DemandKilowattHours=d,DemandSeriesSha256=H.Digest(d)});},"DEMAND_INVALID");
        Reject("unknown generator",()=>{var devices=v.Devices.Select((x,i)=>i==0?x with{DeviceId="wind-OTHER"}:x).ToArray();H.Calculate(m,v with{Devices=devices});},"DEVICE_IDENTITY");
        Reject("duplicate generator",()=>{var devices=v.Devices.Select((x,i)=>i==1?x with{DeviceId="wind-1"}:x).ToArray();H.Calculate(m,v with{Devices=devices});},"DEVICE_IDENTITY");
        Reject("missing PV",()=>H.Calculate(m,v with{Devices=v.Devices.Where(x=>x.Technology!=T.Photovoltaic).ToArray()}),"DEVICE_COUNT");
        Reject("swapped technology",()=>{var ds=v.Devices.Select((x,i)=>i==0?x with{Technology=T.Photovoltaic}:x).ToArray();H.Calculate(m,v with{Devices=ds});},"TECHNOLOGY_MISMATCH");
        Reject("tampered generation digest",()=>{var ds=v.Devices.Select((x,i)=>i==0?x with{SeriesSha256="wrong"}:x).ToArray();H.Calculate(m,v with{Devices=ds});},"GENERATION_PROVENANCE");
        Reject("negative generation",()=>{var d=v.Devices[0].GeneratedKilowattHours.ToArray();d[8]=-2;var ds=v.Devices.Select((x,i)=>i==0?x with{GeneratedKilowattHours=d,SeriesSha256=H.Digest(d)}:x).ToArray();H.Calculate(m,v with{Devices=ds});},"GENERATION_INVALID");
        Reject("monthly PV exceeds native H5056",()=>{var ms=m.Months.Select((x,i)=>i==0?x with{PvGrossKilowattHours=x.PvGrossKilowattHours+11}:x).ToArray();H.Calculate(m with{Months=ms},v);},"MONTHLY_H5056_DEVICE_RECONCILIATION");
        Reject("monthly wind differs from EN410",()=>{var ms=m.Months.Select((x,i)=>i==0?x with{WindGrossKilowattHours=x.WindGrossKilowattHours+11}:x).ToArray();H.Calculate(m with{Months=ms},v);},"MONTHLY_H5056_DEVICE_RECONCILIATION");
        Reject("battery over capacity",()=>{var vv=v with{Battery=Battery() with{InitialStoredKilowattHours=16}};H.Calculate(m,vv);},"BATTERY_SOC");
        Reject("battery zero efficiency",()=>H.Calculate(m,v with{Battery=Battery() with{ChargingEfficiency=0}}),"BATTERY_EFFICIENCY");
        Reject("battery infinite rate",()=>H.Calculate(m,v with{Battery=Battery() with{MaximumChargeKilowattHoursPerHour=double.PositiveInfinity}}),"BATTERY_CHARGE_LIMIT");
        Reject("battery wrong ID",()=>H.Calculate(m,v with{Battery=Battery() with{DeviceId="pv-1"}}),"BATTERY_IDENTITY");
        Reject("meter import not closing",()=>{var r=H.Calculate(m,v);var meters=r.Months.Select((x,i)=>new MeterMonth(x.YearMonth,"bus-1",x.GridImport+(i==0?2:0),x.GridExport,"METER:fixture")).ToArray();H.Calculate(m,v,meters);},"METER_HOURLY_DISAGREEMENT");
        Reject("meter duplicates",()=>{var r=H.Calculate(m,v);var meters=r.Months.Select((x,i)=>new MeterMonth(i==1?r.Months[0].YearMonth:x.YearMonth,"bus-1",x.GridImport,x.GridExport,"METER:fixture")).ToArray();H.Calculate(m,v,meters);},"METER_PROVENANCE");
        Reject("meter fabricated evidence",()=>{var r=H.Calculate(m,v);var meters=r.Months.Select(x=>new MeterMonth(x.YearMonth,"bus-1",x.GridImport,x.GridExport,"random")).ToArray();H.Calculate(m,v,meters);},"METER_PROVENANCE");
        Run("native SITE/REFERENCE opt-in Calculate with storage",()=>{
            var site=H5050ScenarioKind.RealSiteClimate;var reference=H5050ScenarioKind.RealReferenceClimate;
            var result=UnifiedWindPvChpElectricalBus.Apply(NativeResult(),
                new[]{NativeCandidate(site),NativeCandidate(reference)},
                new[]{NativeBus(site),NativeBus(reference)},
                new[]{NativeHourly(site,true),NativeHourly(reference,true)});
            True(result.RealSiteClimate!.UnifiedWindPvChpPhysicalBus is not null &&
                result.RealReferenceClimate!.UnifiedWindPvChpPhysicalBus is not null);
            True(!result.SourceSurfaceClosed && !result.H5050_2NumericallyAccepted);
            var hour=NativeHourly(site,true);
            Conservation(H.Calculate(result.RealSiteClimate.UnifiedWindPvChpPhysicalBus!,hour));
        });
        Reject("native mismatched static storage",()=>{
            var site=H5050ScenarioKind.RealSiteClimate;var reference=H5050ScenarioKind.RealReferenceClimate;
            UnifiedWindPvChpElectricalBus.Apply(NativeResult(),
                new[]{NativeCandidate(site),NativeCandidate(reference)},
                new[]{NativeBus(site),NativeBus(reference)},
                new[]{NativeHourly(site,true),NativeHourly(reference,false)});
        },"R1_FROZEN");
        Console.WriteLine($"Stage6G3R1 hourly physical dispatch: {pass} PASS, {fail} FAIL");
        return fail==0?0:1;
    }
}
