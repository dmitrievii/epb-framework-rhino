using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage;
using Water=IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime;
using HX=IVANCALC.Eaw.Grasshopper.Runtime.FiniteHeatExchangerRuntime;
using Tank=IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime;

static class Program
{
    static int checks;
    static void Check(bool predicate,string name) {if(!predicate)throw new Exception("WP23-E-FAIL: "+name);checks++;}
    static void Bits(double a,double b,string name)=>Check(BitConverter.DoubleToInt64Bits(a)==BitConverter.DoubleToInt64Bits(b),name);
    static void Same<T>(T a,T b,string name)=>Check(JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b),name);
    static void Error(Action a,Action b,string name)
    {
        static string E(Action f) {try{f();return "NO_ERROR";}catch(Exception ex){return ex.GetType().FullName+": "+ex.Message;}}
        var first=E(a);var second=E(b);
        Check(first!="NO_ERROR"&&first==second,name+" (same failure contract)");
    }
    static void Main()
    {
        var pairs=new[]{(typeof(Water),typeof(HomogeneousWaterStoragePhysicalModel)),
                        (typeof(HX),typeof(FiniteUaHeatExchangerPhysicalModel)),
                        (typeof(Tank),typeof(TankInTankPhysicalModel))};
        foreach(var (oldType,newType) in pairs)
        {
            Check(oldType.IsAbstract&&oldType.IsSealed&&oldType.Namespace=="IVANCALC.Eaw.Grasshopper.Runtime","old class identity "+oldType.Name);
            Check(newType.Namespace=="IVANCALC.Eaw.Grasshopper.Runtime.Storage","canonical namespace "+newType.Name);
            foreach(var method in oldType.GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly))
            {
                var ps=method.GetParameters();
                var migrated=newType.GetMethod(method.Name,BindingFlags.Public|BindingFlags.Static,null,ps.Select(p=>p.ParameterType).ToArray(),null);
                Check(migrated!=null&&migrated.ReturnType==method.ReturnType,"method signature "+oldType.Name+"."+method.Name);
                Check(ps.Select(p=>p.IsOptional).SequenceEqual(migrated!.GetParameters().Select(p=>p.IsOptional)),"optional parameters "+method.Name);
            }
        }
        foreach(var (t,parent) in new (Type,Type)[]{
            (typeof(Water.Definition),typeof(Water)),(typeof(Water.State),typeof(Water)),
            (typeof(Water.Request),typeof(Water)),(typeof(Water.StepResult),typeof(Water)),
            (typeof(HX.Definition),typeof(HX)),(typeof(HX.Evaluation),typeof(HX)),
            (typeof(Tank.InnerTank),typeof(Tank)),(typeof(Tank.Definition),typeof(Tank)),
            (typeof(Tank.State),typeof(Tank)),(typeof(Tank.Request),typeof(Tank)),
            (typeof(Tank.StepResult),typeof(Tank))})
            Check(t.DeclaringType==parent&&t.Assembly==parent.Assembly,"DTO assembly+name "+t.Name);
        Check(Water.Boundary==HomogeneousWaterStoragePhysicalModel.Boundary,"homogeneous boundary");
        Check(Tank.Boundary==TankInTankPhysicalModel.Boundary,"tank-in-tank boundary");

        var w=new Water.Definition(350,1,.00116,2.5,18,20,85,14,15,"AUTHORED");
        foreach(var initial in new[]{21d,35d,55d,80d})
        foreach(var duration in new[]{.125d,.5d,1d,4d})
        {
            var s=new Water.State(initial);
            var q=new Water.Request(duration,3.4,2.1,72,40);
            Same(Water.Step(w,s,q),HomogeneousWaterStoragePhysicalModel.Step(w,s,q),"homogeneous exact hourly ledger");
            Bits(Water.PassiveTemperatureCelsius(w,initial,duration),
                 HomogeneousWaterStoragePhysicalModel.PassiveTemperatureCelsius(w,initial,duration),"exact passive UA");
        }
        Error(()=>Water.Step(w,new Water.State(55),new Water.Request(-1,1,1,72,40)),
              ()=>HomogeneousWaterStoragePhysicalModel.Step(w,new Water.State(55),new Water.Request(-1,1,1,72,40)),"bad time");
        Error(()=>Water.PassiveTemperatureCelsius(w,55,double.NaN),
              ()=>HomogeneousWaterStoragePhysicalModel.PassiveTemperatureCelsius(w,55,double.NaN),"nonfinite passive time");

        foreach(var ratio in new[]{.1d,.5d,1d,2d})
        foreach(var ua in new[]{30d,200d,1500d})
        {
            var h=new HX.Definition(ua,.5,ratio,"EXPLICIT_UA");
            Same(HX.Evaluate(h,2.0,35,65,1),FiniteUaHeatExchangerPhysicalModel.Evaluate(h,2,35,65,1),"HX effectiveness and transfer");
        }
        var badHx=new HX.Definition(0,.5,.5,"INPUT");
        Error(()=>HX.Evaluate(badHx,2,35,60,1),()=>FiniteUaHeatExchangerPhysicalModel.Evaluate(badHx,2,35,60,1),"HX invalid UA");

        var inner=new Tank.InnerTank(180,.998,.001163,130,51,"POTABLE");
        var definition=new Tank.Definition(w,inner,55,68,72,"FROZEN_ZM");
        foreach(var initialOuter in new[]{39d,55d,70d})
        foreach(var initialPotable in new[]{30d,47d,62d})
        {
            var state=new Tank.State(initialOuter,initialPotable);
            Same(Tank.PreCharge(definition,state,1),TankInTankPhysicalModel.PreCharge(definition,state,1),"precharge physical limit");
            foreach(var drawn in new[]{0d,35d,150d})
            {
                var request=new Tank.Request(1,3,2.5,35,drawn,10,45);
                Same(Tank.Step(definition,state,request),TankInTankPhysicalModel.Step(definition,state,request),"tank-in-tank exact ledger");
            }
        }
        Error(()=>Tank.PreCharge(definition,new Tank.State(55,50),0),
              ()=>TankInTankPhysicalModel.PreCharge(definition,new Tank.State(55,50),0),"tank precharge zero time");
        Error(()=>Tank.Step(definition,new Tank.State(55,50),new Tank.Request(1,3,2,35,-1,10,45)),
              ()=>TankInTankPhysicalModel.Step(definition,new Tank.State(55,50),new Tank.Request(1,3,2,35,-1,10,45)),"tank negative draw");
        Console.WriteLine($"WP23 R4E API FREEZE + NUMERICAL PARITY PASS {checks}/{checks}");
    }
}
