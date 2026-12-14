using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace Repair6ProjectionTests;

public static class ProjectionChecks
{
    public static int Run()
    {
        var n=0;
        void Check(bool ok,string test){n++;if(!ok)throw new Exception("REPAIR6 PROJECTION FAIL: "+test);Console.WriteLine("PASS R6 "+test);}
        var hp=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
            8,false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
            new H5056SystemOverrides(),true,"H5056");
        var fw=new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,
            12,false,"FW",null,null,"GRID",null,null,null,null,null,
            new H5056SystemOverrides(),true,"H5056");
        var bivalent=new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump,H5056EnergyCarrier.Mixed,8,
            false,"PLANT",null,null,null,null,null,"Parallel",-2,null,
            new H5056SystemOverrides(),true,"TEST",hp,fw);
        var plant=UniversalGenerationRuntime.Resolve(bivalent);
        static EpbThermalBalanceHourlyResult Hourly(params double[] loads)=> new(
            loads,Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(20d,loads.Length).ToArray(),
            Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(0d,loads.Length).ToArray(),1,2);
        static EpbThermalBalanceZoneResult Zone(string id,double h,EpbThermalBalanceHourlyResult hourly)=>new(
            id,Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?h:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),
            h,0,Hourly:hourly);
        var zone1=Zone("zoneA",3,Hourly(99000,3000,-1000));
        var zone2=Zone("zoneB",5,Hourly(99000,4000,1000));
        var thermal=new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"2h","ISO52016",
            new[]{zone1,zone2},8,0,Array.Empty<string>(),Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
        thermal.Validate();
        var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),
            new HourlyGenerationProductionRuntime.WeatherStep(1,-7),
            new HourlyGenerationProductionRuntime.WeatherStep(1,7)};
        var run=HourlyGenerationProductionRuntime.ProjectSystem("S1",plant,new[]{"zoneA","zoneB"},thermal,weather,35);
        Check(run.Hours.Count==2,"only annual hours, not warmup hours, dispatched");
        Check(Math.Abs(run.IdealHeatingNeedKilowattHours-8)<1e-8,"per-zone ideal loads aggregated on native hourly axis");
        Check(Math.Abs(run.DeliveredHeatingKilowattHours+run.UnmetHeatingKilowattHours-8)<1e-8,"plant demand is strictly conservative");
        Check(run.Hours[0].ByGenerator[1].HeatingHeatKilowattHours>0,"district serves cold shortfall");
        Check(run.Hours[1].ByGenerator[1].HeatingHeatKilowattHours==0,"backup off above bivalence");
        Check(!run.IsThermallyCoupled,"zone temperatures do not misleadingly claim coupling");
        var emission=new EawHeatEmissionData(new[]{new ZoneId("zoneA"),new ZoneId("zoneB")},"Underfloor","Control",35,28,
            Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST");
        var sys=new EawHeatingSystemData(new[]{new ZoneId("zoneA"),new ZoneId("zoneB")},emission,
            null,null,bivalent,null,Array.Empty<H5056HeatingDhwDefinition>(),default,true,"TEST")
            {ResolvedGenerationPlant=plant};
        var systems=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=sys}}};
        var proj=HourlyGenerationProductionRuntime.Execute(systems,thermal,weather);
        Check(proj.Status=="GeneratorOnly"&&proj.Plants.Count==1,"Calculate-facing production attachment executes");
        Check(Math.Abs(proj.GeneratorHeatingKilowattHours-run.DeliveredHeatingKilowattHours)<1e-8,"production totals match pure executor");
        Check(proj.Boundary.Contains("not included in AT H5050",StringComparison.Ordinal),"normative monthly result boundary remains separate");
        var unset=systems with {Heating=new[]{new EawHeatingSystem{Data=sys with {Emission=emission with {DesignSupplyTemperatureCelsius=null}}}}};
        var unavailable=HourlyGenerationProductionRuntime.Execute(unset,thermal,weather);
        Check(unavailable.Status=="NotExecutable"&&unavailable.Plants.Count==0,"missing static sink blocks without 35 C fabrication");
        var duplicate=systems with {Heating=new[]{new EawHeatingSystem{Data=sys},new EawHeatingSystem{Data=sys}}};
        var partial=HourlyGenerationProductionRuntime.Execute(duplicate,thermal,weather);
        Check(partial.Status=="PartialGeneratorOnly"&&partial.Plants.Count==1,"double ownership never doubles delivered heat");
        var missingPlant=systems with {Heating=new[]{new EawHeatingSystem{Data=sys with {ResolvedGenerationPlant=null}}}};
        Check(HourlyGenerationProductionRuntime.Execute(missingPlant,thermal,weather).Status=="NotExecutable",
            "production never late-materializes a missing Zone Manager generator");
        return n;
    }
}
