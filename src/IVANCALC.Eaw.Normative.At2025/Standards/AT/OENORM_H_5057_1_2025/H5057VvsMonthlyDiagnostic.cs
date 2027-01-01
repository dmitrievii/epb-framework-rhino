namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Explicit monthly diagnostic boundary. Energy kWh, flow m³/h, temperature °C,
/// duration h, volume m³. LE energy must be independently provided for the same climate.</summary>
public sealed record H5057VvsMonthInput(double CalendarDays, double UsageDays, double HeatingUsageDays,
    double CoolingUsageDays, double DailyRltHours, double DailyUsageHours, double ZoneVolume,
    double HeatingDemand, double CoolingDemand, double HeatingLeEnergy, double CoolingLeEnergy,
    double RoomHeatingTemperature, double RoomCoolingTemperature, double ZoneInletHeatingTemperature,
    double ZoneInletCoolingTemperature, double HygienicAch, double DesignFlow,
    double NightHours, double NightFlow, double SupplySfp, double ExtractSfp,
    double SupplyConstantPressureFraction, double ExtractConstantPressureFraction);

public sealed record H5057VvsMonthReceipt(double RequiredHeatingAch, double RequiredCoolingAch,
    double OperatingHeatingFlow, double OperatingCoolingFlow, double HeatingMonthlyAch,
    double CoolingMonthlyAch, double IntegratedVolume, double MeanFlow, double CubicMoment,
    double SupplyEnergy, double ExtractEnergy, double HeatingFanEnergy, double CoolingFanEnergy,
    double HeatingSupplyFanEnergy, double CoolingSupplyFanEnergy, double? HeatingOutletTemperature,
    double? CoolingOutletTemperature, double NightVolume, bool CapacityLimited,
    double HeatingEquivalentCapacityShortfall, double CoolingEquivalentCapacityShortfall,
    double HeatingResidualWithoutPeriod, double CoolingResidualWithoutPeriod);

public sealed record H5057VvsConditioningReceipt(double HeatingEnergy, double CoolingEnergy, double SteamEnergy)
{
    public H5057CoolingCharacteristicReceipt? CoolingCharacteristic {get;init;}
}

public sealed record H5057VvsReferenceTreatmentReceipt(double SupplyHeatingKwh,double SupplyCoolingKwh,
    double? HeatingOutletTemperature,double? CoolingOutletTemperature,
    H5057VvsConditioningReceipt Conditioning,double HeatingCorrectionKwh);

/// <summary>Diagnostic H5057-1:2025 §§6.1.3, 6.1.4, 6.2.2 and 7.2.3.
/// Capacity limitation is explicit. No production energy posting.</summary>
public static class H5057VvsMonthlyDiagnostic
{
    public const double AirVolumetricHeatCapacityWhPerM3K = 0.34;
    /// <summary>Coupled B3 diagnostic. Integrate the operating flows transferred to
    /// the building, including each branch's minimum. No fan energy posting.</summary>
    public static H5057VvsMonthReceipt Evaluate(H5057VvsMonthInput x) =>
        EvaluateFlow(x, integrateOperatingFlows: true);

    /// <summary>Fan and treatment boundary with the monthly Eq. 66 minimum.</summary>
    public static H5057VvsMonthReceipt EvaluateProcessVolume(H5057VvsMonthInput x) =>
        EvaluateFlow(x, integrateOperatingFlows: false);

    private static H5057VvsMonthReceipt EvaluateFlow(H5057VvsMonthInput x, bool integrateOperatingFlows)
    {
        ArgumentNullException.ThrowIfNull(x);
        var nonnegative = new[] { x.CalendarDays,x.UsageDays,x.HeatingUsageDays,x.CoolingUsageDays,
            x.DailyRltHours,x.DailyUsageHours,x.ZoneVolume,x.HeatingDemand,x.CoolingDemand,x.HeatingLeEnergy,x.CoolingLeEnergy,
            x.HygienicAch,x.DesignFlow,x.NightHours,x.NightFlow,x.SupplySfp,x.ExtractSfp,x.SupplyConstantPressureFraction,x.ExtractConstantPressureFraction };
        if (nonnegative.Any(v=>!double.IsFinite(v)||v<0) || x.CalendarDays<=0 || x.ZoneVolume<=0 || x.DesignFlow<=0 ||
            x.UsageDays>x.CalendarDays || Math.Abs(x.HeatingUsageDays+x.CoolingUsageDays-x.UsageDays)>1e-8 ||
            x.DailyRltHours>24 || x.DailyUsageHours>24 || x.NightHours>24*x.CalendarDays ||
            x.SupplyConstantPressureFraction>1 || x.ExtractConstantPressureFraction>1 ||
            !new[]{x.RoomHeatingTemperature,x.RoomCoolingTemperature,x.ZoneInletHeatingTemperature,x.ZoneInletCoolingTemperature}.All(double.IsFinite))
            throw new ArgumentException("Invalid VVS monthly source boundary.");
        var dh=x.ZoneInletHeatingTemperature-x.RoomHeatingTemperature;
        var dc=x.RoomCoolingTemperature-x.ZoneInletCoolingTemperature;
        if(dh<=0 || dc<=0) throw new ArgumentException("VVS inlet temperatures cannot deliver the declared service.");
        var usageHours=x.UsageDays*x.DailyRltHours;
        if(usageHours+x.NightHours>24*x.CalendarDays+1e-8) throw new ArgumentException("Overlapping monthly duty totals.");
        var hNeed=Math.Max(0,x.HeatingDemand-x.HeatingLeEnergy);
        var cNeed=Math.Max(0,x.CoolingDemand-x.CoolingLeEnergy);
        if(usageHours<=0 && (hNeed>0 || cNeed>0)) throw new ArgumentException("Positive residual load without usage hours.");
        // Eq.23/24 denominator uses all usage days, not period days.
        var hAch=usageHours>0?1000*hNeed/(usageHours*AirVolumetricHeatCapacityWhPerM3K*dh*x.ZoneVolume):0;
        var cAch=usageHours>0?1000*cNeed/(usageHours*AirVolumetricHeatCapacityWhPerM3K*dc*x.ZoneVolume):0;
        var hHours=x.HeatingUsageDays*x.DailyRltHours;
        var cHours=x.CoolingUsageDays*x.DailyRltHours;
        var hRequested=Math.Max(x.HygienicAch,hAch)*x.ZoneVolume;
        var cRequested=Math.Max(x.HygienicAch,cAch)*x.ZoneVolume;
        // Diagnostic operating-flow cap: more restrictive than Eq.25 monthly mean limit.
        var capacityLimited=(hHours>0&&hRequested>x.DesignFlow)||(cHours>0&&cRequested>x.DesignFlow)||
            (x.NightHours>0&&x.NightFlow>x.DesignFlow)||x.HygienicAch*x.ZoneVolume>x.DesignFlow;
        var hFlow=Math.Min(x.DesignFlow,hRequested); var cFlow=Math.Min(x.DesignFlow,cRequested);
        var nightVolume=Math.Min(x.NightFlow,x.DesignFlow)*x.NightHours;
        var hVolume=hFlow*hHours; var cVolume=cFlow*cHours;
        var hygieneVolume=x.HygienicAch*x.ZoneVolume*x.DailyUsageHours*x.UsageDays;
        // H 5057-1:2025-10 p. 26 Eq. 66 uses the process rates of Eqs. 23/24
        // before the monthly hygienic floor. The coil still sees operating flow.
        var processVolume = Math.Min(x.DesignFlow, hAch*x.ZoneVolume)*hHours
                          + Math.Min(x.DesignFlow, cAch*x.ZoneVolume)*cHours;
        var transported = integrateOperatingFlows ? hVolume + cVolume : processVolume;
        var volume = Math.Max(transported, hygieneVolume) + nightVolume;
        var mean=volume/(24*x.CalendarDays);
        if(mean>x.DesignFlow || volume>x.DesignFlow*(Math.Max(usageHours,x.DailyUsageHours*x.UsageDays)+x.NightHours)+1e-7)
            capacityLimited=true;
        var moment=H5057EquationKernel.VvsCubicFlowMoment(volume,mean,x.DesignFlow);
        var supply=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,x.DesignFlow,x.SupplySfp,x.SupplyConstantPressureFraction,1);
        var extract=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,x.DesignFlow,x.ExtractSfp,x.ExtractConstantPressureFraction,1);
        if(x.UsageDays==0 && volume>0) throw new ArgumentException("Eq.59/60 allocation undefined for night-only month without usage days.");
        var fraction=x.UsageDays>0?x.HeatingUsageDays/x.UsageDays:0;
        var hs=supply*fraction; var cs=supply-hs;
        // Eq.29/30: denominator total monthly transported volume; supply heat only.
        double? hOutlet=volume>0?x.ZoneInletHeatingTemperature-1000*hs/(AirVolumetricHeatCapacityWhPerM3K*volume):null;
        double? cOutlet=volume>0?x.ZoneInletCoolingTemperature-1000*cs/(AirVolumetricHeatCapacityWhPerM3K*volume):null;
        return new(hAch,cAch,hFlow,cFlow,hVolume/(24*x.CalendarDays*x.ZoneVolume),cVolume/(24*x.CalendarDays*x.ZoneVolume),
            volume,mean,moment,supply,extract,(supply+extract)*fraction,(supply+extract)*(1-fraction),hs,cs,hOutlet,cOutlet,nightVolume,capacityLimited,
            Math.Max(0,hNeed-hFlow*usageHours*AirVolumetricHeatCapacityWhPerM3K*dh/1000),
            Math.Max(0,cNeed-cFlow*usageHours*AirVolumetricHeatCapacityWhPerM3K*dc/1000),
            hHours==0?hNeed:0,cHours==0?cNeed:0);
    }

    /// <summary>Reference process and Eq.104 using allocated common supply fan heat.
    /// Nonposting branch receipt, not a common mixed-air solution.</summary>
    public static H5057VvsReferenceTreatmentReceipt EvaluateSharedReferenceTreatment(
        H5057RltDefinition d,int month,H5057VvsMonthInput x,H5057VvsMonthReceipt flow,
        double allocatedSupplyKwh,double outdoorTemperature)
    {
        if(month<0||month>=12||!double.IsFinite(allocatedSupplyKwh)||allocatedSupplyKwh<0||
            !double.IsFinite(outdoorTemperature)||!double.IsFinite(flow.IntegratedVolume)||flow.IntegratedVolume<0||
            (flow.IntegratedVolume==0&&allocatedSupplyKwh!=0)||x.NightHours!=0||x.NightFlow!=0||
            d.SystemKind!=H5057SystemKind.VariableVolumeProcess||d.Conditioning!=H5057ConditioningKind.HeatingHumidificationCooling||
            d.HumidifierKind!=H5057HumidifierKind.Steam||d.Humidifier is not {SourceInputsClosed:true}||
            d.AirHeating is not {SourceInputsClosed:true}||d.FrostProtection is not null||
            d.HeatRecoveryKind==H5057HeatRecoveryKind.HeatAndMoisture||d.UseCatalogSiteClimateConversion||
            d.UseLoadResolvedKvsCharacteristics||d.UseAnnualProcessCharacteristic||
            d.MonthlyProcessCharacteristics is not null||d.ProcessCharacteristicVariantNumber is not null||
            d.GroundHeatExchangerHeatingEfficiency!=0||d.GroundHeatExchangerCoolingEfficiency!=0||
            d.HeatRecoveryFraction is not double phi||!double.IsFinite(phi)||phi<0||phi>1)
            throw new ArgumentException("HF3 HF2: unsupported shared reference treatment source.");
        var rows=H5057RltCalculator.ResolveProcessCharacteristics(d);
        if(rows is not {Count:12})throw new InvalidOperationException("HF3 HF2: reference characteristic rows unavailable; no fallback.");
        var fraction=x.UsageDays>0?x.HeatingUsageDays/x.UsageDays:0;
        var hs=allocatedSupplyKwh*fraction;var cs=allocatedSupplyKwh-hs;
        var hOutlet=flow.IntegratedVolume>0?x.ZoneInletHeatingTemperature-1000*hs/(AirVolumetricHeatCapacityWhPerM3K*flow.IntegratedVolume):(double?)null;
        var cOutlet=flow.IntegratedVolume>0?x.ZoneInletCoolingTemperature-1000*cs/(AirVolumetricHeatCapacityWhPerM3K*flow.IntegratedVolume):(double?)null;
        var corrected=flow with{HeatingSupplyFanEnergy=hs,CoolingSupplyFanEnergy=cs,HeatingOutletTemperature=hOutlet,CoolingOutletTemperature=cOutlet};
        var conditioning=EvaluateConditioning(x,corrected,rows[month],d.HumidityRequirement,true);
        var correction=H5057EquationKernel.Eq104AirHeatingDemandCorrection(flow.OperatingHeatingFlow,
            x.HygienicAch*x.ZoneVolume,0,0,x.CalendarDays,x.DailyRltHours,x.HeatingUsageDays,
            x.RoomHeatingTemperature,outdoorTemperature,phi);
        if(!new[]{conditioning.HeatingEnergy,conditioning.CoolingEnergy,conditioning.SteamEnergy,correction}.All(v=>double.IsFinite(v)&&v>=0))
            throw new InvalidOperationException("HF3 HF2: nonfinite or negative treatment result.");
        return new(hs,cs,hOutlet,cOutlet,conditioning,correction);
    }

    /// <summary>Independent mixed-building VVS reference treatment candidate with explicit
    /// night calendar. No statutory admission, site conversion or unequal recovery fallback.</summary>
    public static H5057VvsReferenceTreatmentReceipt EvaluateMixedReferenceTreatment(
        H5057RltDefinition d,int month,H5057VvsMonthInput x,H5057VvsMonthReceipt flow,double nightDays,double dailyNightHours,double outdoorTemperature)
    {
        if(!double.IsFinite(dailyNightHours)||dailyNightHours<0||dailyNightHours>8||x.DailyRltHours+dailyNightHours>24||
            Math.Abs(nightDays*dailyNightHours-x.NightHours)>1e-8||month<0||month>=12||!double.IsFinite(nightDays)||nightDays<0||nightDays>x.CalendarDays||
            !double.IsFinite(outdoorTemperature)||flow!=Evaluate(x)||flow.CapacityLimited||
            d.SystemKind!=H5057SystemKind.VariableVolumeProcess||d.Conditioning!=H5057ConditioningKind.HeatingHumidificationCooling||
            d.AirHeating is not {SourceInputsClosed:true}||d.FrostProtection is not null||
            d.UseCatalogSiteClimateConversion||d.UseLoadResolvedKvsCharacteristics||d.UseAnnualProcessCharacteristic||
            d.GroundHeatExchangerHeatingEfficiency!=0||d.GroundHeatExchangerCoolingEfficiency!=0||
            d.HumidifierKind is not (H5057HumidifierKind.None or H5057HumidifierKind.Steam)||
            (d.HumidifierKind==H5057HumidifierKind.Steam&&d.Humidifier is not {SourceInputsClosed:true})||
            d.HeatRecoveryFraction is not double phi||!double.IsFinite(phi)||phi<0||phi>1)
            throw new ArgumentException("HF12: unsupported VVS reference treatment or capacity-limited flow.");
        var rows=H5057RltCalculator.ResolveProcessCharacteristics(d);
        if(rows is not {Count:12})throw new InvalidOperationException("HF12: native characteristic rows unavailable; unequal heat/moisture recovery requires independently resolved rows.");
        var conditioning=EvaluateConditioning(x,flow,rows[month],d.HumidityRequirement,d.HumidifierKind==H5057HumidifierKind.Steam);
        if(conditioning.CoolingCharacteristic is {Active:true,SourceSupported:false})
            throw new InvalidOperationException("HF12: active cooling characteristic outside native source support; no zero-energy substitution.");
        // Match the native RLT postbalance boundary: no heating-period correction when heating is inactive.
        var correction=x.HeatingUsageDays<=0||flow.OperatingHeatingFlow<=0?0:
            H5057EquationKernel.Eq104AirHeatingDemandCorrection(flow.OperatingHeatingFlow,x.HygienicAch*x.ZoneVolume,x.NightFlow,nightDays,x.CalendarDays,x.DailyRltHours,x.HeatingUsageDays,x.RoomHeatingTemperature,outdoorTemperature,phi);
        if(!new[]{conditioning.HeatingEnergy,conditioning.CoolingEnergy,conditioning.SteamEnergy,correction}.All(v=>double.IsFinite(v)&&v>=0))
            throw new InvalidOperationException("HF12: nonfinite or negative treatment result.");
        return new(flow.HeatingSupplyFanEnergy,flow.CoolingSupplyFanEnergy,flow.HeatingOutletTemperature,flow.CoolingOutletTemperature,conditioning,correction);
    }

    /// <summary>Re-evaluate explicitly supplied characteristic rows at the fan-corrected AHU outlet.
    /// No site-climate scaling or catalog recovery substitution is performed here.</summary>
    public static H5057VvsConditioningReceipt EvaluateConditioning(H5057VvsMonthInput x,
        H5057VvsMonthReceipt r,H5057CharacteristicValues row,H5057HumidityRequirement humidity,bool steamInstalled)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(!new[]{row.HeatingAt20CWhPerCubicMetrePerHour,row.HeatingGradient10,row.HeatingGradient14,row.HeatingGradient28,row.HeatingGradient35,row.HeatingGradient42,row.HeatingGradient50,row.SteamHumidificationWhPerCubicMetrePerHour,row.CoolingAt20CWhPerCubicMetrePerHour,row.CoolingGradient10,row.CoolingGradient14,row.CoolingGradient28}.All(double.IsFinite))
            throw new ArgumentException("Nonfinite characteristic row.");
        if(r.HeatingOutletTemperature is null || r.CoolingOutletTemperature is null) return new(0,0,0);
        if((x.HeatingUsageDays>0 && (r.HeatingOutletTemperature.Value<10||r.HeatingOutletTemperature.Value>50)) ||
            (x.CoolingUsageDays>0 && (r.CoolingOutletTemperature.Value<10||r.CoolingOutletTemperature.Value>28)))
            throw new ArgumentException("Fan-corrected outlet exceeds diagnostic characteristic temperature support.");
        var heat=H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(row,r.HeatingOutletTemperature.Value),
            x.DailyRltHours,x.HeatingUsageDays,x.CalendarDays,H5057OperatingTimeCorrectionKind.Heating);
        var steam=H5057EquationKernel.ApplyOperatingTime(row.SteamHumidificationWhPerCubicMetrePerHour,x.DailyRltHours,
            x.HeatingUsageDays,x.CalendarDays,H5057OperatingTimeCorrectionKind.Humidification);
        var coolingReceipt=H5057EquationKernel.InspectCoolingCharacteristic(row,r.CoolingOutletTemperature.Value,x.DailyRltHours,x.CoolingUsageDays,x.CalendarDays,r.OperatingCoolingFlow,humidity);
        return new(heat*r.OperatingHeatingFlow/1000,coolingReceipt.CandidateEnergy,steamInstalled?steam*r.OperatingHeatingFlow/1000:0) {CoolingCharacteristic=coolingReceipt};
    }

}
