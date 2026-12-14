namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Separate equation authorities for Annex C and the Part-2 validation example.
/// Neither a temperature nor a runtime receipt certifies the entire plant or authorizes
/// mixing the two source prescriptions. Inputs must be supplied independently of targets.</summary>
public static class H5056TwoPipeEquationAuthority
{
    public const string AnnexCSource = "H 5056-1:2025 Annex C(c), p.103";
    public const string Part2Source = "H 5056-2:2025 section 5.2.17 Eq.(1)-(3), p.41";
    public sealed record RuntimeReceipt(double Fraction, double RuntimeHours, double WeightedSharedLossKWh,
        double DhwIncludingSharedLossKWh, double EquationResidualKWh)
    {
        public bool CalendarAdmissible => double.IsFinite(Fraction) && Fraction >= 0 && Fraction <= 1;
    }
    private static void Nonnegative(double v, string name)
    {
        if (!double.IsFinite(v) || v < 0) throw new ArgumentOutOfRangeException(name);
    }
    /// <summary>Demand-weighted mean of 60 C and monthly heating return, with useful
    /// heating and useful hot-water demand (not generator expenditure) as weights.
    /// No temperature is identified by the equation when both demands are zero.</summary>
    public static double? AnnexCMeanTemperature(double usefulHeating, double usefulDhw, double heatingReturnCelsius)
    {
        Nonnegative(usefulHeating, nameof(usefulHeating)); Nonnegative(usefulDhw, nameof(usefulDhw));
        if (!double.IsFinite(heatingReturnCelsius)) throw new ArgumentOutOfRangeException(nameof(heatingReturnCelsius));
        var total = usefulHeating + usefulDhw;
        if (!double.IsFinite(total)) throw new ArithmeticException("Annex C demand overflow");
        if (total == 0) return null;
        var theta = (usefulHeating * heatingReturnCelsius + usefulDhw * 60) / total;
        if (!double.IsFinite(theta)) throw new ArithmeticException("Annex C temperature overflow");
        return theta;
    }
    /// <summary>Part-2 Eq.(1)-(2) temperature; deliberately not Annex C.</summary>
    public static double Part2Temperature(double dhwPipeCelsius, double heatingCircuitCelsius)
    {
        if (!double.IsFinite(dhwPipeCelsius) || !double.IsFinite(heatingCircuitCelsius)) throw new ArgumentException("Non-finite two-pipe temperature");
        return Math.Max(dhwPipeCelsius, heatingCircuitCelsius);
    }
    /// <summary>Part-2 Eq.(3) implicit fixed point: QTW*=base+r Lfull.
    /// Aggregate power and base demand must use the same physical multiplicity.
    /// No clipping. The caller must adjudicate a fraction outside [0,1].
    /// The choice of base (gross or Eq.38 net) is not inferred here.</summary>
    public static RuntimeReceipt Part2Runtime(double usefulHeating, double dhwWithoutSharedLoss, double fullSharedLoss,
        double combinedPower, double calendarHours)
    {
        Nonnegative(usefulHeating,nameof(usefulHeating)); Nonnegative(dhwWithoutSharedLoss,nameof(dhwWithoutSharedLoss));
        Nonnegative(fullSharedLoss,nameof(fullSharedLoss)); Nonnegative(combinedPower,nameof(combinedPower)); Nonnegative(calendarHours,nameof(calendarHours));
        var capacity = combinedPower * calendarHours;
        var denominator = capacity - fullSharedLoss;
        if (!double.IsFinite(denominator) || denominator <= 0) throw new InvalidOperationException("EAW-H5056-TWOPIPE-EQ3: non-positive or non-finite fixed-point denominator.");
        var fraction = (usefulHeating + dhwWithoutSharedLoss) / denominator;
        var loss = fullSharedLoss * fraction;
        var dhw = dhwWithoutSharedLoss + loss;
        var runtime = fraction * calendarHours;
        var residual = fraction * capacity - usefulHeating - dhw;
        if (new[]{fraction,loss,dhw,runtime,residual}.Any(v=>!double.IsFinite(v))) throw new ArithmeticException("Two-pipe runtime overflow");
        return new(fraction,runtime,loss,dhw,residual);
    }
    public static RuntimeReceipt RequirePhysicalCalendar(RuntimeReceipt receipt)
    {
        if (!receipt.CalendarAdmissible) throw new InvalidOperationException("EAW-H5056-TWOPIPE-EQ3-CALENDAR: Eq.(3) exceeds the physical calendar; clipping prohibited for an authoritative receipt.");
        return receipt;
    }
    /// <summary>Separate the literal Part 2 gross load in Eq.(3) from the net Eq.(38)
    /// service boundary and the thermal-only Eq.(21) gains. Not a whole-system admission.</summary>
    public sealed record GrossServiceReceipt(RuntimeReceipt Runtime, double UsefulHeatingKWh,
        double UsefulDhwKWh, double EmissionKWh, double BranchKWh, double StorageKWh,
        double ConditionedStorageKWh, double FullConditionedSharedKWh, double FullUnconditionedSharedKWh,
        double DistributionAuxiliaryKWh, double ExchangerAuxiliaryKWh, double GrossDhwWithoutSharedKWh,
        double ConditionedSharedKWh, double UnconditionedSharedKWh, double RecoverableDhwKWh,
        double DhwAfterAuxiliaryCreditKWh, double CombinedPowerKw, double CalendarHours)
    {
        public bool StatutoryAdmission => false;
        /// <summary>Annex D scales extensive terms and installed capacity together;
        /// runtime and temperature are intensive. Never aggregate only one side of Eq.3.</summary>
        public GrossServiceReceipt Scale(double n)
        {
            if(!double.IsFinite(n) || n<=0) throw new ArgumentOutOfRangeException(nameof(n));
            double S(double x) { var v=x*n; return double.IsFinite(v)?v:throw new ArithmeticException("Two-pipe aggregation overflow"); }
            return this with {
                Runtime=Runtime with { WeightedSharedLossKWh=S(Runtime.WeightedSharedLossKWh),
                    DhwIncludingSharedLossKWh=S(Runtime.DhwIncludingSharedLossKWh), EquationResidualKWh=S(Runtime.EquationResidualKWh) },
                UsefulHeatingKWh=S(UsefulHeatingKWh), UsefulDhwKWh=S(UsefulDhwKWh), EmissionKWh=S(EmissionKWh),
                BranchKWh=S(BranchKWh), StorageKWh=S(StorageKWh), ConditionedStorageKWh=S(ConditionedStorageKWh),
                FullConditionedSharedKWh=S(FullConditionedSharedKWh), FullUnconditionedSharedKWh=S(FullUnconditionedSharedKWh),
                DistributionAuxiliaryKWh=S(DistributionAuxiliaryKWh), ExchangerAuxiliaryKWh=S(ExchangerAuxiliaryKWh),
                GrossDhwWithoutSharedKWh=S(GrossDhwWithoutSharedKWh), ConditionedSharedKWh=S(ConditionedSharedKWh),
                UnconditionedSharedKWh=S(UnconditionedSharedKWh), RecoverableDhwKWh=S(RecoverableDhwKWh),
                DhwAfterAuxiliaryCreditKWh=S(DhwAfterAuxiliaryCreditKWh), CombinedPowerKw=S(CombinedPowerKw)
            };
        }
    }

    public static GrossServiceReceipt Part2GrossServiceBalance(double usefulHeating, double usefulDhw,
        double emission, double branch, double storage, double conditionedStorage,
        double fullConditionedShared, double fullUnconditionedShared, double distributionAuxiliary,
        double exchangerAuxiliary, double combinedPower, double calendarHours)
    {
        foreach (var v in new[]{usefulHeating,usefulDhw,emission,branch,storage,conditionedStorage,
            fullConditionedShared,fullUnconditionedShared,distributionAuxiliary,exchangerAuxiliary})
            Nonnegative(v, "two-pipe service boundary");
        if(conditionedStorage>storage) throw new ArgumentException("Conditioned storage loss exceeds total loss.");
        var gross = usefulDhw+emission+branch+storage;
        var r = RequirePhysicalCalendar(Part2Runtime(usefulHeating,gross,
            fullConditionedShared+fullUnconditionedShared,combinedPower,calendarHours));
        var c=fullConditionedShared*r.Fraction;
        var u=fullUnconditionedShared*r.Fraction;
        var recoverable=H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(emission,c+branch,conditionedStorage,0);
        var net=H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(usefulDhw,emission,c+u+branch,storage,0,0,
            distributionAuxiliary,exchangerAuxiliary);
        if(new[]{c,u,recoverable,net}.Any(x=>!double.IsFinite(x))) throw new ArithmeticException("Two-pipe boundary overflow.");
        return new(r,usefulHeating,usefulDhw,emission,branch,storage,conditionedStorage,fullConditionedShared,
            fullUnconditionedShared,distributionAuxiliary,exchangerAuxiliary,gross,c,u,recoverable,net,combinedPower,calendarHours);
    }
}
