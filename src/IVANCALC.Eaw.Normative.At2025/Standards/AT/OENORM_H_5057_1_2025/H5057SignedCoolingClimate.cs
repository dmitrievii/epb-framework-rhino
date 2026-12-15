using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>H5057 §8.3.4 Eq.102/103: bounded signed-Gh cooling-only extension.
/// Approved M01-R2 domain: actual common CAV steam, not an unrestricted change to
/// the legacy site characteristic. No heating, steam, Eq.104 or statutory posting is inferred.</summary>
public static class H5057SignedCoolingClimate
{
    internal static bool Supports(H5057RltDefinition? d) =>
        d is {SystemKind:H5057SystemKind.ConstantVolumeProcess,Conditioning:H5057ConditioningKind.HeatingHumidificationCooling,
            UseCatalogSiteClimateConversion:true,UseLoadResolvedKvsCharacteristics:true,
            HeatRecoveryKind:H5057HeatRecoveryKind.Heat,MoistureRecoveryFraction:0,
            Humidifier:{Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true},
            SharedFanOwner:{CommonCavCalendar:not null},FrostProtection:null,GroundHeatExchangerHeatingEfficiency:0,
            GroundHeatExchangerCoolingEfficiency:0,MonthlyProcessCharacteristics:null,ProcessCharacteristicVariantNumber:null,
            UseAnnualProcessCharacteristic:false,MonthlyNightVentilationDays:null,UseDeclaredNightBuildingTransfer:false,
            IsCoupledNightCalendar:false,IsComparativeNightCalendar:false};

    // Recompute the native H5056 dHeiz/fH from the same unscaled B8110 demand and climate.
    // The Eq.61 gains subtraction/addition of the DHW recovery cancels; no DHW energy
    // is inferred here. This is a period integrity check, not a substitute DHW prebalance.
    internal static H5056HeatingPeriodResult? VerifyPeriods(EawProject project,MonthlyDemandResult demand,ClimateResult climate)
    {
        if(demand.ClimateBasis!=climate.Basis||demand.Zones.Count!=project.UseZones.Count||
            !demand.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))||
            demand.Zones.Any(z=>z.ClimateBasis!=climate.Basis))return null;
        var result=new H5056HeatingPeriodCalculator().Calculate(project,null,demand,climate);
        return result.ExecutableHeatingPeriodClosed?result:null;
    }

    internal static bool IsInactive(int month,double days,double outdoor,
        H5057ZoneOperatingPeriodResult period,H5056ZoneHeatingPeriodResult? calculated,
        ZoneMonthlyDemandResult demand,ClimateBasis basis)
    {
        if(month is <0 or >=12||calculated is null||!calculated.ExecutableHeatingPeriodClosed||
            !period.SourceInputsClosed||period.Months.Count!=12||calculated.Months.Count!=12||
            period.ZoneId!=demand.ZoneId||calculated.ZoneId!=demand.ZoneId||calculated.ClimateBasis!=basis||demand.ClimateBasis!=basis)
            return false;
        // Exact full-year dHeiz agreement: an arbitrary inactive month or a merely open
        // typed schedule cannot authorize signed cooling. Also verify the actual month state.
        if(!period.Months.Select(m=>m.HeatingDays).SequenceEqual(calculated.Months.Select(m=>m.HeatingDays)))return false;
        var p=period.Months[month];var c=calculated.Months[month];
        return p.CalendarDays==days&&c.CalendarDays==days&&c.MonthNumber==month+1&&
            c.MonthlyMeanOutdoorTemperatureCelsius==outdoor&&p.HeatingDays==0&&c.HeatingDays==0&&
            p.RltHeatingDays==0&&p.RltCoolingDays==days&&p.UsageDaysHeating==0&&p.UsageDaysCooling==p.UsageDays&&
            demand.HeatingDemand[month]==0&&c.UsefulHeatingDemandForMonthStateKilowattHours==0;
    }

    /// <summary>Quantity-level transform. The caller must pass the native computed period
    /// and matching source-closed H5057 handoff. Positive Gh uses the unchanged general route.
    /// Invalid negative-Gh inputs retain the original null/HOLD result.</summary>
    public static H5057SiteCharacteristicReceipt Evaluate(int month,double indoor,double outdoor,double days,
        double heating,double cooling,double steam,double correction,H5057ZoneOperatingPeriodResult period,
        H5056ZoneHeatingPeriodResult? calculated,ZoneMonthlyDemandResult demand,ClimateBasis basis)
    {
        if(!(indoor<outdoor)||heating!=0||steam!=0||correction!=0||
            !IsInactive(month,days,outdoor,period,calculated,demand,basis))
            return H5057EquationKernel.SiteCharacteristicCandidate(month,indoor,outdoor,days,heating,cooling,steam);
        return H5057EquationKernel.SiteCharacteristicCoolingOnly(month,indoor,outdoor,days,heating,cooling,steam);
    }
}
