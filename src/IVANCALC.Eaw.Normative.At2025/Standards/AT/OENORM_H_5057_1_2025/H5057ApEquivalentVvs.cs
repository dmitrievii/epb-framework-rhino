using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>REF11F AP-equivalent VVS nonposting calculation. No AP output or case identity enters the equations.
/// Eq.63/64 mean-flow denominator and independent coil limit are retained distinctly.
/// Effective equal-recovery catalog and opposite cooling gradient are comparison hypotheses only.</summary>
public static class H5057ApEquivalentVvs
{
    public sealed record Month(double HeatingRequiredFlow,double CoolingRequiredFlow,double HeatingCoilFlow,double CoolingCoilFlow,
        double IntegratedVolume,double MeanFlow,double NightVolume,double SupplyEnergy,double ExtractEnergy,
        double HeatingOutlet,double CoolingOutlet,double HeatingLe,double CoolingLe,double HeatingEnergy,double CoolingEnergy,double SteamEnergy);
    public sealed record Receipt(H5057RltResult Result,IReadOnlyList<Month> Months);
    public static Receipt Calculate(H5057RltResult seed,H5057RltDefinition d,ResolvedUsageProfile p,
        H5057OperatingPeriodSchedule schedule, double volume, double effectiveRecovery, double[] outdoor,
        MonthlyValues<EnergyKWh> heating, MonthlyValues<EnergyKWh> cooling, IReadOnlyList<double>? nightDays)
    {
        if(seed.Zones.Count!=1 || d.SystemKind!=H5057SystemKind.VariableVolumeProcess ||
            d.Conditioning!=H5057ConditioningKind.HeatingHumidificationCooling || d.MaximumVolumeFlowCubicMetresPerHour is not >0 ||
            !schedule.SourceInputsClosed || schedule.HeatingDays is null || schedule.HeatingDays.Count!=12 ||
            !double.IsFinite(volume) || volume<=0 || !double.IsFinite(effectiveRecovery) ||
            effectiveRecovery<0 || effectiveRecovery>.90 || outdoor.Length!=12 ||
            !double.IsFinite(d.MaximumVolumeFlowCubicMetresPerHour.Value) || outdoor.Any(x=>!double.IsFinite(x)) ||
            p.CoolingSetpointCelsius is not {} roomC || d.HeatingSupplyTemperatureLimitCelsius<=p.HeatingSetpointCelsius ||
            d.CoolingSupplyTemperatureLimitCelsius>=roomC)
            throw new InvalidOperationException("REF11F VVS comparison source unsupported.");
        if(d.HeatRecoveryKind!=H5057HeatRecoveryKind.HeatAndMoisture || d.MonthlyProcessCharacteristics is not null ||
            d.ProcessCharacteristicVariantNumber is not null)
            throw new InvalidOperationException("REF11F VVS comparison requires physical heat/moisture catalog ownership.");
        var rows=H5057RltCalculator.InterpolateHeatRecoveryCharacteristics(d with {HeatRecoveryFraction=effectiveRecovery,MoistureRecoveryFraction=effectiveRecovery},effectiveRecovery)
            ??throw new InvalidOperationException("REF11F VVS effective-recovery catalog support unavailable.");
        var max=d.MaximumVolumeFlowCubicMetresPerHour.Value;
        var daily=d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours;
        if(!double.IsFinite(daily)||daily<0||daily>24)
            throw new InvalidOperationException("REF11F VVS invalid daily duty.");
        if(d.MonthlyNightVentilationDays is not null &&
            (nightDays is null||!d.MonthlyNightVentilationDays.SequenceEqual(nightDays)))
            throw new InvalidOperationException("REF11F VVS has competing night-calendar owners.");
        var night=H5057NightCalendarBoundary.ResolveDeclaredOperation(nightDays,
            schedule.CalendarDays.Zip(schedule.HeatingDays,(days,h)=>days-h).ToArray(),
            schedule.CalendarDays,d.DailyNightVentilationHoursOverride??p.DailyNightVentilationHours,
            d.NightVentilationAirChangePerHourOverride??p.NightAirChangePerHour);
        double Sfp(bool extract)=>(extract?d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond)??
            H5057EquationKernel.Eq42To43SpecificFanPower((extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal)??(extract?H5057NormativeDefaults.DefaultVvsExtractPressurePascal:H5057NormativeDefaults.DefaultVvsSupplyPressurePascal),
                (extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency)??H5057NormativeDefaults.DefaultFanTotalEfficiency);
        var capacityNotes=new List<Diagnostic>();var months=new List<Month>();var fanReceipts=new List<H5057MonthlyFanReceipt>();var coolingReceipts=new List<H5057CoolingCharacteristicReceipt>();
        var fanH=new double[12];var fanC=new double[12];var hEnergy=new double[12];var cEnergy=new double[12];var steam=new double[12];var leH=new double[12];var leC=new double[12];var hOperating=new double[12];
        for(int m=0;m<12;m++)
        {
            var days=schedule.CalendarDays[m];var usage=p.MonthlyUsageDays[m];var hd=H5057EquationKernel.Eq3UsageDaysHeating(usage,schedule.HeatingDays[m],days);
            var cd=H5057EquationKernel.Eq4UsageDaysCooling(usage,schedule.HeatingDays[m],days);
            var hours=daily*usage;var nh=nightDays is null?0:nightDays[m]*night.DailyHours;
            var nv=nh*volume*night.AirChangesPerHour;
            if(hours+nh>24*days+1e-8)throw new InvalidOperationException("REF11F VVS overlapping runtime.");
            var leSchedule=H5057NormativeDefaults.ResolveNearestDailySchedule(p.DailyUsageHours);
            var factor=p.HygienicAirChangePerHour*volume*usage/days/1000*(1-effectiveRecovery);
            var rawH=H5057NormativeDefaults.AirRenewalHeatingWhPerCubicMetrePerHour(m,leSchedule)*factor;
            var rawC=H5057NormativeDefaults.AirRenewalCoolingWhPerCubicMetrePerHour(m,leSchedule)*factor;
            var site=H5057FinalReconciliationDiagnostic.Site(m,p.HeatingSetpointCelsius,outdoor[m],days,rawH,rawC);
            leH[m]=site.Heating??(hd==0?0:throw new InvalidOperationException("REF11F VVS heating LE degree-hour support open."));
            leC[m]=site.Cooling??(rawC==0?0:throw new InvalidOperationException("REF11F VVS cooling LE degree-hour support open."));
            if(hours<=0 && (heating[m]>0 || cooling[m]>0 || nh>0))throw new InvalidOperationException("REF11F VVS missing runtime.");
            var hRequired=hours>0?1000*Math.Max(0,heating[m]-leH[m])/(hours*.34*(d.HeatingSupplyTemperatureLimitCelsius-p.HeatingSetpointCelsius)):0;
            var cRequired=hours>0?1000*Math.Max(0,cooling[m]-leC[m])/(hours*.34*(roomC-d.CoolingSupplyTemperatureLimitCelsius)):0;
            // Eq.66 hygienic lower bound is applied to total monthly volume, not separately to each process flow.
            var transported=Math.Max(hRequired*daily*hd+cRequired*daily*cd,p.HygienicAirChangePerHour*volume*p.DailyUsageHours*usage)+nv;
            var mean=transported/(24*days);
            if(mean>max+1e-8)
            {
                // Preserve the validated AP expression whenever it is admissible. For an
                // undersized authored installation reuse the existing capacity-limited
                // monthly diagnostic operator, not a fictional larger fan or uncapped Eq.25.
                var bounded=H5057VvsMonthlyDiagnostic.EvaluateProcessVolume(new H5057VvsMonthInput(days,usage,hd,cd,daily,p.DailyUsageHours,
                    volume,heating[m],cooling[m],leH[m],leC[m],p.HeatingSetpointCelsius,roomC,
                    d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,p.HygienicAirChangePerHour,max,
                    nh,volume*night.AirChangesPerHour,Sfp(false),Sfp(true),
                    d.ConstantPressureFractionSupply??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,
                    d.ConstantPressureFractionExtract??H5057NormativeDefaults.DefaultVvsConstantPressureFraction));
                // A hygienic minimum or duty schedule which the installation cannot meet
                // must still fail closed; this extension never claims hygienic coverage.
                if(p.HygienicAirChangePerHour*volume>max+1e-8 || bounded.MeanFlow>max+1e-8 ||
                    bounded.IntegratedVolume>max*(Math.Max(hours,p.DailyUsageHours*usage)+nh)+1e-7)
                    throw new InvalidOperationException($"REF16C_HF1 VVS month {m+1}: hygienic flow or duty calendar exceeds declared {max:R} m³/h; requested monthly mean {mean:R} m³/h.");
                capacityNotes.Add(new Diagnostic("REF16C_HF1_VVS_CAPACITY_LIMIT",DiagnosticSeverity.Warning,
                    FormattableString.Invariant($"Engineering capacity-limited VVS month {m+1}: required mean {mean:R}, installed maximum {max:R}, delivered mean {bounded.MeanFlow:R} m³/h; equivalent heating/cooling shortfalls {bounded.HeatingEquivalentCapacityShortfall:R}/{bounded.CoolingEquivalentCapacityShortfall:R} kWh. Not validated AP accounting or full coverage."),seed.Zones.Single().ZoneId.Value));
                transported=bounded.IntegratedVolume;mean=bounded.MeanFlow;nv=bounded.NightVolume;
            }
            var moment=H5057EquationKernel.VvsCubicFlowMoment(transported,mean,max);
            var supply=mean>0?H5057EquationKernel.VvsFanEnergyKilowattHours(transported,moment,mean,Sfp(false),d.ConstantPressureFractionSupply??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,1):0;
            var extract=mean>0?H5057EquationKernel.VvsFanEnergyKilowattHours(transported,moment,mean,Sfp(true),d.ConstantPressureFractionExtract??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,1):0;
            var fraction=usage>0?hd/usage:0;
            fanH[m]=(supply+extract)*fraction;fanC[m]=(supply+extract)*(1-fraction);
            var hs=supply*fraction;var cs=supply*(1-fraction);
            var th=d.HeatingSupplyTemperatureLimitCelsius-(transported>0?1000*hs/(.34*transported):0);
            var tc=d.CoolingSupplyTemperatureLimitCelsius-(transported>0?1000*cs/(.34*transported):0);
            var hf=Math.Min(max,Math.Max(p.HygienicAirChangePerHour*volume,hRequired));
            var cf=Math.Min(max,Math.Max(p.HygienicAirChangePerHour*volume,cRequired));
            hOperating[m]=hd>0?hf:0;
            if(hd>0 && (th<10||th>50) || cd>0 && (tc<10||tc>28))throw new InvalidOperationException("REF11F VVS characteristic temperature outside source support.");
            var row=rows[m];
            hEnergy[m]=hd>0?H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(row,th),daily,hd,days,H5057OperatingTimeCorrectionKind.Heating)*hf/1000:0;
            steam[m]=hd>0&&d.HumidifierKind==H5057HumidifierKind.Steam?H5057EquationKernel.ApplyOperatingTime(row.SteamHumidificationWhPerCubicMetrePerHour,daily,hd,days,H5057OperatingTimeCorrectionKind.Humidification)*hf/1000:0;
            var raw=cd>0?H5057FinalReconciliationDiagnostic.CoolingCharacteristic(row,tc).SensibleSignRaw:0;
            cEnergy[m]=cd>0?H5057EquationKernel.ApplyOperatingTime(Math.Max(0,raw),daily,cd,days,d.HumidityRequirement==H5057HumidityRequirement.WithoutTolerance?H5057OperatingTimeCorrectionKind.CoolingWithoutHumidityTolerance:H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*cf/1000:0;
            coolingReceipts.Add(new(tc,raw,cf,cEnergy[m],cd>0,false));
            fanReceipts.Add(new(max,transported,moment,supply,extract,nh,nv,fraction,true){SupplyHeatingEnergy=hs,SupplyCoolingEnergy=cs});
            months.Add(new(hRequired,cRequired,hf,cf,transported,mean,nv,supply,extract,th,tc,leH[m],leC[m],hEnergy[m],cEnergy[m],steam[m]));
        }
        var zone=seed.Zones.Single() with {FanFinalEnergyHeating=new MonthlyValues<EnergyKWh>(fanH),FanFinalEnergyCooling=new MonthlyValues<EnergyKWh>(fanC),
            UsefulHeatingConditioning=new MonthlyValues<EnergyKWh>(hEnergy),UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(cEnergy),UsefulHumidification=new MonthlyValues<EnergyKWh>(steam),
            UsefulHeatingAirRenewal=new MonthlyValues<EnergyKWh>(leH),UsefulCoolingAirRenewal=new MonthlyValues<EnergyKWh>(leC),
            AirHeatingDemandCorrection=MonthlyValues<EnergyKWh>.Zero, // not evaluated; prohibited from H5056 posting
            HeatingOperatingVolumeFlowCubicMetresPerHour=hOperating,MonthlyFanReceipts=fanReceipts.ToArray(),CoolingCharacteristicReceipts=coolingReceipts.ToArray(),
            SourceInputsClosed=false,CoverageNote="REF11F AP-equivalent VVS; Eq.104 is not evaluated and no H5056/H5050 posting is permitted."};
        return new(seed with {Zones=new[]{zone},SourceSurfaceClosed=false,H5057_2NumericallyAccepted=false,ExecutionProfileId="REF11F-AP-VVS-NONPOSTING",
            Diagnostics=seed.Diagnostics.Concat(capacityNotes).Concat(new[]{new Diagnostic("REF11F_AP_VVS_HOLD",DiagnosticSeverity.Warning,"Effective-recovery catalog and cooling gradient are AP comparison hypotheses; Eq.104 not evaluated.",zone.ZoneId.Value)}).ToArray()},months.AsReadOnly());
    }
}
