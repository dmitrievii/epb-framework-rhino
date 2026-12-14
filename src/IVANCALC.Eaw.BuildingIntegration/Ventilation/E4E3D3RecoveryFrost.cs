namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Opt-in lumped exhaust equilibrium and isolated ice store. Explicit equipment
/// coefficients, not a normative or geometrically resolved exchanger correlation.
/// Enthalpy reference: liquid water at 0 C. Ice sensible heat and fusion included.
/// </summary>
public static class E4E3D3RecoveryFrost
{
    public sealed record Model(double DegradationPerKg,double DefrostTriggerKg,double MaximumIceKg,double ElectricDefrostKw,string Evidence);
    public sealed record Inventory(double Kg,double EnthalpyKwh,bool DefrostPending);
    public sealed record Plan(double EffectiveEfficiency,bool Bypassed,bool Defrost,Inventory Before);
    public sealed record Receipt(Inventory Before,Inventory After,double EffectiveEfficiency,bool Bypassed,bool Defrost,double DepositedKg,double DepositedEnthalpyKwh,double MeltwaterKg,double DefrostElectricKwh);
    public sealed record Result(double C,double X,En16798Part51SharedAhu.RecoveryDrain? Drain,Receipt Frost);
    public static Inventory Empty {get;}=new(0,0,false);
    public const double FusionKwhKg=333.55/3600;
    public static double IceEnthalpy(double c)=>(2.10*c-333.55)/3600;
    private static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException("HOLD: predictive recovery frost: "+reason);}
    public static void Validate(Model m)
    {
        Require(double.IsFinite(m.DegradationPerKg)&&m.DegradationPerKg>=0&&double.IsFinite(m.DefrostTriggerKg)&&m.DefrostTriggerKg>0&&double.IsFinite(m.MaximumIceKg)&&m.MaximumIceKg>=m.DefrostTriggerKg&&double.IsFinite(m.ElectricDefrostKw)&&m.ElectricDefrostKw>0&&!string.IsNullOrWhiteSpace(m.Evidence)&&(m.Evidence.StartsWith("MODEL:",StringComparison.Ordinal)||m.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal)||m.Evidence.StartsWith("PRODUCT:",StringComparison.Ordinal)),"invalid equipment coefficients/provenance");
    }
    public static double SaturationOverIce(double c,double p)
    {
        Require(c>=-20&&c<=0&&p>=30000&&p<=115000,"ice saturation domain");
        var e=611.21*Math.Exp((23.036-c/333.7)*c/(279.82+c));
        return .62198*e/(p-e);
    }
    public static Plan Prepare(Model m,Inventory before,double efficiency,double outdoorC,bool bypass)
    {
        Validate(m);
        Require(double.IsFinite(before.Kg)&&before.Kg>=0&&before.Kg<=m.MaximumIceKg&&double.IsFinite(before.EnthalpyKwh)&&before.EnthalpyKwh>=before.Kg*IceEnthalpy(-20)-1e-12&&before.EnthalpyKwh<=-before.Kg*FusionKwhKg+1e-12&&(!before.DefrostPending||before.Kg>0)&&double.IsFinite(efficiency)&&efficiency>=0&&efficiency<=1&&double.IsFinite(outdoorC),"invalid prior ice state");
        var defrost=before.Kg>0&&(before.DefrostPending||before.Kg>=m.DefrostTriggerKg||outdoorC>=0);
        return new(bypass||defrost?0:efficiency/(1+m.DegradationPerKg*before.Kg),bypass||defrost,defrost,before);
    }
    public static Result Execute(Model m,Plan plan,double cp,double mo,double me,double outdoorC,double outdoorX,double recoveredC,double recoveredX,double returnC,double returnX,double p,double hours)
    {
        Require(cp>0&&double.IsFinite(cp)&&mo>=0&&double.IsFinite(mo)&&me>0&&double.IsFinite(me)&&hours>0&&double.IsFinite(hours),"invalid flow or duration");
        var x=returnX-mo/me*(recoveredX-outdoorX);
        var h=En16798Part51SharedAhu.MoistEnthalpy(cp,returnC,returnX)-mo/me*(En16798Part51SharedAhu.MoistEnthalpy(cp,recoveredC,recoveredX)-En16798Part51SharedAhu.MoistEnthalpy(cp,outdoorC,outdoorX));
        var t=En16798Part51SharedAhu.TemperatureFromEnthalpy(cp,h,x);
        Require(double.IsFinite(x)&&x>=0&&double.IsFinite(t)&&t>=-20&&t<=50,"exhaust domain");
        double sat(double c)=>c<0?SaturationOverIce(c,p):En16798Part51ClosedLoop.SaturationHumidityRatio(c,p);
        double liquid(double c)=>En16798Part51SharedAhu.LiquidEnthalpy(c);
        double air(double c,double v)=>En16798Part51SharedAhu.MoistEnthalpy(cp,c,v);
        double deposit=0,depositH=0,melt=0,electric=0;En16798Part51SharedAhu.RecoveryDrain? drain=null;
        var before=plan.Before;
        if(plan.Bypassed)
        {
            Require(t>=0&&x<=sat(t)+1e-8,"bypass requires nonfreezing unsaturated exhaust");
            if(plan.Defrost)
            {
                // Ideal isolated electric heating of a proportional portion of the ice inventory to liquid at 0 C.
                // Remaining ice retains its specific enthalpy. No free thaw or air heating.
                electric=Math.Min(-before.EnthalpyKwh,m.ElectricDefrostKw*hours);
                melt=electric>=-before.EnthalpyKwh?before.Kg:before.Kg*electric/-before.EnthalpyKwh;
            }
        }
        else if(x>sat(t)+1e-8)
        {
            double Balance(double c,bool ice){var v=Math.Min(x,ice?SaturationOverIce(c,p):sat(c));return air(c,v)+(x-v)*(ice?IceEnthalpy(c):liquid(c))-h;}
            double Solve(double lo,double hi,bool ice){Require(Balance(lo,ice)<=0&&Balance(hi,ice)>=0,"phase equilibrium outside correlation domain");for(int k=0;k<80;k++){var mid=(lo+hi)/2;if(mid==lo||mid==hi)break;if(Balance(mid,ice)>0)hi=mid;else lo=mid;}return (lo+hi)/2;}
            if(Balance(0,false)<=0){t=Solve(0,50,false);var v=Math.Min(x,sat(t));var kg=me*(x-v);drain=new(kg,kg*liquid(t),t);x=v;}
            else if(Balance(0,true)>=0){t=Solve(-20,0,true);var v=Math.Min(x,SaturationOverIce(t,p));deposit=me*(x-v);depositH=deposit*IceEnthalpy(t);x=v;}
            else
            {
                // Isothermal mixed ice/liquid at melting point, using liquid saturation pressure.
                t=0;var v=Math.Min(x,sat(0));var kg=me*(x-v);deposit=(me*air(0,v)-me*h)/FusionKwhKg;
                Require(deposit>=0&&deposit<=kg,"mixed phase equilibrium outside inventory");
                depositH=-deposit*FusionKwhKg;drain=new(kg-deposit,0,0);x=v;
            }
        }
        var afterKg=before.Kg+deposit-melt;var afterH=before.EnthalpyKwh+depositH+electric;
        if(melt==before.Kg&&before.Kg>0&&plan.Defrost){afterKg=0;afterH=0;}
        Require(afterKg>=0&&afterKg<=m.MaximumIceKg&&Math.Abs(me*h+electric-me*air(t,x)-(drain?.EnthalpyKwh??0)-(afterH-before.EnthalpyKwh))<=1e-7,"ice capacity or exchanger enthalpy closure");
        var initialVapor=returnX-mo/me*(recoveredX-outdoorX);
        Require(Math.Abs(me*(initialVapor-x)-(drain?.CondensateKg??0)-melt-(afterKg-before.Kg))<=1e-7,"exchanger water closure");
        return new(t,x,drain,new(before,new(afterKg,afterH,plan.Defrost&&afterKg>0),plan.EffectiveEfficiency,plan.Bypassed,plan.Defrost,deposit,depositH,melt,electric));
    }
}
