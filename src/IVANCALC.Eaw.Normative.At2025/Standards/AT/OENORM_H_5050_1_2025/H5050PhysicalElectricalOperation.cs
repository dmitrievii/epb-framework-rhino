namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Technology-independent physical electricity balance. No national PV credit,
/// tariff, export priority, inferred chronology or reference battery is defined here.</summary>
public static class H5050PhysicalElectricalOperation
{
    public readonly record struct DirectBalance(double Direct,double Deficit,double Surplus);
    public static DirectBalance Split(double demand,double generation)
    {
        if(!Nonnegative(demand)||!Nonnegative(generation))throw new ArgumentOutOfRangeException(nameof(demand),"Finite nonnegative physical energy required.");
        var direct=Math.Min(generation,demand);
        return new(direct,Math.Max(0,demand-direct),Math.Max(0,generation-direct));
    }
    public sealed record Storage(double Capacity,double MaximumCharge,double MaximumDischarge,double ChargeEfficiency,double DischargeEfficiency);
    public readonly record struct Interval(double Direct,double Charge,double Discharge,double Loss,double ClosingSoc,double Import,double Export);

    /// <summary>Demand-first, surplus-only charging for one chronologically resolved interval.
    /// Power limits have already been converted to interval energy. Never apply this to monthly totals
    /// as a substitute for the missing battery trajectory.</summary>
    public static Interval Dispatch(double demand,double generation,double openingSoc,Storage? battery)
    {
        var split=Split(demand,generation);
        const double tolerance=1e-6;
        if(!double.IsFinite(openingSoc)||openingSoc < -tolerance||
            (battery is null?openingSoc!=0:!Nonnegative(battery.Capacity)||battery.Capacity<=0||
            openingSoc>battery.Capacity+tolerance||!Nonnegative(battery.MaximumCharge)||!Nonnegative(battery.MaximumDischarge)||
            !double.IsFinite(battery.ChargeEfficiency)||battery.ChargeEfficiency<=0||battery.ChargeEfficiency>1||
            !double.IsFinite(battery.DischargeEfficiency)||battery.DischargeEfficiency<=0||battery.DischargeEfficiency>1))
            throw new InvalidOperationException("Invalid electrical storage operating point.");
        var soc=openingSoc;
        var charge=battery is null?0:Math.Min(Math.Min(split.Surplus,battery.MaximumCharge),Math.Max(0,(battery.Capacity-soc)/battery.ChargeEfficiency));
        var loss=battery is null?0:charge*(1-battery.ChargeEfficiency);
        soc+=battery is null?0:charge*battery.ChargeEfficiency;
        var discharge=battery is null?0:Math.Min(Math.Min(split.Deficit,battery.MaximumDischarge),soc*battery.DischargeEfficiency);
        if(battery is not null){soc-=discharge/battery.DischargeEfficiency;loss+=discharge*(1/battery.DischargeEfficiency-1);}
        if(Math.Abs(soc)<1e-10)soc=0;
        var import=Math.Max(0,split.Deficit-discharge);
        var export=Math.Max(0,split.Surplus-charge);
        bool Near(double a,double b)=>Math.Abs(a-b)<=tolerance*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
        if(new[]{charge,discharge,loss,import,export}.Any(x=>!Nonnegative(x))||soc < -tolerance||
            (battery is not null&&soc>battery.Capacity+tolerance)||charge>1e-9&&discharge>1e-9||
            !Near(generation+import+discharge,demand+export+charge)||!Near(openingSoc+charge,soc+discharge+loss))
            throw new InvalidOperationException("Electrical storage interval balance does not close.");
        return new(split.Direct,charge,discharge,loss,soc,import,export);
    }
    private static bool Nonnegative(double x)=>double.IsFinite(x)&&x>=0;
}
