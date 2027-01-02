using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056HeatingGenerationMonthDiagnostic(
    int Month,
    double RequiredHeatingKilowattHours,
    double RequiredDhwKilowattHours,
    double RoomHeaterBasisQhStarKilowattHours,
    double RequiredCombinedKilowattHours,
    double HeatingShare,
    double DhwShare,
    double NominalPowerPerSystemKilowatts,
    double DhwNominalPowerPerSystemKilowatts,
    double DhwStorageBridgeMinutes,
    double DhwCyclingFactor,
    double AvailableHours,
    double LoadFactor,
    double RuntimeHours,
    double StandbyHours,
    double MeanHeatingCircuitTemperatureCelsius,
    double DhwTemperatureBasisCelsius,
    double CombinedBoilerMeanTemperatureCelsius,
    double GeneratorRoomTemperatureCelsius,
    H5056CombinedBoilerDhwTemperatureBasis CombinedBoilerDhwTemperatureBasis,
    double Eta100,
    double Eta30,
    double StandbyLossFraction,
    double BoilerOrHeatExchangerLossKilowattHours,
    double SecondaryHeatExchangerLossKilowattHours,
    double TertiaryHeatExchangerLossKilowattHours,
    double HeatingCyclingLossKilowattHours,
    double DhwCyclingLossKilowattHours,
    double CombinedCyclingLossKilowattHours,
    double HeatingGenerationLossKilowattHours,
    double DhwGenerationLossKilowattHours,
    string Branch,
    H5056Eq114SourceStatus Eq114SourceStatus,
    bool Eq114PrintedStorageTemperatureIsDefined,
    double CombinedGenerationLossBeforeAllocationKilowattHours,
    double CombinedLossAllocationIdentityDeltaKilowattHours)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public double? DisplacedHotReadinessKwh {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public double? DisplacedCalendarCyclingKwh {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public double? DeliveredSolarKwh {get;internal init;}
    /// <summary>Volume used by Eq.(53); zero means no DHW store.</summary>
    public double DhwCyclingStorageVolumePerSystemLitres { get; init; }
    public string DhwCyclingStorageVolumeSource { get; init; } = "Unspecified";
    // REF6P non-posting provenance for independent conversion-loss reconstruction.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pEffectiveUnitMultiplier"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pEffectiveUnitMultiplier")] public double EffectiveUnitMultiplier { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pHigherToLowerHeatingValueFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pHigherToLowerHeatingValueFactor")] public double HigherToLowerHeatingValueFactor { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pModulating"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pModulating")] public bool Modulating { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pRoomHeaterExpenditureFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pRoomHeaterExpenditureFactor")] public double RoomHeaterExpenditureFactor { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pHeatingCyclingFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pHeatingCyclingFactor")] public double HeatingCyclingFactor { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pCarrierFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pCarrierFactor")] public double CarrierFactor { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pOverheatFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pOverheatFactor")] public double OverheatFactor { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pCombinedExchangerStandby"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pCombinedExchangerStandby")] public double CombinedExchangerStandby { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6pCombinedStandbyRating"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6pCombinedStandbyRating")] public double CombinedStandbyRating { get; init; }

}

public sealed record H5056HeatingGenerationDiagnostics(
    H5056HeatingGenerationRoute Route,
    int SystemUnitCount,
    string Source,
    string NoStorageInterpretationId,
    string NoStorageCombinedTemperatureInterpretationId,
    string RoomHeaterQhStarInterpretationId,
    string RoomHeaterDedicatedLossRouteInterpretationId,
    H5056CombinedHeatExchangerPowerResolution? CombinedHeatExchangerPowerResolution,
    MonthlyValues<EnergyKWh> RequiredHeatingEnergy,
    MonthlyValues<EnergyKWh> RequiredDhwEnergy,
    IReadOnlyList<H5056HeatingGenerationMonthDiagnostic> Months);

internal sealed record H5056HeatingGenerationCalculation(
    MonthlyValues<EnergyKWh> HeatingGenerationLosses,
    MonthlyValues<EnergyKWh> DhwGenerationLosses,
    H5056HeatingGenerationDiagnostics Diagnostics,
    bool SourceClosed);

internal static class H5056HeatingGenerationCalculator
{
    public const string NoStorageInterpretationId = H5056HeatingGenerationInterpretationProfiles.NoStorageCyclingLimit;
    public const string NoStorageCombinedTemperatureInterpretationId = H5056HeatingGenerationInterpretationProfiles.NoStorageEq114Reconciliation;
    public const string CombinedLossAllocationInterpretationId = H5056HeatingGenerationInterpretationProfiles.CombinedLossAllocation;
    public const string RoomHeaterQhStarInterpretationId = H5056HeatingGenerationInterpretationProfiles.RoomHeaterQhStarBinding;
    public const string RoomHeaterDedicatedLossRouteInterpretationId = H5056HeatingGenerationInterpretationProfiles.RoomHeaterDedicatedLossRoute;

    public static H5056HeatingGenerationCalculation Calculate(
        H5056HeatingGenerationInput row,
        IReadOnlyList<double> requiredHeating,
        IReadOnlyList<double> requiredDhw,
        IReadOnlyList<double> roomHeaterBasisQhStar,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        double dailyHeatingHours,
        IReadOnlyList<double> meanHeatingCircuitTemperatureCelsius,
        IReadOnlyList<double> outdoorTemperatureCelsius,
        double referenceFloorAreaSquareMetres,
        double dailyDhwWhPerSquareMetre,
        double conditionedTemperatureCelsius,
        double dhwStorageMeanTemperatureCelsius,
        IReadOnlyList<double> dhwMeanPipeTemperatureCelsius,
        double higherToLowerHeatingValueFactor,
        double? nominalPowerOverrideKilowatts = null,
        H5056CombinedHeatExchangerPowerResolution? combinedHeatExchangerPowerResolution = null,
        double? resolvedDhwStorageVolumePerSystemLitres = null,
        bool diagnosticStoredCombinedBoilerSharedCycling = false,
        bool diagnosticLocalInstantaneousBoiler = false,
        bool singleFamilyHouse = false, bool diagnosticMaximumReferenceCombinedRuntime = false, bool diagnosticSolarZeroDemandShutdown = false, double? standbyRatingPerUnit = null, bool diagnosticTertiaryOnly = false, double? sharedBufferLitres = null, H5056ActualDhwServiceRating? actualDhwServiceRating = null,H5056CombinedBoilerOperation? boilerDuty=null,
        IReadOnlyList<double>? solarDisplacement=null,
        IReadOnlyList<H5056ChpPhysicalDispatch.Receipt>? heatLedShutdown=null)
    {
        if(heatLedShutdown is not null && (solarDisplacement is not null || diagnosticSolarZeroDemandShutdown ||
            heatLedShutdown.Count!=12 || !row.IsCombined || !row.IsBoiler || row.SystemUnitCount!=1 ||
            row.Fuel!=H5056BoilerFuel.Gas))
            throw new InvalidOperationException("Competing or inconsistent heat-led backup control.");
        if(solarDisplacement is not null &&
           (solarDisplacement.Count!=12||solarDisplacement.Any(v=>!double.IsFinite(v)||v<0)||
            !row.IsCombined||!row.IsBoiler||row.SystemUnitCount!=1||diagnosticSolarZeroDemandShutdown))
            throw new InvalidOperationException("Invalid solar-supported boiler operating boundary.");
        row.ValidateCombinedBoilerTemperatureBoundary(diagnosticLocalInstantaneousBoiler);
        if (requiredHeating.Count != 12 || requiredDhw.Count != 12 || roomHeaterBasisQhStar.Count != 12 || heatingDays.Count != 12 || usageDays.Count != 12 ||
            meanHeatingCircuitTemperatureCelsius.Count != 12 || outdoorTemperatureCelsius.Count != 12 || dhwMeanPipeTemperatureCelsius.Count != 12)
            throw new ArgumentException("QH,WB generation requires twelve monthly values.");
        if (row.SystemUnitCount <= 0) throw new ArgumentOutOfRangeException(nameof(row.SystemUnitCount));
        if (!double.IsFinite(dailyHeatingHours) || dailyHeatingHours <= 0.0 || dailyHeatingHours > 24.0)
            throw new ArgumentOutOfRangeException(nameof(dailyHeatingHours));

        var units = row.SystemUnitCount;
        var bfPerSystem = referenceFloorAreaSquareMetres / units;
        var nominalPerSystem = nominalPowerOverrideKilowatts is { } ov && ov > 0.0 ? ov / units : row.NominalPowerPerSystemKilowatts;
        var annualRequiredHPerSystem = requiredHeating.Sum() / units;
        var annualHeatingDays = heatingDays.Sum();
        var carrier = row.Fuel switch { H5056BoilerFuel.Gas => 0.25, H5056BoilerFuel.Oil => 0.35, H5056BoilerFuel.Solid => 0.50, _ => 0.0 };
        var overheat = row.Modulating ? 0.50 : 0.70;
        var hFeh = row.IsBoiler ? H5056NormativeEquationKernel.Table35HeatingCyclingFactor(bfPerSystem, 0.0) : 0.0;
        if (resolvedDhwStorageVolumePerSystemLitres is { } volume &&
            (!double.IsFinite(volume) || volume < 0 || (row.HasDhwStorage ? volume <= 0 : volume != 0)))
            throw new InvalidOperationException("EAW-H5056-EQ53-VOLUME: resolved storage volume conflicts with generator DHW storage topology.");
        var dhwStorageVolume = resolvedDhwStorageVolumePerSystemLitres ??
            (row.HasDhwStorage ? Math.Max(175.0, 1.75 * bfPerSystem) : 0.0);
        var dhwVolumeSource = resolvedDhwStorageVolumePerSystemLitres.HasValue
            ? "Resolved DHW loss topology" : "Legacy default (no resolved DHW topology supplied)";
        // Eq. (53) is explicitly based on the DHW nominal power P_TW,KN.  A combined
        // boiler's P_kom,KN remains the power basis of Eq. (101)/(107)/(117), but it
        // must not silently replace P_TW,KN in the DHW cycling branch.  When H 5056-2
        // leaves P_TW,KN blank, the default is reconstructed by Eq. (43)/(44).
        if (actualDhwServiceRating is not null && (diagnosticStoredCombinedBoilerSharedCycling || diagnosticMaximumReferenceCombinedRuntime || diagnosticLocalInstantaneousBoiler || diagnosticSolarZeroDemandShutdown || sharedBufferLitres.HasValue))
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-007: competing diagnostic rating/cycling boundary.");
        var dhwNominalPowerPerSystem = actualDhwServiceRating?.ResolveForBoiler(row, nominalPerSystem) ?? (row.HasDhwStorage
            ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(bfPerSystem, dailyDhwWhPerSquareMetre)
            : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bfPerSystem, dailyDhwWhPerSquareMetre));
        if (actualDhwServiceRating is not null) row = row with { Source = row.Source + "; declared actual P_TW,KN: " + actualDhwServiceRating.SourceId };
        // A truly heating-only separate boiler has no Eq.(53) DHW service, storage or
        // nominal rating. Preserve all positive-DHW routes and their source guards.
        bool absentDhw = row.Route == H5056HeatingGenerationRoute.SeparateBoiler && !row.HasDhwStorage &&
            actualDhwServiceRating is null && dailyDhwWhPerSquareMetre == 0 && requiredDhw.All(v => v == 0);
        var dhwBridge = row.IsBoiler && !absentDhw ? H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(dhwStorageVolume, dhwNominalPowerPerSystem) : 0.0;
        var twFeh = row.IsBoiler && !absentDhw ? H5056NormativeEquationKernel.Table19DhwCyclingFactor(bfPerSystem, dhwBridge) : 0.0;
        // B8C hypothesis: one stored combined boiler, one Table 35 cycling state.
        // Dedicated DHW nominal power remains separately reported; only the cycling
        // bridge uses combined nominal power. No oracle values enter this operator.
        if(boilerDuty is not null&&(diagnosticStoredCombinedBoilerSharedCycling||diagnosticLocalInstantaneousBoiler||
           diagnosticMaximumReferenceCombinedRuntime||diagnosticSolarZeroDemandShutdown||sharedBufferLitres.HasValue||
           actualDhwServiceRating is not null||nominalPowerOverrideKilowatts.HasValue||
           boilerDuty.RatedKw!=nominalPerSystem||boilerDuty.Stored!=row.HasDhwStorage))
            throw new InvalidOperationException("Shared boiler cycle has competing rating or storage ownership.");
        if (boilerDuty is {Stored:true} || diagnosticStoredCombinedBoilerSharedCycling || (diagnosticMaximumReferenceCombinedRuntime && row.IsBoiler))
        {
            if (row.Route != H5056HeatingGenerationRoute.CombinedBoiler || !row.Modulating || units != 1 ||
                !row.HasDhwStorage || !resolvedDhwStorageVolumePerSystemLitres.HasValue || (nominalPowerOverrideKilowatts.HasValue && !diagnosticMaximumReferenceCombinedRuntime) ||
                row.Fuel is not (H5056BoilerFuel.Gas or H5056BoilerFuel.Solid))
                throw new InvalidOperationException("EAW-H5056-B8C: shared cycling requires a resolved single stored combined boiler.");
            dhwBridge = H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(dhwStorageVolume, nominalPerSystem);
            hFeh = H5056NormativeEquationKernel.Table35HeatingCyclingFactorWithFinalCap(bfPerSystem, dhwBridge);
            twFeh = hFeh;
            dhwVolumeSource += boilerDuty?.Source??"; B8C shared Table35 bridge on Pkom,KN (validation only)";
        }
        if (boilerDuty is {Stored:false} || diagnosticLocalInstantaneousBoiler)
        {
            if (diagnosticStoredCombinedBoilerSharedCycling || row.Route != H5056HeatingGenerationRoute.CombinedBoiler ||
                !row.Modulating || row.Fuel != H5056BoilerFuel.Gas || row.HasDhwStorage || units != 1 ||
                resolvedDhwStorageVolumePerSystemLitres != 0 || nominalPowerOverrideKilowatts.HasValue || nominalPerSystem != 24)
                throw new InvalidOperationException("EAW-H5056-B8D: single resolved storage-free 24 kW gas boiler required.");
            hFeh = H5056NormativeEquationKernel.Table35HeatingCyclingFactorWithFinalCap(bfPerSystem, 0.0);
            twFeh = hFeh;
            dhwVolumeSource += boilerDuty?.Source??"; B8D local instantaneous shared Table35 state; no storage (validation only)";
            row = row with { CombinedBoilerDhwTemperatureBasis = H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwServiceTemperatureDiagnostic,
                Source = row.Source + (boilerDuty?.Source??"; B8D branch-only topology and Eq114 service-temperature hypothesis (validation only)") };
        }
        if (sharedBufferLitres is double buffer)
        {
            if ((!diagnosticSolarZeroDemandShutdown&&solarDisplacement is null) || row.Route!=H5056HeatingGenerationRoute.CombinedBoiler || !row.Modulating || row.HasDhwStorage || row.Fuel!=H5056BoilerFuel.Solid || units!=1 || (solarDisplacement is null&&nominalPerSystem!=25) || buffer<=0 || !double.IsFinite(buffer)) throw new InvalidOperationException("REF5X shared solar buffer scope");
            dhwBridge=H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(buffer,nominalPerSystem);
            hFeh=twFeh=H5056NormativeEquationKernel.Table35HeatingCyclingFactor(bfPerSystem,dhwBridge);
            dhwVolumeSource+=solarDisplacement is null
                ?"; REF5X shared heating buffer Table35 (diagnostic, no independent DHW vessel)"
                :"; connected solar buffer Table35 cycling bridge (source interpretation open)";
        }
        var dhwTransferPower = row.Route is H5056HeatingGenerationRoute.CombinedDistrictTertiary or H5056HeatingGenerationRoute.SeparateDistrictTertiary
            ? (row.HasDhwStorage
                ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(bfPerSystem, dailyDhwWhPerSquareMetre)
                : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bfPerSystem, dailyDhwWhPerSquareMetre))
            : 0.0;
        // Eq. (99) requires PH,WT. For a separate tertiary route this must be a typed
        // exchanger rating (or an explicit heating-power override); it is not the DHW rating.
        var heatingTransferPower = row.Route == H5056HeatingGenerationRoute.SeparateDistrictTertiary
            ? nominalPerSystem
            : 0.0;
        var combinedTransferPower = row.Route == H5056HeatingGenerationRoute.CombinedDistrictTertiary
            ? combinedHeatExchangerPowerResolution?.CombinedTransferPowerPerSystemKilowatts
                ?? throw new InvalidOperationException("EAW-H5056-PKOMWT-003: combined tertiary generation requires the resolved Pkom,WT contract.")
            : 0.0;
        if (row.Route == H5056HeatingGenerationRoute.CombinedDistrictTertiary &&
            Math.Abs(combinedHeatExchangerPowerResolution!.DhwTransferPowerPerSystemKilowatts - dhwTransferPower) > 1e-9)
            throw new InvalidOperationException("EAW-H5056-PKOMWT-004: PTW,WT differs between the DHW and combined-exchanger contracts.");
        var dhwExchangerStandby = dhwTransferPower > 0.0
            ? H5056NormativeEquationKernel.Table39To40HeatExchangerStandbyLoss(dhwTransferPower, row.HeatExchangerInsulated)
            : 0.0;
        var heatingExchangerStandby = heatingTransferPower > 0.0
            ? H5056NormativeEquationKernel.Table39To40HeatExchangerStandbyLoss(heatingTransferPower, row.HeatExchangerInsulated)
            : 0.0;
        if (standbyRatingPerUnit.HasValue && (row.Route != H5056HeatingGenerationRoute.CombinedDistrictTertiary || !double.IsFinite(standbyRatingPerUnit.Value) || standbyRatingPerUnit<=0)) throw new InvalidOperationException("REF5S standby rating scope");
        if (diagnosticTertiaryOnly && (!standbyRatingPerUnit.HasValue || row.Route != H5056HeatingGenerationRoute.CombinedDistrictTertiary)) throw new InvalidOperationException("REF5T tertiary-only route scope");
        var standbyRating = standbyRatingPerUnit ?? combinedTransferPower;
        var combinedExchangerStandby = standbyRating > 0.0
            ? H5056NormativeEquationKernel.Table39To40HeatExchangerStandbyLoss(standbyRating, row.HeatExchangerInsulated)
            : 0.0;

        var hLoss = new double[12];
        var twLoss = new double[12];
        var months = new H5056HeatingGenerationMonthDiagnostic[12];

        for (var i = 0; i < 12; i++)
        {
            var qh = Math.Max(0.0, requiredHeating[i]);
            var qt = Math.Max(0.0, requiredDhw[i]);
            var qhRoom = Math.Max(0.0, roomHeaterBasisQhStar[i]);
            var qc = qh + qt;
            var shares = H5056NormativeEquationKernel.Eq9To12DemandShares(qh, qt);
            double available = 0, load = 0, runtime = 0, standby = 0, eta100 = 0, eta30 = 0, qbb = 0;
            double dhwTemperatureBasis = 0, combinedBoilerMeanTemperature = 0, generatorRoomTemperature = 0;
            double principal = 0, secondaryHeatExchangerLoss = 0, tertiaryHeatExchangerLoss = 0, cycH = 0, cycTw = 0, cycCombined = 0;
            double combinedLossBeforeAllocation = 0, allocationIdentityDelta = 0;
            double? displacedReadiness=null,displacedCycling=null;
            var branch = row.Route.ToString();

            switch (row.Route)
            {
                case H5056HeatingGenerationRoute.RoomHeaterOrStove:
                    hLoss[i] = H5056NormativeEquationKernel.Eq94RoomHeaterOrStoveLoss(row.RoomHeaterEnergyExpenditureFactor, qhRoom);
                    twLoss[i] = H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(qt);
                    principal = hLoss[i] + twLoss[i];
                    break;

                case H5056HeatingGenerationRoute.CombinedDistrictSecondary:
                    secondaryHeatExchangerLoss = H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(qc);
                    principal = secondaryHeatExchangerLoss;
                    var secondaryAllocation = H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(principal, qh, qt);
                    combinedLossBeforeAllocation = secondaryAllocation.TotalCombinedGenerationLossKilowattHours;
                    allocationIdentityDelta = secondaryAllocation.AllocationIdentityDeltaKilowattHours;
                    hLoss[i] = secondaryAllocation.HeatingAllocatedLossKilowattHours;
                    twLoss[i] = secondaryAllocation.DhwAllocatedLossKilowattHours;
                    break;

                case H5056HeatingGenerationRoute.SeparateDistrictSecondary:
                    hLoss[i] = H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(qh);
                    twLoss[i] = H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(qt);
                    secondaryHeatExchangerLoss = hLoss[i] + twLoss[i];
                    principal = secondaryHeatExchangerLoss;
                    break;

                case H5056HeatingGenerationRoute.CombinedDistrictTertiary:
                    available = Math.Max(usageDays[i], heatingDays[i]);
                    secondaryHeatExchangerLoss = diagnosticTertiaryOnly ? 0 : H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(qc);
                    tertiaryHeatExchangerLoss = units * H5056NormativeEquationKernel.Eq122TertiaryCombinedHeatExchangerLoss(combinedExchangerStandby, standbyRating, available);
                    principal = secondaryHeatExchangerLoss + tertiaryHeatExchangerLoss; // Eq. (120) = Eq. (121) + Eq. (122)
                    var tertiaryAllocation = H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(principal, qh, qt);
                    combinedLossBeforeAllocation = tertiaryAllocation.TotalCombinedGenerationLossKilowattHours;
                    allocationIdentityDelta = tertiaryAllocation.AllocationIdentityDeltaKilowattHours;
                    hLoss[i] = tertiaryAllocation.HeatingAllocatedLossKilowattHours;
                    twLoss[i] = tertiaryAllocation.DhwAllocatedLossKilowattHours;
                    runtime = combinedTransferPower > 0 ? qc / (units * combinedTransferPower) : 0.0;
                    break;

                case H5056HeatingGenerationRoute.SeparateDistrictTertiary:
                    var perSystemH = qh / units;
                    var perSystemTw = qt / units;
                    if (heatingTransferPower <= 0.0)
                        throw new InvalidOperationException($"Eq. (99) requires a positive typed PH,WT for {row.Source}.");
                    hLoss[i] = units * H5056NormativeEquationKernel.Eq99TertiaryHeatingHeatExchangerLoss(heatingExchangerStandby, heatingTransferPower, heatingDays[i]);
                    twLoss[i] = units * H5056NormativeEquationKernel.Eq122TertiaryCombinedHeatExchangerLoss(dhwExchangerStandby, dhwTransferPower, usageDays[i]);
                    principal = hLoss[i] + twLoss[i];
                    runtime = (heatingTransferPower > 0 ? perSystemH / heatingTransferPower : 0.0)
                              + (dhwTransferPower > 0 ? perSystemTw / dhwTransferPower : 0.0);
                    break;

                case H5056HeatingGenerationRoute.CombinedBoiler:
                case H5056HeatingGenerationRoute.SeparateBoiler:
                    if (nominalPerSystem <= 0.0) throw new InvalidOperationException($"Nominal boiler power is not positive for {row.Source}.");
                    var qPer = (row.IsCombined ? qc : qh) / units;
                    var eff = H5056NormativeEquationKernel.Eq325To327BoilerDefaults(nominalPerSystem,
                        row.EfficiencyA,row.EfficiencyB,row.EfficiencyC,row.EfficiencyD,row.StandbyE,row.StandbyF);
                    eta100 = eff.Eta100; eta30 = eff.Eta30;
                    available = row.IsCombined ? Math.Max(usageDays[i], heatingDays[i]) * 24.0 : heatingDays[i] * dailyHeatingHours;
                    dhwTemperatureBasis = row.CombinedBoilerDhwTemperatureBasis switch
                    {
                        H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16 => dhwStorageMeanTemperatureCelsius,
                        H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy => dhwMeanPipeTemperatureCelsius[i],
                        H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwServiceTemperatureDiagnostic => boilerDuty?.DrawTemperature??H5056InstantaneousBoilerDiagnostic.DhwServiceTemperature(singleFamilyHouse),
                        _ => 0.0,
                    };
                    combinedBoilerMeanTemperature = row.IsCombined
                        ? H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(
                            meanHeatingCircuitTemperatureCelsius[i], dhwTemperatureBasis, shares.DhwShare)
                        : Math.Max(40.0, meanHeatingCircuitTemperatureCelsius[i]);
                    generatorRoomTemperature = row.Placement == H5056BoilerPlacement.Conditioned
                        ? conditionedTemperatureCelsius
                        : 0.5 * (outdoorTemperatureCelsius[i] + conditionedTemperatureCelsius);
                    qbb = H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(
                        eff.QbbPb, combinedBoilerMeanTemperature, generatorRoomTemperature);
                    load = H5056NormativeEquationKernel.Eq91Or117LoadFactor(qPer, available, nominalPerSystem);
                    runtime = H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(qPer, nominalPerSystem);
                    standby = row.IsCombined
                        ? H5056NormativeEquationKernel.Eq109CombinedStandbyHours(usageDays[i], heatingDays[i], runtime)
                        : H5056NormativeEquationKernel.Eq81HeatingStandbyHours(heatingDays[i], dailyHeatingHours, runtime);
                    var boiler=H5056PhysicalThermalOperation.BoilerLoss(row.Modulating,nominalPerSystem,available,load,
                        runtime,standby,higherToLowerHeatingValueFactor,eta100,eta30,qbb);
                    principal = units * boiler.Total;
                    cycH = units * H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(carrier, overheat, hFeh,
                        heatingDays[i], annualHeatingDays, annualRequiredHPerSystem);
                    cycTw = units * H5056NormativeEquationKernel.Eq52DhwCyclingLoss(carrier, overheat, twFeh, qt / units);
                    if (row.IsCombined)
                    {
                        cycCombined = 0.60 * (cycH + cycTw); // Eq. (118)
                        var total = principal + cycCombined;
                        var displaced=heatLedShutdown is null ? solarDisplacement?[i] :
                            heatLedShutdown[i].HeatingKilowattHours+heatLedShutdown[i].DhwKilowattHours;
                        if (qh == 0.0 && qt == 0.0 && (diagnosticSolarZeroDemandShutdown ||
                            (displaced is >0 &&
                             runtime==0 && cycH>=0 && cycTw==0 && principal>=0 && double.IsFinite(total))))
                        {
                            // Conditional cold shutdown, not a deletion of operating losses. Retain the rejected hot-readiness counterfactual.
                            if(displaced is not null)
                            {
                                // Eq.92 distributes an annual heating term over heating days.
                                // It is not evidence that the displaced burner actually cycled.
                                displacedReadiness=principal;
                                displacedCycling=cycCombined;
                            }
                            branch += heatLedShutdown is not null
                                ? FormattableString.Invariant($"; CHP-displaced backup cold shutdown; delivered={displaced:R} kWh")
                                : solarDisplacement is null
                                ? FormattableString.Invariant($"; B12F cold shutdown hypothesis; hot-readiness counterfactual={total:R} kWh")
                                : FormattableString.Invariant($"; solar-displaced cold shutdown (conditional); delivered={solarDisplacement[i]:R} kWh; hot-readiness={principal:R} kWh; calendar cycling={cycCombined:R} kWh (counterfactual)");
                            available = standby = principal = cycH = cycTw = cycCombined = total = 0.0;
                        }
                        if (total > 0.0 && qh == 0.0 && qt == 0.0)
                            throw new H5056UnallocatedCombinedGenerationLossException(total, FormattableString.Invariant(
                                $"A positive Qkom,WB cannot be allocated when QH*=QTW*=0. Month={i+1}; qH={qh:R}; qTW={qt:R}; principal={principal:R} kWh; cycling={cycCombined:R} kWh; available={available:R} h; runtime={runtime:R} h; standby={standby:R} h; nominal={nominalPerSystem:R} kW; standbyFraction={qbb:R}; boilerTemperature={combinedBoilerMeanTemperature:R} C; roomTemperature={generatorRoomTemperature:R} C."), i+1);
                        var boilerAllocation = H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(total, qh, qt);
                        combinedLossBeforeAllocation = boilerAllocation.TotalCombinedGenerationLossKilowattHours;
                        allocationIdentityDelta = boilerAllocation.AllocationIdentityDeltaKilowattHours;
                        hLoss[i] = boilerAllocation.HeatingAllocatedLossKilowattHours;
                        twLoss[i] = boilerAllocation.DhwAllocatedLossKilowattHours;
                    }
                    else
                    {
                        hLoss[i] = principal + cycH;
                        twLoss[i] = H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(qt);
                    }
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(row.Route), row.Route, "Unsupported QH,WB generation route.");
            }

            months[i] = new H5056HeatingGenerationMonthDiagnostic(i+1,qh,qt,qhRoom,qc,shares.HeatingShare,shares.DhwShare,
                nominalPerSystem,dhwNominalPowerPerSystem,dhwBridge,twFeh,available,load,runtime,standby,meanHeatingCircuitTemperatureCelsius[i],
                dhwTemperatureBasis,combinedBoilerMeanTemperature,generatorRoomTemperature,row.CombinedBoilerDhwTemperatureBasis,
                eta100,eta30,qbb,principal,secondaryHeatExchangerLoss,tertiaryHeatExchangerLoss,cycH,cycTw,cycCombined,hLoss[i],twLoss[i],branch,
                row.Eq114SourceStatus,row.Eq114PrintedStorageTemperatureIsDefined,
                combinedLossBeforeAllocation,allocationIdentityDelta)
            {
                DisplacedHotReadinessKwh=displacedReadiness,DisplacedCalendarCyclingKwh=displacedCycling,
                DeliveredSolarKwh=solarDisplacement?[i],
                DhwCyclingStorageVolumePerSystemLitres = sharedBufferLitres ?? dhwStorageVolume,
                DhwCyclingStorageVolumeSource = dhwVolumeSource,
                EffectiveUnitMultiplier = units,
                HigherToLowerHeatingValueFactor = higherToLowerHeatingValueFactor,
                Modulating = row.Modulating,
                RoomHeaterExpenditureFactor = row.RoomHeaterEnergyExpenditureFactor,
                HeatingCyclingFactor = hFeh,
                CarrierFactor = carrier,
                OverheatFactor = overheat,
                CombinedExchangerStandby = combinedExchangerStandby,
                CombinedStandbyRating = standbyRating
            };
        }

        var diagnostics = new H5056HeatingGenerationDiagnostics(row.Route,units,row.Source,NoStorageInterpretationId,NoStorageCombinedTemperatureInterpretationId,RoomHeaterQhStarInterpretationId,RoomHeaterDedicatedLossRouteInterpretationId,
            combinedHeatExchangerPowerResolution,
            new MonthlyValues<EnergyKWh>(requiredHeating),new MonthlyValues<EnergyKWh>(requiredDhw),months);
        var sourceClosed = boilerDuty is null && !sharedBufferLitres.HasValue && !standbyRatingPerUnit.HasValue && !diagnosticLocalInstantaneousBoiler && !diagnosticStoredCombinedBoilerSharedCycling && (row.Route != H5056HeatingGenerationRoute.CombinedBoiler
            || row.Eq114PrintedStorageTemperatureIsDefined);
        return new(new MonthlyValues<EnergyKWh>(hLoss),new MonthlyValues<EnergyKWh>(twLoss),diagnostics,sourceClosed);
    }
}
