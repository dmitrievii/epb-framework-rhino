namespace IVANCALC.Eaw.Orchestration;

/// <summary>Validation-only NWG hypothesis discriminator. No fitted rating or published HEB is an input.</summary>
public static class H5050NwgReferenceBoundaryDiagnostic
{
    public enum RatingBasis { Reference, ActualHygienicVentilation, ReferenceVolumeOfficeAirChange, PhysicalVolumeResidentialAirChange, GrossFloorAreaDhwNegativeControl }
    public enum GainBasis { Inherited, ReferenceLightingUsageDays, ReferenceLightingCalendarDays, ReferenceLightingNetArea, ReferenceLightingNetAreaCalendarDays, ReferenceLightingNetAreaEqualMonths, ReferenceLightingUseHours, ReferenceLightingEqualMonthBase, ReferenceLightingFullBenchmark }
    public sealed record Hypothesis(RatingBasis Sizing,GainBasis Gains);
    private static readonly int[] CalendarDays={31,28,31,30,31,30,31,31,30,31,30,31};
    public static Hypothesis? Resolve(string mode) => mode switch
    {
        "b9a-stop-01-nwg-b9d-hygienic"=>new(RatingBasis.ActualHygienicVentilation,GainBasis.Inherited),
        "b9a-stop-01-nwg-b9d-refvolume-office"=>new(RatingBasis.ReferenceVolumeOfficeAirChange,GainBasis.Inherited),
        "b9a-stop-01-nwg-b9d-realvolume-residential"=>new(RatingBasis.PhysicalVolumeResidentialAirChange,GainBasis.Inherited),
        "b9a-stop-01-nwg-b9d-gross-dhw"=>new(RatingBasis.GrossFloorAreaDhwNegativeControl,GainBasis.Inherited),
        "b9a-stop-01-nwg-b9d-light-usage"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingUsageDays),
        "b9a-stop-01-nwg-b9d-light-calendar"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingCalendarDays),
        "b9a-stop-01-nwg-b9d-light-net"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingNetArea),
        "b9a-stop-01-nwg-b9d-light-net-calendar"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingNetAreaCalendarDays),
        "b9a-stop-01-nwg-b9d-light-net-equal"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingNetAreaEqualMonths),
        "b9a-stop-01-nwg-b9d-light-use-hours"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingUseHours),
        "b9a-stop-01-nwg-b9d-light-equal-base"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingEqualMonthBase),
        "b9a-stop-01-nwg-b9d-light-full"=>new(RatingBasis.Reference,GainBasis.ReferenceLightingFullBenchmark),
        _=>null
    };
    public static double TransformGain(GainBasis basis,double inheritedGain,double oldLighting,double oldBase,double annualReferenceLightingGain,
        double grossFloorArea,double officeGainDensity,double usageDays,double annualUsageDays,double hoursPerUsageDay,int month)
    {
        if(month<0 || month>=12 || grossFloorArea<=0 || annualUsageDays<=0) throw new ArgumentOutOfRangeException(nameof(month));
        var usage=usageDays/annualUsageDays;
        var calendar=CalendarDays[month]/365d;
        var gain=inheritedGain-oldLighting;
        return basis switch
        {
            GainBasis.Inherited=>inheritedGain,
            GainBasis.ReferenceLightingUsageDays=>gain+annualReferenceLightingGain*usage,
            GainBasis.ReferenceLightingCalendarDays=>gain+annualReferenceLightingGain*calendar,
            GainBasis.ReferenceLightingNetArea=>gain+.8*annualReferenceLightingGain*usage,
            GainBasis.ReferenceLightingNetAreaCalendarDays=>gain+.8*annualReferenceLightingGain*calendar,
            GainBasis.ReferenceLightingNetAreaEqualMonths=>gain+.8*annualReferenceLightingGain/12d,
            GainBasis.ReferenceLightingUseHours=>gain-oldBase+officeGainDensity*.8*grossFloorArea*usageDays*hoursPerUsageDay/1000+annualReferenceLightingGain*usage,
            GainBasis.ReferenceLightingEqualMonthBase=>gain-oldBase+officeGainDensity*.8*grossFloorArea*8760/12/1000+annualReferenceLightingGain*usage,
            GainBasis.ReferenceLightingFullBenchmark=>gain+2*annualReferenceLightingGain*usage,
            _=>throw new ArgumentOutOfRangeException(nameof(basis))
        };
    }
}
