using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

// Diagnostic only. H5050 §7.2.1/2/3 states the heating period is independent of systems.
// This experiment removes only the recoverable DHW gain from the calendar selector;
// it does NOT change Eq61 gains or Eq60–63 fH, nor the production orchestrator.
internal static class Ref6jHeatingPeriodAudit
{
    public static bool Enabled => Environment.GetEnvironmentVariable("REF6J_BASE_DAYS") == "1";
    public static double BaseUsefulHeating(H5056HeatingPeriodMonthResult m) => BaseUsefulHeating(m.HeatTransferHeatingKilowattHours,m.BaseHeatGainsHeatingKilowattHours,m.NumericalParameterHeating ?? throw new InvalidOperationException("REF6J missing a"));
    public static double BaseUsefulHeating(double l,double g,double a)
    {
        if(!double.IsFinite(l)||!double.IsFinite(g)||!double.IsFinite(a)||a<=0||Math.Abs(l)<=1e-12)
            throw new InvalidOperationException("REF6J invalid independent calendar inputs");
        double gamma=g/l;
        if(gamma>2 || (gamma<=0 && g>0)) return 0;
        double eta=gamma<=0?1:H5050EquationKernel.UtilizationFactor(gamma,a);
        double q=l-eta*g;
        if(q < -1e-9) throw new InvalidOperationException("REF6J negative Eq27 candidate; signed boundary unresolved");
        return Math.Max(0,q);
    }
    public static void RunTests()
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS,"+name);n++;}
        void Reject(Action a,string name){try{a();}catch(InvalidOperationException){Check(true,name);return;}throw new Exception(name);}
        Check(BaseUsefulHeating(100,0,3)==100,"zero gains");
        Check(BaseUsefulHeating(100,201,3)==0,"gamma > 2");
        Check(BaseUsefulHeating(100,200,3)>0,"gamma = 2 not vetoed");
        Check(Math.Abs(BaseUsefulHeating(100,100,3)-25)<1e-12,"gamma = 1");
        Check(BaseUsefulHeating(-100,10,3)==0,"negative loss positive gains");
        Check(BaseUsefulHeating(100,-10,3)==110,"negative gains");
        Reject(()=>BaseUsefulHeating(0,10,3),"zero denominator fails closed");
        Reject(()=>BaseUsefulHeating(100,10,0),"invalid a fails closed");
        Reject(()=>BaseUsefulHeating(double.NaN,10,3),"nonfinite input fails closed");
        Reject(()=>BaseUsefulHeating(-100,-10,3),"negative useful candidate fails closed");
        Console.WriteLine($"PASS,{n} REF6J contract checks");
    }
    public static H5056HeatingPeriodResult Select(H5056HeatingPeriodResult p)
    {
        if(!Enabled) return p;
        if(!p.ExecutableHeatingPeriodClosed) throw new InvalidOperationException("REF6J incomplete period");
        return p with { Zones=p.Zones.Select(z=>z with {
            Months=z.Months.Select(m=>{
                double q=BaseUsefulHeating(m); bool active=q>1e-12;
                return m with {HeatingDays=active?m.CalendarDays:0, UsefulHeatingProxyPositive=active,
                    UsefulHeatingDemandForMonthStateKilowattHours=q,
                    UsefulHeatingDemandBranch="REF6J equipment-independent Eq18–27 candidate (DHW removed only)",
                    CrossStandardHeatingMonthContradiction=active!=(m.HeatingFraction>1e-12)};
            }).ToArray(), MappingState="REF6J_BASE_DAYS_DIAGNOSTIC_ONLY",SourceNote="Eq59 calendar candidate; Eq60–63 fraction preserved; no statutory admission"}).ToArray()};
    }
}
