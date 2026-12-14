using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.TechnicalSystems;
using W = IVANCALC.Epb.Core.TechnicalSystems.En15316Part410FrozenWindValidator;
using Bus = IVANCALC.Eaw.Orchestration.UnifiedWindPvChpElectricalBus;

static class Program
{
    private static int passed, failed;
    private static void Run(string n, Action a) {try{a();passed++;}catch(Exception e){failed++;Console.WriteLine("FAIL "+n+": "+e);}}
    private static void Reject(string n, Action a) => Run(n,()=> {try{a();}catch(InvalidOperationException e) when((e.Message.StartsWith("EN410-6G3-",StringComparison.Ordinal) || e.Message.StartsWith("EN410-6G2-",StringComparison.Ordinal))){return;}throw new Exception("Missing EN410-6G3 rejection");});
    private static void Check(bool c, string s){if(!c)throw new Exception(s);}
    private static void Close(double x,double y){if(Math.Abs(x-y)>1e-6)throw new Exception($"{x:G17}!={y:G17}");}
    private static En15316Part410SourcedValue P(double x)=>new(x,"PRODUCT:6G3-fixture");
    private static En15316Part410FrozenWindContract Wind(string id="wind-1",string bus="bus-a") => W.Freeze(new(
        "system-1",id,bus,id+"-owner",id+"-station",
        En15316Part410TurbineCategory.XS,En15316Part410PowerRoute.Clauses5_5To5_8Simplified,
        En15316Part410EvidenceKind.ProductDeclaration,"ZONE_MANAGER:6G3/fixture",
        "STANDARD:EN15316-4-10:2017/ANNEX_A/PROJECT",
        P(15),P(4),P(18),P(4),P(16),P(2),P(.14),P(.2),P(5000),
        Array.Empty<En15316Part410ProductPowerClass>(),Array.Empty<En15316Part410AuxiliaryDevice>()));
    private static WindElectricalCandidate Candidate(H5050ScenarioKind state,string id="wind-1",string bus="bus-a")
    {
        var frozen=Wind(id,bus);
        var weather=Enumerable.Range(1,12).Select(m=>new En15316Part410MonthlyWindReceipt(
            id,id+"-station",state.ToString()+"-2026",$"2026-{m:00}",
            En15316Part410WindDataOrigin.SiteMeasurement,6,10,1.225,
            DateTime.DaysInMonth(2026,m),"MEASUREMENT:6G3/"+state)).ToArray();
        return new(state,frozen,new(id,bus,id+"-owner",new[]{"pv-1","chp-1"},"LEDGER:physical-bus"),weather,"SOURCE:6G3");
    }
    private static MonthlyValues<EnergyKWh> M(double v)=>new(Enumerable.Repeat(v,12));
    private static H5050ScenarioResult Scenario(H5050ScenarioKind kind,double demand=1200,double pv=250,double chp=350)
    {
        var allocation=new H5050OnSiteElectricityAllocationResult(M(demand),M(chp),M(pv),M(pv+chp),
            M(Math.Min(demand,pv+chp)),M(Math.Max(0,pv+chp-demand)),null,null,false,"H5056/16","TEST:baseline");
        return new(kind,M(100),M(0),M(10),M(100),M(1400),M(1500),M(1000),M(500),M(250),
            200,6,84,90,60,30,15,0,H5050EnergyCarrierLedger.Empty,true,"NATIONAL:fixture")
        {OnSiteElectricityAllocation=allocation};
    }
    private static ElectricalBusEvidence Evidence(H5050ScenarioKind scenario,
        IReadOnlyList<MeterMonth>? meters=null)=>new(scenario,"bus-a",new[]{"pv-1"},new[]{"chp-1"},meters,"LEDGER:physical-6g3");
    private static (H5050ScenarioResult S,ElectricalBusEvidence E,WindElectricalCandidate C) Setup()
    {
        var state=H5050ScenarioKind.RealSiteClimate;
        return (Scenario(state),Evidence(state),Candidate(state));
    }
    private static ElectricalBusEvidence WithMeter(H5050ScenarioResult s,ElectricalBusEvidence e,WindElectricalCandidate c)
    {
        var unmetered=Bus.Calculate(s,e,new[]{c});
        return e with {BoundaryMeterMonths=unmetered.Months.Select(x=>new MeterMonth(x.YearMonth,
            e.ElectricalBusId,x.MinimumPossibleGridImportKilowattHours,x.MinimumPossibleExportKilowattHours,
            "METER:synthetic-fixture-only")).ToArray()};
    }
    private static H5050Result National()
    {
        var kinds=Enum.GetValues<H5050ScenarioKind>();
        return new(BuildingCategory(),200,1,kinds.Select(k=>Scenario(k)).ToArray(),
            Array.Empty<H5050RequirementResult>(),Array.Empty<Diagnostic>(),true,true);
    }
    private static IVANCALC.Eaw.Core.Model.BuildingCategory BuildingCategory() =>
        IVANCALC.Eaw.Core.Model.BuildingCategory.SingleFamilyHouse;

    public static int Main()
    {
        var (s,e,c)=Setup();
        Run("unmetered bounds",()=>{
            var result=Bus.Calculate(s,e,new[]{c});
            Check(result.Months.Count==12&&!result.MeteredPhysicalClosure&&!result.H5050WindLegalCreditAuthorized,"no false claim");
            foreach(var m in result.Months){Close(m.WindGrossKilowattHours+m.PvGrossKilowattHours+m.ChpGrossKilowattHours,m.TotalGenerationKilowattHours);
                Check(m.MeasuredDirectUseKilowattHours is null&&m.MinimumPossibleGridImportKilowattHours>=0,"unknown time coincidence");}
        });
        Run("metered balance",()=>{
            var result=Bus.Calculate(s,WithMeter(s,e,c),new[]{c});
            Check(result.MeteredPhysicalClosure&&!result.H5050WindLegalCreditAuthorized,"physical not national");
            foreach(var m in result.Months){Close(m.TotalGenerationKilowattHours+m.MeasuredGridImportKilowattHours!.Value,
                m.DemandKilowattHours+m.MeasuredExportKilowattHours!.Value);Close(m.MeasuredDirectUseKilowattHours!.Value,
                Math.Min(m.TotalGenerationKilowattHours,m.DemandKilowattHours));}
        });
        Run("national unchanged",()=>{
            var national=National();
            var input=new[]{Candidate(H5050ScenarioKind.RealReferenceClimate),Candidate(H5050ScenarioKind.RealSiteClimate)};
            var proof=new[]{Evidence(H5050ScenarioKind.RealReferenceClimate),Evidence(H5050ScenarioKind.RealSiteClimate)};
            var newResult=Bus.Apply(national,input,proof);
            Check(!newResult.SourceSurfaceClosed&&!newResult.H5050_2NumericallyAccepted&&
                newResult.Diagnostics.Any(d=>d.Code=="EAW-EN410-6G3-NATIONAL-WIND-HOLD"),"normative fail-closed");
            for(var i=0;i<national.Scenarios.Count;i++){
                Close(national.Scenarios[i].FinalEnergyDemand.AnnualSum,newResult.Scenarios[i].FinalEnergyDemand.AnnualSum);
                Close(national.Scenarios[i].PrimaryEnergyDemand.AnnualSum,newResult.Scenarios[i].PrimaryEnergyDemand.AnnualSum);
                Close(national.Scenarios[i].CarbonDioxideEquivalentKilograms.AnnualSum,newResult.Scenarios[i].CarbonDioxideEquivalentKilograms.AnnualSum);
            }
            Check(newResult.Scenarios.Count(x=>x.UnifiedWindPvChpPhysicalBus is not null)==2,"two physical climates");
            Check(newResult.Scenarios.Count(x=>!x.IsComplete)==2,"real states only failclosed");
            Check(newResult.Scenarios.Count(x=>x.UnifiedWindPvChpPhysicalBus is null)==4,"reference states unchanged");
        });
        Run("no evidence unchanged",()=>{var n=National();Check(ReferenceEquals(n,Bus.Apply(n,Array.Empty<WindElectricalCandidate>(),Array.Empty<ElectricalBusEvidence>())),"legacy unchanged");});
        Reject("missing PV source ownership",()=>Bus.Calculate(s,e with {PvDeviceIds=Array.Empty<string>()},new[]{c}));
        Reject("missing CHP source ownership",()=>Bus.Calculate(s,e with {ChpDeviceIds=Array.Empty<string>()},new[]{c}));
        Reject("duplicate device id",()=>Bus.Calculate(s,e with {ChpDeviceIds=new[]{"pv-1"}},new[]{c}));
        Reject("wrong bus",()=>Bus.Calculate(s,e with {ElectricalBusId="bus-b"},new[]{c}));
        Reject("wrong scenario",()=>Bus.Calculate(s,e with {Scenario=H5050ScenarioKind.RealReferenceClimate},new[]{c}));
        Reject("missing candidate",()=>Bus.Calculate(s,e,Array.Empty<WindElectricalCandidate>()));
        Reject("duplicate turbine",()=>Bus.Calculate(s,e,new[]{c,c}));
        Reject("foreign device in binding",()=>Bus.Calculate(s,e,new[]{c with {Binding=c.Binding with{OtherGenerationDeviceIds=new[]{"unknown"}}}}));
        Reject("roster incomplete",()=>Bus.Calculate(s,e,new[]{c with {Binding=c.Binding with{OtherGenerationDeviceIds=new[]{"pv-1"}}}}));
        Reject("different weather month",()=>Bus.Calculate(s,e,new[]{c with {Weather=c.Weather.Select((x,i)=>i==5?x with {YearMonth="2025-06"}:x).ToArray()}}));
        Reject("missing climate",()=>Bus.Calculate(s,e,new[]{c with {Weather=c.Weather.Select((x,i)=>i==5?x with {ClimateScenarioId="OTHER"}:x).ToArray()}}));
        Reject("meter incomplete",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Take(11).ToArray()},new[]{c}));
        Reject("meter different bus",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Select((x,i)=>i==3?x with {BusId="WRONG"}:x).ToArray()},new[]{c}));
        Reject("meter off balance",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Select((x,i)=>i==3?x with {GridImportKilowattHours=x.GridImportKilowattHours+100}:x).ToArray()},new[]{c}));
        Reject("meter doubled",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Select((x,i)=>i==3?x with {YearMonth="2026-02"}:x).ToArray()},new[]{c}));
        Reject("meter negative",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Select((x,i)=>i==3?x with {GridExportKilowattHours=-1}:x).ToArray()},new[]{c}));
        Reject("meter lacking evidence",()=>Bus.Calculate(s,e with {BoundaryMeterMonths=WithMeter(s,e,c).BoundaryMeterMonths!.Select((x,i)=>i==3?x with {MeterEvidence="none"}:x).ToArray()},new[]{c}));
        Reject("one climate in national",()=>Bus.Apply(National(),new[]{c},new[]{e}));
        Reject("reference benchmark wind forbidden",()=>Bus.Apply(National(),new[]{c with {Scenario=H5050ScenarioKind.AllowableReferenceClimate}},new[]{e}));
        Reject("missing paired reference climate",()=>Bus.Apply(National(),new[]{c,Candidate(H5050ScenarioKind.RealReferenceClimate)},new[]{e,e with{Scenario=H5050ScenarioKind.RealSiteClimate}}));
        Reject("site/reference turbine static change",()=>{
            var windRef=Candidate(H5050ScenarioKind.RealReferenceClimate);
            var changed=windRef with {FrozenTurbine=W.Freeze(windRef.FrozenTurbine.Authoring with {HubHeightMetres=P(20)})};
            Bus.Apply(National(),new[]{c,changed},new[]{e,Evidence(H5050ScenarioKind.RealReferenceClimate)});
        });
        Reject("site/reference bus topology change",()=>Bus.Apply(National(),
            new[]{c,Candidate(H5050ScenarioKind.RealReferenceClimate)},
            new[]{e,Evidence(H5050ScenarioKind.RealReferenceClimate) with {ElectricalBusId="DIFFERENT"}}));
        Reject("battery state needs storage accounting",()=>{
            var batteryScenario=s with{Ledger=s.Ledger with{PhotovoltaicElectricalStoragePresent=true}};
            Bus.Calculate(batteryScenario,e,new[]{c});
        });
        Reject("unmetered generator auxiliaries",()=>{
            var fa=c.FrozenTurbine.Authoring with {AuxiliaryDevices=new[]{new En15316Part410AuxiliaryDevice(
                "turbine-fan",En15316Part410AuxiliaryOwner.TurbineGeneration,"LEDGER:turbine-fan")}};
            Bus.Calculate(s,e,new[]{c with{FrozenTurbine=W.Freeze(fa)}});
        });
        Run("two wind generators one physical bus",()=>{
            var other=Candidate(H5050ScenarioKind.RealSiteClimate,"wind-2");
            var first=c with{Binding=c.Binding with{OtherGenerationDeviceIds=new[]{"pv-1","chp-1","wind-2"}}};
            var second=other with{Binding=other.Binding with{OtherGenerationDeviceIds=new[]{"pv-1","chp-1","wind-1"}}};
            var result=Bus.Calculate(s,e,new[]{first,second});
            Check(result.TurbineIds.Count==2,"two unique turbines");
            var alone=Bus.Calculate(s,e,new[]{c});
            for(var i=0;i<12;i++)Close(result.Months[i].WindGrossKilowattHours,2*alone.Months[i].WindGrossKilowattHours);
        });
        Console.WriteLine($"Stage 6G.3 Unified Electrical Bus: {passed} PASS, {failed} FAIL");
        return failed==0?0:1;
    }
}
