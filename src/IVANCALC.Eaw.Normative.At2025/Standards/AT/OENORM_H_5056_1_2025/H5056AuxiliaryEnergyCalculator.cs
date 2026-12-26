using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056AuxiliaryEnergyMonthDiagnostic(
    int Month,
    double DhwDistributionAuxiliaryKilowattHours,
    double DhwStorageAuxiliaryKilowattHours,
    double DhwHeatExchangerAuxiliaryKilowattHours,
    double DhwBoilerAuxiliaryKilowattHours,
    double DhwOilPreheatingAuxiliaryKilowattHours,
    double DhwBiomassFeedAuxiliaryKilowattHours,
    double DhwTotalAuxiliaryKilowattHours,
    double HeatingEmissionAuxiliaryKilowattHours,
    double HeatingHydronicDistributionAuxiliaryKilowattHours,
    double HeatingAirDistributionAuxiliaryKilowattHours,
    double HeatingStorageAuxiliaryKilowattHours,
    double HeatingBoilerAuxiliaryKilowattHours,
    double HeatingOilPreheatingAuxiliaryKilowattHours,
    double HeatingBiomassFeedAuxiliaryKilowattHours,
    double HeatingTotalAuxiliaryKilowattHours,
    double HeatPumpAuxiliaryKilowattHours,
    double SolarAuxiliaryKilowattHours,
    double TotalSection13AuxiliaryKilowattHours,
    double DhwDistributionRecoveryCreditKilowattHours,
    double DhwHeatExchangerRecoveryCreditKilowattHours,
    double HeatingPumpRecoveredHeatKilowattHours,
    double DhwPumpRecoveredHeatKilowattHours,
    double HeatingRuntimeHours,
    double DhwRuntimeHours,
    double CombinedGeneratorRuntimeHours,
    double HeatingRuntimePowerTotalKilowatts,
    double DhwRuntimePowerTotalKilowatts,
    double HeatingPumpPowerKilowatts,
    double DhwChargingPowerKilowatts)
{
    // Aggregate circulation timebase, not generator, compressor or charging pump schedule.
    public H5056HydronicRuntimeBasis HydronicDistributionRuntimeBasis { get; init; }
    public double HydronicDistributionRuntimeHours { get; init; }
    public double HydronicDistributionCalendarHours { get; init; }
    public bool HydronicDistributionRuntimeExceedsCalendar { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fHeatingExchangerRatingKw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fHeatingExchangerRatingKw")] public double? HeatingExchangerRatingKw { get; init; }
    // Eq.23 heating-period-qualified bounds; legacy all-month recovery retained for compatibility.
    public double? DhwHeatingPeriodPumpRecoveryMinimumKilowattHours { get; init; }
    public double? DhwHeatingPeriodPumpRecoveryMaximumKilowattHours { get; init; }
    // Non-posting Eq.23 receipt. Computed from scaled bounds, including Annex D.
    public double? DhwHeatingPeriodPumpRecoveryExactKilowattHours =>
        DhwHeatingPeriodPumpRecoveryMinimumKilowattHours is double lo &&
        DhwHeatingPeriodPumpRecoveryMaximumKilowattHours is double hi && lo == hi ? lo : null;
    public string DhwHeatingPeriodPumpRecoveryStatus => DhwHeatingPeriodPumpRecoveryExactKilowattHours.HasValue
        ? "ExactGivenCalendar" : DhwHeatingPeriodPumpRecoveryMinimumKilowattHours.HasValue && DhwHeatingPeriodPumpRecoveryMaximumKilowattHours.HasValue
        ? "UnresolvedOverlap" : "InvalidOrUnavailableCalendar";
    // Distinct from the compressor runtime (Eq.137) and source-pump runtime (Eq.256).
    // Eq.243 specifies boiler runtime, not a normative HP distribution duration.
    public double? GroundwaterHydronicPumpRuntimeHours { get; init; }
    public string? GroundwaterHydronicPumpRuntimeBasis { get; init; }
    public bool? GroundwaterHydronicPumpRuntimeSourceClosed { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalBackupRuntimeHours {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalBackupAvailableHours {get;init;}
    public double? HeatPumpActualRuntimeHours { get; init; }
    public double? HeatPumpNormPointCop { get; init; }
    public double? HeatPumpNormPointThermalPowerKilowatts { get; init; }
    public double? HeatPumpNormPointElectricalPowerKilowatts { get; init; }
    public double? HeatPumpSourcePumpPowerKilowatts { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalHeatPumpDhwRuntimeHours {get;init;}
}

public sealed record H5056AuxiliaryEnergyDiagnostics(
    string Source,
    bool SourceClosed,
    MonthlyValues<EnergyKWh> DhwDistributionAuxiliary,
    MonthlyValues<EnergyKWh> DhwStorageAuxiliary,
    MonthlyValues<EnergyKWh> DhwHeatExchangerAuxiliary,
    MonthlyValues<EnergyKWh> DhwGenerationAuxiliary,
    MonthlyValues<EnergyKWh> DhwTotalAuxiliary,
    MonthlyValues<EnergyKWh> HeatingEmissionAuxiliary,
    MonthlyValues<EnergyKWh> HeatingHydronicDistributionAuxiliary,
    MonthlyValues<EnergyKWh> HeatingAirDistributionAuxiliary,
    MonthlyValues<EnergyKWh> HeatingStorageAuxiliary,
    MonthlyValues<EnergyKWh> HeatingGenerationAuxiliary,
    MonthlyValues<EnergyKWh> HeatingTotalAuxiliary,
    MonthlyValues<EnergyKWh> HeatPumpAuxiliary,
    MonthlyValues<EnergyKWh> SolarAuxiliary,
    MonthlyValues<EnergyKWh> TotalSection13Auxiliary,
    MonthlyValues<EnergyKWh> DhwDistributionRecoveryCredit,
    MonthlyValues<EnergyKWh> DhwHeatExchangerRecoveryCredit,
    MonthlyValues<EnergyKWh> HeatingPumpRecoveredHeat,
    MonthlyValues<EnergyKWh> DhwPumpRecoveredHeat,
    IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic> Months);

internal sealed record H5056AuxiliaryPreGenerationCalculation(
    MonthlyValues<EnergyKWh> DhwDistributionAuxiliary,
    MonthlyValues<EnergyKWh> DhwStorageAuxiliary,
    MonthlyValues<EnergyKWh> DhwHeatExchangerAuxiliary,
    double DhwChargingPowerPerSystemKilowatts,
    double DhwStoragePumpPowerPerSystemKilowatts,
    bool SourceClosed,
    string Source)
{
    public double AppliedDhwStorageChargingPowerPerSystemKilowatts { get; init; }
    public bool DhwCirculationUsesContinuousCalendar { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5sLocalHydronicCount"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5sLocalHydronicCount")] public int? LocalHydronicUnitCount { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5sSharedRatingTotalKw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5sSharedRatingTotalKw")] public double? SharedHydronicRatingTotalKw { get; init; }
}

internal sealed record H5056AuxiliaryEnergyCalculation(
    MonthlyValues<EnergyKWh> AggregateHeatingAuxiliary,
    MonthlyValues<EnergyKWh> AggregateDhwAuxiliary,
    H5056AuxiliaryEnergyDiagnostics Diagnostics);

internal static class H5056AuxiliaryEnergyCalculator
{
    // Shared exact REF7/REF9I combined burner-drive branch. Arithmetic/order unchanged.
    internal static double CombinedBoilerDrive(double componentPower,double runtime,int units,bool modulating,bool bounded,double usageDays,double heatingDays)
        => bounded ? units * componentPower * Math.Min(1.5 * runtime,24.0 * Math.Max(usageDays,heatingDays))
            : units * H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(componentPower,runtime,modulating);

    internal static (double HoursHeating,double HoursWater,double Heating,double Water) SourceDriveMonth(
        IReadOnlyList<H5056CrossClassReceipt> cells,int month,double power)
    {
        var h=cells.Where(c=>c.Month==month).Sum(c=>c.HeatingHours);
        var w=cells.Where(c=>c.Month==month).Sum(c=>c.DhwHours);
        return (h,w,H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(power,h),
            H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(power,w));
    }

    internal static H5056AuxiliaryEnergyCalculation ApplyPhysicalSourceDrive(H5056AuxiliaryEnergyCalculation prior,H5056PhysicalHeatPumpServices services,IReadOnlyList<H5056CrossClassReceipt> cells)
    {
        var declared=services.SourceAuxiliary ?? throw new InvalidOperationException("REF7L missing explicit COP boundary");
        var p=declared.ResolvePower(services.SourceKind);
        var d=prior.Diagnostics;
        var months=d.Months.Select((m,i)=>{
            var (h,w,eh,ew)=SourceDriveMonth(cells,i+1,p);
            return m with { HeatPumpAuxiliaryKilowattHours=eh, PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours=ew,
                TotalSection13AuxiliaryKilowattHours=m.TotalSection13AuxiliaryKilowattHours-m.HeatPumpAuxiliaryKilowattHours+eh+ew,
                HeatPumpActualRuntimeHours=h,PhysicalHeatPumpDhwRuntimeHours=w,HeatPumpNormPointElectricalPowerKilowatts=declared.NominalElectricalKw,HeatPumpSourcePumpPowerKilowatts=p };
        }).ToArray();
        MonthlyValues<EnergyKWh> Values(Func<H5056AuxiliaryEnergyMonthDiagnostic,double> f)=>new(months.Select(f));
        var heat=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>prior.AggregateHeatingAuxiliary[i]-d.HeatPumpAuxiliary[i]+months[i].HeatPumpAuxiliaryKilowattHours));
        var water=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>prior.AggregateDhwAuxiliary[i]+months[i].PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value));
        return new(heat,water,d with {Source=d.Source+"; REF7L declared source drive Eq256 by service; "+declared.SourceId,SourceClosed=false,
            HeatPumpAuxiliary=Values(m=>m.HeatPumpAuxiliaryKilowattHours),TotalSection13Auxiliary=Values(m=>m.TotalSection13AuxiliaryKilowattHours),Months=months});
    }

    internal static MonthlyValues<EnergyKWh> PhysicalBackupDrive(H5056PhysicalSecondaryBoiler backup,
        IReadOnlyList<H5056BivalentBoilerMonthReceipt> receipts)
    {
        if(receipts.Count!=12||!receipts.Select((r,i)=>r.Month==i+1&&double.IsFinite(r.RuntimeHours)&&
            r.RuntimeHours>=0&&r.RuntimeHours<=r.AvailableHours+1e-8).All(x=>x))
            throw new InvalidOperationException("Invalid secondary generation calendar.");
        return new(receipts.Select(r=>r.RuntimeHours*backup.ExternalDriveKw));
    }

    internal static H5056AuxiliaryEnergyCalculation ApplyPhysicalBackupDrive(H5056AuxiliaryEnergyCalculation prior,H5056PhysicalSecondaryBoiler backup,IReadOnlyList<H5056BivalentBoilerMonthReceipt> receipts)
    {
        var d=prior.Diagnostics;
        if(receipts.Count!=12 || d.HeatingGenerationAuxiliary.AnnualSum!=0 || d.DhwGenerationAuxiliary.AnnualSum!=0) throw new InvalidOperationException("REF7O: competing generator auxiliary ownership.");
        var drive=PhysicalBackupDrive(backup,receipts);
        var months=d.Months.Select((m,i)=>{
            var e=drive[i];
            return m with {HeatingBoilerAuxiliaryKilowattHours=e,HeatingTotalAuxiliaryKilowattHours=m.HeatingTotalAuxiliaryKilowattHours+e,
                TotalSection13AuxiliaryKilowattHours=m.TotalSection13AuxiliaryKilowattHours+e,
                PhysicalBackupRuntimeHours=receipts[i].RuntimeHours,PhysicalBackupAvailableHours=receipts[i].AvailableHours};
        }).ToArray();
        MonthlyValues<EnergyKWh> Values(Func<H5056AuxiliaryEnergyMonthDiagnostic,double> f)=>new(months.Select(f));
        return new(new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>prior.AggregateHeatingAuxiliary[i]+months[i].HeatingBoilerAuxiliaryKilowattHours)),prior.AggregateDhwAuxiliary,
            d with {Source=d.Source+"; REF7O explicitly declared backup drive; no DHW allocation",SourceClosed=false,HeatingGenerationAuxiliary=Values(m=>m.HeatingBoilerAuxiliaryKilowattHours),HeatingTotalAuxiliary=Values(m=>m.HeatingTotalAuxiliaryKilowattHours),TotalSection13Auxiliary=Values(m=>m.TotalSection13AuxiliaryKilowattHours),Months=months});
    }

    // The local bivalent and graph-network operators use the same Eq245/246
    // charging pump. The declared thermal rating is not compressor nameplate.
    internal static MonthlyValues<EnergyKWh> SharedBufferDrive(IReadOnlyList<MonthlyValues<EnergyKWh>> heatingInlets,
        double rating,double area,IReadOnlyList<double> heatingDays)
    {
        if(heatingInlets.Count==0||!double.IsFinite(rating)||rating<=0||
            !double.IsFinite(area)||area<=0||heatingDays.Count!=12||
            heatingDays.Any(d=>!double.IsFinite(d)||d<0)||heatingInlets.Any(v=>v.ToArray().Any(q=>!double.IsFinite(q)||q<0)))
            throw new InvalidOperationException("Invalid shared buffer charging boundary.");
        return new(Enumerable.Range(0,12).Select(i=>{
            var runtime=H5056NormativeEquationKernel.Eq246HeatingStorageRuntime(heatingInlets.Sum(v=>v[i]),rating);
            if(runtime>heatingDays[i]*24+1e-8)throw new InvalidOperationException("REF7P shared buffer charging capacity insufficient.");
            return H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(area,runtime);
        }));
    }

    internal static H5056AuxiliaryEnergyCalculation ApplySharedPhysicalBuffer(H5056AuxiliaryEnergyCalculation prior,H5056PhysicalSecondaryBoiler secondary,IReadOnlyList<double> requiredH,double area,IReadOnlyList<double> heatingDays)
    {
        if(secondary.SharedBufferChargingKw is not double rating || requiredH.Count!=12 || heatingDays.Count!=12) throw new InvalidOperationException("REF7P missing shared buffer rating/calendar.");
        var d=prior.Diagnostics;
        var charging=SharedBufferDrive(new[]{new MonthlyValues<EnergyKWh>(requiredH)},rating,area,heatingDays);
        var months=d.Months.Select((m,i)=>{
            var e=charging[i];
            var delta=e-m.HeatingStorageAuxiliaryKilowattHours;
            return m with {HeatingStorageAuxiliaryKilowattHours=e,HeatingTotalAuxiliaryKilowattHours=m.HeatingTotalAuxiliaryKilowattHours+delta,TotalSection13AuxiliaryKilowattHours=m.TotalSection13AuxiliaryKilowattHours+delta};
        }).ToArray();
        MonthlyValues<EnergyKWh> Values(Func<H5056AuxiliaryEnergyMonthDiagnostic,double> f)=>new(months.Select(f));
        return new(new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>prior.AggregateHeatingAuxiliary[i]-d.HeatingStorageAuxiliary[i]+months[i].HeatingStorageAuxiliaryKilowattHours)),prior.AggregateDhwAuxiliary,
            d with {Source=d.Source+"; REF7P single declared shared buffer pump Eq245/246; comparative",SourceClosed=false,HeatingStorageAuxiliary=Values(m=>m.HeatingStorageAuxiliaryKilowattHours),HeatingTotalAuxiliary=Values(m=>m.HeatingTotalAuxiliaryKilowattHours),TotalSection13Auxiliary=Values(m=>m.TotalSection13AuxiliaryKilowattHours),Months=months});
    }

    private static readonly int[] CalendarDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    // One ownership-aware operator for the retained single/multi-system
    // calculation and common reference networks. Preserve evaluation order
    // and the independent charging rating, not the heating generator rating.
    internal static double DhwCirculationEnergy(double bfPerSystem,double calendarDays,int units)
        =>units*H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(bfPerSystem,calendarDays);
    internal static double DhwStorageChargingEnergy(double bfPerStorage,double usefulPerStorage,
        double usageDays,double chargingRating,int storageUnits)
    {
        var runtime=H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(usefulPerStorage,usageDays,chargingRating);
        return storageUnits*H5056NormativeEquationKernel.Eq227DhwStorageChargingPumpAuxiliary(bfPerStorage,runtime,usageDays);
    }

    public static H5056AuxiliaryPreGenerationCalculation CalculatePreGenerationDhw(
        H5056AuxiliaryEnergyInput row,
        H5056DhwLossInput dhwRow,
        H5056ZonePreBalanceResult pre,
        ResolvedUsageProfile profile,
        IReadOnlyList<double> usageDays,
        double? diagnosticStorageChargingRating = null, H5056B12GAuxiliaryPolicy diagnosticTertiaryPolicy = H5056B12GAuxiliaryPolicy.Inherited, double? diagnosticAnnexDUnits = null, H5056ActualDhwServiceRating? actualDhwServiceRating = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(dhwRow);
        ArgumentNullException.ThrowIfNull(pre);
        ArgumentNullException.ThrowIfNull(profile);
        if (usageDays.Count != 12) throw new ArgumentException("Section-13 DHW auxiliary calculation requires twelve usage-day values.", nameof(usageDays));
        if (row.SystemUnitCount != dhwRow.SystemUnitCount)
            throw new InvalidOperationException($"Section-13 unit count {row.SystemUnitCount} does not match the DHW topology count {dhwRow.SystemUnitCount} for {pre.Preset}.");

        var units = row.SystemUnitCount;
        var bfPerSystem = pre.ReferenceFloorAreaSquareMetres / units;
        var usefulDhw = pre.UsefulDhwHeatDemandKilowattHours.ToArray();
        var hasIndirectStorage = dhwRow.StorageType is H5056DhwStorageType.IndirectPost1994 or H5056DhwStorageType.IndirectHeatPumpPost1994;
        if (actualDhwServiceRating is not null && (!hasIndirectStorage || !row.HasDhwStorageChargingPump || row.HasDhwHeatExchangerChargingPump || units != 1 || diagnosticStorageChargingRating.HasValue || diagnosticTertiaryPolicy != H5056B12GAuxiliaryPolicy.Inherited || diagnosticAnnexDUnits.HasValue))
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-008: actual stored boiler power cannot be combined with a competing pump/rating boundary.");
        var chargingPower = actualDhwServiceRating?.Kilowatts ?? (hasIndirectStorage
            ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(bfPerSystem, profile.DailyDhwHeatDemandWhPerSquareMetre)
            : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bfPerSystem, profile.DailyDhwHeatDemandWhPerSquareMetre));
        var storageUnits = dhwRow.LocalStorageUnitCount ?? units;
        if (storageUnits <= 0 || (dhwRow.LocalStorageUnitCount.HasValue && (units != 1 || dhwRow.SourceTranscribed || dhwRow.ProjectDeclaredAndValidated || !hasIndirectStorage)))
            throw new InvalidOperationException("REF5S: invalid mixed storage pump ownership.");
        var storageBf = pre.ReferenceFloorAreaSquareMetres / storageUnits;
        var storageChargingPower = actualDhwServiceRating?.Kilowatts ?? (hasIndirectStorage ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(storageBf, profile.DailyDhwHeatDemandWhPerSquareMetre) : chargingPower);
        var storagePumpPower = 0.001 * (44.0 + 0.076 * storageBf);

        var qWv = new double[12];
        var qWs = new double[12];
        var qWt = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var qtwPerSystem = usefulDhw[i] / units;
            if (row.HasDhwCirculationPump)
                qWv[i] = DhwCirculationEnergy(bfPerSystem, CalendarDays[i], units);

            if (row.HasDhwStorageChargingPump)
            {
                qWs[i] = DhwStorageChargingEnergy(storageBf,usefulDhw[i]/storageUnits,usageDays[i],diagnosticStorageChargingRating ?? storageChargingPower,storageUnits);
            }

            if (row.HasDhwHeatExchangerChargingPump)
            {
                if (dhwRow.LocalStorageUnitCount.HasValue) throw new InvalidOperationException("REF5S: independent exchanger ownership unresolved.");
                var t = H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(qtwPerSystem, usageDays[i], chargingPower);
                qWt[i] = units * H5056NormativeEquationKernel.Eq229DhwHeatExchangerPumpAuxiliary(bfPerSystem, t, usageDays[i]);
            }
        }

        if (diagnosticTertiaryPolicy != H5056B12GAuxiliaryPolicy.Inherited)
        {
            if (units != 1 || diagnosticAnnexDUnits != 36 || !hasIndirectStorage || !row.HasDhwStorageChargingPump || !row.HasDhwHeatExchangerChargingPump || diagnosticStorageChargingRating.HasValue)
                throw new InvalidOperationException("B12G incompatible tertiary charging equipment");
            for (int i=0;i<12;i++)
            {
                // Full building ownership is resolved first; return the equivalent mean-unit share exactly once.
                var n=36;
                var r=H5056B12GSharedAuxiliary.Evaluate(diagnosticTertiaryPolicy, n, bfPerSystem, chargingPower, n*usefulDhw[i], usageDays[i], CalendarDays[i], row.HasDhwCirculationPump);
                qWv[i]=r.Circulation/n; qWs[i]=r.Storage/n; qWt[i]=r.Exchanger/n;
            }
        }
        return new(
            new MonthlyValues<EnergyKWh>(qWv),
            new MonthlyValues<EnergyKWh>(qWs),
            new MonthlyValues<EnergyKWh>(qWt),
            chargingPower,
            storagePumpPower,
            diagnosticTertiaryPolicy == H5056B12GAuxiliaryPolicy.Inherited && row.SourceTranscribed && (dhwRow.SourceTranscribed || dhwRow.ProjectDeclaredAndValidated),
            row.Source + (actualDhwServiceRating is null ? "" : "; declared actual P_TW,KN: " + actualDhwServiceRating.SourceId) + (diagnosticTertiaryPolicy == H5056B12GAuxiliaryPolicy.Inherited ? "" : "; B12G conditional " + diagnosticTertiaryPolicy)) { AppliedDhwStorageChargingPowerPerSystemKilowatts = diagnosticStorageChargingRating ?? storageChargingPower,
                DhwCirculationUsesContinuousCalendar = row.HasDhwCirculationPump && diagnosticTertiaryPolicy == H5056B12GAuxiliaryPolicy.Inherited };
    }

    public static H5056AuxiliaryEnergyCalculation CalculatePostGeneration(
        H5056AuxiliaryEnergyInput row,
        H5056AuxiliaryPreGenerationCalculation preAux,
        H5056PresetMetadata metadata,
        H5056HeatingGenerationInput? generationRow,
        H5056HeatingDistributionInput? distributionRow,
        H5056ZonePreBalanceResult pre,
        ZoneMonthlyDemandResult building,
        ResolvedUsageProfile profile,
        ClimateResult climate,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        IReadOnlyList<double> heatingFractions,
        IReadOnlyList<double> utilizationFactors,
        IReadOnlyList<double> requiredHeating,
        IReadOnlyList<double> requiredDhw,
        IReadOnlyList<double> recoverableDhwLosses,
        H5056SystemDefaultSet defaults,
        double transmissionConductanceHeatingWattsPerKelvin,
        double januaryVentilationConductanceHeatingWattsPerKelvin,
        double? nominalHeatingPowerOverrideKilowatts = null,
        bool diagnosticCombinedSecondaryExchangerRuntime = false,
        bool diagnosticSharedSecondaryExchangerPump = false,
        bool diagnosticOfficeMaximumExchangerRating = false,
        bool diagnosticCombinedBoilerAuxiliaryOwnership = false,
        bool diagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime = false, bool diagnosticMaximumReferenceCombinedRuntime = false,
        H5056GroundwaterHeatingOnlyAuxiliaryBasis? groundwaterAuxiliaryBasis = null, bool diagnosticAirWaterReferenceHeatPump = false, bool diagnosticAirWaterCrossClassTimebase = false, bool diagnosticBivalentJointTimebase = false,bool diagnosticB11JEq23=false, bool diagnosticTertiarySharedHydronicRuntime=false, bool diagnosticSolarSharedBoilerAuxiliary=false,bool hourlyDiagnosticSolar=false,double[]? solarFanOperatingDays=null, IReadOnlyList<double>? referenceIntervalHeatingRuntime = null, bool ownedHeatingBuffer = false, H5056AnnexCProjectPlant? annexCPlant = null, H5056ActualHeatingServiceRating? actualHeatingRating = null,H5056CombinedBoilerOperation? boilerDuty=null,
        H5056SharedReferenceEquipment.ReferenceHeatPumpRating? referenceCapacity=null,
        string? solarBufferOwner=null,H5056LocalHeatPumpEquipment? groundwaterEquipment=null,
        MonthlyValues<EnergyKWh>? localFanEnergy=null)
    {
        if (heatingDays.Count != 12 || usageDays.Count != 12 || heatingFractions.Count != 12 || utilizationFactors.Count != 12 ||
            requiredHeating.Count != 12 || requiredDhw.Count != 12 || recoverableDhwLosses.Count != 12)
            throw new ArgumentException("Section-13 auxiliary calculation requires twelve monthly values.");

        var units = row.SystemUnitCount;
        var bfPerSystem = pre.ReferenceFloorAreaSquareMetres / units;
        var from2004 = row.ComponentAge == H5056AuxiliaryComponentAge.From2004;
        var burnerFrom2004 = (row.BurnerFanAge ?? row.ComponentAge) == H5056AuxiliaryComponentAge.From2004;
        var isBoiler = generationRow?.IsBoiler == true;
        var isCombined = generationRow?.IsCombined == true;
        var nominalPerSystem = generationRow is not null && generationRow.NominalPowerPerSystemKilowatts > 0.0
            ? generationRow.NominalPowerPerSystemKilowatts
            : 0.0;
        if (nominalHeatingPowerOverrideKilowatts is { } ov && ov > 0.0)
            nominalPerSystem = ov / units;

        var defaultHeatingPowerTotal = H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(
            transmissionConductanceHeatingWattsPerKelvin,
            januaryVentilationConductanceHeatingWattsPerKelvin,
            profile.HeatingSetpointCelsius,
            climate.NormalOutdoorTemperatureCelsius);
        var heatingServicePowerPerSystem = actualHeatingRating?.Resolve(generationRow, nominalPerSystem, units, row.HasHydronicHeatingDistributionPump) ?? nominalPerSystem;
        var heatingRuntimePowerTotal = heatingServicePowerPerSystem > 0.0 ? heatingServicePowerPerSystem * units : defaultHeatingPowerTotal;
        if (diagnosticCombinedSecondaryExchangerRuntime)
        {
            // §8.5.7 / Eq.108: Qkom*/Pkom,WT, allocated by heating heat share.
            // Only the storage-free secondary-exchanger topology (Eq.44) is tested.
            if (generationRow?.Route != H5056HeatingGenerationRoute.CombinedDistrictSecondary ||
                generationRow.HasDhwStorage || !row.HasDhwHeatExchangerChargingPump ||
                generationRow.SystemUnitCount != units || nominalHeatingPowerOverrideKilowatts.HasValue ||
                !double.IsFinite(preAux.DhwChargingPowerPerSystemKilowatts) || preAux.DhwChargingPowerPerSystemKilowatts <= 0)
                throw new InvalidOperationException("EAW-H5056-B7D: unsupported combined secondary exchanger topology or override.");
            heatingRuntimePowerTotal = preAux.DhwChargingPowerPerSystemKilowatts * units;
        }

        if (diagnosticTertiarySharedHydronicRuntime)
        {
            if (generationRow?.Route!=H5056HeatingGenerationRoute.CombinedDistrictTertiary || preAux.SourceClosed || diagnosticCombinedSecondaryExchangerRuntime)
                throw new InvalidOperationException("B12G invalid tertiary runtime context");
            heatingRuntimePowerTotal=preAux.DhwChargingPowerPerSystemKilowatts*units;
        }
        if (diagnosticSharedSecondaryExchangerPump && (!diagnosticCombinedSecondaryExchangerRuntime ||
            !row.HasHydronicHeatingDistributionPump || row.HasDhwStorageChargingPump || row.HasHeatingStorageChargingPump ||
            preAux.DhwHeatExchangerAuxiliary.ToArray().Any(v => v != 0.0) || distributionRow is null))
            throw new InvalidOperationException("EAW-H5056-B7H: inconsistent shared-pump equipment or pre-generation auxiliary ownership.");

        if (diagnosticOfficeMaximumExchangerRating)
        {
            if (!diagnosticSharedSecondaryExchangerPump || metadata.Preset != H5056HeatingDhwPreset.NwgDistrictHeating60_35)
                throw new InvalidOperationException("EAW-H5056-B7I: maximum effective rating is office-only diagnostic.");
            heatingRuntimePowerTotal = Math.Max(heatingRuntimePowerTotal, defaultHeatingPowerTotal);
        }
        var sharedDrive=boilerDuty is not null||diagnosticCombinedBoilerAuxiliaryOwnership;
        var boundedDrive=boilerDuty is {Stored:true}||diagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime;
        if(boilerDuty is not null&&(diagnosticCombinedBoilerAuxiliaryOwnership||diagnosticMaximumReferenceCombinedRuntime||
            boilerDuty.RatedKw!=nominalPerSystem||generationRow?.HasDhwStorage!=boilerDuty.Stored||
            boilerDuty.Stored&&preAux.AppliedDhwStorageChargingPowerPerSystemKilowatts!=nominalPerSystem))
            throw new InvalidOperationException("Boiler drive and cylinder charging rating have different owners.");
        if (sharedDrive && (generationRow?.Route != H5056HeatingGenerationRoute.CombinedBoiler ||
            !generationRow.Modulating || generationRow.SystemUnitCount != units || nominalPerSystem <= 0 ||
            nominalHeatingPowerOverrideKilowatts.HasValue || row.HasDhwHeatExchangerChargingPump || (row.HasHeatingStorageChargingPump && !ownedHeatingBuffer) ||
            row.HasOilPump || row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Blower))
            throw new InvalidOperationException("EAW-H5056-B8B: inconsistent combined boiler auxiliary topology.");
        if (diagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime && (!diagnosticCombinedBoilerAuxiliaryOwnership ||
            generationRow is null || !generationRow.HasDhwStorage || units != 1))
            throw new InvalidOperationException("EAW-H5056-B8C: bounded runtime requires single stored combined boiler ownership.");
        H5056HeatingDistributionInput? dist = distributionRow;
        var heatingPumpPowerPerSystem = row.HasHydronicHeatingDistributionPump && dist is not null
            ? H5056NormativeEquationKernel.Table56HydronicPumpPowerKilowatts(
                bfPerSystem,
                dist.DesignFlowTemperatureCelsius,
                dist.DesignReturnTemperatureCelsius,
                dist.EmitterType,
                heatingServicePowerPerSystem > 0.0 ? heatingServicePowerPerSystem : defaultHeatingPowerTotal / units)
            : 0.0;
        var heatingPumpPowerTotal = annexCPlant?.HeatingPump.ElectricalKw ?? units * heatingPumpPowerPerSystem;
        if (preAux.SharedHydronicRatingTotalKw is double shared)
        {
            if (preAux.SourceClosed || preAux.LocalHydronicUnitCount is not int localCount || localCount<=0 || !double.IsFinite(shared) || shared<=0 || dist is null || !row.HasHydronicHeatingDistributionPump || dist.EmitterType==H5056EmitterType.FanCoil)
                throw new InvalidOperationException("REF5S shared auxiliary topology invalid.");
            heatingRuntimePowerTotal=shared;
            heatingPumpPowerTotal=localCount*H5056NormativeEquationKernel.Table56HydronicPumpPowerKilowatts(pre.ReferenceFloorAreaSquareMetres/localCount,dist.DesignFlowTemperatureCelsius,dist.DesignReturnTemperatureCelsius,dist.EmitterType,shared/localCount);
        }

        var dhwWv = preAux.DhwDistributionAuxiliary.ToArray();
        var dhwWs = preAux.DhwStorageAuxiliary.ToArray();
        var dhwWt = preAux.DhwHeatExchangerAuxiliary.ToArray();
        var dhwGen = new double[12];
        var dhwTotal = new double[12];
        var hWa = new double[12];
        var hWvHw = new double[12];
        var hWvLh = new double[12];
        var hWs = new double[12];
        var hGen = new double[12];
        var hTotal = new double[12];
        var hpAux = new double[12];
        var solarAux = new double[12];
        var total = new double[12];
        var qTwWvCredit = new double[12];
        var qTwWtCredit = new double[12];
        var qHVp = new double[12];
        var qTwVp = new double[12];
        var months = new H5056AuxiliaryEnergyMonthDiagnostic[12];

        var annualIrradiation = climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.AnnualSum;
        var solarRuntimes = H5056NormativeEquationKernel.Table60SolarAnnualRuntimes(metadata.Features.HasFlag(H5056SystemFeature.SpaceHeating));
        var solarPumpPower = H5056NormativeEquationKernel.Table59SolarCollectorPumpPowerWatts(defaults.SolarCollectorAreaSquareMetres);

        for (var i = 0; i < 12; i++)
        {
            var qh = Math.Max(0.0, requiredHeating[i]);
            var qtw = Math.Max(0.0, requiredDhw[i]);
            var tH = H5056HydronicOperatingTime.EquivalentHours(qh, heatingRuntimePowerTotal);
            // Eq. (42), Eq. (233) and Eq. (235) require the dedicated DHW nominal
            // power P_TW,KN.  For combined boilers H 5056-2 may only print P_kom,KN;
            // the missing service power is therefore resolved by Eq. (43)/(44), as
            // already done by the storage-charging branch in preAux.
            var dhwNominalPowerTotal = isBoiler ? preAux.DhwChargingPowerPerSystemKilowatts * units : 0.0;
            var tTw = dhwNominalPowerTotal > 0.0 ? qtw / dhwNominalPowerTotal : 0.0;

            hWa[i] = row.HasFanCoilEmission ? H5056NormativeEquationKernel.Eq241FanCoilAuxiliary(building.HeatingDemand[i]) : 0.0;
            // Eq.108 combined operation is retained only for existing diagnostic routes.
            var combinedHydronic = diagnosticSharedSecondaryExchangerPump || sharedDrive ||
                diagnosticMaximumReferenceCombinedRuntime || diagnosticTertiarySharedHydronicRuntime || preAux.SharedHydronicRatingTotalKw.HasValue || solarFanOperatingDays is not null || solarBufferOwner is not null;
            var combinedEquivalent = combinedHydronic ? (qh + qtw) / heatingRuntimePowerTotal : 0.0;
            if ((diagnosticTertiarySharedHydronicRuntime || preAux.SharedHydronicRatingTotalKw.HasValue) && (!double.IsFinite(combinedEquivalent) || combinedEquivalent > CalendarDays[i] * 24.0))
                throw new InvalidOperationException("B12G Eq108 combined heat-equivalent runtime exceeds calendar");
            var hydronic = annexCPlant is not null
                ? H5056HydronicOperatingTime.Declared(heatingPumpPowerTotal,annexCPlant.HeatingPump.MonthlyHours[i],CalendarDays[i]*24.0)
                : H5056HydronicOperatingTime.Inherited(row.HasHydronicHeatingDistributionPump, heatingPumpPowerTotal,
                tH, combinedEquivalent, combinedHydronic, isBoiler,
                generationRow?.Route is H5056HeatingGenerationRoute.SeparateDistrictSecondary or H5056HeatingGenerationRoute.CombinedDistrictSecondary or
                    H5056HeatingGenerationRoute.SeparateDistrictTertiary or H5056HeatingGenerationRoute.CombinedDistrictTertiary,
                nominalPerSystem > 0, CalendarDays[i] * 24.0);
            if (row.DistrictDesignRuntime)
            {
                // §8.5.7 calculation rating remains unchanged. Eq76 design power is a separate,
                // explicitly conditional hydronic denominator; no capping of hours is permitted.
                if (!double.IsFinite(defaultHeatingPowerTotal) || defaultHeatingPowerTotal<=0 || !row.HasHydronicHeatingDistributionPump || generationRow?.Route!=H5056HeatingGenerationRoute.CombinedDistrictSecondary || combinedHydronic)
                    throw new InvalidOperationException("REF6E district design-runtime witness incompatible.");
                hydronic=H5056HydronicOperatingTime.RatedHeating(qh,defaultHeatingPowerTotal,heatingPumpPowerTotal,CalendarDays[i]*24.0,H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified);
            }
            if (row.DistrictHeatingExchangerRatingKw is double heatingExchangerRating)
            {
                if (!row.HasHydronicHeatingDistributionPump || generationRow?.Route!=H5056HeatingGenerationRoute.CombinedDistrictSecondary || combinedHydronic || units!=1)
                    throw new InvalidOperationException("REF6F Eq80 independent heating exchanger scope mismatch.");
                hydronic=H5056DistrictReferenceHydraulics.Evaluate(qh,heatingExchangerRating,heatingPumpPowerTotal,CalendarDays[i]*24.0);
            }
            var hydronicPumpRuntime = annexCPlant is not null || row.DistrictDesignRuntime || row.DistrictHeatingExchangerRatingKw.HasValue ? hydronic.RuntimeHours : combinedHydronic ? combinedEquivalent : tH; // compatibility for historical groundwater receipt
            if(referenceIntervalHeatingRuntime is not null)
            {
                if(!diagnosticAirWaterReferenceHeatPump || (!diagnosticAirWaterCrossClassTimebase&&referenceCapacity is null) || referenceIntervalHeatingRuntime.Count!=12 || !row.HasHydronicHeatingDistributionPump || combinedHydronic) throw new InvalidOperationException("REF5M: unexpected auxiliary ownership");
                hydronic = H5056HydronicOperatingTime.Declared(heatingPumpPowerTotal,referenceIntervalHeatingRuntime[i],CalendarDays[i]*24.0) with { Basis=H5056HydronicRuntimeBasis.ReferenceHeatPumpIntervalDiagnostic };
                hydronicPumpRuntime=hydronic.RuntimeHours;
            }
            if(groundwaterEquipment is not null)
            {
                if(groundwaterAuxiliaryBasis is null || !row.HasHydronicHeatingDistributionPump ||
                   units!=1 || groundwaterEquipment.NominalHeatPumpKilowatts!=groundwaterAuxiliaryBasis.NominalThermalPowerKilowatts ||
                   combinedHydronic || referenceIntervalHeatingRuntime is not null || row.HasHeatingStorageChargingPump)
                    throw new InvalidOperationException("Local groundwater runtime requires a single heating-only compressor.");
                hydronicPumpRuntime=groundwaterAuxiliaryBasis.HeatingRuntimeHours[i];
                hydronic=H5056HydronicOperatingTime.Declared(heatingPumpPowerTotal,hydronicPumpRuntime,CalendarDays[i]*24)
                    with {Basis=H5056HydronicRuntimeBasis.CompressorAndBoilerRuntimeDiagnostic};
            }
            hWvHw[i] = hydronic.ElectricityKilowattHours;
            // Only a graph without an RLT owner can supply this declared local fan.
            if(localFanEnergy is not null&&(solarBufferOwner is null||solarFanOperatingDays is not null||groundwaterEquipment is not null))
                throw new InvalidOperationException("Missing or competing local air renewal owner.");
            hWvLh[i] = groundwaterEquipment is null ? (localFanEnergy?[i]??0) : groundwaterEquipment.FanPowerKilowatts*heatingDays[i]*24;

            if (row.HasHeatingStorageChargingPump)
            {
                var storageBasis = isCombined ? qh + qtw : qh;
                var tStore = H5056NormativeEquationKernel.Eq246HeatingStorageRuntime(storageBasis, Math.Max(1e-12, heatingRuntimePowerTotal));
                hWs[i] = units * H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(bfPerSystem, tStore);
            }

            double hBoiler = 0.0, hOil = 0.0, hBio = 0.0;
            double twBoiler = 0.0, twOil = 0.0, twBio = 0.0;
            if (isBoiler && generationRow is not null && nominalPerSystem > 0.0)
            {
                var solid = row.BurnerFanType == H5056AuxiliaryBurnerFanType.SolidFuel;
                var hasFan = row.BurnerFanType != H5056AuxiliaryBurnerFanType.None;
                var hOilPower = row.HasOilPump ? H5056NormativeEquationKernel.Table57HeatingOilPumpPowerKilowatts(nominalPerSystem, from2004) : 0.0;
                var hFanPower = H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(heatingServicePowerPerSystem,burnerFrom2004, solid, hasFan);
                var hComponentPower = H5056NormativeEquationKernel.Eq250HeatingBoilerComponentPower(hOilPower, hFanPower);
                hBoiler = units * H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(hComponentPower, tH, generationRow.Modulating);
                if (row.HasOilPump)
                    hOil = H5056NormativeEquationKernel.Eq251HeatingOilPreheatingAuxiliary(
                        building.HeatTransferHeating[i], utilizationFactors[i],
                        building.HeatGainsHeating[i] + recoverableDhwLosses[i],
                        pre.UsefulDhwHeatDemandKilowattHours[i], isCombined, heatingFractions[i]);
                if (row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw)
                {
                    var feedPower = H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(nominalPerSystem, from2004, true);
                    var screwRuntime = (generationRow.Modulating ? 1.5 : 1.0) * tH; // Eq.(249) defines tH,K,HE.
                    hBio = units * H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(feedPower, screwRuntime);
                }
                else if (row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Blower)
                {
                    var feedPower = H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(nominalPerSystem, from2004, false);
                    hBio = units * H5056NormativeEquationKernel.Eq253HeatingBiomassBlowerAuxiliary(feedPower, heatingDays[i], usageDays[i], isCombined);
                }

                if (sharedDrive || diagnosticMaximumReferenceCombinedRuntime)
                {
                    var combinedRuntime = (qh + qtw) / heatingRuntimePowerTotal;
                    hBoiler = CombinedBoilerDrive(hComponentPower,combinedRuntime,units,generationRow.Modulating,
                        boundedDrive || diagnosticMaximumReferenceCombinedRuntime,usageDays[i],heatingDays[i]);
                    if (row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw)
                    {
                        var feedPower = H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(nominalPerSystem, from2004, true);
                        // B8C negative-control reference interpretation: screw and burner
                        // have distinct runtime contracts; Eq.252 printed cross-reference remains open.
                        hBio = units * H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(feedPower,
                            (boundedDrive || diagnosticMaximumReferenceCombinedRuntime) ? combinedRuntime : 1.5 * combinedRuntime);
                    }
                }
                else
                {
                    var dhwNominalPowerPerSystem = preAux.DhwChargingPowerPerSystemKilowatts;
                    var twOilPower = row.HasOilPump ? H5056NormativeEquationKernel.Table55DhwOilPumpPowerKilowatts(dhwNominalPowerPerSystem, from2004) : 0.0;
                    var twFanPower = H5056NormativeEquationKernel.Table55DhwBurnerFanPowerKilowatts(dhwNominalPowerPerSystem,burnerFrom2004, solid, hasFan);
                    twBoiler = units * H5056NormativeEquationKernel.Eq232Or233DhwBoilerAuxiliary(twOilPower + twFanPower, tTw, generationRow.Modulating);
                    if (row.HasOilPump)
                        twOil = H5056NormativeEquationKernel.Eq234DhwOilPreheatingAuxiliary(pre.UsefulDhwHeatDemandKilowattHours[i]);
                    if (row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw)
                    {
                        var fF1 = generationRow.Modulating ? 1.5 : 1.0;
                        twBio = units * H5056NormativeEquationKernel.Eq235DhwBiomassScrewAuxiliary(preAux.DhwStoragePumpPowerPerSystemKilowatts, fF1, tTw);
                    }
                    else if (row.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Blower)
                    {
                        // Phase 5.3 AUD-H5056-004: Eq. (236) prints P_TW,BE without an authoritative
                        // definition. Binding it to P_TW,KN was an implementation assumption, not a
                        // source equation. Fail closed until the source defines the power basis.
                        if (row.SharedBlower && isCombined)
                            twBio = 0.0; // Eq253 combined already owns the physical device; conditional ledger placement.
                        else if (row.HistoricalEq236 && isCombined)
                            twBio = units * H5056NormativeEquationKernel.Eq236DhwBiomassBlowerAuxiliary(dhwNominalPowerPerSystem,usageDays[i]);
                        else H5056ConventionalGeneratorSourceSemantics.ThrowEq236UndefinedPower();
                    }
                }
            }

            if (diagnosticSolarSharedBoilerAuxiliary && solarBufferOwner is null)
            {
                // Conditional shared-device interpretation: one Table49 25 kW burner and screw,
                // both use Eq249/252 duration, allocated by service heat-equivalent runtime.
                // Eq235 remains the independent-DHW default elsewhere. No calendar clipping.
                if ((solarBufferOwner is null&&metadata.Preset != H5056HeatingDhwPreset.EfhSolarThermalWoodChip) || units != 1 ||
                    generationRow is not { IsCombined:true, IsBoiler:true, Modulating:true } ||
                    (solarBufferOwner is null&&nominalPerSystem != 25) || nominalPerSystem<=0 ||
                    row.BiomassFeedType != H5056AuxiliaryBiomassFeedType.Screw || row.BurnerFanType != H5056AuxiliaryBurnerFanType.SolidFuel || row.HasOilPump)
                    throw new InvalidOperationException("B12H: incompatible single shared wood-chip boiler");
                var hHours=qh/nominalPerSystem; var twHours=qtw/nominalPerSystem;
                if (1.5*(hHours+twHours)>24*CalendarDays[i])
                    throw new InvalidOperationException("B12H: shared modulating runtime exceeds calendar");
                var fan=H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(nominalPerSystem,burnerFrom2004,true,true);
                var screw=H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(nominalPerSystem,from2004,true);
                hBoiler=H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(fan,hHours,true);
                twBoiler=H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(fan,twHours,true);
                hBio=H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(screw,1.5*hHours);
                twBio=H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(screw,1.5*twHours);
            }

            if (solarBufferOwner is not null || solarFanOperatingDays is not null)
            {
                if(solarBufferOwner is not null && (solarFanOperatingDays is not null || diagnosticSolarSharedBoilerAuxiliary ||
                    units!=1 || generationRow is not {IsCombined:true,IsBoiler:true,Modulating:true} ||
                    !double.IsFinite(nominalPerSystem) || nominalPerSystem<=0 || !row.HasHeatingStorageChargingPump ||
                    row.BiomassFeedType!=H5056AuxiliaryBiomassFeedType.Screw ||
                    row.BurnerFanType!=H5056AuxiliaryBurnerFanType.SolidFuel || row.HasOilPump))
                    throw new InvalidOperationException("Solar buffer requires one modulating solid-fuel boiler with one fan and screw.");
                if (solarBufferOwner is null && (!hourlyDiagnosticSolar || metadata.Preset!=H5056HeatingDhwPreset.EfhSolarThermalWoodChip || units!=1 || generationRow is not {IsCombined:true,IsBoiler:true,Modulating:true} || nominalPerSystem!=25 || !row.HasHeatingStorageChargingPump || row.BiomassFeedType!=H5056AuxiliaryBiomassFeedType.Screw || row.BurnerFanType!=H5056AuxiliaryBurnerFanType.SolidFuel || row.HasOilPump)) throw new InvalidOperationException("REF5X auxiliary ownership scope");
                var rt=(qh+qtw)/nominalPerSystem;
                if(1.5*rt>24*CalendarDays[i]) throw new InvalidOperationException("REF5X runtime exceeds calendar");
                hBoiler=H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(nominalPerSystem,burnerFrom2004,true,true),rt,true);
                hBio=H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(nominalPerSystem,from2004,true),rt);
                twBoiler=twOil=twBio=0;
                // The shared boiler owns the two drives once. Eq.249
                // modulates the burner fan only. Eq.252 uses boiler hours.
                // The air system keeps its own fan and calendar.
                if(solarFanOperatingDays is not null) hWvLh[i]=bfPerSystem*2.6*.28*1500/3600/1000*solarFanOperatingDays[i]*24;
            }
            hGen[i] = H5056NormativeEquationKernel.Eq247HeatingGenerationAuxiliary(hBoiler, hOil, hBio);
            dhwGen[i] = H5056NormativeEquationKernel.Eq231DhwGenerationAuxiliary(twBoiler, twOil, twBio);
            hTotal[i] = H5056NormativeEquationKernel.Eq239HeatingAuxiliaryEnergy(hWa[i], hWvHw[i] + hWvLh[i], hWs[i], hGen[i]);
            dhwTotal[i] = H5056NormativeEquationKernel.Eq224DhwAuxiliaryEnergy(dhwWv[i], dhwWs[i], dhwGen[i], dhwWt[i]);

            if (diagnosticAirWaterReferenceHeatPump || diagnosticBivalentJointTimebase)
            {
                // Table 58 lists only brine and groundwater circulation pumps. No such pump in the typed A/W topology.
                // External A/W auxiliary COP boundary remains source-open.
                hpAux[i] = 0.0;
            }
            else if (groundwaterAuxiliaryBasis is not null)
            {
                // Eq.256 uses Eq.137 sum of actual interval runtimes; Table58 uses nominal W10/W35 power.
                if (metadata.Preset != H5056HeatingDhwPreset.EfhGroundwaterHeatPump || groundwaterAuxiliaryBasis.HeatingRuntimeHours.Count != 12)
                    throw new InvalidOperationException("EAW-H5056-B11-HP-AUX: incompatible groundwater auxiliary basis.");
                hpAux[i] = H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(groundwaterAuxiliaryBasis.StandardPumpPowerKilowatts, groundwaterAuxiliaryBasis.HeatingRuntimeHours[i]);
            }
            else if (metadata.Features.HasFlag(H5056SystemFeature.HeatPump) &&
                metadata.Preset != H5056HeatingDhwPreset.MfhGasHeatPump)
            {
                var ratedThermal = nominalHeatingPowerOverrideKilowatts is { } hpOv && hpOv > 0.0 ? hpOv : Math.Max(defaultHeatingPowerTotal, 0.0);
                if (ratedThermal > 0.0)
                {
                    var cop = H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(
                        defaults.HeatPumpThermodynamicQualityFactor,
                        Math.Max(defaults.HeatingFlowTemperatureCelsius, defaults.DhwMeanTemperatureCelsius),
                        defaults.HeatPumpSourceTemperatureCelsius);
                    var electricalRated = ratedThermal / cop;
                    var groundwater = metadata.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
                    var pAux = H5056NormativeEquationKernel.Table58HeatPumpAuxiliaryPowerKilowatts(electricalRated, false, groundwater);
                    // H 5056-2 Table 45 groundwater DHW is direct electric, not an HP service.
                    // Bivalent RH/DHW remains validation-only until the post-Eq.(145) shared-runtime
                    // algorithm is clarified, so its summed-service auxiliary runtime is never source-closed.
                    var hpServiceHeat = groundwater ? qh : qh + qtw;
                    var runtime = hpServiceHeat / ratedThermal;
                    hpAux[i] = H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(pAux, runtime);
                }
            }

            if (metadata.Features.HasFlag(H5056SystemFeature.SolarThermal) && defaults.SolarCollectorAreaSquareMetres > 0.0)
            {
                solarAux[i] = H5056NormativeEquationKernel.Eq257SolarAuxiliaryEnergy(
                    3.0, usageDays[i], solarPumpPower, solarRuntimes.PumpRuntimeHours,
                    7.0, solarRuntimes.ValveRuntimeHours,
                    hourlyDiagnosticSolar?H5056RenewableSpecialRoutes.South45Irradiation(climate,i):climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[i], hourlyDiagnosticSolar?Enumerable.Range(0,12).Sum(j=>H5056RenewableSpecialRoutes.South45Irradiation(climate,j)):annualIrradiation);
            }

            total[i] = H5056NormativeEquationKernel.Eq223TotalMonthlyAuxiliaryEnergy(hTotal[i], dhwTotal[i], 0.0, hpAux[i], solarAux[i]);
            qTwWvCredit[i] = 0.5 * dhwWv[i];
            qTwWtCredit[i] = 0.5 * dhwWt[i];
            // Eq. (22) receipt uses actual hydronic distribution/storage pump energy;
            // Eq. (19) and Eq. (127) do not consume this receipt. Eq. (244) fan energy
            // is not a liquid distribution pump; its general Eq. (240) boundary remains separate.
            qHVp[i] = H5056HydronicOperatingTime.LiquidPumpRecoveryKilowattHours(hWvHw[i], hWs[i]);
            // Legacy all-month DHW potential retained for diagnostic compatibility. It is not
            // an Eq. (23) heating-period-qualified credit when DHW pumps operate outside that period.
            if (diagnosticAirWaterCrossClassTimebase || diagnosticB11JEq23)
            {
                // The B11E schedule accepts only all-or-none heating months. Do not silently
                // fractionally assign DHW pump energy to an unresolved partial-month calendar.
                if (heatingDays[i] != 0 && Math.Abs(heatingDays[i]-CalendarDays[i])>1e-8)
                    throw new InvalidOperationException("EAW-H5056-B11E: Eq23 heating-period ownership is unresolved for a partial month.");
                qTwVp[i] = H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(dhwWv[i], dhwWs[i],
                    heatingDays[i] > 0 ? dhwWv[i] : 0, heatingDays[i] > 0 ? dhwWs[i] : 0);
            }
            else qTwVp[i] = 0.5 * H5056NormativeEquationKernel.Eq225DhwDistributionPumpAuxiliaryForRecovery(dhwWv[i], dhwWs[i]);

            // Eq.226 continuous circulation is known only on the ordinary pre-generation path.
            // Legacy out-of-calendar diagnostic states must not be reinterpreted as known overlap.
            var dhwRecoveryBounds = heatingDays[i] >= 0 && heatingDays[i] <= CalendarDays[i] + 1e-8 &&
                double.IsFinite(heatingDays[i]) ? H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(
                    dhwWv[i], dhwWs[i], heatingDays[i], CalendarDays[i], preAux.DhwCirculationUsesContinuousCalendar) : null;
            var combinedGeneratorRuntime = diagnosticCombinedSecondaryExchangerRuntime || diagnosticTertiarySharedHydronicRuntime || preAux.SharedHydronicRatingTotalKw.HasValue
                ? (qh + qtw) / heatingRuntimePowerTotal
                : isCombined && nominalPerSystem > 0.0
                ? (qh + qtw) / (nominalPerSystem * units)
                : 0.0;
            months[i] = new H5056AuxiliaryEnergyMonthDiagnostic(
                i + 1, dhwWv[i], dhwWs[i], dhwWt[i], twBoiler, twOil, twBio, dhwTotal[i],
                hWa[i], hWvHw[i], hWvLh[i], hWs[i], hBoiler, hOil, hBio, hTotal[i], hpAux[i], solarAux[i], total[i],
                qTwWvCredit[i], qTwWtCredit[i], qHVp[i], qTwVp[i], tH, tTw, combinedGeneratorRuntime,
                heatingRuntimePowerTotal, dhwNominalPowerTotal, heatingPumpPowerTotal, (preAux.SharedHydronicRatingTotalKw.HasValue ? preAux.SharedHydronicRatingTotalKw.Value/units : (diagnosticBivalentJointTimebase || referenceIntervalHeatingRuntime is not null) ? preAux.AppliedDhwStorageChargingPowerPerSystemKilowatts : sharedDrive && row.HasDhwStorageChargingPump ? nominalPerSystem : preAux.DhwChargingPowerPerSystemKilowatts) * units)
            {
                HydronicDistributionRuntimeBasis = hydronic.Basis,
                HydronicDistributionRuntimeHours = hydronic.RuntimeHours,
                HydronicDistributionCalendarHours = hydronic.CalendarHours,
                HydronicDistributionRuntimeExceedsCalendar = hydronic.ExceedsCalendar,
                HeatingExchangerRatingKw = row.DistrictHeatingExchangerRatingKw,
                DhwHeatingPeriodPumpRecoveryMinimumKilowattHours = dhwRecoveryBounds?.MinimumKilowattHours,
                DhwHeatingPeriodPumpRecoveryMaximumKilowattHours = dhwRecoveryBounds?.MaximumKilowattHours,
                GroundwaterHydronicPumpRuntimeHours = groundwaterAuxiliaryBasis is null ? null : hydronicPumpRuntime,
                GroundwaterHydronicPumpRuntimeBasis = groundwaterEquipment is not null ? "Connected compressor runtime; comparative only" : groundwaterAuxiliaryBasis is null ? null : (nominalPerSystem > 0.0 ? "INHERITED_NOMINAL_GENERATOR_EQUIVALENT_HOURS_NOT_HP_HYDRONIC_SCHEDULE" : "INHERITED_EQ76_BUILDING_DESIGN_POWER_EQUIVALENT_HOURS_NOT_HP_HYDRONIC_SCHEDULE"),
                GroundwaterHydronicPumpRuntimeSourceClosed = groundwaterAuxiliaryBasis is null ? null : false,
                HeatPumpActualRuntimeHours = groundwaterAuxiliaryBasis?.HeatingRuntimeHours[i],
                HeatPumpNormPointCop = groundwaterAuxiliaryBasis?.NominalCop,
                HeatPumpNormPointThermalPowerKilowatts = groundwaterAuxiliaryBasis?.NominalThermalPowerKilowatts,
                HeatPumpNormPointElectricalPowerKilowatts = groundwaterAuxiliaryBasis?.NominalElectricalPowerKilowatts,
                HeatPumpSourcePumpPowerKilowatts = groundwaterAuxiliaryBasis?.StandardPumpPowerKilowatts
            };
        }

        var aggregateH = Enumerable.Range(0, 12).Select(i => hTotal[i] + hpAux[i] + solarAux[i]).ToArray();
        var conventionalGeneratorSourceClosed = H5056ConventionalGeneratorSourceSemantics.SourceSemanticsClosedForPreset(metadata.Preset);
        var heatPumpSourceClosed = !metadata.Features.HasFlag(H5056SystemFeature.HeatPump)
            || metadata.Preset == H5056HeatingDhwPreset.MfhGasHeatPump
            || (metadata.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump && defaults.SourceInputsClosed && groundwaterAuxiliaryBasis is null); // COP test-boundary share is still open for the Table45 fixture.
        var solarThermalSourceClosed = H5056SolarThermalSourceSemantics.SourceSemanticsClosedForPreset(metadata.Preset);
        var diagnostics = new H5056AuxiliaryEnergyDiagnostics(
            solarBufferOwner is not null ? row.Source+"; connected common solar buffer boiler fan and screw; Eq249/252 interpretation open" :
            solarFanOperatingDays is not null ? row.Source + "; REF5X conditional combined boiler runtime, separate screw/fan duration and reference ventilation calendar" : diagnosticTertiarySharedHydronicRuntime ? preAux.Source + "; B12G conditional shared Eq108 hydronic runtime" : !preAux.SourceClosed && preAux.Source.Contains("B12G conditional") ? preAux.Source :
            diagnosticBivalentJointTimebase ? row.Source + "; B11G validation-only A/W; no brine or groundwater pump; external auxiliaries and hydronic runtimes open" :
            referenceIntervalHeatingRuntime is not null ? row.Source + "; REF5M reference-only interval runtime; Eq243 normative applicability remains open" :
            diagnosticAirWaterCrossClassTimebase ? row.Source + "; B11E validation-only air/water reference; Eq23 period-qualified receipt, Eq243 pump-runtime boundary open" :
            boilerDuty is not null ? row.Source+"; "+boilerDuty.Source :
            diagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime ? row.Source + "; B8C validation-only burner calendar bound and distinct screw runtime" :
            diagnosticCombinedBoilerAuxiliaryOwnership ? row.Source + "; B8B validation-only shared boiler auxiliaries and combined charging rating" :
            diagnosticSharedSecondaryExchangerPump ? row.Source + "; B7H validation-only shared-pump Eq.108 full runtime; no separate DHW exchanger pump" :
            diagnosticCombinedSecondaryExchangerRuntime ? row.Source + "; B7D validation-only Eq.108 runtime allocation" :
            actualHeatingRating is not null ? row.Source + "; declared actual P_H,KN: " + actualHeatingRating.SourceId : row.Source,
            groundwaterEquipment is null && solarBufferOwner is null && actualHeatingRating is null && solarFanOperatingDays is null && !sharedDrive && !diagnosticMaximumReferenceCombinedRuntime && !diagnosticCombinedSecondaryExchangerRuntime && row.SourceTranscribed && preAux.SourceClosed && conventionalGeneratorSourceClosed && heatPumpSourceClosed && solarThermalSourceClosed,
            new(dhwWv), new(dhwWs), new(dhwWt), new(dhwGen), new(dhwTotal),
            new(hWa), new(hWvHw), new(hWvLh), new(hWs), new(hGen), new(hTotal),
            new(hpAux), new(solarAux), new(total), new(qTwWvCredit), new(qTwWtCredit), new(qHVp), new(qTwVp), months);
        return new(new MonthlyValues<EnergyKWh>(aggregateH), new MonthlyValues<EnergyKWh>(dhwTotal), diagnostics);
    }
}
