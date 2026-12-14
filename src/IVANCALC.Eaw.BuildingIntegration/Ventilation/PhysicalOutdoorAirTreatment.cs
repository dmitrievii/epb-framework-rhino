using G = IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Source-owned dry earth-to-air heat exchanger with prescribed uniform inner-wall temperature.
/// UA is the effective air-to-wall conductance at the executed operating point, not an H5057 monthly factor.
/// No soil storage, condensation, leakage or additional pressure loss is inferred.</summary>
public static class PhysicalOutdoorAirTreatment
{
    public sealed record GroundInput(double WallC,double UaWattsPerK,string Evidence);
    public sealed record GroundReceipt(double InletC,double OutletC,double HumidityRatio,double DryMassKg,
        double SignedHeatKwh,double WallC,double UaWattsPerK,string Evidence);
    public sealed record NightInput(bool Available,double SupplyM3H,double HeatingCriterionC,double CoolingCriterionC,
        bool VerifiedRecoveryBypass,bool VerifiedGroundBypass,string Evidence);
    private static void Need(bool condition,string why){if(!condition)throw new InvalidOperationException("PHYSICAL-OUTDOOR-AIR HOLD: "+why);}
    private static bool Evidence(string s)=>!string.IsNullOrWhiteSpace(s);
    public static void Validate(GroundInput p)=>Need(double.IsFinite(p.WallC)&&p.WallC>=-20&&p.WallC<=50&&double.IsFinite(p.UaWattsPerK)&&p.UaWattsPerK>0&&Evidence(p.Evidence),"explicit wall temperature, positive UA and source required");
    public static GroundReceipt Ground(GroundInput p,double inletC,double x,double pressure,double massKg,double hours,double dryCp)
    {
        Validate(p);Need(double.IsFinite(inletC)&&double.IsFinite(x)&&x>=0&&double.IsFinite(massKg)&&massKg>=0&&double.IsFinite(hours)&&hours>0&&double.IsFinite(dryCp)&&dryCp>0,"invalid air state");
        Need(x<=En16798Part51ClosedLoop.SaturationHumidityRatio(inletC,pressure)+1e-10,"ambient state supersaturated");
        if(massKg==0)return new(inletC,inletC,x,0,0,p.WallC,p.UaWattsPerK,p.Evidence);
        // Even a dry outlet does not exclude condensation at the colder wall.
        Need(x<=En16798Part51ClosedLoop.SaturationHumidityRatio(Math.Min(inletC,p.WallC),pressure)+1e-10,"ground surface condensation/frost requires a separate model");
        var capacity=massKg*G.MoistCp(dryCp,x);
        var outlet=p.WallC+(inletC-p.WallC)*Math.Exp(-p.UaWattsPerK*hours/(1000*capacity));
        return new(inletC,outlet,x,massKg,capacity*(outlet-inletC),p.WallC,p.UaWattsPerK,p.Evidence);
    }
    public static void Validate(NightInput p)=>Need(double.IsFinite(p.SupplyM3H)&&p.SupplyM3H>0&&double.IsFinite(p.HeatingCriterionC)&&double.IsFinite(p.CoolingCriterionC)&&p.HeatingCriterionC<p.CoolingCriterionC&&p.VerifiedRecoveryBypass&&Evidence(p.Evidence),"explicit night airflow, criteria, verified recovery bypass and source required");
    public static bool NightActive(NightInput p,double previousZoneC,double outdoorC,bool baseOn)
    {
        Validate(p);Need(double.IsFinite(previousZoneC)&&double.IsFinite(outdoorC),"invalid night controller temperature");
        return p.Available&&!baseOn&&EawHourlyVentilationRuntimeController.FreeCoolingEligible(previousZoneC,outdoorC,p.HeatingCriterionC,p.CoolingCriterionC);
    }
}
