using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Primitives;

internal static class Program
{
    private static int passed,failed;
    private static void Yes(bool success,string message)
    { if(success)passed++;else{failed++;Console.Error.WriteLine("FAIL "+message);} }
    private static void Fail(Action action,string message)
    { try{action();failed++;Console.Error.WriteLine("FAIL unexpected acceptance "+message);}
      catch(InvalidOperationException){passed++;} }
    private static bool Close(double a,double b)=>Math.Abs(a-b)<1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static MonthlyValues<EnergyKWh> Month(IReadOnlyList<double> d)=>new(d);
    private static EpbThermalBalanceResult Iso(int year,double watts=5000,int active=24,int initialization=2)
    {
        int hours=DateTime.IsLeapYear(year)?8784:8760, length=hours+initialization;
        var signed=Enumerable.Range(0,length).Select(i=>i>=initialization&&i<initialization+active?watts:0d).ToArray();
        var monthly=Enumerable.Range(1,12).Select(m=>{
            var q=Enumerable.Range(0,hours).Where(h=>new DateTime(year,1,1).AddHours(h).Month==m)
                .Sum(h=>Math.Max(0,signed[initialization+h])/1000);
            return new EpbThermalBalanceMonthResult(m,q,0,null,null,null,null,null,null,null,null,null,null);
        }).ToArray();
        var qannual=monthly.Sum(m=>m.HeatingNeedKilowattHours);
        var hourly=new EpbThermalBalanceHourlyResult(signed,Enumerable.Repeat(20d,length).ToArray(),
            Enumerable.Repeat(20d,length).ToArray(),Enumerable.Repeat(20d,length).ToArray(),
            new double[length],initialization,hours);
        var zone=new EpbThermalBalanceZoneResult("ROOM_1",monthly,qannual,0,Hourly:hourly);
        return new("ISO52016_NATIVE",EpbThermalBalanceMethod.Hourly,"HOURLY","EN ISO 52016-1 source solver",
            new[]{zone},qannual,0,Array.Empty<string>(),Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
    }
    private static En15316Part48FrozenHeaterContract Freeze(string id="HEATER_1",string room="ROOM_1",bool shared=false)
    {
        var product=new En15316Part48ProductRating(10,9,90,null,10,11,"MANUFACTURER:TEST","FUEL:TEST");
        var a=new En15316Part48HeaterAuthoring("SYSTEM_SET",id,room,"GAS_1",
            En15316Part48HeaterFamily.AirHeating,En15316Part48PowerControl.OnOff,
            En15316Part48EvidenceBasis.ManufacturerDeclared,En15316Part48FuelHeatingValueBasis.Net,
            shared?En15316Part48AirMoverOwner.SharedVentilation:En15316Part48AirMoverOwner.LocalGenerator,
            shared?"AHU_1":null,"ZONE_MANAGER:TEST","NATIONAL:TEST",product,
            Array.Empty<En15316Part48StaticParameter>(),Array.Empty<En15316Part48DedicatedRoomTransfer>(),
            new[]{new En15316Part48AuxiliaryDevice(id+"_FAN",shared?En15316Part48AuxiliaryOwner.Ventilation:En15316Part48AuxiliaryOwner.Generator,"TEST:OWNER")},null);
        return En15316Part48FrozenValidator.Freeze(a);
    }
    private static En48OnOffInput Input(double required) => new(required,10,required==0?0:1,
        10,20,20,0,0,0,0,0,0,90,0,0,0,0,0,20);
    private static En48HourlyDeviceSchedule Schedule(En15316Part48FrozenHeaterContract frozen,int year,
        string scenario="SITE",double load=5,int active=24)
    {
        int total=DateTime.IsLeapYear(year)?8784:8760;
        var hours=Enumerable.Range(0,total).Select(h=>new En48HourlyOperatingStep(Input(h<active?load:0),null,null,
            "CONTROL:"+scenario+":"+h,"OPERATING:EXPLICIT:"+scenario+":"+h)).ToArray();
        return new(frozen,scenario,year,hours,"ZONE_MANAGER:TEST");
    }
    private static H5050NativeEn48HeatingCandidate Candidate(En48NativeHourlyGenerationLedger ledger)
      => new(ledger.ClimateScenarioId=="SITE"?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate,
           "SYSTEM_SET","HEATER_1","ROOM_1",H5050EnergyCarrier.GaseousFossil,ledger,
           Month(ledger.MonthlyDirectRoomHeatKwh),Month(ledger.MonthlyFuelInputKwh),
           Month(ledger.MonthlyGeneratorAuxElectricityKwh),"ZONE_MANAGER:TEST");

    private static void MainTests()
    {
        var f=Freeze();var iso=Iso(2025);var schedule=Schedule(f,2025);
        var empty=new H5050EnergyCarrierLedger(Array.Empty<H5050MonthlyEnergyFlow>());
        var result=En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule});
        Yes(result.Hours.Count==8760,"8760 real-hour generator outputs");
        Yes(Close(result.MonthlyIsoHeatingKwh.Sum(),120),"exclude 2 ISO initialization samples");
        Yes(Close(result.AnnualRoomHeatKwh,120),"room heat physics");
        Yes(result.AnnualFuelKwh>120,"net fuel exceeds delivered room heat");
        Yes(Close(result.AnnualUnmetRoomHeatKwh,0),"full 24-hour delivery");
        Yes(result.Hours.Skip(24).All(h=>h.ActualDirectRoomHeatKwh==0),"zero-operation policy");
        Yes(result.MonthlyIsoHeatingKwh.Skip(1).All(x=>x==0),"calendar aggregation");
        Yes(result.Hours.All(x=>x.Iso52016SourceReceipt.StartsWith("ISO52016:",StringComparison.Ordinal)),"per-hour signed source receipt");
        Yes(result.SourceBoundary==En15316Part48NativeHourlyCoupling.EvidenceBoundary,"no duplicate ledger ownership");
        Yes(result.MonthlyWaterHeatAvailableKwh.All(x=>x==0),"direct air heater not hydronic");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_2","SYSTEM_SET","SITE",2025,new[]{schedule}),"cross-room dispatch");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","REFERENCE",2025,new[]{schedule}),"scenario separation");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2024,new[]{schedule}),"leap calendar identity");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule with{FrozenZoneManagerSnapshotId="OTHER"}}),"frozen snapshot");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule with{Hours=schedule.Hours.Take(8000).ToArray()}}),"incomplete year");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule,schedule}),"device cannot be counted twice");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule with{
            Hours=schedule.Hours.Select((h,i)=>i==0?h with{OnOff=Input(4)}:h).ToArray()}}),"one hour request cannot be changed downstream");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule with{
            Hours=schedule.Hours.Select((h,i)=>i==0?h with{Modulating=new En48ModulatingInput("modulating",5,10,5,1,0,0,20,20,0,0,0,0,0,0,100,100,0,0,0,0,0,0,0,20)}:h).ToArray()}}),"two method inputs forbidden");
        Fail(()=>En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{schedule with{
            Hours=schedule.Hours.Select((h,i)=>i==0?h with{OnOff=Input(5) with{FullLoadThermalInputKw=12}}:h).ToArray()}}),"no late static resolution");
        var second=Freeze("HEATER_2");
        var half=Schedule(f,2025,load:2.5);var half2=Schedule(second,2025,load:2.5);
        var multi=En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","SITE",2025,new[]{half,half2});
        Yes(multi.Hours.Count==2*8760,"two devices have separate hourly identities");
        Yes(Close(multi.AnnualRoomHeatKwh,120),"multiple devices conserve room heat");
        Yes(multi.Hours.Where(x=>x.HourOfYear==0).All(x=>Close(x.AllocatedRoomHeatingKwh,2.5)),"§5.3 rating based load shares");
        Yes(Close(multi.AnnualUnmetRoomHeatKwh,0),"multi-device room delivery");
        var shortfall=En15316Part48NativeHourlyCoupling.Calculate(Iso(2025,watts:15000),"ROOM_1","SYSTEM_SET","SITE",2025,
            new[]{Schedule(f,2025,load:15)});
        Yes(shortfall.AnnualUnmetRoomHeatKwh>0,"capacity shortfall preserved");
        Yes(shortfall.AnnualRoomHeatKwh<shortfall.MonthlyIsoHeatingKwh.Sum(),"capacity cannot create room heat");
        Fail(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{Candidate(shortfall)}),"cannot certify unmet heat");
        var csite=Candidate(result);
        var refResult=En15316Part48NativeHourlyCoupling.Calculate(iso,"ROOM_1","SYSTEM_SET","REFERENCE",2025,
            new[]{Schedule(f,2025,"REFERENCE")});
        var cref=Candidate(refResult);
        H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{csite,cref});
        Yes(true,"site/reference climate pairs accepted after two executions");
        Fail(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{csite}),"single scenario posting forbidden");
        Fail(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{csite,csite}),"duplicate climate posting forbidden");
        Fail(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{csite,cref with{FuelCarrier=H5050EnergyCarrier.SolidBiogenic}}),"fuel mismatch across climates");
        Fail(()=>H5050NativeEn48HeatingCoupling.ValidateClimatePair(new[]{csite with{FuelInput=Month(new double[12])},cref}),"forged monthly fuel input");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(empty,Array.Empty<H5056ZoneHeatingDhwSystemResult>(),
            new[]{csite},H5050ScenarioKind.RealSiteClimate),"no H5056 source row");
        Yes(ReferenceEquals(H5050NativeEn48HeatingCoupling.Apply(empty,Array.Empty<H5056ZoneHeatingDhwSystemResult>(),
            Array.Empty<H5050NativeEn48HeatingCandidate>(),H5050ScenarioKind.RealSiteClimate),empty),"absent opt-in preserves original ledger");
        var nationalLedger=new H5056MonthlySystemLedger(
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            csite.FuelInput,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            null,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero);
        var currentMonth=csite.GeneratorDirectRoomHeat;
        var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("ROOM_1"),H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,
            currentMonth,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,currentMonth,
            currentMonth,nationalLedger,true,true,"TEST:READY") {
              NativeGeneratorIdentity=new H5056NativeGeneratorIdentity("SYSTEM_SET","HEATER_1",new ZoneId("ROOM_1"),
                H5056GeneratorKind.RoomHeater,H5056EnergyCarrier.NaturalGas,true,false,"ZONE_MANAGER:TEST"),
              Readiness=new H5056SourceReadiness(H5056ClosureLevel.EquationChainRecertified,true,"TEST",Array.Empty<string>(),"READY"),
              HeatingGeneration=new H5056HeatingGenerationDiagnostics(default,1,"TEST","A","B","C","D",null,
                currentMonth,MonthlyValues<EnergyKWh>.Zero,Array.Empty<H5056HeatingGenerationMonthDiagnostic>())
            };
        var zero=MonthlyValues<EnergyKWh>.Zero;
        var existingFuel=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,
            csite.FuelInput,"H5056:SOURCE"){
            NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent("H5056/ROOM_1/HEATING_GENERATION",
                "SYSTEM_SET","HEATER_1","ROOM_1",H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,
                csite.FuelInput,"H5056:SOURCE",true,true)}
        };
        var genAux=new H5050NativeAuxiliaryComponent("H5056/ROOM_1/HEATING_GENERATION","GENERATION",zero,"H5056:AUX");
        var otherAux=new H5050NativeAuxiliaryComponent("H5056/ROOM_1/HEATING_EMISSION","EMISSION",Month(Enumerable.Repeat(1d,12).ToArray()),"H5056:EMISSION");
        var otherEnergy=Month(Enumerable.Repeat(1d,12).ToArray());
        var existingAux=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,
            otherEnergy,"H5056:AUX") {NativeAuxiliaryComponents=new[]{genAux,otherAux}};
        var before=new H5050EnergyCarrierLedger(new[]{existingFuel,existingAux});
        var after=H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone},new[]{csite},H5050ScenarioKind.RealSiteClimate);
        Yes(after.Flows.Count==before.Flows.Count,"no new H5050 carrier rows");
        Yes(Close(after.Flows[0].EnergyKilowattHours.AnnualSum,result.AnnualFuelKwh),"fuel row replaced from EN48 full year");
        Yes(Close(after.Flows[1].EnergyKilowattHours.AnnualSum,otherEnergy.AnnualSum),"unowned electricity unchanged");
        Yes(Close(before.Flows[0].EnergyKilowattHours.AnnualSum,csite.FuelInput.AnnualSum),"candidate did not mutate original ledger");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone with{HeatingGeneration=null}},
            new[]{csite},H5050ScenarioKind.RealSiteClimate),"no implied missing generation data");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone with{NativeGeneratorIdentity=null}},
            new[]{csite},H5050ScenarioKind.RealSiteClimate),"no fake generator identity");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone with{
            HeatingGeneration=zone.HeatingGeneration! with{RequiredHeatingEnergy=Month(Enumerable.Repeat(999d,12).ToArray())}}},
            new[]{csite},H5050ScenarioKind.RealSiteClimate),"no independent source energy posting");
        var wrongSource=new H5050EnergyCarrierLedger(new[]{existingFuel with{EnergyKilowattHours=zero},existingAux});
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(wrongSource,new[]{zone},new[]{csite},
            H5050ScenarioKind.RealSiteClimate),"cannot silently change H5050 fuel while H5056 remains old");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone with{
            Ledger=nationalLedger with{GenerationFinalEnergyGaseousHeating=zero}}},new[]{csite},
            H5050ScenarioKind.RealSiteClimate),"different national H5056 fuel requires atomic rebase");
        var noFuel=new H5050EnergyCarrierLedger(new[]{existingAux});
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(noFuel,new[]{zone},new[]{csite},H5050ScenarioKind.RealSiteClimate),"missing H5050 fuel row blocked");
        var noAux=new H5050EnergyCarrierLedger(new[]{existingFuel});
        Yes(H5050NativeEn48HeatingCoupling.Apply(noAux,new[]{zone},new[]{csite},H5050ScenarioKind.RealSiteClimate).Flows.Count==1,
            "zero auxiliary generator may use no separate auxiliary carrier row");
        var badAux=csite with{GeneratorAuxiliaryElectricity=Month(Enumerable.Repeat(2d,12).ToArray())};
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone},new[]{badAux},H5050ScenarioKind.RealSiteClimate),
            "forged auxiliary monthly values rejected");
        Fail(()=>H5050NativeEn48HeatingCoupling.Apply(before,new[]{zone},new[]{csite,csite},H5050ScenarioKind.RealSiteClimate),
            "no double fuel claim");
        var copy=after with{Flows=after.Flows.ToArray()};
        Yes(Close(copy.AnnualImportedKilowattHours,after.AnnualImportedKilowattHours),"H5050 carrier totals remain pure");
        Console.WriteLine($"STAGE6F3: {passed} PASS, {failed} FAIL");
    }
    public static int Main(){try{MainTests();}catch(Exception e){failed++;Console.Error.WriteLine(e);}return failed==0?0:1;}
}
