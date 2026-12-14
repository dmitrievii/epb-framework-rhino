using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using F=IVANCALC.Eaw.Grasshopper.Runtime.FanCoil;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Fixed-temperature common supply header, independently pumped external branches.
/// Generator reservations include on-cycle pipe gains and pump work. No shared pressure
/// network, primary pump, or dynamic water inventory is implied.</summary>
public static class FanCoilHydronicBinding
{
    public sealed record Branch(string ZoneId,double HeaderSupplyC,HydronicCoil.Declaration Circuit);
    public sealed record CircuitInput(string ZoneId,HydronicCoil.Declaration Circuit);
    public sealed record Header(double SupplyC,IReadOnlyList<CircuitInput> Circuits)
    {
        public Branch Resolve(string zone)=>new(zone,SupplyC,Circuits.Single(c=>c.ZoneId==zone).Circuit);
    }
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("HF2B-HF3-HOLD: "+why);}
    public static double Inlet(F.Definition t,Branch b)
    {
        Require(b.ZoneId==t.ZoneId&&double.IsFinite(b.HeaderSupplyC)&&b.HeaderSupplyC>=0&&b.HeaderSupplyC<=35,"invalid header or owner");
        HydronicCoil.Validate(b.Circuit,t.WaterSide,true);
        var d=b.Circuit.Distribution;
        Require(b.HeaderSupplyC>=d.MinimumGeneratorCelsius&&b.HeaderSupplyC<=d.MaximumGeneratorCelsius,"header outside generator limits");
        // This subset permits only heat gains from external ambient, never passive free cooling.
        Require(d.Supply.Location.ExternalCelsius!.Value>=b.HeaderSupplyC&&d.Return.Location.ExternalCelsius!.Value>=b.HeaderSupplyC,"external ambient below header unsupported");
        return HydronicCoil.HeatingCoilInlet(b.Circuit,t.WaterSide,b.HeaderSupplyC);
    }
    public static F.Definition Bind(F.Definition t,Branch b)
    {
        var inlet=Inlet(t,b);
        var bound=t with{WaterSupplyC=inlet,Hydronic=b};
        F.Validate(bound,new(20,0,101325,0,0,false));return bound;
    }
    static PhysicalDistributionRuntime.Receipt Evaluate(F.Definition t,Branch b,double outlet,double hours)
    {
        var w=t.WaterSide;var rho=b.Circuit.WaterDensityKgM3;
        var r=PhysicalDistributionRuntime.Evaluate(t.TerminalId+":CIRCUIT",b.Circuit.Distribution,true,t.WaterSupplyC,outlet,w.WaterMassFlowKgPerHour/rho,w.WaterSpecificHeatKwhPerKgK*rho,hours);
        Require(Math.Abs(r.GeneratorSupplyCelsius-b.HeaderSupplyC)<1e-8,"common supply header mismatch");return r;
    }
    public static double CoilBudget(F.Definition t,Branch b,double reservedKw)
    {
        Require(double.IsFinite(reservedKw)&&reservedKw>=0&&Math.Abs(Inlet(t,b)-t.WaterSupplyC)<1e-8,"invalid reservation or stale inlet");
        var w=t.WaterSide;var rate=w.WaterMassFlowKgPerHour*w.WaterSpecificHeatKwhPerKgK;
        // The existing exponential return-pipe relation is affine in the coil load at fixed on-flow.
        var slope=Math.Exp(-b.Circuit.Distribution.Return.UaWPerK/1000/rate);
        var probe=Evaluate(t,b,t.WaterSupplyC+1/rate,1);
        var intercept=probe.GeneratorKwh-slope;
        Require(slope>0&&double.IsFinite(intercept)&&intercept>=-1e-10,"negative or invalid hydronic overhead");
        return Math.Max(0,Math.Min(reservedKw,(reservedKw-Math.Max(0,intercept))/slope));
    }
    public static PhysicalDistributionRuntime.Receipt Settle(F.Definition t,Branch b,double peakCoilKw,double returnC,double hours,double reservedKw)
    {
        var r=Evaluate(t,b,returnC,hours);
        Require(Math.Abs(r.TerminalKwh-peakCoilKw*hours)<1e-8&&r.GeneratorKwh<=reservedKw*hours+1e-8&&Math.Abs(r.ResidualKwh(true))<1e-8,"accepted water energy or peak budget mismatch");
        return r;
    }
}
