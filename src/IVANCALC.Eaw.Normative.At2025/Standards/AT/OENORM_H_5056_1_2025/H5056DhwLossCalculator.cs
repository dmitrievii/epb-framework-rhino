using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056TwoPipeDhwDiagnostics(
    string RuntimeProfileId,
    string PowerInterpretationId,
    double HeatingHeatExchangerPowerPerSystemKilowatts,
    double DhwHeatExchangerPowerPerSystemKilowatts,
    double CombinedHeatExchangerPowerPerSystemKilowatts,
    H5056CombinedHeatExchangerPowerSourceStatus PowerSourceStatus,
    double PowerIdentityDeltaKilowatts,
    MonthlyValues<TemperatureCelsius> SharedPipeMeanTemperatureCelsius,
    IReadOnlyList<double> RuntimeFractions,
    MonthlyValues<EnergyKWh> FullTimeConditionedSharedLosses,
    MonthlyValues<EnergyKWh> FullTimeUnconditionedSharedLosses,
    MonthlyValues<EnergyKWh> WeightedConditionedSharedLosses,
    MonthlyValues<EnergyKWh> WeightedUnconditionedSharedLosses,
    string Source)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056TwoPipeEquationAuthority.GrossServiceReceipt>? GrossServiceMonths { get; init; }
}

/// <summary>Non-posting intermediate ledger for the ordinary two-pipe calculation.
/// Null stages are quantities absent from the source boundary or unavailable at this
/// calculator boundary. The ledger contains calculated production operands only and
/// never supplies an expected result or changes admission.</summary>
public sealed record H5056TwoPipeIntermediateLedger(
    IReadOnlyList<double?> UsefulHeatingKWh,
    IReadOnlyList<double?> UsefulDhwKWh,
    IReadOnlyList<double?> CommonPipeLossKWh,
    IReadOnlyList<double?> MeanPipeTemperatureCelsius,
    IReadOnlyList<double?> GrossDhwBeforeSharedLossKWh,
    IReadOnlyList<double?> Eq3RuntimeFraction,
    IReadOnlyList<double?> WeightedSharedLossKWh,
    IReadOnlyList<double?> StorageLossKWh,
    IReadOnlyList<double?> AuxiliaryCreditKWh,
    IReadOnlyList<double?> ConditionedRecoveryKWh,
    IReadOnlyList<double?> Eq38DhwAfterCreditKWh,
    IReadOnlyList<double?> CombinedTransferPowerKilowatts,
    IReadOnlyList<double?> HebAndFinalAuxiliaryKWh,
    string SourceNote)
{
    public const int StageCount = 13;
    public IReadOnlyList<double>? FinalHeatingAuxiliaryKWh { get; init; }
    public IReadOnlyList<double>? FinalDhwAuxiliaryKWh { get; init; }
}

public sealed record H5056DhwLossDiagnostics(
    H5056HeatingDhwPreset Preset,
    int SystemUnitCount,
    double GrossFloorAreaPerSystemSquareMetres,
    double ReferenceFloorAreaPerSystemSquareMetres,
    double TotalReferenceFloorAreaSquareMetres,
    double DistributionLengthPerSystemMetres,
    double RiserLengthPerSystemMetres,
    double CirculationDistributionLengthPerSystemMetres,
    double CirculationRiserLengthPerSystemMetres,
    double BranchLengthPerSystemMetres,
    double DistributionPipeHeatEmissionWattsPerMetreKelvin,
    double RiserPipeHeatEmissionWattsPerMetreKelvin,
    double CirculationPipeHeatEmissionWattsPerMetreKelvin,
    double DistributionEquivalentLengthFactor,
    double RiserEquivalentLengthFactor,
    double BranchTemperatureChangeLossWattsPerMetre,
    double StorageVolumePerSystemLitres,
    double StorageDailyStandbyLossPerSystemKilowattHours,
    double StorageConnectionLossPerSystemWattsPerKelvin,
    double StorageMeanTemperatureCelsius,
    MonthlyValues<TemperatureCelsius> MeanPipeTemperatureCelsius,
    MonthlyValues<EnergyKWh> EmissionLosses,
    MonthlyValues<EnergyKWh> ConditionedDistributionLosses,
    MonthlyValues<EnergyKWh> UnconditionedDistributionLosses,
    MonthlyValues<EnergyKWh> BranchTemperatureChangeLosses,
    MonthlyValues<EnergyKWh> DistributionLosses,
    MonthlyValues<EnergyKWh> ConditionedStorageLosses,
    MonthlyValues<EnergyKWh> UnconditionedStorageLosses,
    MonthlyValues<EnergyKWh> StorageLosses,
    MonthlyValues<EnergyKWh> RecoverableLosses,
    bool SourceClosed,
    string Source,
    H5056TwoPipeDhwDiagnostics? TwoPipe = null)
{
    public int StorageUnitCount { get; init; } = SystemUnitCount;
    public IReadOnlyList<H5056DhwPipeMonthReceipt>? PipeLedger { get; init; }
    public H5056TwoPipeIntermediateLedger? IntermediateLedger { get; init; }
}

public static class H5056DhwLossCalculator
{
    private static readonly double[] CalendarDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    public static H5056DhwLossDiagnostics Calculate(
        H5056HeatingDhwPreset preset,
        H5056DhwLossInput row,
        double totalGrossFloorAreaSquareMetres,
        double totalReferenceFloorAreaSquareMetres,
        IReadOnlyList<double> monthlyUsageDays,
        double dailyOperatingHours,
        IReadOnlyList<double> monthlyOutdoorTemperatureCelsius,
        double conditionedRoomTemperatureCelsius)
        => CalculateCore(preset, row, totalGrossFloorAreaSquareMetres, totalReferenceFloorAreaSquareMetres,
            monthlyUsageDays, dailyOperatingHours, monthlyOutdoorTemperatureCelsius, conditionedRoomTemperatureCelsius, null);

    /// <summary>Part 1 Annex C/§8.3 distribution component for an explicitly authored project.
    /// Narrow scope: one whole-building equivalent network with one indirect store and
    /// documented continuous operation under the Eq.29 usage calendar. No Part 2 runtime,
    /// mean dwelling multiplication, assumed pumps or generator admission. The supplied
    /// useful demands and return temperatures must come from the same building iteration.
    /// </summary>
    public static H5056DhwLossDiagnostics CalculateAnnexCProject(
        H5056DhwPhysicalTopology dhw,
        H5056HeatingDistributionAuthoringDefinition heating,
        double grossFloorAreaSquareMetres, double referenceFloorAreaSquareMetres,
        IReadOnlyList<double> usefulHeatingKWh, IReadOnlyList<double> usefulDhwKWh,
        IReadOnlyList<double> monthlyReturnCelsius,
        IReadOnlyList<double> monthlyOutdoorCelsius, double conditionedRoomCelsius,
        IReadOnlyList<double> documentedSharedOperatingHours, string operationEvidenceId)
    {
        ArgumentNullException.ThrowIfNull(dhw); ArgumentNullException.ThrowIfNull(heating);
        dhw.Validate(); heating.Validate();
        var row = dhw.LossInput;
        if (dhw.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator ||
            !row.ProjectDeclaredAndValidated || row.SourceTranscribed || string.IsNullOrWhiteSpace(row.Source) ||
            row.SystemUnitCount != 1 || row.GrossFloorAreaPerSystemSquareMetres.HasValue || row.LocalStorageUnitCount.HasValue ||
            !row.DistributionAndRiserApplicable || !row.HasCirculation || row.SingleFamilyHouse ||
            row.StorageType != H5056DhwStorageType.IndirectPost1994 || row.StorageHasElectricImmersionHeater || row.StorageHasSolarRegister ||
            row.StorageVolumeLitres is not > 0 || row.DistributionLengthMetres is not >= 0 || row.RiserLengthMetres is not >= 0 ||
            row.CirculationDistributionLengthMetres is not >= 0 || row.CirculationRiserLengthMetres is not >= 0 || row.BranchLengthMetres is not > 0 ||
            row.DistributionLengthMetres + row.RiserLengthMetres <= 0 || row.CirculationDistributionLengthMetres + row.CirculationRiserLengthMetres <= 0 ||
            row.DistributionLocation is not (H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned) ||
            row.RiserLocation is not (H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned) ||
            row.StorageLocation is not (H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned) ||
            heating.SharedTwoPipeDistribution != true || heating.DistributionLengthMetres != 0 || heating.RiserLengthMetres != 0 ||
            heating.BranchLengthMetres is not > 0 || string.IsNullOrWhiteSpace(heating.SourceId) ||
            heating.DesignFlowTemperatureCelsius is not > 0 || heating.DesignReturnTemperatureCelsius is not > 0 ||
            string.IsNullOrWhiteSpace(operationEvidenceId))
            throw new InvalidOperationException("EAW-H5056-ANNEXC-PROJECT-TOPOLOGY: explicit project dimensions, shared DHW ownership, indirect storage, local heating branches and documented continuous operation required.");
        var vectors = new[] { usefulHeatingKWh, usefulDhwKWh, monthlyReturnCelsius, monthlyOutdoorCelsius, documentedSharedOperatingHours };
        if (vectors.Any(v => v is null || v.Count != 12 || v.Any(x => !double.IsFinite(x))) ||
            !double.IsFinite(conditionedRoomCelsius) || !double.IsFinite(referenceFloorAreaSquareMetres) ||
            !double.IsFinite(grossFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0 || referenceFloorAreaSquareMetres > grossFloorAreaSquareMetres)
            throw new ArgumentException("EAW-H5056-ANNEXC-PROJECT-INPUT: twelve finite monthly project inputs and positive consistent areas required.");
        var operation = new TwoPipeOperatingAuthority.AnnexCMonth[12];
        for (var m = 0; m < 12; m++)
        {
            if (documentedSharedOperatingHours[m] != 24 * CalendarDays[m] || usefulHeatingKWh[m] < 0 || usefulDhwKWh[m] <= 0 ||
                monthlyReturnCelsius[m] < conditionedRoomCelsius || monthlyReturnCelsius[m] > heating.DesignReturnTemperatureCelsius.Value)
                throw new InvalidOperationException("EAW-H5056-ANNEXC-PROJECT-CALENDAR: continuous non-leap residential calendar, positive DHW and resolved heating returns required; do not infer Part 2 runtime.");
            operation[m] = TwoPipeOperatingAuthority.BindAnnexC(m, heating, usefulHeatingKWh[m],
                usefulDhwKWh[m], monthlyReturnCelsius[m], documentedSharedOperatingHours[m]);
            var mean = operation[m].TemperatureCelsius;
            // Avoid silent clipping of negative pipe heat transfer in the existing loss kernel.
            if (mean < conditionedRoomCelsius || mean < H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(monthlyOutdoorCelsius[m], conditionedRoomCelsius))
                throw new InvalidOperationException("EAW-H5056-ANNEXC-PROJECT-DELTA: signed pipe heat gains are outside this component scope.");
        }
        // The preset labels the service family only; every length, pipe/fitment and storage
        // parameter is supplied by the actual project row. Do not select any Part 2 table row.
        return CalculateCore(H5056HeatingDhwPreset.MfhDistrictHeating, row, grossFloorAreaSquareMetres,
            referenceFloorAreaSquareMetres, CalendarDays, 24, monthlyOutdoorCelsius, conditionedRoomCelsius, operation) with
        {
            Source = row.Source + "; " + H5056TwoPipeEquationAuthority.AnnexCSource + "; §8.3; Eq.(21),(28)-(36); continuous project calendar: " + operationEvidenceId +
                "; COMPONENT_ONLY, no whole-system admission; project topology: " + dhw.SourceId + "; heating: " + heating.SourceId
        };
    }

    /// <summary>Verify the existing Eq35/36 and Tables12–16 storage
    /// quantities against the physical topology and its own climate. Table13
    /// explicitly includes solar/HP tanks under indirectly heated DHW
    /// storage, hence the existing indirect Table12 standby formula applies.
    /// This is component evidence, not a whole-generator admission flag.
    /// Explicit authored volumes remain valid unless the caller requires
    /// the normative default for an independently constructed reference.</summary>
    public static bool VerifyStorageLosses(H5056DhwLossInput row,H5056DhwLossDiagnostics loss,
        IReadOnlyList<double> outdoor,double room,bool requireDefaultVolume=false)
    {
        if(row is null||loss is null||outdoor is null||outdoor.Count!=12||outdoor.Any(v=>!double.IsFinite(v))||
            !double.IsFinite(room)||row.SystemUnitCount<=0||loss.SystemUnitCount!=row.SystemUnitCount||
            loss.StorageUnitCount!=(row.LocalStorageUnitCount??row.SystemUnitCount)||loss.StorageUnitCount<=0||
            !double.IsFinite(loss.TotalReferenceFloorAreaSquareMetres)||loss.TotalReferenceFloorAreaSquareMetres<=0)
            return false;
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
        var bf=loss.TotalReferenceFloorAreaSquareMetres/loss.StorageUnitCount;
        var defaultVolume=H5056DhwLossCatalog.StorageVolumeLitres(row.StorageType,bf);
        var volume=row.StorageVolumeLitres??defaultVolume;
        if(!Near(loss.StorageVolumePerSystemLitres,volume)||requireDefaultVolume&&!Near(volume,defaultVolume)||
            !Near(loss.StorageDailyStandbyLossPerSystemKilowattHours,H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(row.StorageType,volume,bf))||
            !Near(loss.StorageConnectionLossPerSystemWattsPerKelvin,H5056DhwLossCatalog.StorageConnectionLossWattsPerKelvin(row))||
            !Near(loss.StorageMeanTemperatureCelsius,H5056DhwLossCatalog.StorageMeanTemperatureCelsius(row)))return false;
        if(row.StorageType!=H5056DhwStorageType.None&&
            row.StorageLocation is not (H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned))return false;
        for(int m=0;m<12;m++)
        {
            var conditioned=row.StorageLocation==H5056PipeLocation.Conditioned;
            var ambient=conditioned?room:H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(outdoor[m],room);
            var expected=row.StorageType==H5056DhwStorageType.None?0:
                loss.StorageUnitCount*H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.DomesticHotWater,
                    loss.StorageDailyStandbyLossPerSystemKilowattHours,loss.StorageConnectionLossPerSystemWattsPerKelvin,
                    loss.StorageMeanTemperatureCelsius,ambient,CalendarDays[m],conditioned).Total;
            if(!Near(loss.StorageLosses[m],expected)||!Near(loss.ConditionedStorageLosses[m],conditioned?expected:0)||
                !Near(loss.UnconditionedStorageLosses[m],conditioned?0:expected)||
                !Near(loss.RecoverableLosses[m],H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(
                    loss.EmissionLosses[m],loss.ConditionedDistributionLosses[m]+loss.BranchTemperatureChangeLosses[m],
                    loss.ConditionedStorageLosses[m],0)))return false;
        }
        return true;
    }

    private static H5056DhwLossDiagnostics CalculateCore(
        H5056HeatingDhwPreset preset, H5056DhwLossInput row,
        double totalGrossFloorAreaSquareMetres, double totalReferenceFloorAreaSquareMetres,
        IReadOnlyList<double> monthlyUsageDays, double dailyOperatingHours,
        IReadOnlyList<double> monthlyOutdoorTemperatureCelsius, double conditionedRoomTemperatureCelsius,
        IReadOnlyList<TwoPipeOperatingAuthority.AnnexCMonth>? sharedOperation)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(monthlyUsageDays);
        ArgumentNullException.ThrowIfNull(monthlyOutdoorTemperatureCelsius);
        if (monthlyUsageDays.Count != 12 || monthlyOutdoorTemperatureCelsius.Count != 12)
            throw new ArgumentException("DHW loss calculation requires twelve monthly values.");
        if (!double.IsFinite(totalGrossFloorAreaSquareMetres) || totalGrossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(totalGrossFloorAreaSquareMetres));
        if (!double.IsFinite(totalReferenceFloorAreaSquareMetres) || totalReferenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(totalReferenceFloorAreaSquareMetres));
        if (!double.IsFinite(dailyOperatingHours) || dailyOperatingHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(dailyOperatingHours));
        if (row.SystemUnitCount <= 0) throw new InvalidOperationException("DHW system-unit count must be positive.");

        var units = row.SystemUnitCount;
        var bgfPerSystem = row.GrossFloorAreaPerSystemSquareMetres ?? totalGrossFloorAreaSquareMetres / units;
        var bfPerSystem = row.GrossFloorAreaPerSystemSquareMetres.HasValue
            ? 0.8 * bgfPerSystem
            : totalReferenceFloorAreaSquareMetres / units;
        var totalBf = bfPerSystem * units;
        var storageUnits = row.LocalStorageUnitCount ?? units;
        if (storageUnits <= 0 || (row.LocalStorageUnitCount.HasValue && (row.SourceTranscribed || row.ProjectDeclaredAndValidated || row.StorageType == H5056DhwStorageType.None || units != 1)))
            throw new InvalidOperationException("REF5S: mixed storage ownership requires explicit non-admitted single-boundary topology and installed storage.");
        var storageBf = totalBf / storageUnits;

        var lengths = H5056PhysicalPipeLengths.ResolveDhw(row, bfPerSystem);
        var lDistribution = lengths.Distribution;
        var lRiser = lengths.Riser;
        var lCirculationDistribution = lengths.CirculationDistribution;
        var lCirculationRiser = lengths.CirculationRiser;
        var lBranch = lengths.Branch;

        var dDistribution = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Distribution);
        var dRiser = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Riser);
        var dCirculation = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Circulation);
        var qDistribution = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation, dDistribution);
        var qRiser = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.RiserInsulation, dRiser);
        var qCirculationDistribution = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation, dCirculation);
        var qCirculationRiser = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.RiserInsulation, dCirculation);
        var fDistribution = H5056DhwLossCatalog.EquivalentLengthFactor(H5056DhwPipeSection.Distribution, row.DistributionInsulation, row.DistributionFittingsInsulated);
        var fRiser = H5056DhwLossCatalog.EquivalentLengthFactor(H5056DhwPipeSection.Riser, row.RiserInsulation, row.RiserFittingsInsulated);
        var qBranch = H5056DhwLossCatalog.BranchTemperatureChangeLossWattsPerMetre(row.BranchMaterial);

        var storageMean = H5056DhwLossCatalog.StorageMeanTemperatureCelsius(row);
        var storageVolume = row.StorageVolumeLitres ?? H5056DhwLossCatalog.StorageVolumeLitres(row.StorageType, storageBf);
        var storageDaily = H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(row.StorageType, storageVolume, storageBf);
        var storageConnections = H5056DhwLossCatalog.StorageConnectionLossWattsPerKelvin(row);
        var meanPipeTemperature = H5056DhwLossCatalog.MeanPipeTemperatureCelsius(row.HasCirculation, row.SingleFamilyHouse, bfPerSystem, storageMean);

        var emission = new double[12];
        var conditionedDistribution = new double[12];
        var unconditionedDistribution = new double[12];
        var branch = new double[12];
        var distribution = new double[12];
        var conditionedStorage = new double[12];
        var unconditionedStorage = new double[12];
        var storage = new double[12];
        var recoverable = new double[12];
        var meanPipe = sharedOperation?.Select(x=>x.TemperatureCelsius).ToArray() ?? Enumerable.Repeat(meanPipeTemperature, 12).ToArray();
        var pipeLedger = new List<H5056DhwPipeMonthReceipt>(12);

        for (var month = 0; month < 12; month++)
        {
            var usageDays = monthlyUsageDays[month];
            var unconditionedRoom = H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(
                monthlyOutdoorTemperatureCelsius[month], conditionedRoomTemperatureCelsius);
            var deltaBeh = H5056NormativeEquationKernel.Eq30DhwTemperatureDifferenceConditioned(meanPipe[month], conditionedRoomTemperatureCelsius);
            var deltaU = H5056NormativeEquationKernel.Eq31DhwTemperatureDifferenceUnconditioned(meanPipe[month], unconditionedRoom);

            var pipePower = H5056DhwPipeOwnership.Calculate(deltaBeh, deltaU, row.DistributionLocation, row.RiserLocation,
                lDistribution, lRiser, lCirculationDistribution, lCirculationRiser,
                qDistribution, qRiser, qCirculationDistribution, qCirculationRiser, fDistribution, fRiser);
            var qBehPerSystem = pipePower.ConditionedWatts;
            var qUPerSystem = pipePower.UnconditionedWatts;

            // Shared mains have their own calendar. Draw-off, branches and
            // storage retain the independent use and standby calendars below.
            var networkDays = sharedOperation is null ? usageDays : sharedOperation[month].Hours / 24;
            var networkDailyHours = sharedOperation is null ? dailyOperatingHours : 24;
            var networkHours = networkDays*networkDailyHours;
            pipeLedger.Add(H5056DhwPipeMonthReceipt.Create(month+1, units, networkHours, 1,
                deltaBeh, deltaU, row.DistributionLocation, row.RiserLocation,
                lDistribution, lRiser, lCirculationDistribution, lCirculationRiser,
                qDistribution, qRiser, qCirculationDistribution, qCirculationRiser, fDistribution, fRiser));
            emission[month] = H5056NormativeEquationKernel.Eq28MonthlyDhwEmissionLoss(
                H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(row.FittingType),
                H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(row.AccountingType),
                totalBf, usageDays, dailyOperatingHours);
            branch[month] = units * H5056NormativeEquationKernel.Eq34MonthlyDhwBranchTemperatureChangeLoss(
                lBranch, qBranch, usageDays, dailyOperatingHours);
            conditionedDistribution[month] = qBehPerSystem * units * networkDays * networkDailyHours / 1000.0;
            unconditionedDistribution[month] = qUPerSystem * units * networkDays * networkDailyHours / 1000.0;
            distribution[month] = H5056NormativeEquationKernel.Eq29MonthlyDhwDistributionLoss(
                qBehPerSystem * units, qUPerSystem * units,
                networkDays, networkDailyHours, branch[month]);

            if (row.StorageType != H5056DhwStorageType.None)
            {
                var room = row.StorageLocation == H5056PipeLocation.Conditioned ? conditionedRoomTemperatureCelsius : unconditionedRoom;
                var loss=H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.DomesticHotWater,
                    storageDaily,storageConnections,storageMean,room,CalendarDays[month],row.StorageLocation==H5056PipeLocation.Conditioned);
                storage[month]=loss.Total*storageUnits;
                conditionedStorage[month]=loss.Conditioned*storageUnits;
                unconditionedStorage[month]=loss.Unconditioned*storageUnits;
            }

            recoverable[month] = H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(
                emission[month], conditionedDistribution[month] + branch[month], conditionedStorage[month], 0.0);
        }

        return new H5056DhwLossDiagnostics(
            preset, units, bgfPerSystem, bfPerSystem, totalBf,
            lDistribution, lRiser, lCirculationDistribution, lCirculationRiser, lBranch,
            qDistribution, qRiser, qCirculationDistribution,
            fDistribution, fRiser, qBranch,
            storageVolume, storageDaily, storageConnections, storageMean,
            new MonthlyValues<TemperatureCelsius>(meanPipe),
            new MonthlyValues<EnergyKWh>(emission),
            new MonthlyValues<EnergyKWh>(conditionedDistribution),
            new MonthlyValues<EnergyKWh>(unconditionedDistribution),
            new MonthlyValues<EnergyKWh>(branch),
            new MonthlyValues<EnergyKWh>(distribution),
            new MonthlyValues<EnergyKWh>(conditionedStorage),
            new MonthlyValues<EnergyKWh>(unconditionedStorage),
            new MonthlyValues<EnergyKWh>(storage),
            new MonthlyValues<EnergyKWh>(recoverable),
            row.StorageType != H5056DhwStorageType.IndirectHeatPumpPost1994 && (row.SourceTranscribed || row.ProjectDeclaredAndValidated),
            row.Source + (row.StorageType == H5056DhwStorageType.IndirectHeatPumpPost1994 ? "; B11D Table 12 indirect loss applicability pending; Tables 13/16 resolved" : "") + (row.DistributionAndRiserApplicable
                ? string.Empty
                : $"; {H5056AnnexDProfiles.PointOfUseDhwBranchOnly}")) { StorageUnitCount = storageUnits, PipeLedger = pipeLedger.AsReadOnly() };
    }

    public const string TwoPipeRuntimeProfileId = "AT2025-H5056-PART2-TABLE36-TWO-PIPE-RUNTIME-v1";
    public const string TwoPipePowerInterpretationId = H5056CombinedHeatExchangerPowerProfiles.CombinedExchangerUsesDhwPower;

    /// <summary>
    /// H 5056-2:2025 section 5.2.17, equations (1)-(3), for Ausstattung 7.
    /// Shared distribution/riser losses are calculated at max(thetaTW,m, thetaH,m) and weighted
    /// by the two-pipe runtime fraction. The printed Pkom,WT has no separate default equation in
    /// the validation equipment row. The explicit combined-exchanger power contract is supplied by
    /// the caller and is shared with Eq.(108)/(122); it is never inferred from a validation target.
    /// </summary>
    public static H5056DhwLossDiagnostics ApplyTwoPipeRuntimeWeighting(
        H5056DhwLossDiagnostics baseline,
        H5056DhwLossInput row,
        IReadOnlyList<double> usefulHeatingDemand,
        IReadOnlyList<double> usefulDhwDemand,
        IReadOnlyList<double> meanHeatingCircuitTemperatureCelsius,
        IReadOnlyList<double> monthlyUsageDays,
        double dailyOperatingHours,
        IReadOnlyList<double> monthlyOutdoorTemperatureCelsius,
        double conditionedRoomTemperatureCelsius,
        double dailyDhwWhPerSquareMetre,
        H5056CombinedHeatExchangerPowerResolution combinedHeatExchangerPower,
        IReadOnlyList<double> dhwDistributionAuxiliary,
        IReadOnlyList<double> dhwHeatExchangerAuxiliary, bool diagnosticGrossRuntimeDemand=false,
        double diagnosticSharedNetworkUnitCount=1.0, IReadOnlyList<double>? diagnosticAnnexCReturnTemperature=null, double? diagnosticContinuousDesignReturn=null)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(combinedHeatExchangerPower);
        var vectors = new[]
        {
            usefulHeatingDemand, usefulDhwDemand, meanHeatingCircuitTemperatureCelsius,
            monthlyUsageDays, monthlyOutdoorTemperatureCelsius, dhwDistributionAuxiliary,
            dhwHeatExchangerAuxiliary
        };
        if (vectors.Any(x => x.Count != 12))
            throw new ArgumentException("Two-pipe runtime weighting requires twelve monthly values.");
        if (!double.IsFinite(dailyOperatingHours) || dailyOperatingHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(dailyOperatingHours));
        if (baseline.Preset != H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe)
            throw new InvalidOperationException("H 5056-2 section 5.2.17 runtime weighting is registered only for Ausstattung 7.");
        if (!row.HasCirculation || !row.DistributionAndRiserApplicable || row.StorageType == H5056DhwStorageType.None)
            throw new InvalidOperationException("Ausstattung 7 two-pipe topology requires circulation, shared distribution/risers and DHW storage.");

        var units = row.SystemUnitCount;
        var bfPerSystem = baseline.ReferenceFloorAreaPerSystemSquareMetres;
        var bgfPerSystem = baseline.GrossFloorAreaPerSystemSquareMetres;
        var transferPowerPerSystem = combinedHeatExchangerPower.CombinedTransferPowerPerSystemKilowatts;
        if (!double.IsFinite(transferPowerPerSystem) || transferPowerPerSystem <= 0.0)
            throw new InvalidOperationException("H 5056-2 Eq.(3) requires a positive Pkom,WT interpretation.");
        if (Math.Abs(combinedHeatExchangerPower.IdentityDeltaKilowatts) > 1e-12)
            throw new InvalidOperationException("EAW-H5056-PKOMWT-002: source-exact Pkom,WT = PTW,WT identity is not closed.");

        // A shared network is resolved once at whole-building area and its losses allocated
        // to the mean unit. Local branches, storage and exchangers remain unchanged.
        if (!double.IsFinite(diagnosticSharedNetworkUnitCount) || diagnosticSharedNetworkUnitCount < 1 ||
            (diagnosticAnnexCReturnTemperature is not null && (diagnosticAnnexCReturnTemperature.Count != 12 || diagnosticAnnexCReturnTemperature.Any(t => !double.IsFinite(t)))))
            throw new ArgumentException("B12W invalid geometry or return-temperature input");
        if (diagnosticGrossRuntimeDemand && (diagnosticAnnexCReturnTemperature is not null || diagnosticContinuousDesignReturn.HasValue))
            throw new InvalidOperationException("EAW-H5056-TWOPIPE-MIXED-AUTHORITY: Part 2 gross runtime cannot be labelled as Annex C or continuous replay.");
        var operatingAuthority = new TwoPipeOperatingAuthority(
            diagnosticSharedNetworkUnitCount, diagnosticAnnexCReturnTemperature,
            diagnosticContinuousDesignReturn, diagnosticGrossRuntimeDemand);
        var sharedN = operatingAuthority.SharedNetworkUnitCount;
        if (sharedN != 1)
        {
            var geometry=H5056PhysicalPipeLengths.ResolveSharedDhw(row,bfPerSystem,sharedN);
            baseline = baseline with {
                DistributionLengthPerSystemMetres=geometry.Distribution,
                RiserLengthPerSystemMetres=geometry.Riser,
                CirculationDistributionLengthPerSystemMetres=geometry.CirculationDistribution,
                CirculationRiserLengthPerSystemMetres=geometry.CirculationRiser };
            bgfPerSystem *= sharedN;
        }
        var dDistribution = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Distribution);
        var dRiser = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Riser);
        var dCirculation = H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(bgfPerSystem, H5056DhwPipeSection.Circulation);
        var qDistribution = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation, dDistribution);
        var qRiser = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.RiserInsulation, dRiser);
        var qCirculationDistribution = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation, dCirculation);
        var qCirculationRiser = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.RiserInsulation, dCirculation);
        var fDistribution = H5056DhwLossCatalog.EquivalentLengthFactor(
            H5056DhwPipeSection.Distribution, row.DistributionInsulation, row.DistributionFittingsInsulated);
        var fRiser = H5056DhwLossCatalog.EquivalentLengthFactor(
            H5056DhwPipeSection.Riser, row.RiserInsulation, row.RiserFittingsInsulated);

        if (operatingAuthority.ContinuousDesignReturn.HasValue)
        {
            if (sharedN<=1 || operatingAuthority.AnnexCReturnTemperature is not null || !double.IsFinite(operatingAuthority.ContinuousDesignReturn.Value) || row.DistributionInsulation!=H5056PipeInsulationRatio.ThreeThirds || row.RiserInsulation!=H5056PipeInsulationRatio.ThreeThirds) throw new InvalidOperationException("REF5T continuous legacy network scope");
            // Old equal-diameter insulation, explicit alternative to modern ThreeThirds.
            qDistribution=qRiser=qCirculationDistribution=qCirculationRiser=H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.EqualDiameterPre2025,dDistribution);
        }
        var fullConditioned = new double[12];
        var fullUnconditioned = new double[12];
        var weightedConditioned = new double[12];
        var weightedUnconditioned = new double[12];
        var runtimeFractions = new double[12];
        var meanShared = new double[12];
        var distribution = new double[12];
        var recoverable = new double[12];
        var grossDhwBeforeShared = new double[12];
        var auxiliaryCredit = new double[12];
        var pipeLedger = new List<H5056DhwPipeMonthReceipt>(12);
        var grossReceipts = operatingAuthority.GrossRuntimeDemand ? new List<H5056TwoPipeEquationAuthority.GrossServiceReceipt>(12) : null;
        var baselineBranch = baseline.BranchTemperatureChangeLosses.ToArray();
        var emission = baseline.EmissionLosses.ToArray();
        var storage = baseline.StorageLosses.ToArray();
        var conditionedStorage = baseline.ConditionedStorageLosses.ToArray();

        for (var month = 0; month < 12; month++)
        {
            var usageDays = monthlyUsageDays[month];
            var thetaShared = operatingAuthority.ResolveTemperature(month,
                usefulHeatingDemand[month], usefulDhwDemand[month],
                baseline.MeanPipeTemperatureCelsius[month], meanHeatingCircuitTemperatureCelsius[month]);
            meanShared[month] = thetaShared;
            var thetaU = H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(
                monthlyOutdoorTemperatureCelsius[month], conditionedRoomTemperatureCelsius);
            var deltaBeh = Math.Max(0.0, thetaShared - conditionedRoomTemperatureCelsius);
            var deltaU = Math.Max(0.0, thetaShared - thetaU);

            var pipePower = H5056DhwPipeOwnership.Calculate(deltaBeh, deltaU, row.DistributionLocation, row.RiserLocation,
                baseline.DistributionLengthPerSystemMetres, baseline.RiserLengthPerSystemMetres,
                baseline.CirculationDistributionLengthPerSystemMetres, baseline.CirculationRiserLengthPerSystemMetres,
                qDistribution, qRiser, qCirculationDistribution, qCirculationRiser, fDistribution, fRiser);
            var qBehPerSystem = pipePower.ConditionedWatts;
            var qUPerSystem = pipePower.UnconditionedWatts;

            // Gross Eq.3 returns runtime divided by month hours. Multiplying
            // that fraction by service hours would apply availability twice.
            var networkDays = grossReceipts is null ? usageDays : CalendarDays[month];
            var networkDailyHours = grossReceipts is null ? dailyOperatingHours : 24;
            var networkHours = networkDays*networkDailyHours;
            fullConditioned[month] = qBehPerSystem * units * networkDays * networkDailyHours / 1000.0;
            fullUnconditioned[month] = qUPerSystem * units * networkDays * networkDailyHours / 1000.0;
            var fullShared = fullConditioned[month] + fullUnconditioned[month];

            // Eq.(3) and Eq.(38) form a linear fixed point because QTW* contains the weighted
            // shared distribution/riser loss. Solve it analytically; do not iterate against targets.
            var qTwWithoutShared = Math.Max(0.0,
                usefulDhwDemand[month] + emission[month] + baselineBranch[month] + storage[month]
                - (operatingAuthority.GrossRuntimeDemand?0:0.5 * (Math.Max(0.0, dhwDistributionAuxiliary[month]) + Math.Max(0.0, dhwHeatExchangerAuxiliary[month]))));
            grossDhwBeforeShared[month] = usefulDhwDemand[month] + emission[month] + baselineBranch[month] + storage[month];
            auxiliaryCredit[month] = 0.5 * (Math.Max(0.0, dhwDistributionAuxiliary[month]) + Math.Max(0.0, dhwHeatExchangerAuxiliary[month]));
            var monthHours = CalendarDays[month] * 24.0;
            double fraction;
            if (operatingAuthority.ContinuousDesignReturn.HasValue) fraction = 1.0;
            else if (grossReceipts is not null)
            {
                var receipt=H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(usefulHeatingDemand[month], usefulDhwDemand[month],
                    emission[month],baselineBranch[month],storage[month],conditionedStorage[month],fullConditioned[month],fullUnconditioned[month],
                    dhwDistributionAuxiliary[month],dhwHeatExchangerAuxiliary[month],transferPowerPerSystem*units,monthHours);
                grossReceipts.Add(receipt);
                fraction=receipt.Runtime.Fraction;

            }
            else
            {
                var receipt = H5056TwoPipeEquationAuthority.Part2Runtime(Math.Max(0.0,usefulHeatingDemand[month]),
                    qTwWithoutShared,fullShared,transferPowerPerSystem*units,monthHours);
                fraction = receipt.Fraction;
            }
            // Legacy validation replay only: preserve the historical clip here. The equation
            // receipt never clips and the unresolved Annex-C production gate remains closed.
            runtimeFractions[month] = grossReceipts is not null ? fraction : Math.Clamp(fraction, 0.0, 1.0);
            pipeLedger.Add(H5056DhwPipeMonthReceipt.Create(month+1, units, networkHours, runtimeFractions[month],
                deltaBeh, deltaU, row.DistributionLocation, row.RiserLocation,
                baseline.DistributionLengthPerSystemMetres, baseline.RiserLengthPerSystemMetres,
                baseline.CirculationDistributionLengthPerSystemMetres, baseline.CirculationRiserLengthPerSystemMetres,
                qDistribution, qRiser, qCirculationDistribution, qCirculationRiser, fDistribution, fRiser));
            weightedConditioned[month] = fullConditioned[month] * runtimeFractions[month];
            weightedUnconditioned[month] = fullUnconditioned[month] * runtimeFractions[month];
            distribution[month] = weightedConditioned[month] + weightedUnconditioned[month] + baselineBranch[month];
            // This local boundary has no generation/yield operands. Complete Eq.38
            // is attached by the enclosing full-system settlement, independently
            // of the diagnostic runtime selection.
            recoverable[month] = H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(
                emission[month], weightedConditioned[month] + baselineBranch[month], conditionedStorage[month], 0.0);
        }

        var twoPipe = new H5056TwoPipeDhwDiagnostics(
            operatingAuthority.ContinuousDesignReturn.HasValue ? "REF5T_CONTINUOUS_DESIGN_RETURN_DIAGNOSTIC" : TwoPipeRuntimeProfileId,
            operatingAuthority.ContinuousDesignReturn.HasValue ? "NOT_USED_FOR_RUNTIME" : TwoPipePowerInterpretationId,
            combinedHeatExchangerPower.HeatingTransferPowerPerSystemKilowatts,
            combinedHeatExchangerPower.DhwTransferPowerPerSystemKilowatts,
            transferPowerPerSystem,
            combinedHeatExchangerPower.SourceStatus,
            combinedHeatExchangerPower.IdentityDeltaKilowatts,
            new MonthlyValues<TemperatureCelsius>(meanShared),
            runtimeFractions,
            new MonthlyValues<EnergyKWh>(fullConditioned),
            new MonthlyValues<EnergyKWh>(fullUnconditioned),
            new MonthlyValues<EnergyKWh>(weightedConditioned),
            new MonthlyValues<EnergyKWh>(weightedUnconditioned),
            grossReceipts is not null ? "H 5056-2:2025 section 5.2.17 Eq.(1)-(3), gross runtime; H 5056-1 Eq.(21),(29)-(34),(38),(43), section 8.5.7 Pkom=PTW,WT; no Annex C temperature authority, validation only." :
            "H 5056-2:2025 section 5.2.17 Eq.(1)-(3); H 5056-1 Eq.(21),(29)-(34),(38),(43), section 8.5.7 Pkom=PTW,WT, Annex C.") { GrossServiceMonths=grossReceipts?.AsReadOnly() };

        var ledger = new H5056TwoPipeIntermediateLedger(
            usefulHeatingDemand.Cast<double?>().ToArray(), usefulDhwDemand.Cast<double?>().ToArray(),
            fullConditioned.Zip(fullUnconditioned, (c,u) => (double?)(c+u)).ToArray(),
            meanShared.Cast<double?>().ToArray(), grossDhwBeforeShared.Cast<double?>().ToArray(),
            runtimeFractions.Cast<double?>().ToArray(),
            weightedConditioned.Zip(weightedUnconditioned, (c,u) => (double?)(c+u)).ToArray(),
            storage.Cast<double?>().ToArray(), auxiliaryCredit.Cast<double?>().ToArray(),
            recoverable.Cast<double?>().ToArray(), Enumerable.Repeat<double?>(null, 12).ToArray(),
            Enumerable.Repeat<double?>(transferPowerPerSystem * units, 12).ToArray(),
            Enumerable.Repeat<double?>(null, 12).ToArray(),
            "Non-posting ordinary-Calculate ledger. Stage 13 requires the enclosing full-system final balance and is null here when this boundary is evaluated.");

        return baseline with
        {
            DistributionPipeHeatEmissionWattsPerMetreKelvin = qDistribution,
            RiserPipeHeatEmissionWattsPerMetreKelvin = qRiser,
            CirculationPipeHeatEmissionWattsPerMetreKelvin = qCirculationDistribution,
            MeanPipeTemperatureCelsius = twoPipe.SharedPipeMeanTemperatureCelsius,
            ConditionedDistributionLosses = twoPipe.WeightedConditionedSharedLosses,
            UnconditionedDistributionLosses = twoPipe.WeightedUnconditionedSharedLosses,
            DistributionLosses = new MonthlyValues<EnergyKWh>(distribution),
            RecoverableLosses = new MonthlyValues<EnergyKWh>(recoverable),
            SourceClosed = grossReceipts is null && baseline.SourceClosed && sharedN == 1 && operatingAuthority.AnnexCReturnTemperature is null && !operatingAuthority.ContinuousDesignReturn.HasValue,
            Source = baseline.Source + $"; {TwoPipeRuntimeProfileId}; {TwoPipePowerInterpretationId}"
                + (grossReceipts is not null ? "; REF8B separate literal gross runtime, Eq38 net and Eq21 recovery; validation only" : "")
                + (sharedN != 1 ? "; B12W whole-building shared geometry candidate" : "")
                + (operatingAuthority.AnnexCReturnTemperature is not null ? "; B12W Annex C weighted return-temperature candidate" : "") + (operatingAuthority.ContinuousDesignReturn.HasValue ? "; REF5T non-admitted continuous design-return network with legacy insulation" : ""),
            TwoPipe = twoPipe,
            PipeLedger = pipeLedger.AsReadOnly(),
            IntermediateLedger = ledger
        };
    }

}


/// <summary>Explicit two-pipe operating inputs. The existing diagnostic caller is a
/// comparative adapter only; this record does not grant statutory admission.</summary>
internal sealed record TwoPipeOperatingAuthority(
    double SharedNetworkUnitCount,
    IReadOnlyList<double>? AnnexCReturnTemperature,
    double? ContinuousDesignReturn,
    bool GrossRuntimeDemand)
{
    internal readonly record struct AnnexCMonth(double TemperatureCelsius, double Hours);

    // Independent of the Part 2 exchanger rating and Eq.3 runtime.
    internal static AnnexCMonth BindAnnexC(int month, H5056HeatingDistributionAuthoringDefinition heating,
        double heatingKWh, double dhwKWh, double returnCelsius, double hours)
    {
        if (heating.SharedTwoPipeDistribution != true || heating.DistributionLengthMetres != 0 ||
            heating.RiserLengthMetres != 0 || !double.IsFinite(hours) || hours <= 0 ||
            hours > 24 * DateTime.DaysInMonth(2025, month+1))
            throw new InvalidOperationException("Annex C requires one shared network and a physical monthly calendar.");
        var temperature = H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(heatingKWh,dhwKWh,returnCelsius)
            ?? throw new InvalidOperationException("No Annex C temperature authority at zero combined demand.");
        return new(temperature,hours);
    }

    internal double ResolveTemperature(int month, double heating, double dhw,
        double dhwPipeTemperature, double heatingCircuitTemperature)
    {
        if (ContinuousDesignReturn.HasValue)
            return 0.5 * (60 + ContinuousDesignReturn.Value);
        if (AnnexCReturnTemperature is not null)
            return H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(
                Math.Max(0, heating), Math.Max(0, dhw), AnnexCReturnTemperature[month]) ?? 60;
        return H5056TwoPipeEquationAuthority.Part2Temperature(
            dhwPipeTemperature, heatingCircuitTemperature);
    }
}
