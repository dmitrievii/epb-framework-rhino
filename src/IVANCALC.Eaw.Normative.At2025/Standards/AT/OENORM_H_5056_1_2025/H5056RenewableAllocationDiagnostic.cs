using IVANCALC.Epb.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Opt-in monthly equation diagnostics; no physical posting or statutory admission.</summary>
public static class H5056RenewableAllocationDiagnostic
{
    public enum Collector { Simple, Selective, Vacuum }
    public enum SolarService { HeatingOnly, DhwOnly, DhwFirst, HeatingFirst }
    public enum SolarBuilding { SmallOrDecentralizedRow, LargeOrCentralizedRow }
    public enum SolarTank { Mixed, Stratified }
    public enum LegalUsage { TwentyFourHour, Daytime }
    public enum PvMounting { Integrated, RoofMounted, Ventilated }
    public enum IrradiationBasis { UnshadedPlane, AlreadyShadedPlane }
    public sealed record SolarPlant(string CollectorId, string StorageId, string Evidence,
        Collector Type, double ApertureM2, double ConnectedLitres, SolarService Service,
        SolarBuilding Building, SolarTank Tank, double? SiteHwbKWhM2, double? CharacteristicLengthM,
        int StorageDesignCoveragePercent);
    public sealed record SolarMonth(int Month, bool InHeatingPeriod, double PlaneKWhM2, double Horizon,
        IrradiationBasis Basis, double HeatingNeed, double DhwNeed, double PipeLossKWh);
    public sealed record SolarReceipt(int Month, double AreaM2, double Efficiency, double Gross,
        double ControlLoss, double RequestedPipeLoss, double AppliedPipeLoss, double Net,
        double Heating, double Dhw, double Unused, double CapCurtailment);
    public sealed record SolarYear(IReadOnlyList<SolarReceipt> Months, double? HeatingPeriodCap,
        double CapScale, bool MonthlyCapAllocationSourceClosed, string Status);
    public sealed record PvArray(string DeviceId, string Evidence, double PeakSolG, double PeakKomp,
        double PeakOpt, PvMounting Mounting, double PlaneKWhM2, double Horizon, IrradiationBasis Basis);
    public sealed record PvReceipt(string DeviceId, double GrossSolG, double GrossKomp, double GrossOpt)
    { public double Gross => GrossSolG + GrossKomp + GrossOpt; }
    public sealed record PvLegalReceipt(double Demand, double Coverable, double CompensationNet,
        double TotalNet, double DemandAfterCompensation, double DemandAfterTotal, double LegalExport);
    private static void Require(bool condition, string code)
    { if (!condition) throw new InvalidOperationException("E5D4C4-" + code); }
    private static bool Named(string? s) => !string.IsNullOrWhiteSpace(s);
    private static bool Nonnegative(double x) => double.IsFinite(x) && x >= 0;
    private static bool Fraction(double x) => Nonnegative(x) && x <= 1;
    private static double Factor(double h, IrradiationBasis basis)
    {
        Require(Fraction(h) && Enum.IsDefined(basis), "IRRADIATION");
        Require(basis != IrradiationBasis.AlreadyShadedPlane || h == 1, "DOUBLE_SHADING");
        return h;
    }
    public static double StorageLitresPerM2(Collector type, int designCoveragePercent)
    {
        Require(Enum.IsDefined(type) && designCoveragePercent is 20 or 30 or 40 or 50,"TABLE46");
        return (type switch { Collector.Simple => 40, Collector.Selective => 50, _ => 70 }) + designCoveragePercent - 20;
    }
    public static double? HeatingPeriodCapFraction(SolarPlant p)
    {
        Require(Enum.IsDefined(p.Service) && Enum.IsDefined(p.Building) && Enum.IsDefined(p.Tank),"PLANT_ENUM");
        if (p.Service is SolarService.DhwOnly or SolarService.HeatingOnly) return null;
        bool small = p.Building == SolarBuilding.SmallOrDecentralizedRow;
        if (p.Tank == SolarTank.Mixed) return small ? .20 : .05;
        Require(p.SiteHwbKWhM2 is double h && Nonnegative(h) && p.CharacteristicLengthM is double l && double.IsFinite(l) && l > 0,"STRATIFIED_EVIDENCE");
        double limit = small ? 33*(1+2/p.CharacteristicLengthM!.Value) : 17*(1+2.5/p.CharacteristicLengthM!.Value);
        Require(p.SiteHwbKWhM2!.Value <= limit,"STRATIFIED_HWB_LIMIT");
        return small ? .50 : .30;
    }
    public static SolarYear Solar(SolarPlant p, IReadOnlyList<SolarMonth> months)
    {
        Require(Named(p.CollectorId) && Named(p.StorageId) && p.CollectorId != p.StorageId && Named(p.Evidence),"SOLAR_OWNERSHIP");
        Require(Nonnegative(p.ApertureM2) && Nonnegative(p.ConnectedLitres),"SOLAR_SIZE");
        Require(months.Count == 12 && months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)),"CALENDAR");
        double litres = StorageLitresPerM2(p.Type,p.StorageDesignCoveragePercent);
        var capFraction = HeatingPeriodCapFraction(p);
        var (eta0,a1) = p.Type switch { Collector.Simple => (.80,4.1), Collector.Selective => (.80,3.5), _ => (.77,1.9) };
        var rows = new List<SolarReceipt>();
        foreach(var m in months)
        {
            Require(new[]{m.PlaneKWhM2,m.HeatingNeed,m.DhwNeed,m.PipeLossKWh}.All(Nonnegative),"SOLAR_INPUT");
            Require(m.InHeatingPeriod || m.HeatingNeed == 0,"HEATING_PERIOD");
            double area = m.InHeatingPeriod && capFraction.HasValue ? p.ApertureM2 : Math.Min(p.ApertureM2,p.ConnectedLitres/litres);
            double x = H5056RenewableSpecialRoutes.MonthlySolarOperatingPointX[m.Month-1];
            double eta = eta0-a1*x;
            double gross = En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorGrossKWh(area,m.PlaneKWhM2,Factor(m.Horizon,m.Basis),eta0,a1,x);
            double net = En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorNetToStorageKWh(gross,.95,m.PipeLossKWh);
            double heatingNeed = p.Service==SolarService.DhwOnly ? 0 : m.HeatingNeed;
            double dhwNeed = p.Service==SolarService.HeatingOnly ? 0 : m.DhwNeed;
            var allocation = p.Service==SolarService.HeatingFirst ? H5056NormativeEquationKernel.Eq167To172AllocateSolarYield(net,heatingNeed,dhwNeed) : H5056NormativeEquationKernel.Eq161To166AllocateSolarYield(net,dhwNeed,heatingNeed);
            Require(double.IsFinite(gross) && double.IsFinite(net),"SOLAR_OVERFLOW");
            rows.Add(new(m.Month,area,eta,gross,.05*gross,m.PipeLossKWh,Math.Min(.95*gross,m.PipeLossKWh),net,allocation.SolarHeating,allocation.SolarDhw,Math.Max(0,net-allocation.SolarHeating-allocation.SolarDhw),0));
        }
        double? cap = capFraction * months.Where(x=>x.InHeatingPeriod).Sum(x=>x.HeatingNeed+x.DhwNeed);
        double allocated = rows.Where(x=>months[x.Month-1].InHeatingPeriod).Sum(x=>x.Heating+x.Dhw);
        Require(double.IsFinite(allocated) && (!cap.HasValue || double.IsFinite(cap.Value)),"ANNUAL_OVERFLOW");
        double scale = cap.HasValue && allocated>cap.Value ? cap.Value/allocated : 1;
        // Explicit proportional curtailment candidate; §10.1 specifies only the aggregate limit.
        if(scale<1) for(int i=0;i<12;i++) if(months[i].InHeatingPeriod)
        { var r=rows[i]; double cut=(r.Heating+r.Dhw)*(1-scale); rows[i]=r with { Heating=r.Heating*scale,Dhw=r.Dhw*scale,CapCurtailment=cut }; }
        return new(rows,cap,scale,scale==1,scale<1 ? "HOLD_CAP_ALLOCATION_POLICY_PROPORTIONAL" : "EQUATION_DIAGNOSTIC_ONLY");
    }
    public static IReadOnlyList<PvReceipt> Pv(IReadOnlyList<PvArray> arrays)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        return arrays.Select(a=>{
            Require(Named(a.DeviceId) && Named(a.Evidence) && ids.Add(a.DeviceId),"PV_OWNERSHIP");
            Require(Enum.IsDefined(a.Mounting) && new[]{a.PeakSolG,a.PeakKomp,a.PeakOpt,a.PlaneKWhM2}.All(Nonnegative),"PV_INPUT");
            double pr=a.Mounting switch { PvMounting.Integrated=>.76,PvMounting.RoofMounted=>.80,_=>.82 };
            double plane=a.PlaneKWhM2*Factor(a.Horizon,a.Basis);
            double Yield(double peak)=>En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(plane,peak,pr,1);
            var r=new PvReceipt(a.DeviceId,Yield(a.PeakSolG),Yield(a.PeakKomp),Yield(a.PeakOpt));
            Require(double.IsFinite(r.Gross),"PV_OVERFLOW"); return r;
        }).ToArray();
    }
    /// <summary>OIB RL6:2025 §4.9.4. Explicit use-profile classification and storage presence;
    /// caller must establish applicable jurisdiction, site and legal pathway.</summary>
    public static double MaximumCoverage(LegalUsage usage, bool batteryPresent)
    {
        Require(Enum.IsDefined(usage),"LEGAL_USAGE");
        return usage == LegalUsage.TwentyFourHour ? (batteryPresent ? .70 : .60) : (batteryPresent ? .80 : .70);
    }
    /// <summary>H5056 §12 only: alternative assessment paths, NOT additive credits or physical imports.</summary>
    public static PvLegalReceipt Legal(double eligibleDemand, double grossSolG, double grossKomp, double grossOpt, double xmax)
    {
        Require(new[]{eligibleDemand,grossSolG,grossKomp,grossOpt}.All(Nonnegative) && Fraction(xmax),"LEGAL_INPUT");
        double gross=grossSolG+grossKomp+grossOpt; Require(double.IsFinite(gross),"PV_OVERFLOW");
        double cap=eligibleDemand*xmax, komp=Math.Min(grossKomp,cap), net=Math.Min(gross,cap);
        return new(eligibleDemand,cap,komp,net,eligibleDemand-komp,eligibleDemand-net,.8*Math.Max(0,gross-net));
    }
}
