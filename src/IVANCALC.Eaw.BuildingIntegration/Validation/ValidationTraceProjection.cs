using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Projects already-calculated common EPB results into the opt-in validation-trace transport without
/// recomputing the underlying method. Source method values, branch identifiers and temporal ownership
/// are preserved exactly as calculated.
/// </summary>
public static class EawValidationTraceProjection
{
    /// <summary>Records a native monthly thermal-balance result as twelve calculation periods.</summary>
    public static void RecordMonthlyThermalBalance(EawHourlyTraceSession session,EpbThermalBalanceResult thermal)
    {
        ArgumentNullException.ThrowIfNull(session);
        foreach(var r in BuildMonthlyThermalBalanceRecords(thermal))
        {
            if(r.NumericValue is { } n)
                session.Record(r.Step,r.Timestamp,r.Category,r.Quantity,r.Scope,r.ZoneId,r.ObjectId,n,r.Unit,r.Initialization,r.NodeIndex,r.PeriodLabel);
            else
                session.RecordText(r.Step,r.Timestamp,r.Category,r.Quantity,r.Scope,r.ZoneId,r.ObjectId,r.TextValue,r.Unit,r.Initialization,r.NodeIndex,r.PeriodLabel);
        }
    }

    /// <summary>Builds monthly trace records suitable both for a native monthly trace and for augmenting an hourly-to-monthly projection trace.</summary>
    public static IReadOnlyList<EawHourlyTraceRecord> BuildMonthlyThermalBalanceRecords(EpbThermalBalanceResult thermal)
    {
        ArgumentNullException.ThrowIfNull(thermal);
        thermal.Validate();
        if(thermal.Method!=EpbThermalBalanceMethod.Monthly)
            throw new ArgumentException("Monthly validation projection requires an EpbThermalBalanceMethod.Monthly result.",nameof(thermal));
        var rows=new List<EawHourlyTraceRecord>();

        foreach(var zone in thermal.Zones.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            foreach(var month in zone.Months.OrderBy(x=>x.Month))
            {
                var step=month.Month-1;
                var stamp=CanonicalMonthTimestamp(month.Month);
                var label=$"Month {month.Month:00}";
                N("time","month",month.Month,"1");
                N("monthly","heating_need_kwh",month.HeatingNeedKilowattHours,"kWh");
                N("monthly","cooling_need_kwh",month.CoolingNeedKilowattHours,"kWh");
                Optional("monthly","heat_transfer_heating_kwh",month.HeatTransferHeatingKilowattHours,"kWh");
                Optional("monthly","heat_transfer_cooling_kwh",month.HeatTransferCoolingKilowattHours,"kWh");
                Optional("monthly","heat_gains_heating_kwh",month.HeatGainsHeatingKilowattHours,"kWh");
                Optional("monthly","heat_gains_cooling_kwh",month.HeatGainsCoolingKilowattHours,"kWh");
                Optional("monthly","gamma_heating",month.HeatingBalanceRatio,"1");
                Optional("monthly","gamma_cooling",month.CoolingBalanceRatio,"1");
                Optional("monthly","a_heating",month.HeatingNumericalParameter,"1");
                Optional("monthly","a_cooling",month.CoolingNumericalParameter,"1");
                Optional("monthly","eta_heating",month.HeatingGainUtilizationFactor,"1");
                Optional("monthly","eta_cooling",month.CoolingHeatTransferUtilizationFactor,"1");
                Optional("monthly","tau_heating_h",month.HeatingTimeConstantHours,"h");
                Optional("monthly","tau_cooling_h",month.CoolingTimeConstantHours,"h");
                Optional("monthly","cooling_intermit_reduction",month.CoolingIntermittencyReductionFactor,"1");
                Optional("monthly","national_cooling_correction",month.NationalCoolingCorrectionFactor,"1");
                if(!string.IsNullOrWhiteSpace(month.HeatingBranch))T("monthly","heating_branch",month.HeatingBranch!);
                if(!string.IsNullOrWhiteSpace(month.CoolingBranch))T("monthly","cooling_branch",month.CoolingBranch!);

                void N(string category,string quantity,double value,string unit)=>rows.Add(new EawHourlyTraceRecord(step,stamp,category,quantity,EawHourlyTraceScope.Zone,zone.ZoneId,string.Empty,null,value,null,unit,false){PeriodLabel=label});
                void T(string category,string quantity,string value)=>rows.Add(new EawHourlyTraceRecord(step,stamp,category,quantity,EawHourlyTraceScope.Zone,zone.ZoneId,string.Empty,null,null,value,string.Empty,false){PeriodLabel=label});
                void Optional(string category,string quantity,double? value,string unit){if(value is { } x)N(category,quantity,x,unit);}
            }
        }

        var annualStamp=new DateTimeOffset(2001,12,31,23,0,0,TimeSpan.Zero);
        rows.Add(new EawHourlyTraceRecord(12,annualStamp,"annual","heating_need_kwh",EawHourlyTraceScope.Global,string.Empty,string.Empty,null,thermal.AnnualHeatingNeedKilowattHours,null,"kWh",false){PeriodLabel="Annual"});
        rows.Add(new EawHourlyTraceRecord(12,annualStamp,"annual","cooling_need_kwh",EawHourlyTraceScope.Global,string.Empty,string.Empty,null,thermal.AnnualCoolingNeedKilowattHours,null,"kWh",false){PeriodLabel="Annual"});
        rows.Add(new EawHourlyTraceRecord(12,annualStamp,"method","profile_id",EawHourlyTraceScope.Global,string.Empty,string.Empty,null,null,thermal.ProfileId,string.Empty,false){PeriodLabel="Annual"});
        rows.Add(new EawHourlyTraceRecord(12,annualStamp,"method","time_basis",EawHourlyTraceScope.Global,string.Empty,string.Empty,null,null,thermal.TimeBasis,string.Empty,false){PeriodLabel="Annual"});
        rows.Add(new EawHourlyTraceRecord(12,annualStamp,"method","owner",EawHourlyTraceScope.Global,string.Empty,string.Empty,null,null,thermal.MethodOwner,string.Empty,false){PeriodLabel="Annual"});
        return rows;
    }

    /// <summary>Canonical month-of-year timestamp used only for deterministic ordering; PeriodLabel carries the normative month identity.</summary>
    public static DateTimeOffset CanonicalMonthTimestamp(int month)
    {
        if(month is <1 or >12)throw new ArgumentOutOfRangeException(nameof(month));
        return new DateTimeOffset(2001,month,1,0,0,0,TimeSpan.Zero);
    }
}
