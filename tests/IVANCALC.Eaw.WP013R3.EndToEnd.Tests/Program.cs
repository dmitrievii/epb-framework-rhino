using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;
using J = IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using J2 = IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using I = IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using H = IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using G = IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using V = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C = IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;

var assertions=0;
var yearHours = args.Length>1 && int.TryParse(args[1],out var y) ? y : 8760;
if(yearHours is not (8760 or 8784))throw new ArgumentOutOfRangeException(nameof(yearHours));
void Check(bool ok,string message){if(!ok)throw new Exception("WP013R3 FAIL: "+message);assertions++;}
void Near(double value,double expected,double tol,string msg) => Check(double.IsFinite(value)&&Math.Abs(value-expected)<=tol,msg+" "+value+" versus "+expected);
const string ahu="AHU-J-01", ev="MODEL:WP013R3:TWO_ZONE_PHYSICAL";
var zones = new[]{"Z1","Z2"};
var network=new J.FrozenNetwork(ahu,ev,
    new J.Node[]{new("O",J.NodeKind.OutsideReference),new("MIX",J.NodeKind.Duct),new("SUP",J.NodeKind.Duct),
        new("Z1N",J.NodeKind.Zone,"Z1"),new("Z2N",J.NodeKind.Zone,"Z2"),new("RET",J.NodeKind.Duct),new("EXH",J.NodeKind.Duct)},
    new J.Duct[]{new("OA","O","MIX",J.PathKind.OutsideIntake,4000,1,ev),
        new("REC","RET","MIX",J.PathKind.Recirculation,2500,.7,ev),
        new("VAV1","SUP","Z1N",J.PathKind.TerminalVav,6000,1,ev),
        new("VAV2","SUP","Z2N",J.PathKind.TerminalVav,8000,1,ev),
        new("RETURN1","Z1N","RET",J.PathKind.Return,5000,1,ev),
        new("RETURN2","Z2N","RET",J.PathKind.Return,5000,1,ev),
        new("EXHAUST","EXH","O",J.PathKind.Exhaust,3000,1,ev)},
    new J.Fan[]{new("SUPF","MIX","SUP",J.FanMode.FanCurve,500,800,800,.70,.20,1,1400,ev),
        new("EXF","RET","EXH",J.FanMode.FanCurve,300,800,800,.65,.20,1,1400,ev)},
    "OA","REC","SUPF","EXF",ev);
var plant = new G.Plant(ahu,ev,zones,1.2,.000279,.68,500,300,.7,.65,.8,.30,true);
var frozen=new H.FrozenAhu(plant,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,-3,
    H.FrostStrategy.SourceVerified,"MODEL:CONTROL:WP013R3");
var passports=new I.ZonePassport[]{new("Z1",250,1.2,1100,ev),new("Z2",190,1.2,900,ev)};
var exterior = zones.ToDictionary(z=>z,z=>(IReadOnlyList<V.Input>)Enumerable.Range(0,yearHours).Select(step=>
    new V.Input(z,"SITE",step,1.2,293.15,293.15,293.15,1.2,1.2,0,
    new[]{new V.PressurePath("LEAK:"+z,V.PathCategory.Leakage,1,0,100,0.65,ev)},
    Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray());
var demand = new J.Demand("SITE",0,1,400,.80,new Dictionary<string,double>{{"Z1",100},{"Z2",100}},null,ev);
var demands = new Dictionary<string,IReadOnlyList<J.Demand>>{{ahu,Enumerable.Range(0,yearHours).Select(h=>demand with {Hour=h}).ToArray()}};
// Deliberately nonzero legacy zone humidity source, which MUST be replaced by the new dynamic source.
var hourlySources=Enumerable.Range(0,yearHours).Select(hour=>new J2.HourSource("SITE",hour,
    420,20,.004,101325,20,.004,0,0,G.HeatRecoveryControl.Uncontrolled,15,20,
    -5,.002,.004,false,3,0,0,0,
    new[]{new I.ZoneCo2Source("Z1",.03,ev),new I.ZoneCo2Source("Z2",.01,ev)},
    new Dictionary<string,double>{{"Z1",.005},{"Z2",.005}},
    Array.Empty<I.InterzoneTransfer>(),ev)).ToArray();
var physiology=new EpbSiaHumanPhysiology(1.2,1,.5,21,26,0,"MODEL:SIA2024_USER_CODE:OFFICE:MET_CLO");
var profileSettings=new EawIso7730CouplingSettings(
    new Dictionary<string,IReadOnlyList<double>>{{"Z1",Enumerable.Repeat(.03d,yearHours).ToArray()},
        {"Z2",Enumerable.Repeat(.02d,yearHours).ToArray()}},
    new Dictionary<string,string>{{"Z1","MODEL:PLANTS:Z1"},{"Z2","MODEL:PLANTS:Z2"}});

(double t1,double t2,double x1,double x2,double co2,double fan,double recovered,double minClo,double maxClo,int count) Run(int hours, bool occupied, double moistureRecovery, double extraOtherSensibleW=0)
{
    var sourcedYear=hourlySources.Select(s=>s with
    {
        MoistureRecoveryEfficiency=moistureRecovery,
        // Zero-occupancy control scenario also removes independently sourced
        // human CO2 (not a second, simultaneously active person source).
        ZoneCo2Generation=occupied?s.ZoneCo2Generation:new[]{
            new I.ZoneCo2Source("Z1",0,ev),new I.ZoneCo2Source("Z2",0,ev)}
    }).ToArray();
    var j2=new J2(new[]{frozen},passports,new Dictionary<string,double>{{"Z1",.008},{"Z2",.009}},
        new Dictionary<string,IReadOnlyList<J2.HourSource>>{{ahu,sourcedYear}},0,yearHours);
    var bridge=new VentilationHourlyCouplingAdapter(new[]{network},demands,exterior,zones,0,yearHours,j2);
    var temps=new Dictionary<string,double>{{"Z1",22},{"Z2",24}};
    var states=new Dictionary<string,IReadOnlyList<double>?>{{"Z1",null},{"Z2",null}};
    var oldX=new Dictionary<string,double>{{"Z1",.008},{"Z2",.009}};
    double totalFan=0, recovered=0,minClo=double.PositiveInfinity,maxClo=0;
    for(var step=0;step<hours;step++)
    {
        var previousAir=new Dictionary<string,double>(temps);
        var previousHumidity=new Dictionary<string,double>(oldX);
        var paths=bridge.ResolveHour(step,previousAir,1);
        var resulting=new Dictionary<string,double>();
        var executed = new Dictionary<string,C.HourBoundary>();
        var expectedX = new Dictionary<string,double>();
        var vapor = new Dictionary<string,double>();
        var initialCounts=j2.Completed.Count;
        foreach(var zone in zones)
        {
            var supply=bridge.PhysicalSupplyTemperatureC(step,zone)!.Value;
            var receipt=C.SolveHour(paths[zone],previousAir[zone],20,supply);
            executed.Add(zone,receipt);
            var humans=occupied?(zone=="Z1"?3:2):0;
            var oldHuman=zone=="Z1"?200d:120d;
            var b=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{20d},
                new[]{receipt.EquivalentSupplyTemperatureC},new[]{receipt.EquivalentHWattsPerKelvin},
                new[]{300d+extraOtherSensibleW},new[]{20d},new[]{27d},
                new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{0d}}},new[]{1});
            var zoneModel=new Iso52016ZoneInput(zone,60,600000,5,.4,.1,1,1,100000,100000);
            var wall = new Iso52016ElementInput("W-"+zone,Iso52016ElementKind.OpaqueExterior,
                80,2,null,100000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"S");
            var one=new Iso52016HourlySolverInput(zoneModel,new[]{wall},b,0,1,previousAir[zone],
                Iso52016Standard.Source("6.5")) {InitialStateSnapshot=states[zone]};
            var nonHuman=zone=="Z1"?.03d:.02d;
            var (thermal,hum,executedInput)=EawIso7730CoupledHour.Solve(step,zone,one,
                oldHuman,humans,physiology,nonHuman,oldX[zone],bridge.AtmosphericPressurePa(step,zone),
                water=>bridge.PreviewZoneHumidityRatio(step,zone,receipt,water,1),profileSettings);
            Check(thermal.AirTemperatureCelsius.Count==1&&hum.Iterations<=40,"real coupled native solved");
            Check(j2.Completed.Count==initialCounts,"humidity preview MUST NOT commit");
            Near(executedInput.Boundary.InternalHeatGainsWatts[0],300+extraOtherSensibleW-oldHuman,1e-8,"exclusive people replacement");
            minClo=Math.Min(minClo,hum.Human.MeanClothingClo);maxClo=Math.Max(maxClo,hum.Human.MeanClothingClo);
            Near(thermal.MeanRadiantTemperatureCelsius[0],hum.SolverMrtC,1e-12,"existing MRT unchanged");
            Near(hum.Human.ConvectiveGainW+hum.Human.RadiantGainW+hum.Human.LatentHeatW+hum.Human.BodyStorageResidualW,
                hum.Human.MetabolicHeatAfterWorkW,1e-7,"human energy closed");
            Check(hum.Human.WaterVaporKgH>=0,"human vapor nonnegative");
            resulting.Add(zone,thermal.AirTemperatureCelsius[0]);
            states[zone]=thermal.FinalStateSnapshot;
            vapor.Add(zone,nonHuman+hum.Human.WaterVaporKgH);
            expectedX.Add(zone,hum.EndHumidityRatio);
            if(step==0 && zone=="Z1")
                Console.WriteLine($"FIRST {nameof(occupied)}={occupied}: T={hum.AirTemperatureC:F3}; MRT={hum.SolverMrtC:F3}; RH={hum.RelativeHumidityPercent:F2}; water={hum.Human.WaterVaporKgH:F4}; it={hum.Iterations}");
        }
        bridge.ConfirmHour(step,executed,previousAir,1,resulting,vapor);
        Check(j2.Completed.Count==step+1 && bridge.Completed.Count==step+1,"native Stage J commit exactly once");
        foreach(var zone in zones)
        {
            Near(j2.PreviousHumidityRatio[zone],expectedX[zone],1e-10,"native J2 preview equals actual commit");
            oldX[zone]=expectedX[zone];temps[zone]=resulting[zone];
        }
        // Independent analytic control of actual Stage-J2 dry-air water balance.
        // Do not use Stage J2 Preview/Confirm code to derive this expectation.
        foreach(var zone in zones)
        {
            var flow=executed[zone].Airflow.Receipts;
            var mechanical=flow.Where(p=>p.Category==V.PathCategory.MechanicalSupply)
                .Sum(p=>Math.Max(0,p.SignedMassKgH));
            var incoming=flow.Sum(p=>Math.Max(0,p.SignedMassKgH));
            var outgoing=flow.Sum(p=>Math.Max(0,-p.SignedMassKgH));
            var capacity=(zone=="Z1"?250d:190d)*1.2d;
            var supplyX=j2.Completed[step].SupplyByAhu[ahu].SupplyX;
            var source=mechanical*supplyX+(incoming-mechanical)*sourcedYear[step].OutdoorAmbientX+vapor[zone];
            var decay=Math.Exp(-outgoing/capacity);
            var reference = outgoing>1e-12
                ? previousHumidity[zone]*decay+source/outgoing*(1-decay)
                : previousHumidity[zone]+source/capacity;
            Near(j2.PreviousHumidityRatio[zone],reference,2e-10,
                "independently solved water inventory exactly matches committed Stage J2");
        }
        Check(j2.Completed[step].MaximumHumidityResidualKg<1e-8,"Stage J2 full moisture balance conserved");
        Check(j2.Completed[step].MaximumCo2ResidualKg<1e-8,"Stage I CO2 mass balance conserved");
        Near(j2.Completed[step].FanElectricKwh,bridge.Completed[step].FanElectricKwh,1e-10,"unique fan energy");
        totalFan+=bridge.Completed[step].FanElectricKwh;
        recovered+=j2.Completed[step].ThermalByAhu[ahu].RecoveredMoistureKg;
    }
    Near(j2.Completed.Take(hours).Sum(x=>x.FanElectricKwh),totalFan,1e-8,"fan sums once");
    return (temps["Z1"],temps["Z2"],oldX["Z1"],oldX["Z2"],
        j2.PreviousPpm["Z1"],totalFan,recovered,minClo,maxClo,assertions);
}
var longHours=args.Length>0&&int.TryParse(args[0],out var parsed)?parsed:24;
var a=Run(longHours,true,.4);
var b=Run(longHours,false,.4);
Check(a.x1>b.x1,"occupied human vapor raises humidity in zone Z1");
Check(a.x2>b.x2,"occupied human vapor raises humidity in zone Z2");
Check(a.t1!=b.t1 && a.t2!=b.t2,"people gains change thermal zone results");
Check(a.co2>b.co2,"independently sourced occupied CO2 affects causal AHU control and zone CO2 balance");
var c=Run(longHours,true,0);
Check(Math.Abs(a.recovered)>1e-8 && Math.Abs(c.recovered)<1e-9,
    "AHU moisture recovery contributes to physical AHU energy/mass receipt while posthumidifier holds supply humidity");
var warm=Run(48,true,.4,2500d);
Check(warm.minClo < a.minClo - .01,"physical warm-zone test exercises temperature-dependent clothing interpolation");
Console.WriteLine($"WP013-R3 {longHours}-hour 2-zone actual ISO52016+StageJ2+AHU; assertions={assertions}, T={a.t1:F4}/{a.t2:F4}C, x={a.x1:F6}/{a.x2:F6}, fan kWh={a.fan:F5}; PASS");
Console.WriteLine($"CONTROL comparison: human x1={a.x1:F8}, no-human x1={b.x1:F8}, human x2={a.x2:F8}, no-human x2={b.x2:F8}; CO2={a.co2:F2}/{b.co2:F2} ppm");
Console.WriteLine($"AHU recovery: moisture recovered={a.recovered:F5} kg vs bypassed {c.recovered:F5} kg; warm-zone clothing [{warm.minClo:F4},{warm.maxClo:F4}] clo");
