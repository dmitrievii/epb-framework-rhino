using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage;
using IVANCALC.Eaw.Grasshopper.Runtime.Emission;
using Boiler=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerPhysicalRuntime;
using HP=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime;
using Tank=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;
using Draw=IVANCALC.Eaw.Grasshopper.Runtime.DhwDrawResolutionRuntime;
using Aux=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime;

static class Program
{
    static int checks;
    static void Pass(bool ok,string name) {if(!ok)throw new Exception("WP23 R4D FAILED: "+name);checks++;}
    static void Bits(double a,double b,string name)=>Pass(BitConverter.DoubleToInt64Bits(a)==BitConverter.DoubleToInt64Bits(b),name);
    static void SameError(Action old,Action next,string name) {
        string? Error(Action act) {try{act();return null;}catch(Exception ex){return ex.GetType().FullName+":"+ex.Message;}}
        var a=Error(old);var b=Error(next);Pass(a!=null&&a==b,name);
    }
    static void Main()
    {
        // Old static class and nested DTO/enum AssemblyQualifiedName are unchanged.
        foreach(var cls in new[]{typeof(Boiler),typeof(HP),typeof(Tank),typeof(Draw),typeof(Aux)})
            Pass(cls.IsAbstract&&cls.IsSealed&&cls.Namespace=="IVANCALC.Eaw.Grasshopper.Runtime","legacy type " + cls.Name);
        foreach(var (type,parent) in new (Type,Type)[]{
          (typeof(Boiler.Hour),typeof(Boiler)),(typeof(Boiler.Plant),typeof(Boiler)),(typeof(Boiler.Result),typeof(Boiler)),
          (typeof(HP.PointResult),typeof(HP)),(typeof(HP.VerifiedBin),typeof(HP)),(typeof(HP.SeriesResult),typeof(HP)),
          (typeof(HP.PlantResult),typeof(HP)),(typeof(HP.Result),typeof(HP)),
          (typeof(Tank.Model),typeof(Tank)),(typeof(Tank.SourceType),typeof(Tank)),(typeof(Tank.ServiceType),typeof(Tank)),
          (typeof(Tank.Definition),typeof(Tank)),(typeof(Tank.State),typeof(Tank)),(typeof(Tank.Source),typeof(Tank)),
          (typeof(Tank.Demand),typeof(Tank)),(typeof(Tank.Request),typeof(Tank)),(typeof(Tank.SourceResult),typeof(Tank)),
          (typeof(Tank.DemandResult),typeof(Tank)),(typeof(Tank.StepResult),typeof(Tank)),
          (typeof(Draw.Resolution),typeof(Draw)),
          (typeof(Aux.FrozenAuxiliary),typeof(Aux)),(typeof(Aux.AuxiliaryMonth),typeof(Aux)),(typeof(Aux.AuxiliarySystemResult),typeof(Aux))})
             Pass(type.DeclaringType==parent,"nested DTO: "+type.Name);
        // Explicit old/new method surfaces, including optional arguments and return types.
        foreach(var (oldType,newType) in new []{
          (typeof(Boiler),typeof(En15316BoilerPhysicalCalculator)),
          (typeof(HP),typeof(En15316HeatPumpPerformanceCalculator)),
          (typeof(Tank),typeof(En15316ThermalStorageModel)),
          (typeof(Draw),typeof(HourlyDomesticHotWaterDrawResolver)),
          (typeof(Aux),typeof(En15316EmissionAuxiliaryEnergyModel))}) {
             foreach(var m in oldType.GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.DeclaredOnly)) {
                 var sig=m.GetParameters().Select(p=>p.ParameterType).ToArray();
                 var migrated=newType.GetMethod(m.Name,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static,null,sig,null);
                 Pass(migrated!=null&&m.ReturnType==migrated.ReturnType,"API signature "+oldType.Name+"."+m.Name);
                 Pass(m.GetParameters().Select(p=>p.IsOptional).SequenceEqual(migrated!.GetParameters().Select(p=>p.IsOptional)),"optional params "+m.Name);
             }
        }
        Pass(Boiler.Boundary==En15316BoilerPhysicalCalculator.Boundary,"boiler boundary");
        Pass(HP.Boundary==En15316HeatPumpPerformanceCalculator.Boundary,"HP boundary");
        Pass(Draw.DistributeNormativeDailyEnergy(0,Enumerable.Repeat(1d,24).ToArray(),1,.00116,40).All(x=>x==0),"zero draw");
        foreach(var load in new[]{0d,.05,.3,.6,.98,1d})
            Bits(Boiler.InterpolatedPower(load,.3,.1,.25,.8),En15316BoilerPhysicalCalculator.InterpolatedPower(load,.3,.1,.25,.8),"boiler power parity");
        SameError(()=>Boiler.InterpolatedPower(1.1,.3,.1,.25,.8),()=>En15316BoilerPhysicalCalculator.InterpolatedPower(1.1,.3,.1,.25,.8),"boiler limit");
        foreach(var (h,o) in new[]{(24d,6d),(12d,12d),(0d,0d)})
            Bits(HP.PhysicalEffectiveBinHours(h,o),En15316HeatPumpPerformanceCalculator.PhysicalEffectiveBinHours(h,o),"effective bin hours");
        var oldWeights=HP.PhysicalWeightsFromCumulativeDegreeHours(new[]{0d,2d,3d},"CLIMATE:test");
        var newWeights=En15316HeatPumpPerformanceCalculator.PhysicalWeightsFromCumulativeDegreeHours(new[]{0d,2d,3d},"CLIMATE:test");
        Pass(oldWeights.Count==newWeights.Count,"bin weights size");
        for(var i=0;i<oldWeights.Count;i++)Bits(oldWeights[i],newWeights[i],"bin weights parity");
        SameError(()=>HP.PhysicalEffectiveBinHours(4,5),()=>En15316HeatPumpPerformanceCalculator.PhysicalEffectiveBinHours(4,5),"bin bounds");
        // Annex 15316-5 Method B physical state ledger and failure propagation.
        var def=new Tank.Definition("TANK-A",Tank.Model.HomogeneousB,500,1,.00116,1,1,1,20,55,80,new[]{500d},"SOURCE:TEST");
        var state=new Tank.State(new[]{55d});
        var request=new Tank.Request(1,Array.Empty<Tank.Source>(),Array.Empty<Tank.Demand>(),true,.25,0);
        var oldStep=Tank.Step(def,state,request);var newStep=En15316ThermalStorageModel.Step(def,state,request);
        Bits(oldStep.EndState.TemperaturesC[0],newStep.EndState.TemperaturesC[0],"tank end temperature");
        Bits(oldStep.StandbyLossKwh,newStep.StandbyLossKwh,"tank standby loss");
        Bits(oldStep.DeltaStoredKwh,newStep.DeltaStoredKwh,"tank delta stored");
        Bits(oldStep.EnergyResidualKwh,newStep.EnergyResidualKwh,"tank residual");
        Pass(Math.Abs(oldStep.EnergyResidualKwh)<1e-8,"tank closure");
        Bits(Tank.StoredEnergy(def,state),En15316ThermalStorageModel.StoredEnergy(def,state),"tank energy");
        Bits(Tank.InitializeAtSetPoint(def).TemperaturesC[0],En15316ThermalStorageModel.InitializeAtSetPoint(def).TemperaturesC[0],"tank initialize");
        SameError(()=>Tank.Step(def,state,request with{DurationHours=-1}),()=>En15316ThermalStorageModel.Step(def,state,request with{DurationHours=-1}),"tank invalid duration");
        // Source-exact hourly draw and auxiliary parsing, including explicit failures.
        var weights=Enumerable.Range(1,24).Select(x=>(double)x).ToArray();
        var v1=Draw.DistributeNormativeDailyEnergy(4,weights,1,.00116,40);
        var v2=HourlyDomesticHotWaterDrawResolver.DistributeNormativeDailyEnergy(4,weights,1,.00116,40);
        for(var i=0;i<24;i++)Bits(v1[i],v2[i],"draw hour parity");
        var hours=Enumerable.Range(1,48).Select(x=>(x-1)%24+1).ToArray();
        var expansionOld=Draw.ExpandAuthoredLitres(weights,hours);
        var expansionNew=HourlyDomesticHotWaterDrawResolver.ExpandAuthoredLitres(weights,hours);
        for(var i=0;i<48;i++)Bits(expansionOld[i],expansionNew[i],"calendar profile parity");
        SameError(()=>Draw.ExpandAuthoredLitres(new[]{1d,2d},hours),()=>HourlyDomesticHotWaterDrawResolver.ExpandAuthoredLitres(new[]{1d,2d},hours),"draw wrong length");
        var parsedOld=Aux.Parse("basis=B13;category=fan_coil_unit;equipment_boundary=EMISSION_ONLY");
        var parsedNew=En15316EmissionAuxiliaryEnergyModel.Parse("basis=B13;category=fan_coil_unit;equipment_boundary=EMISSION_ONLY");
        Pass(parsedOld.OrderBy(p=>p.Key).SequenceEqual(parsedNew.OrderBy(p=>p.Key)),"aux source parse parity");
        SameError(()=>Aux.Parse("bad"),()=>En15316EmissionAuxiliaryEnergyModel.Parse("bad"),"invalid aux parse");
        Console.WriteLine($"WP23 R4D COMPATIBILITY: {checks}/{checks} PASS");
    }
}
