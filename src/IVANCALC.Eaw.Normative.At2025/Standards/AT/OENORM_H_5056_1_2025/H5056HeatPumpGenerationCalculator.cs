using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Source-transcribed H 5056-1:2025 heat-pump generation routes used by the H 5056-2
/// gas-absorption, groundwater and bivalent-alternative validation equipment.
/// No H 5056-2 result value is used as a production input.
/// </summary>
internal static class H5056HeatPumpGenerationCalculator
{
    public const string InterpretationProfileId = "AT2025-H5056-HEATPUMP-T41-T45-EQ123-159-PHASE5.4-v1";
    public const string ReferenceFrequencyInterpretationProfileId = "AT2025-H5056-HEATPUMP-RK-MONTHLY-WITH-SITE-ANNEX-C-FREQUENCY-v1";
    public const double GasAbsorptionEnergyExpenditureRatio = 0.65;
    public const double GasAbsorptionEnvironmentalHeatFraction = 0.40;
    public const double GroundwaterThermodynamicQuality2005To2016 = 0.40;
    public const double AirWaterThermodynamicQuality2005To2016 = 0.30;
    public const double GroundwaterSourceTemperatureCelsius = 10.0;
    public const double BivalenceTemperatureCelsius = -2.0;
    public const double GroundwaterNominalThermalPowerKilowatts = 12.0;
    public const double BivalentNominalThermalPowerKilowatts = 8.0;
    // Table47 declares two independent equipment ratings. In the isolated T48 validation
    // route a HP rating override cannot silently change the logwood boiler rating.
    public const double BivalentTable47CombinedBoilerNominalThermalPowerKilowatts = 8.0;
    public const double GasAbsorptionNominalThermalPowerKilowatts = 220.0;

    public static H5056HeatPumpGenerationCalculation? TryCalculate(
        H5056HeatingDhwPreset preset,
        H5056SystemDefaultSet defaults,
        ClimateResult climate,
        IReadOnlyList<double> requiredHeatingKilowattHours,
        IReadOnlyList<double> requiredDhwKilowattHours,
        H5056HeatingDistributionDiagnostics distribution,
        H5056HeatPumpTemperatureFrequencyInput? temperatureFrequency,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        double dailyHeatingHours,
        double heatingSetpointCelsius,
        double referenceFloorAreaSquareMetres,
        double dailyDhwHeatDemandWhPerSquareMetre,
        IReadOnlyList<double> dhwMeanPipeTemperatureCelsius,
        double? nominalPowerOverrideKilowatts,
        H5056ExecutionContext executionContext, H5056EmitterType resolvedEmitterType, double? resolvedHeatingBufferVolumeLitres = null,H5056HeatingDhwDefinition? definition=null,H5056CoupledPlant? connectedPlant=null)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(requiredHeatingKilowattHours);
        ArgumentNullException.ThrowIfNull(requiredDhwKilowattHours);
        ArgumentNullException.ThrowIfNull(distribution);
        ArgumentNullException.ThrowIfNull(executionContext);
        ValidateTwelve(requiredHeatingKilowattHours, nameof(requiredHeatingKilowattHours));
        ValidateTwelve(requiredDhwKilowattHours, nameof(requiredDhwKilowattHours));
        ValidateTwelve(heatingDays, nameof(heatingDays));
        ValidateTwelve(usageDays, nameof(usageDays));
        ValidateTwelve(dhwMeanPipeTemperatureCelsius, nameof(dhwMeanPipeTemperatureCelsius));

        if (executionContext.HourlyDiagnosticMode is not null)
        {
            if (!executionContext.ValidationOnlyContext || preset is not (H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler) || dailyHeatingHours != 24 || (executionContext.LocalHeatPumpEquipment is null ? Math.Abs(referenceFloorAreaSquareMetres-153.6)>1e-8 : !double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres<=0) || resolvedEmitterType != H5056EmitterType.RadiatorOrIndividualHeater)
                throw new InvalidOperationException("REF5W isolated actual EFH only");
            bool gw=preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
            var equipment=executionContext.LocalHeatPumpEquipment?.Validate(gw);
            if(temperatureFrequency is null || (equipment is null ? (nominalPowerOverrideKilowatts.HasValue && nominalPowerOverrideKilowatts.Value != (gw?12d:8d)) : nominalPowerOverrideKilowatts!=equipment.NominalHeatPumpKilowatts) || Math.Abs((resolvedHeatingBufferVolumeLitres??0)-(equipment?.HeatingBufferLitres??(gw?0d:200d)))>1e-8 || defaults.HeatingFlowTemperatureCelsius!=40 || defaults.HeatingReturnTemperatureCelsius!=30)
                throw new InvalidOperationException("REF5W fixture equipment mismatch");
            return HourlyDiagnostic.Calculate(preset,climate,temperatureFrequency,distribution,requiredHeatingKilowattHours,requiredDhwKilowattHours,heatingDays,executionContext,heatingSetpointCelsius,referenceFloorAreaSquareMetres);
        }
        return preset switch
        {
            H5056HeatingDhwPreset.MfhGasHeatPump => CalculateGasAbsorption(
                requiredHeatingKilowattHours, requiredDhwKilowattHours, executionContext.DiagnosticGasAbsorptionDirectInput || connectedPlant?.Operation?.CylinderBank==true, executionContext.DiagnosticGasAbsorptionNetExpenditure),
            H5056HeatingDhwPreset.EfhGroundwaterHeatPump => CalculateMonovalentElectrical(
                defaults, climate, requiredHeatingKilowattHours, requiredDhwKilowattHours,
                distribution, temperatureFrequency
                    ?? throw new InvalidOperationException("EAW-H5056-HP-CLIMATE-001: groundwater heat-pump route requires source-bound Annex-C temperature-frequency input."),
                heatingDays, dailyHeatingHours, heatingSetpointCelsius,
                H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
                ResolvePositive(nominalPowerOverrideKilowatts, GroundwaterNominalThermalPowerKilowatts),
                "H 5056-2 Table 45: 12 kW monovalent RH heat pump; separate direct-electric DHW storage per Eq.(54).",
                largeAreaEmission: ResolveLargeAreaEmission(resolvedEmitterType, requiredHeatingKilowattHours),
                heatingBufferVolumeLitres: resolvedHeatingBufferVolumeLitres ?? 0.0, sinkPolicy: executionContext.DiagnosticGroundwaterGeneratorSink ? executionContext.GeneratorSinkPolicy : H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,
                installedCircuit:connectedPlant?.Operation?.Groundwater is null ? null :
                    new H5056SharedReferenceEquipment.IntervalCircuit(distribution.Months,defaults.HeatingFlowTemperatureCelsius,resolvedEmitterType)),
            H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => CalculateBivalentAlternative(
                defaults, climate, requiredHeatingKilowattHours, requiredDhwKilowattHours,
                distribution, temperatureFrequency
                    ?? throw new InvalidOperationException("EAW-H5056-HP-CLIMATE-001: bivalent heat-pump route requires source-bound Annex-C temperature-frequency input."),
                heatingDays, usageDays, dailyHeatingHours, heatingSetpointCelsius,
                referenceFloorAreaSquareMetres, dailyDhwHeatDemandWhPerSquareMetre,
                dhwMeanPipeTemperatureCelsius,
                ResolvePositive(nominalPowerOverrideKilowatts, BivalentNominalThermalPowerKilowatts),
                executionContext.ValidationOnlyContext, executionContext.DiagnosticBivalentJointTimebase, resolvedHeatingBufferVolumeLitres,executionContext.GeneratorSinkPolicy,
                definition??throw new InvalidOperationException("Bivalent source definition missing."),connectedPlant),
            _ => null,
        };
    }

    public static H5056HeatPumpGenerationCalculation? TryCalculateGeneric(
        H5056GeneratorClassification? classification,
        H5056SystemDefaultSet defaults,
        ClimateResult climate,
        IReadOnlyList<double> requiredHeatingKilowattHours,
        IReadOnlyList<double> requiredDhwKilowattHours,
        H5056HeatingDistributionDiagnostics distribution,
        H5056HeatPumpTemperatureFrequencyInput? temperatureFrequency,
        IReadOnlyList<double> heatingDays,
        double dailyHeatingHours,
        double heatingSetpointCelsius,
        double nominalPowerKilowatts,
        H5056EmitterType emitterType, double heatingBufferVolumeLitres,
        bool sharedHeatingDhwGenerator = false, bool referenceSurfaceHeating = false, bool crossClassTimebase = false,H5056GeneratorSinkPolicy sinkPolicy=H5056GeneratorSinkPolicy.LegacyMonthlyCircuit, H5056ComparisonClimateClasses? referenceClassesInput = null, double referenceDhwStorageLitres = 0, H5056PhysicalHeatPumpServices? physicalServices = null, double physicalFloorArea=0)
    {
        if (classification is null) return null;
        if (classification.GeneratorKind == H5056GeneratorKind.GasHeatPump)
            throw new InvalidOperationException(
                "EAW-H5056-HP-GAS-TECH-001: generic GasHeatPump is not sufficient to identify " +
                "Gasmotor, Gas-Absorption or Adsorption/Zeolith. H5056-2 Table 20 validates " +
                "one gas-absorption configuration, not every gas heat pump. Select a typed " +
                "technology with a verified production route; no automatic GasAbsorption substitution.");
        if (classification.GeneratorKind != H5056GeneratorKind.HeatPump ||
            classification.HeatPumpSourceSinkFamily is not { } family)
            return null;

        if(physicalServices is null) H5056HeatPumpTechnologyRegistry.EnsureExecutable(family);
        else {
            physicalServices.Validate(family);
            if(!sharedHeatingDhwGenerator || referenceSurfaceHeating || crossClassTimebase || referenceClassesInput is not null || !double.IsFinite(dailyHeatingHours) || dailyHeatingHours<=0 || dailyHeatingHours>24 || referenceDhwStorageLitres<=0)
                throw new InvalidOperationException("REF7K: unsupported physical shared HP calendar or storage topology.");
        }
        if (!double.IsFinite(heatingBufferVolumeLitres) || heatingBufferVolumeLitres < 0)
            throw new ArgumentOutOfRangeException(nameof(heatingBufferVolumeLitres));
        var largeAreaEmission = ResolveLargeAreaEmission(emitterType, requiredHeatingKilowattHours);
        if (referenceSurfaceHeating && (!largeAreaEmission || heatingBufferVolumeLitres != 0))
            throw new InvalidOperationException("EAW-H5056-B11F: reference diagnostic requires surface emission and no heating buffer.");
        var frequency = temperatureFrequency
            ?? throw new InvalidOperationException($"EAW-H5056-HP-CLIMATE-001: generic {family} heat-pump route requires source-bound Annex-C temperature-frequency input.");
        return CalculateMonovalentElectrical(
            defaults, climate, requiredHeatingKilowattHours, requiredDhwKilowattHours,
            distribution, frequency, heatingDays, dailyHeatingHours, heatingSetpointCelsius,
            family, nominalPowerKilowatts,
            $"Generic production generator override: {family}; H 5056-1 Tables 41/43/45. DHW connection={(sharedHeatingDhwGenerator ? "SHARED_HP" : "INDEPENDENT_DIRECT_ELECTRIC")}; no historical fixture may silently change the physical generator. Shared runtime policy={H5056HeatPumpRuntimeCalculator.SharedRuntimeProfile}; source closure remains pending.",
            sharedHeatingDhwGenerator, referenceSurfaceHeating, crossClassTimebase, largeAreaEmission, heatingBufferVolumeLitres,sinkPolicy,referenceClassesInput,referenceDhwStorageLitres,physicalServices,physicalFloorArea);
    }

    // The local physical HP route and common graph-bound multi-zone inlet use
    // the same numerical service operator. Once per compressor, not per zone.
    internal static H5056HeatPumpGenerationCalculation CalculatePhysicalPlant(
        H5056PhysicalHeatPumpPlant.Prepared plant,H5056GeneratorClassification classification,
        H5056SystemDefaultSet defaults,ClimateResult climate,H5056HeatingDistributionDiagnostics distribution,
        H5056HeatPumpTemperatureFrequencyInput? frequency,H5056GeneratorSinkPolicy sinkPolicy)
    {
        if(plant.Climate!=climate.Basis||classification.GeneratorKind!=H5056GeneratorKind.HeatPump||
            classification.HeatPumpSourceSinkFamily!=plant.Services.Family||
            classification.NominalPowerKilowatts!=plant.NominalKw)
            throw new InvalidOperationException("Physical monthly HP: climate, classification or nameplate differs from prepared plant.");
        if(distribution.Months.Count!=12||distribution.Months.Select((m,i)=>m.MonthNumber==i+1 && double.IsFinite(m.HeatingDays) && Math.Abs(m.HeatingDays-plant.HeatingDays[i])<=1e-8).Any(ok=>!ok))
            throw new InvalidOperationException("Physical monthly HP: complete common circuit receipt required.");
        if(plant.NetworkMean is {} mean&&plant.NetworkOutdoor is {} outdoor&&
            !distribution.Months.Select((m,i)=>Math.Abs(mean[i]-m.MeanHeatingCircuitTemperatureCelsius)<=1e-8&&
                Math.Abs(outdoor[i]-climate.MonthlyOutdoorTemperatureCelsius[i])<=1e-8&&
                Math.Abs(outdoor[i]-m.MonthlyOutdoorTemperatureCelsius)<=1e-8).All(x=>x))
            throw new InvalidOperationException("Physical monthly HP: generation and network temperatures disagree.");
        return TryCalculateGeneric(classification,defaults,climate,
            plant.Loads.For(EawTechnicalService.SpaceHeating).ToArray(),
            plant.Loads.For(EawTechnicalService.DomesticHotWater).ToArray(),
            distribution,frequency,plant.HeatingDays,plant.DailyHeatingHours,plant.IndoorCelsius,
            plant.NominalKw,plant.Emitter,plant.BufferLitres,true,false,false,sinkPolicy,null,
            plant.CylinderLitres,plant.Services,plant.ReferenceArea)
            ??throw new InvalidOperationException("Physical monthly HP: no applicable numerical operator.");
    }

    private static H5056HeatPumpGenerationCalculation CalculateGasAbsorption(
        IReadOnlyList<double> requiredH,
        IReadOnlyList<double> requiredTw, bool diagnosticDirectInput = false, bool diagnosticNetExpenditure = false)
    {
        var genH = new double[12];
        var genTw = new double[12];
        var envH = new double[12];
        var envTw = new double[12];
        var gasH = new double[12];
        var gasTw = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var h = Math.Max(0.0, requiredH[i]);
            var tw = Math.Max(0.0, requiredTw[i]);
            // Historical numerical hypothesis only: eAWZ is treated as incremental loss.
            // Definition 3.18 names fEAZ, not eAWZ; this equivalence is not proven.
            // Eq.(14)-(16): final carrier = Q* + Q_WB - Q_Umw.
            genH[i] = GasAbsorptionEnergyExpenditureRatio * h;
            genTw[i] = GasAbsorptionEnergyExpenditureRatio * tw;
            envH[i] = GasAbsorptionEnvironmentalHeatFraction * h;
            envTw[i] = GasAbsorptionEnvironmentalHeatFraction * tw;
            if (diagnosticDirectInput)
            {
                // Interpret eAWZ as gas input per delivered heat, retaining printed 40% environmental heat.
                // First-law implied generation loss = (0.65 + 0.40 - 1) Q.
                genH[i] = (GasAbsorptionEnergyExpenditureRatio + GasAbsorptionEnvironmentalHeatFraction - 1.0) * h;
                genTw[i] = (GasAbsorptionEnergyExpenditureRatio + GasAbsorptionEnvironmentalHeatFraction - 1.0) * tw;
            }
            if (diagnosticNetExpenditure)
            {
                // B13B: conditional incremental loss on the net thermal requirement (Eq.38/74 order).
                // Section 8.5.4 does not uniquely prescribe this interpretation.
                genH[i] = GasAbsorptionEnergyExpenditureRatio * (h - envH[i]);
                genTw[i] = GasAbsorptionEnergyExpenditureRatio * (tw - envTw[i]);
            }
            gasH[i] = h + genH[i] - envH[i];
            gasTw[i] = tw + genTw[i] - envTw[i];
        }

        return H5056HeatPumpGenerationCalculation.Create(
            genH, genTw, envH, envTw,
            electricityH: null, electricityTw: null,
            gaseousH: gasH, gaseousTw: gasTw,
            solidH: null, solidTw: null,
            hpDeliveredH: requiredH, additionalDeliveredH: null,
            sourceClosed: false,
            source: diagnosticNetExpenditure ? "B13B conditional incremental expenditure on required heat net of 40% environment; not admitted" : diagnosticDirectInput ? "B12F conditional direct eAWZ gas input and 40% environment, first-law closure; not admitted" : "H 5056-1:2025-10 §8.5.4, Eq.(14)-(16): inherited non-source-closed interpretation eAWZ as incremental generation loss. Definition 3.18 defines fEAZ, not eAWZ. Gas input and environmental heat boundary pending independent source closure; no target fit.");
    }

    private static H5056HeatPumpGenerationCalculation CalculateMonovalentElectrical(
        H5056SystemDefaultSet defaults,
        ClimateResult climate,
        IReadOnlyList<double> requiredH,
        IReadOnlyList<double> requiredTw,
        H5056HeatingDistributionDiagnostics distribution,
        H5056HeatPumpTemperatureFrequencyInput temperatureFrequency,
        IReadOnlyList<double> heatingDays,
        double dailyHeatingHours,
        double indoorTemperatureCelsius,
        H5056HeatPumpSourceSinkFamily family,
        double nominalPowerKilowatts,
        string topologyNote,
        bool sharedHeatingDhwGenerator = false, bool referenceSurfaceHeating = false, bool crossClassTimebase = false,
        bool largeAreaEmission = false, double heatingBufferVolumeLitres = 0,H5056GeneratorSinkPolicy sinkPolicy=H5056GeneratorSinkPolicy.LegacyMonthlyCircuit, H5056ComparisonClimateClasses? referenceClassesInput = null, double referenceDhwStorageLitres = 0,H5056PhysicalHeatPumpServices? physicalServices = null,double physicalFloorArea=0,
        H5056SharedReferenceEquipment.IntervalCircuit? installedCircuit=null)
    {
        var genH = new double[12];
        var genTw = new double[12];
        var envH = new double[12];
        var envTw = new double[12];
        var electricH = new double[12];
        var electricTw = new double[12];
        var hpDeliveredH = new double[12];
        var runtimeH = new double[12];
        var backup=physicalServices?.EffectiveBackup;
        var backupMonths=backup is null?null:new List<H5056BivalentBoilerMonthInput>();
        var directReference = referenceClassesInput is not null;
        if (directReference && (!crossClassTimebase || !referenceSurfaceHeating || !sharedHeatingDhwGenerator || !largeAreaEmission || heatingBufferVolumeLitres != 0 || referenceDhwStorageLitres <= 0 || family != H5056HeatPumpSourceSinkFamily.OutdoorAirToWater || dailyHeatingHours != 24))
            throw new InvalidOperationException("REF5M: incompatible reference topology");
        var referenceClasses = directReference ? ReadReferenceClasses(referenceClassesInput!) : null;
        var referenceIntervals = installedCircuit is not null || referenceSurfaceHeating && (!crossClassTimebase || directReference) ? new List<H5056ReferenceHeatPumpIntervalReceipt>() : null;
        var crossCells = (crossClassTimebase && !directReference || physicalServices is not null) ? new List<H5056CrossClassReceipt>() : null;
        if (crossClassTimebase && (!referenceSurfaceHeating || !sharedHeatingDhwGenerator || family != H5056HeatPumpSourceSinkFamily.OutdoorAirToWater || dailyHeatingHours != 24))
            throw new InvalidOperationException("EAW-H5056-B11E: full-day nonmodulating isolated reference only.");
        var temperatureBins = BuildTemperatureBins(climate, temperatureFrequency, heatingDays, crossClassTimebase || physicalServices is not null, hourlyComparison:installedCircuit is not null);

        for (var month = 0; month < 12; month++)
        {
            var h = Math.Max(0.0, requiredH[month]);
            var flow = ResolveFlowTemperature(distribution, month, defaults.HeatingFlowTemperatureCelsius);
            var hp = physicalServices is not null ? CalculateCrossClassMonth(h,requiredTw[month],temperatureBins[month],flow,defaults.DhwMeanTemperatureCelsius,indoorTemperatureCelsius,defaults.HeatPumpThermodynamicQualityFactor,nominalPowerKilowatts,heatingDays[month],month+1,crossCells!,null,physicalServices,largeAreaEmission,heatingBufferVolumeLitres,referenceDhwStorageLitres,dailyHeatingHours) : directReference ? CalculateReferenceClassMonth(h,requiredTw[month],referenceClasses![month+1],defaults.DhwMeanTemperatureCelsius,indoorTemperatureCelsius,defaults.HeatPumpThermodynamicQualityFactor,nominalPowerKilowatts,heatingDays[month],month+1,distribution.Months[month],defaults.HeatingFlowTemperatureCelsius,referenceDhwStorageLitres,referenceIntervals!) : crossClassTimebase ? CalculateCrossClassMonth(h,requiredTw[month],temperatureBins[month],flow,defaults.DhwMeanTemperatureCelsius,indoorTemperatureCelsius,defaults.HeatPumpThermodynamicQualityFactor,nominalPowerKilowatts,heatingDays[month],month+1,crossCells!,H5056GeneratorSinkDiagnostic.Selector(sinkPolicy,distribution.Months[month],indoorTemperatureCelsius,defaults.HeatingFlowTemperatureCelsius)) : CalculateElectricalHeatPumpMonth(
                h, sharedHeatingDhwGenerator ? requiredTw[month] : 0.0, temperatureBins[month], flow, defaults.DhwMeanTemperatureCelsius,
                indoorTemperatureCelsius, family,
                defaults.HeatPumpThermodynamicQualityFactor, nominalPowerKilowatts,
                heatingDays[month], dailyHeatingHours,
                storageVolumeLitres: heatingBufferVolumeLitres, modulating: false,
                bivalentAlternative: false, defaults.HeatPumpBivalenceTemperatureCelsius,
                validationOnlyCombinedSeparateService: false,
                sharedHeatingDhwGenerator: sharedHeatingDhwGenerator, referenceIntervals: referenceIntervals, monthIndex: month, largeAreaEmission: largeAreaEmission, heatingSinkSelector: h>0 && installedCircuit is not null
                    ? temperature=>installedCircuit.Sink(month,temperature,indoorTemperatureCelsius)
                    : h>0 && sinkPolicy != H5056GeneratorSinkPolicy.LegacyMonthlyCircuit ? H5056GeneratorSinkDiagnostic.Selector(sinkPolicy, distribution.Months[month], indoorTemperatureCelsius, defaults.HeatingFlowTemperatureCelsius) : null);
            electricH[month] = hp.ElectricityHeating;
            envH[month] = hp.EnvironmentalHeating;
            hpDeliveredH[month] = hp.DeliveredHeating;
            runtimeH[month] = hp.HeatingRuntimeHours;

            var tw = Math.Max(0.0, requiredTw[month]);
            if(backup is not null)
            {
                var monthCells=crossCells!.Where(c=>c.Month==month+1).ToArray();
                var calendarHours=monthCells.Sum(c=>c.CalendarHours);
                var heatingHours=heatingDays[month]*dailyHeatingHours;
                // The backup can incur standby loss only during eligible heating hours.
                var available=Math.Abs(heatingHours-calendarHours)<=1e-8
                    ?monthCells.Where(c=>backup.OwnsHeatingClass(c.DailyClass)).Sum(c=>c.CalendarHours)
                    :temperatureBins[month].HeatingDayCounts.Where(c=>backup.OwnsHeatingClass(c.Key)).Sum(c=>c.Value*dailyHeatingHours);
                var secondaryHeat=monthCells.Sum(c=>c.PhysicalSecondaryHeatKwh??0);
                if(Math.Abs(h-hp.DeliveredHeating-secondaryHeat)>1e-8) throw new InvalidOperationException("REF7O: unserved heating.");
                backupMonths!.Add(new(month+1,calendarHours,heatingHours,available,h,tw,secondaryHeat,distribution.Months[month].MeanHeatingCircuitTemperatureCelsius));
            }
            if (sharedHeatingDhwGenerator)
            {
                // One physical compressor serves both heat and DHW; calculate both
                // services in the SAME interval state and do not duplicate the generator.
                electricTw[month] = hp.ElectricityDhw;
                envTw[month] = hp.EnvironmentalDhw;
                genTw[month] = 0.0;
            }
            else
            {
                // H 5056-2 Table 45 and explicitly independent direct-electric DHW.
                genTw[month] = H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(tw);
                electricTw[month] = tw + genTw[month];
            }
        }

        var backupReceipts=backup is null?null:H5056BivalentBoilerOwnershipDiagnostic.Calculate(backupMonths!,
            H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly,backup.NominalThermalKw,physicalFloorArea,indoorTemperatureCelsius,defaults.DhwMeanTemperatureCelsius,
            backup.SharedBufferId is null?0:heatingBufferVolumeLitres,physicalServices?.SecondaryBoiler);
        if(backupReceipts is not null) backupReceipts.Select(x=>x.HeatingLoss).ToArray().CopyTo(genH,0);
        return H5056HeatPumpGenerationCalculation.Create(
            genH, genTw, envH, envTw,
            electricH, electricTw, physicalServices?.SecondaryBoiler?.Carrier==H5056EnergyCarrier.NaturalGas?backupReceipts?.Select(x=>x.PhysicalGaseousHeating).ToArray():null, null, backupReceipts?.Select(x=>x.WoodHeating).ToArray(), null,
            hpDeliveredH, backupMonths?.Select(x=>x.BoilerUsefulHeatingHeat).ToArray(), defaults.SourceInputsClosed && !sharedHeatingDhwGenerator,
            $"H 5056-1:2025-10 §9 Eq.(123)-(145), Tables 41-45: {family}, f0={defaults.HeatPumpThermodynamicQualityFactor:R}, source-executable Table-43 capacity and Table-45 source-temperature route. {topologyNote} Table-41 source status: {defaults.SourceNote}. Temperature-frequency evidence: {temperatureFrequency.Source}.{(temperatureFrequency.DiagnosticMeanCentered ? " B12V discrete-mean anchor diagnostic; source admission HOLD." : "")} Shared RH/DHW uses an explicit sequential interval capacity reconciliation and is NOT claimed source-closed until independent H5056-2 verification. CrossClassDiagnostic={crossClassTimebase}; REF5M archived histogram diagnostic={directReference}; not normative climate authority. Table44 large-area={largeAreaEmission}, heating buffer litres={heatingBufferVolumeLitres:R}." + (physicalServices is null ? "" : $" REF7K physical joint calendar, source={physicalServices.SourceKind}; Table44 policy={physicalServices.PartLoadPolicy}, DHW={referenceDhwStorageLitres:R} L; comparison only.") + "") with
        { PhysicalBackupMonths=backupReceipts, ReferenceHeatPumpIntervals = referenceIntervals, ReferenceHeatPumpCrossClassCells = crossCells, GroundwaterHeatingOnlyAuxiliaryBasis = family == H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater && !sharedHeatingDhwGenerator
            ? new(nominalPowerKilowatts, defaults.HeatPumpThermodynamicQualityFactor, runtimeH) : null };
    }

    private static H5056HeatPumpGenerationCalculation CalculateBivalentAlternative(
        H5056SystemDefaultSet defaults,
        ClimateResult climate,
        IReadOnlyList<double> requiredH,
        IReadOnlyList<double> requiredTw,
        H5056HeatingDistributionDiagnostics distribution,
        H5056HeatPumpTemperatureFrequencyInput temperatureFrequency,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        double dailyHeatingHours,
        double indoorTemperatureCelsius,
        double referenceFloorAreaSquareMetres,
        double dailyDhwHeatDemandWhPerSquareMetre,
        IReadOnlyList<double> dhwMeanPipeTemperatureCelsius,
        double nominalPowerKilowatts,
        bool validationOnlyContext, bool jointTimebase, double? resolvedHeatingBufferVolumeLitres,H5056GeneratorSinkPolicy sinkPolicy,
        H5056HeatingDhwDefinition definition,H5056CoupledPlant? connectedPlant)
    {
        var genH = new double[12];
        var genTw = new double[12];
        var envH = new double[12];
        var envTw = new double[12];
        var electricH = new double[12];
        var electricTw = new double[12];
        var solidH = new double[12];
        var solidTw = new double[12];
        var hpDeliveredH = new double[12];
        var additionalDeliveredH = new double[12];
        if (jointTimebase && (!validationOnlyContext || resolvedHeatingBufferVolumeLitres is null))
            throw new InvalidOperationException("EAW-H5056-B11G: explicit validation-only resolved heating storage required.");
        // Bind once per plant. Temperature classes select the space-heating
        // source only. The DHW charging service stays on the compressor.
        if(connectedPlant is null)
        {
            // Standalone H5056 callers have no orchestration graph.
            var graph=H505xTechnicalSystemBootstrap.Materialize(new[]{definition});
            if(!graph.IsValid)throw new InvalidOperationException("Invalid standalone alternative plant.");
            connectedPlant=new H5056CoupledPlant(graph.Model,definition.ZoneId);
        }
        var alternative=connectedPlant.RequireAlternative(definition.ZoneId,
            defaults.HeatPumpBivalenceTemperatureCelsius,nominalPowerKilowatts);
        bool PrimaryOwns(int temperature)=>alternative.CompressorOwns(temperature);
        var bivalentCells=jointTimebase ? new List<H5056BivalentJointCell>() : null;
        var temperatureBins = BuildTemperatureBins(climate, temperatureFrequency, heatingDays,jointTimebase);

        for (var month = 0; month < 12; month++)
        {
            var h = Math.Max(0.0, requiredH[month]);
            var tw = Math.Max(0.0, requiredTw[month]);
            var flow = ResolveFlowTemperature(distribution, month, defaults.HeatingFlowTemperatureCelsius);
            ElectricalHeatPumpMonth hp;
            if(jointTimebase)
            {
                var bins=temperatureBins[month];
                var cells=H5056BivalentJointDiagnostic.CalculateClasses(month+1,bins.CrossClassHours!,bins.HeatingDayCounts,bins.HourCounts,h,tw,flow,defaults.DhwMeanTemperatureCelsius,indoorTemperatureCelsius,defaults.HeatPumpThermodynamicQualityFactor,nominalPowerKilowatts,resolvedHeatingBufferVolumeLitres!.Value,defaults.HeatPumpBivalenceTemperatureCelsius,heatingDays[month],dailyHeatingHours,H5056BivalenceClassOwner.HeatPump,H5056GeneratorSinkDiagnostic.Selector(sinkPolicy,distribution.Months[month],indoorTemperatureCelsius,defaults.HeatingFlowTemperatureCelsius),PrimaryOwns);
                bivalentCells!.AddRange(cells);
                var qh=cells.Sum(x=>x.HeatingHeat); var eh=cells.Sum(x=>x.HeatingElectricity); var ew=cells.Sum(x=>x.DhwElectricity);
                hp=new(qh,eh,qh-eh,ew,tw-ew,cells.Sum(x=>x.HeatingRuntime));
            }
            else hp = CalculateElectricalHeatPumpMonth(
                h, tw, temperatureBins[month], flow, defaults.DhwMeanTemperatureCelsius,
                indoorTemperatureCelsius, H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
                defaults.HeatPumpThermodynamicQualityFactor, nominalPowerKilowatts,
                heatingDays[month], dailyHeatingHours,
                storageVolumeLitres: 25.0 * nominalPowerKilowatts, modulating: true,
                bivalentAlternative: true, defaults.HeatPumpBivalenceTemperatureCelsius,
                validationOnlyCombinedSeparateService: validationOnlyContext,primaryOwns:PrimaryOwns);

            hpDeliveredH[month] = hp.DeliveredHeating;
            additionalDeliveredH[month] = Math.Max(0.0, h - hp.DeliveredHeating);
            electricH[month] = hp.ElectricityHeating;
            electricTw[month] = hp.ElectricityDhw;
            envH[month] = hp.EnvironmentalHeating;
            envTw[month] = hp.EnvironmentalDhw;

            // DHW remains on the heat pump (H 5056-1 §9.3); the additional logwood
            // system is allocated only by Eq.(149)-(151) to space heating.
            genTw[month] = 0.0;
        }

        // Table 47 registers the additional generator as a conditioned, non-modulating,
        // manually fed biomass boiler (1995-2012), nominally 8 kW, in a combined RH/WW
        // equipment topology. The inherited validation-only route assumes the HP supplies
        // useful DHW under §9.3. Its mixed pre-HP DHW loss-share and boiler-only runtime
        // basis is not a coherent Eq.(101)/(107) combined-generator boundary (B11K audit).
        // Retain legacy receipts for regression; do not infer a new service connection,
        // transfer losses, or admit this route from aggregate HEB agreement.
        var logWoodLosses = CalculateBivalentLogWoodBoilerLosses(
            additionalDeliveredH,
            requiredTw,
            heatingDays,
            usageDays,
            dailyHeatingHours,
            distribution,
            climate,
            referenceFloorAreaSquareMetres,
            indoorTemperatureCelsius,
            defaults.DhwMeanTemperatureCelsius,
            H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.LogWood),
            alternative.BackupKw ?? BivalentTable47CombinedBoilerNominalThermalPowerKilowatts);
        for (var month = 0; month < 12; month++)
        {
            genH[month] = logWoodLosses.HeatingLosses[month];
            genTw[month] = logWoodLosses.DhwLosses[month];
            solidH[month] = additionalDeliveredH[month] + genH[month];
            solidTw[month] = genTw[month];
        }

        // Capture the exact bins consumed above, not a second climate materialization.
        var dispatchTrace = bivalentCells is null ? null : Enumerable.Range(0,12).Select(m =>
        {
            var bins = temperatureBins[m];
            var split = H5056BivalentAlternativeHeatAllocationCalculator.Calculate(bins.HeatingDayCounts, indoorTemperatureCelsius, defaults.HeatPumpBivalenceTemperatureCelsius, PrimaryOwns);
            var cells = bivalentCells.Where(x => x.Month == m+1).ToArray();
            var exactClassHgt = bins.HeatingDayCounts.Where(x => x.Key == defaults.HeatPumpBivalenceTemperatureCelsius).Sum(x => Math.Max(0,indoorTemperatureCelsius-x.Key)*x.Value);
            return new H5056BivalentMonthlyDispatchReceipt(m+1,climate.Basis.ToString(),temperatureFrequency.InterpretationProfileId,temperatureFrequency.ClimateRegionCode,
                climate.MonthlyOutdoorTemperatureCelsius[m],(temperatureFrequency.DiagnosticFrequencyMonthlyMeans ?? climate.MonthlyOutdoorTemperatureCelsius)[m],
                temperatureFrequency.MonthlyDailyTemperatureAmplitudeKelvin[m],temperatureFrequency.MonthlyTemperatureAmplitudeKelvin[m],temperatureFrequency.DiagnosticMeanCentered,
                heatingDays[m],bins.HourCounts.Values.Sum(),bins.HeatingDayCounts,bins.HourCounts,split.TotalHeatingDegreeDays,split.HeatPumpHeatingDegreeDays,split.AdditionalGeneratorHeatingDegreeDays,exactClassHgt,
                Math.Max(0,requiredH[m]),Math.Max(0,requiredTw[m]),hpDeliveredH[m],additionalDeliveredH[m],cells.Sum(x=>x.DhwHeat),cells.Sum(x=>x.HeatingRuntime),cells.Sum(x=>x.DhwRuntime),electricH[m],electricTw[m],envH[m],envTw[m],solidH[m],solidTw[m],false);
        }).ToArray();
        return H5056HeatPumpGenerationCalculation.Create(
            genH, genTw, envH, envTw,
            electricH, electricTw, null, null, solidH, solidTw,
            hpDeliveredH, additionalDeliveredH, false,
            $"H 5056-1:2025-10 §9.3 and §9.4.1 Eq.(123)-(151), Tables 41-45: air/water f0={defaults.HeatPumpThermodynamicQualityFactor:R}, bivalence {defaults.HeatPumpBivalenceTemperatureCelsius:R} °C. Exact θBp is assigned once to the HP under {H5056HeatPumpSourceSemantics.BivalenceHpInclusiveBoundaryProfile}; modulating runtime uses {H5056HeatPumpRuntimeCalculator.ModulatingDurationReconciliationProfile}; combined RH/DHW separate-service states are permitted only in validation-only context under {H5056HeatPumpSourceSemantics.CombinedSeparateServiceEvidenceProfile}. H 5056-2 'ab 2005' Table-41 period remains non-source-closed unless explicitly supplied. Temperature-frequency evidence: {temperatureFrequency.Source}. Joint mode={jointTimebase}; {H5056BivalentJointDiagnostic.Profile}; legacy combined wood-loss allocation remains source-open.") with { BivalentJointCells=bivalentCells, BivalentDispatchTrace=dispatchTrace };
    }

    private static BivalentLogWoodBoilerLosses CalculateBivalentLogWoodBoilerLosses(
        IReadOnlyList<double> additionalHeating,
        IReadOnlyList<double> dhwServiceBasis,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        double dailyHeatingHours,
        H5056HeatingDistributionDiagnostics distribution,
        ClimateResult climate,
        double referenceFloorAreaSquareMetres,
        double conditionedTemperatureCelsius,
        double dhwStorageMeanTemperatureCelsius,
        double higherToLowerHeatingValueFactor,
        double nominalPowerKilowatts)
    {
        var heatingLosses = new double[12];
        var dhwLosses = new double[12];
        var efficiency = H5056NormativeEquationKernel.Eq325To327BoilerDefaults(
            nominalPowerKilowatts, 65.3, 7.7, 0.0, 0.0, 5.0, 1.0);
        var annualHeatingDays = heatingDays.Sum();
        var annualAdditionalHeat = additionalHeating.Sum();
        var heatingCyclingFactor = H5056NormativeEquationKernel.Table35HeatingCyclingFactor(
            referenceFloorAreaSquareMetres, 0.0);

        for (var month = 0; month < 12; month++)
        {
            var qh = Math.Max(0.0, additionalHeating[month]);
            var qtService = Math.Max(0.0, dhwServiceBasis[month]);
            var shares = H5056NormativeEquationKernel.Eq9To12DemandShares(qh, qtService);
            var meanHeatingCircuitTemperature = distribution.Months[month].MeanHeatingCircuitTemperatureCelsius;
            var combinedTemperature = H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(
                meanHeatingCircuitTemperature, dhwStorageMeanTemperatureCelsius, shares.DhwShare);
            var qbb = H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(
                efficiency.QbbPb, combinedTemperature, conditionedTemperatureCelsius);
            var runtime = H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(qh, nominalPowerKilowatts);
            var standby = H5056NormativeEquationKernel.Eq109CombinedStandbyHours(
                usageDays[month], heatingDays[month], runtime);
            var operatingLoss = H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(
                nominalPowerKilowatts, higherToLowerHeatingValueFactor, efficiency.Eta100, runtime);
            var standbyLoss = H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(
                nominalPowerKilowatts, qbb, standby);
            var heatingCyclingLoss = H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(
                0.50, 0.70, heatingCyclingFactor,
                heatingDays[month], annualHeatingDays, annualAdditionalHeat);
            var totalCombinedLoss = operatingLoss + standbyLoss + 0.60 * heatingCyclingLoss;
            var allocation = H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(
                totalCombinedLoss, qh, qtService);
            heatingLosses[month] = allocation.HeatingAllocatedLossKilowattHours;
            dhwLosses[month] = allocation.DhwAllocatedLossKilowattHours;
        }

        return new BivalentLogWoodBoilerLosses(heatingLosses, dhwLosses);
    }

    // Shared reference plant adapter: use the SAME interval operation,
    // capacity, COP and joint compressor runtime as ordinary H5056.
    internal sealed record SharedReferenceIntervalResult(double DesignRatingKw,double MinimumJointRatingKw,
        double ExecutedRatingKw,IReadOnlyList<H5056CrossClassReceipt> Intervals);

    // Independent reference rating witness using the same joint daily/hourly
    // calendar, capacity curves and conversion operator as the existing B11E route.
    // Eq103 design is retained. A capacity-sized extension is comparative only.
    internal static SharedReferenceIntervalResult CalculateSharedReferenceIntervals(
        EawProject project,ClimateResult climate,IReadOnlyList<double> heatingDays,double dailyHeatingHours,
        double room,double nominal,double dhwSink,IReadOnlyList<double> flow,
        IReadOnlyList<double> heating,IReadOnlyList<double> dhw,double? pairedRatingFloor=null)
        =>CalculateSharedReferenceIntervals(climate,H5056HeatingDhwCalculator.ResolveHeatPumpTemperatureFrequency(project,climate),
            heatingDays,dailyHeatingHours,room,nominal,dhwSink,flow,heating,dhw,pairedRatingFloor);

    internal static SharedReferenceIntervalResult CalculateSharedReferenceIntervals(
        ClimateResult climate,H5056HeatPumpTemperatureFrequencyInput frequency,IReadOnlyList<double> heatingDays,
        double dailyHeatingHours,double room,double nominal,double dhwSink,IReadOnlyList<double> flow,
        IReadOnlyList<double> heating,IReadOnlyList<double> dhw,double? pairedRatingFloor=null,double? cylinderLitres=null,
        H5056SharedReferenceEquipment.IntervalCircuit? circuit=null)
    {
        if(pairedRatingFloor is double floor&&(!double.IsFinite(floor)||floor<=0))
            throw new InvalidOperationException("Invalid independently calculated paired reference capacity.");
        ValidateTwelve(heatingDays,nameof(heatingDays));ValidateTwelve(flow,nameof(flow));
        ValidateTwelve(heating,nameof(heating));ValidateTwelve(dhw,nameof(dhw));
        if(!double.IsFinite(nominal)||nominal<=0||!double.IsFinite(dailyHeatingHours)||dailyHeatingHours<=0||dailyHeatingHours>24||
            !double.IsFinite(room)||!double.IsFinite(dhwSink)||dhwSink<=room||
            flow.Any(v=>!double.IsFinite(v)||v<room)||heating.Concat(dhw).Any(v=>!double.IsFinite(v)||v<0))
            throw new InvalidOperationException("Invalid independent combined reference HP input.");
        var hourly=circuit?.HourlyComparison==true;
        var bins=BuildTemperatureBins(climate,frequency,heatingDays,crossClass:true,hourlyComparison:hourly);
        double minimum=0;
        for(int m=0;m<12;m++)
        {
            var b=bins[m];
            var calendar=b.CrossClassHours??throw new InvalidOperationException("Reference joint calendar missing");
            var totalHours=calendar.Values.Sum();
            var hgt=b.HeatingDayCounts.ToDictionary(x=>x.Key,x=>Math.Max(0,room-x.Key)*x.Value);
            var total=hgt.Values.Sum();
            if(heating[m]>0&&total<=0)throw new InvalidOperationException("Positive reference heating has no daily class.");
            double Capacity(double sink,int temperature)=>H5056HeatPumpTable43.ThermalCapacityKilowatts(
                H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,1,sink,hourly?temperature+0.5:temperature);
            var hr=hgt.Where(x=>x.Value>0&&heating[m]>0).ToDictionary(x=>x.Key,x=>heating[m]*x.Value/total/Capacity(circuit?.Sink(m,x.Key,room)??flow[m],x.Key));
            var wr=b.HourCounts.Where(x=>x.Value>0&&dhw[m]>0).ToDictionary(x=>x.Key,x=>dhw[m]*x.Value/totalHours/Capacity(dhwSink,x.Key));
            minimum=Math.Max(minimum,H5056JointTimebaseDiagnostic.MinimumRating(calendar,hr,wr));
            foreach(var x in hr)
            {
                var available=b.HeatingDayCounts[x.Key]*dailyHeatingHours;
                if(available<=0)throw new InvalidOperationException("Heating duty has no operating hours.");
                minimum=Math.Max(minimum,x.Value/available);
            }
        }
        // A strict numerical margin is required by Allocate; do not clip loads.
        var rating=Math.Max(Math.Max(nominal,pairedRatingFloor??0),hourly?minimum*(1+1e-9)+1e-9:minimum*(1+1e-8)+1e-9);
        if(!double.IsFinite(rating))throw new InvalidOperationException("Reference joint rating is not finite.");
        var intervals=new List<H5056CrossClassReceipt>();
        for(int m=0;m<12;m++)
        {
            var cells=new List<H5056CrossClassReceipt>();
            _=CalculateCrossClassMonth(heating[m],dhw[m],bins[m],flow[m],dhwSink,room,.36,rating,heatingDays[m],m+1,cells,
                serviceDailyHeatingHours:dailyHeatingHours,referenceCylinderLitres:cylinderLitres,referenceCircuit:circuit);
            foreach(var row in cells.GroupBy(c=>c.DailyClass))
            {
                // H 5056-1 §9.2.1, Eq. 138–139. Positive runtime must be strictly
                // below the available interval. A zero-load, zero-day bin is valid.
                var runtime=row.Sum(c=>c.HeatingHours);
                var limit=bins[m].HeatingDayCounts[row.Key]*dailyHeatingHours;
                if(!double.IsFinite(runtime)||!double.IsFinite(limit)||runtime<0||limit<0||
                    (runtime>0 && runtime>=limit))
                    throw new InvalidOperationException($"Reference heating runtime outside interval: month {m+1}, class {row.Key}, {runtime:R} h of {limit:R} h.");
            }
            intervals.AddRange(cells);
        }
        return new(nominal,minimum,rating,intervals.AsReadOnly());
    }

    internal static H5056HeatPumpGenerationCalculation CalculateSizedReference(
        H5056SharedReferenceEquipment.ReferenceHeatPumpRating rating,H5056SystemDefaultSet defaults,
        ClimateResult climate,H5056HeatPumpTemperatureFrequencyInput frequency,
        IReadOnlyList<double> requiredH,IReadOnlyList<double> requiredTw,H5056HeatingDistributionDiagnostics distribution,
        IReadOnlyList<double> heatingDays,double hours,double room,double cylinderLitres)
    {
        var flow=Enumerable.Range(0,12).Select(m=>ResolveFlowTemperature(distribution,m,defaults.HeatingFlowTemperatureCelsius)).ToArray();
        if(defaults.HeatPumpThermodynamicQualityFactor!=.36)
            throw new InvalidOperationException("Reference HP capacity requires the resolved reference quality factor.");
        var design=H5056SharedReferenceEquipment.ResolveReferenceHeatPumpCapacity(climate,frequency,rating.CandidateKw,room,hours,
            defaults.DhwMeanTemperatureCelsius,heatingDays,flow,new MonthlyValues<EnergyKWh>(requiredH),
            new MonthlyValues<EnergyKWh>(requiredTw),rating.NominalKw,cylinderLitres,
            new H5056SharedReferenceEquipment.IntervalCircuit(distribution.Months,defaults.HeatingFlowTemperatureCelsius,
                H5056EmitterType.SurfaceHeating){HourlyComparison=rating.HourlyComparison});
        if(design.Sizing.ExecutedNominalKw!=rating.NominalKw)
            throw new InvalidOperationException("Reference HP physical rating insufficient for recalculated inlets; rematerialization required.");
        double[] Sum(Func<H5056CrossClassReceipt,double> selector)=>Enumerable.Range(1,12)
            .Select(m=>design.Intervals.Where(c=>c.Month==m).Sum(selector)).ToArray();
        var heat=Sum(c=>c.Heat);var water=Sum(c=>c.Dhw);
        var eh=Sum(c=>c.HeatingDrive);var ew=Sum(c=>c.DhwDrive);
        return H5056HeatPumpGenerationCalculation.Create(new double[12],new double[12],
            heat.Zip(eh,(q,e)=>q-e).ToArray(),water.Zip(ew,(q,e)=>q-e).ToArray(),
            eh,ew,null,null,null,null,heat,null,false,
            "Capacity-sized independent A/W reference: common Table43/44 joint interval conversion; statutory authority remains open.")
            with {ReferenceHeatPumpCrossClassCells=design.Intervals};
    }

    private static ElectricalHeatPumpMonth CalculateElectricalHeatPumpMonth(
        double requiredHeating,
        double requiredDhw,
        HeatPumpTemperatureBins temperatureBins,
        double heatingFlowTemperatureCelsius,
        double dhwSinkTemperatureCelsius,
        double indoorTemperatureCelsius,
        H5056HeatPumpSourceSinkFamily sourceSinkFamily,
        double thermodynamicQualityFactor,
        double nominalThermalPowerKilowatts,
        double heatingDays,
        double dailyHeatingHours,
        double storageVolumeLitres,
        bool modulating,
        bool bivalentAlternative,
        double bivalenceTemperatureCelsius,
        bool validationOnlyCombinedSeparateService,
        bool sharedHeatingDhwGenerator = false, List<H5056ReferenceHeatPumpIntervalReceipt>? referenceIntervals = null, int monthIndex = 0, bool largeAreaEmission = false, Func<int,double>? heatingSinkSelector = null,Func<int,bool>? primaryOwns=null)
    {
        if (requiredHeating <= 0.0 && requiredDhw <= 0.0)
            return default;

        if (!sharedHeatingDhwGenerator)
            H5056HeatPumpSourceSemantics.EnsureCombinedOperationAllowed(
                requiredHeating, requiredDhw, validationOnlyCombinedSeparateService);
        H5056HeatPumpTechnologyRegistry.EnsureExecutable(sourceSinkFamily);

        var heatingWeights = new Dictionary<int, double>();
        var totalHeatingDegreeDays = 0.0;
        foreach (var pair in temperatureBins.HeatingDayCounts)
        {
            var interval = pair.Key;
            var degree = Math.Max(0.0, indoorTemperatureCelsius - interval);
            var value = degree * pair.Value;
            if (value <= 0.0) continue;
            totalHeatingDegreeDays += value;
            if (!bivalentAlternative || (primaryOwns??throw new InvalidOperationException("Bivalent control missing."))(interval))
                heatingWeights[interval] = value;
        }

        if (requiredHeating > 0.0 && totalHeatingDegreeDays <= 1e-12)
            throw new InvalidOperationException("EAW-H5056-HP-HGT: positive heating demand has no allocatable heating degree-days.");
        var hpHeatingDegreeDays = heatingWeights.Values.Sum();
        var hpHeatingFraction = bivalentAlternative
            ? H5056BivalentAlternativeHeatAllocationCalculator.Calculate(
                temperatureBins.HeatingDayCounts, indoorTemperatureCelsius, bivalenceTemperatureCelsius, primaryOwns).HeatPumpShare
            : (totalHeatingDegreeDays <= 1e-12 ? 1.0 : Math.Clamp(hpHeatingDegreeDays / totalHeatingDegreeDays, 0.0, 1.0));
        var deliveredHeating = requiredHeating * hpHeatingFraction;
        var totalMonthHours = temperatureBins.HourCounts.Values.Sum();
        if (requiredDhw > 0.0 && totalMonthHours <= 1e-12)
            throw new InvalidOperationException("EAW-H5056-HP-HOURS: positive DHW demand has no allocatable temperature-bin hours.");

        var electricityHeating = 0.0;
        var environmentalHeating = 0.0;
        var electricityDhw = 0.0;
        var environmentalDhw = 0.0;
        var runtimeH = 0.0;

        foreach (var interval in temperatureBins.HeatingDayCounts.Keys
                     .Union(temperatureBins.HourCounts.Keys)
                     .OrderBy(x => x))
        {
            var hours = temperatureBins.HourCounts.TryGetValue(interval, out var intervalHours)
                ? Math.Max(0.0, intervalHours) : 0.0;
            var heatingDayCount = temperatureBins.HeatingDayCounts.TryGetValue(interval, out var intervalDays)
                ? Math.Max(0.0, intervalDays) : 0.0;
            if (hours <= 0.0 && heatingDayCount <= 0.0) continue;
            var source = H5056HeatPumpTable45.SourceTemperatureCelsius(sourceSinkFamily, interval);
            var heatingWeight = hpHeatingDegreeDays <= 1e-12 || !heatingWeights.TryGetValue(interval, out var hgt)
                ? 0.0 : hgt / hpHeatingDegreeDays;
            var qH = deliveredHeating * heatingWeight;
            var qTw = requiredDhw > 0.0 ? requiredDhw * hours / totalMonthHours : 0.0;
            if (qH <= 0.0 && qTw <= 0.0) continue;

            var sinkH = qH > 0 ? heatingSinkSelector?.Invoke(interval) ?? heatingFlowTemperatureCelsius : heatingFlowTemperatureCelsius;
            var capH = qH > 0.0 ? H5056HeatPumpTable43.ThermalCapacityKilowatts(sourceSinkFamily, nominalThermalPowerKilowatts, sinkH, source) : 0.0;
            var capTw = qTw > 0.0 ? H5056HeatPumpTable43.ThermalCapacityKilowatts(sourceSinkFamily, nominalThermalPowerKilowatts, dhwSinkTemperatureCelsius, source) : 0.0;
            var availableHeatingHours = Math.Max(0.0, heatingDayCount * Math.Max(0.0, dailyHeatingHours));

            // Shared equipment may operate sequentially at two sink temperatures.
            // The sum of compressor runtime must fit the SAME interval. This is an
            // explicit named reconciliation for H5056-1 §9.3, not a claimed exact
            // source interpretation of an unspecified denominator.
            var runtimePolicy = modulating
                ? H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration
                : H5056HeatPumpRuntimePolicy.SourceExactNonModulating;
            (H5056HeatPumpRuntimeState? Heating,H5056HeatPumpRuntimeState? Dhw,double CommonLoadFactor,double TotalRuntimeHours) joint=default;
            if(sharedHeatingDhwGenerator)
            {
                try { joint=H5056HeatPumpRuntimeCalculator.ResolveJoint(qH,capH,availableHeatingHours,qTw,capTw,hours,runtimePolicy); }
                catch(InvalidOperationException ex) when(referenceIntervals is not null)
                {
                    throw new InvalidOperationException(FormattableString.Invariant($"{ex.Message} B11D month={monthIndex+1}; class={interval}; QH={qH:R}; QTW={qTw:R}; PH={capH:R}; PTW={capTw:R}; dailyHeatingHours={availableHeatingHours:R}; hourlyIntervalHours={hours:R}; nominal={nominalThermalPowerKilowatts:R}"),ex);
                }
            }
            H5056HeatPumpRuntimeState? hRuntime = sharedHeatingDhwGenerator
                ? joint.Heating
                : qH > 0.0 ? H5056HeatPumpRuntimeCalculator.Resolve(qH, capH, availableHeatingHours, runtimePolicy) : null;
            H5056HeatPumpRuntimeState? twRuntime = sharedHeatingDhwGenerator
                ? joint.Dhw
                : qTw > 0.0 ? H5056HeatPumpRuntimeCalculator.Resolve(qTw, capTw, hours, runtimePolicy) : null;
            var commonLoadFactor = sharedHeatingDhwGenerator ? joint.CommonLoadFactor : 0.0;
            double driveH=0, driveTw=0, plH=0, plTw=0;
            if (qH > 0.0)
            {
                var operating = hRuntime!;
                runtimeH += operating.RuntimeHours;
                var partLoad = H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeAreaEmission,
                    sharedHeatingDhwGenerator ? commonLoadFactor : operating.LoadFactor, storageVolumeLitres, nominalThermalPowerKilowatts);
                var energy = H5056HeatPumpIntervalEquations.CalculateEnergy(qH, thermodynamicQualityFactor,
                    sinkH, source, partLoad, operating.ModulationFactor);
                driveH=energy.DriveEnergyKilowattHours; plH=partLoad;
                electricityHeating += energy.DriveEnergyKilowattHours;
                environmentalHeating += energy.EnvironmentalHeatKilowattHours;
            }
            if (qTw > 0.0)
            {
                var operating = twRuntime!;
                var partLoad = H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeAreaEmission,
                    sharedHeatingDhwGenerator ? commonLoadFactor : operating.LoadFactor, storageVolumeLitres, nominalThermalPowerKilowatts);
                var energy = H5056HeatPumpIntervalEquations.CalculateEnergy(qTw, thermodynamicQualityFactor,
                    dhwSinkTemperatureCelsius, source, partLoad, operating.ModulationFactor);
                driveTw=energy.DriveEnergyKilowattHours; plTw=partLoad;
                electricityDhw += energy.DriveEnergyKilowattHours;
                environmentalDhw += energy.EnvironmentalHeatKilowattHours;
            }
            referenceIntervals?.Add(new(monthIndex+1,interval,hours,availableHeatingHours,qH,qTw,capH,capTw,hRuntime?.RuntimeHours??0,twRuntime?.RuntimeHours??0,sharedHeatingDhwGenerator?commonLoadFactor:hRuntime?.LoadFactor??0,sinkH,dhwSinkTemperatureCelsius,source,plH,plTw,driveH,driveTw));
        }

        return new ElectricalHeatPumpMonth(
            deliveredHeating,
            electricityHeating,
            environmentalHeating,
            electricityDhw,
            environmentalDhw, runtimeH);
    }

    // REF5M: lower edge for HGT and Eq.(4)/(5) curve, midpoint for source.
    // Hour-frequency/24 as day-equivalent is a diagnostic convention, not a normative daily-class claim.
    private static Dictionary<int, Dictionary<int,double>> ReadReferenceClasses(H5056ComparisonClimateClasses input)
    {
        return input.CopyHours().Select((a,i)=>(Month:i+1,Values:a.Select((h,k)=>(Key:k-30,Hours:h)).ToDictionary(x=>x.Key,x=>x.Hours))).ToDictionary(x=>x.Month,x=>x.Values);
    }
    private static ElectricalHeatPumpMonth CalculateReferenceClassMonth(double requiredH, double requiredTw,
        Dictionary<int,double> classes, double sinkTw, double indoor, double f0, double nominal,
        double heatingDays, int month, H5056HeatingCircuitMonthDiagnostics distribution, double designFlow,
        double dhwStorageLitres, List<H5056ReferenceHeatPumpIntervalReceipt> receipts)
    {
        double hoursTotal=classes.Values.Sum();
        if(Math.Abs(hoursTotal-distribution.CalendarDays*24)>1e-8 || (heatingDays!=0 && Math.Abs(heatingDays*24-hoursTotal)>1e-8))
            throw new InvalidOperationException("REF5M: calendar mismatch");
        var hgt=classes.Sum(x=>Math.Max(0,indoor-x.Key)*x.Value);
        if(requiredH>0 && (hgt<=0 || distribution.HeatingLimitTemperatureCelsius is null)) throw new InvalidOperationException("REF5M: no heating weight or boundary");
        double heat=0,water=0,driveH=0,driveTw=0,runtime=0;
        foreach(var (lower,hours) in classes.OrderBy(x=>x.Key))
        {
            if(hours==0) continue;
            var source=H5056HeatPumpIntervalEquations.Table45SourceTemperatureCelsius(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,lower+0.5);
            var qh=requiredH>0?requiredH*Math.Max(0,indoor-lower)*hours/hgt:0;
            var qw=requiredTw*hours/hoursTotal;
            var sinkH=qh>0?H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(
                H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(distribution.HeatingLimitTemperatureCelsius!.Value,lower,distribution.NormalOutdoorTemperatureCelsius),
                H5056HeatingDistributionCatalog.EmitterExponent(H5056EmitterType.SurfaceHeating),designFlow,indoor,indoor):indoor;
            var capH=qh>0?H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sinkH,source):0;
            var capW=qw>0?H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sinkTw,source):0;
            var th=qh>0?qh/capH:0; var tw=qw>0?qw/capW:0;
            var fc=(th+tw)/hours;
            if(!double.IsFinite(fc)||fc<0||fc>1) throw new InvalidOperationException(FormattableString.Invariant(
                $"REF5M: interval capacity exceeded; month={month}; lowerC={lower}; hours={hours:R}; heatingKwh={qh:R}; dhwKwh={qw:R}; sourceC={source:R}; heatingSinkC={sinkH:R}; dhwSinkC={sinkTw:R}; heatingCapacityKw={capH:R}; dhwCapacityKw={capW:R}; nominalKw={nominal:R}; normalOutdoorC={distribution.NormalOutdoorTemperatureCelsius:R}; heatingHours={th:R}; dhwHours={tw:R}; occupancy={fc:R}; intervalMinimumNominalKwAtFixedBoundary={nominal*fc:R}"));
            var plH=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,fc,0,nominal);
            var plW=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,dhwStorageLitres,nominal);
            var eh=qh>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qh,f0,sinkH,source,plH,1).DriveEnergyKilowattHours:0;
            var ew=qw>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qw,f0,sinkTw,source,plW,1).DriveEnergyKilowattHours:0;
            heat+=qh;water+=qw;driveH+=eh;driveTw+=ew;runtime+=th;
            receipts.Add(new(month,lower,hours,requiredH>0?hours:0,qh,qw,capH,capW,th,tw,fc,sinkH,sinkTw,source,plH,plW,eh,ew));
        }
        if(Math.Abs(heat-requiredH)>1e-8 || Math.Abs(water-requiredTw)>1e-8) throw new InvalidOperationException("REF5M: heat allocation does not close");
        return new(heat,driveH,heat-driveH,driveTw,water-driveTw,runtime);
    }
    // B11E: sufficient calendar allocation witness, preserving the two normative class margins.
    // Cell occupancy is a conditional Table 44 denominator, not source-closed §9.3.
    // REF7T: reuse the same service/calendar operator for accepted storage charging duties.
    internal static IReadOnlyList<H5056CrossClassReceipt> CalculateStorageChargingMonth(
        H5056SharedStorageGeneratorConversion.HeatPumpInput input,
        H5056SharedStorageGeneratorConversion.HeatPumpMonth m, int month)
    {
        var rows=m.Calendar.GroupBy(x=>x.Key.Daily).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value)/24d);
        var cols=m.Calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        if(m.HeatingDays==0) rows=rows.ToDictionary(x=>x.Key,x=>0d);
        var cells=new List<H5056CrossClassReceipt>();
        CalculateCrossClassMonth(m.HeatingChargeKwh,m.DhwChargeKwh,new(rows,cols,m.Calendar),
            m.HeatingSinkC,m.DhwSinkC,input.IndoorC,input.QualityFactor,input.NominalKw,m.HeatingDays,month,
            cells,m.HeatingSinkByDailyClass is {} sinks?j=>sinks[j]:null,input.Services,input.LargeAreaEmission,input.StorageLitres,input.StorageLitres);
        return cells.AsReadOnly();
    }

    private static ElectricalHeatPumpMonth CalculateCrossClassMonth(double requiredH,double requiredTw,HeatPumpTemperatureBins bins,
        double sinkH,double sinkTw,double indoor,double f0,double nominal,double heatingDays,int month,List<H5056CrossClassReceipt> receipts,Func<int,double>? heatingSinkByClass=null,H5056PhysicalHeatPumpServices? physicalServices=null,bool largeArea=true,double heatingBufferLitres=0,double dhwStorageLitres=0,double? serviceDailyHeatingHours=null,double? referenceCylinderLitres=null,
        H5056SharedReferenceEquipment.IntervalCircuit? referenceCircuit=null)
    {
        var calendar=bins.CrossClassHours ?? throw new InvalidOperationException("EAW-H5056-B11E: calendar missing");
        var allHours=calendar.Values.Sum();
        if(serviceDailyHeatingHours is {} dailyHours)
        {
            if(heatingSinkByClass is not null||!double.IsFinite(dailyHours)||dailyHours<=0||dailyHours>24||
                !double.IsFinite(heatingDays)||heatingDays<0||heatingDays*24>allHours+1e-8||
                Math.Abs(bins.HeatingDayCounts.Values.Sum()-heatingDays)>1e-8)
                throw new InvalidOperationException("Invalid joint compressor heating calendar.");
        }
        else if (heatingDays!=0 && Math.Abs(heatingDays*24-allHours)>1e-8)
            throw new InvalidOperationException("EAW-H5056-B11E: partial heating calendar not resolved");
        var hgt=bins.HeatingDayCounts.ToDictionary(x=>x.Key,x=>Math.Max(0,indoor-x.Key)*x.Value);
        var total=hgt.Values.Sum();
        if(requiredH>0 && total<=0)throw new InvalidOperationException("EAW-H5056-B11E: no positive heating class");
        double Source(int source)=>physicalServices?.SourceTemperature(source)??
            (referenceCircuit?.HourlyComparison==true?source+0.5:source);
        double Capacity(double power,double sink,int source)=>physicalServices is null?H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,power,sink,Source(source)):H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(physicalServices.Family,power,sink,Source(source));
        if(referenceCircuit is not null && (physicalServices is not null || heatingSinkByClass is not null || serviceDailyHeatingHours is null))
            throw new InvalidOperationException("Competing heat pump interval circuit authority.");
        double Sink(int source)=>referenceCircuit?.Sink(month-1,source,indoor)??heatingSinkByClass?.Invoke(source)??sinkH;
        var backup=physicalServices?.EffectiveBackup;
        // §9.4.2 Eq.152–159: the primary receives the capped degree-day contribution;
        // the secondary receives its complementary cold-class excess on the same Eq.127 heat basis.
        // The printed runtime statement is NOT established by the joint service allocation below.
        var parallel=backup?.Dispatch==H5056PhysicalBivalentDispatch.ParallelDegreeDays;
        var secondary=backup is null?new Dictionary<int,double>():hgt.Where(x=>x.Value>0 && requiredH>0 && backup.OwnsHeatingClass(x.Key)).ToDictionary(x=>x.Key,x=>backup.DispatchHeatingClass(x.Key,requiredH,total,bins.HeatingDayCounts[x.Key],indoor,serviceDailyHeatingHours??24).Secondary);
        var secondaryHours=calendar.GroupBy(x=>x.Key.Daily).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        if(backup is not null)
            foreach(var x in secondary)
                EawGeneratorDispatch.RequireCalendar(serviceDailyHeatingHours is double operatingHours
                    ? bins.HeatingDayCounts[x.Key]*operatingHours : secondaryHours[x.Key],1e-9,x.Value/backup.NominalThermalKw);
        var hr=parallel?hgt.Where(x=>x.Value>0 && requiredH>0).ToDictionary(x=>x.Key,x=>(requiredH*x.Value/total-secondary.GetValueOrDefault(x.Key))/Capacity(1,Sink(x.Key),x.Key)):
            hgt.Where(x=>x.Value>0 && requiredH>0 && !secondary.ContainsKey(x.Key)).ToDictionary(x=>x.Key,x=>requiredH*x.Value/total/Capacity(1,Sink(x.Key),x.Key));
        var wr=bins.HourCounts.Where(x=>x.Value>0 && requiredTw>0).ToDictionary(x=>x.Key,x=>requiredTw*x.Value/allHours/Capacity(1,sinkTw,x.Key));
        // REF7Q: reserve the *unreduced* monovalent heating duration first; retain the DHW
        // calendar margin. Reduced HP heat is represented by utilization, not shorter runtime.
        var preserveRuntime=parallel && backup!.ParallelRuntimePolicy==H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration;
        var monoHr=preserveRuntime?hgt.Where(x=>x.Value>0 && requiredH>0).ToDictionary(x=>x.Key,x=>requiredH*x.Value/total/Capacity(1,Sink(x.Key),x.Key)):null;
        if(preserveRuntime && monoHr!.Any(x=>x.Value>0 && hr.GetValueOrDefault(x.Key)<=0))
            throw new InvalidOperationException("REF7Q: positive monovalent duration with zero parallel HP contribution requires a separate standby model.");
        var schedule=H5056JointTimebaseDiagnostic.Allocate(calendar,monoHr??hr,wr,nominal);
        // Daily heating classes use the heating-day margin. Water service keeps
        // the complete hourly margin. Check actual run time after modulation.
        var heatingRuntimeByClass=new Dictionary<int,double>();
        double heat=0,water=0,driveH=0,driveTw=0,runtime=0;
        foreach(var c in schedule.Cells)
        {
            // Schedule allocates equivalent full-power durations. Common modulation preserves each service's thermal energy.
            var operating=physicalServices?.ResolveSharedRuntime(c.HeatingHours,c.DhwHours,c.CalendarHours) ?? (c.HeatingHours,c.DhwHours,1d,1d);
            var (heatingHours,dhwHours,degree,modulationFactor)=operating;
            if(serviceDailyHeatingHours is double hoursPerDay && heatingHours>0)
            {
                var used=heatingRuntimeByClass.GetValueOrDefault(c.DailyClass)+heatingHours;
                var available=bins.HeatingDayCounts[c.DailyClass]*hoursPerDay;
                if(!double.IsFinite(used)||used>=available)
                    throw new InvalidOperationException($"Compressor heating duty exceeds class calendar: month {month}, class {c.DailyClass}, {used:R} h of {available:R} h.");
                heatingRuntimeByClass[c.DailyClass]=used;
            }
            // Effective loading is energy-equivalent full-rated occupancy; actual compressor
            // occupancy remains the monovalent duration. The common heating/DHW Table44
            // denominator is still a comparative reconciliation, not statutory authority.
            var heatingLoad=preserveRuntime && monoHr!.GetValueOrDefault(c.DailyClass)>0?hr.GetValueOrDefault(c.DailyClass)/monoHr![c.DailyClass]:1d;
            var fc=(heatingHours*heatingLoad+dhwHours)/c.CalendarHours;
            var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,fc,0,nominal);
            // The common compressor occupancy does not make the DHW
            // cylinder a surface emitter. Apply the REF5M water row.
            var plTw=referenceCylinderLitres is double litres
                ? H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,litres,nominal) : pl;
            if(physicalServices is not null) (pl,plTw)=physicalServices.PartLoad(fc,largeArea,heatingBufferLitres,dhwStorageLitres,nominal);
            var qh=c.HeatingHours>0?c.HeatingHours*Capacity(nominal,Sink(c.DailyClass),c.DailyClass)*heatingLoad:0;
            var qw=c.DhwHours>0?c.DhwHours*Capacity(nominal,sinkTw,c.HourlyClass):0;
            var eh=qh>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qh,f0,Sink(c.DailyClass),Source(c.DailyClass),pl,modulationFactor).DriveEnergyKilowattHours:0;
            var ew=qw>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qw,f0,sinkTw,Source(c.HourlyClass),plTw,modulationFactor).DriveEnergyKilowattHours:0;
            heat+=qh;water+=qw;driveH+=eh;driveTw+=ew;runtime+=heatingHours;
            double? secondaryHeat=backup is null?null:secondary.GetValueOrDefault(c.DailyClass)*c.CalendarHours/secondaryHours[c.DailyClass];
            receipts.Add(new H5056CrossClassReceipt(month,c.DailyClass,c.HourlyClass,c.CalendarHours,heatingHours,dhwHours,fc,pl,qh,qw,eh,ew,schedule.MinimumRatingForUniformPolicy)
            { PhysicalSecondaryHeatKwh=secondaryHeat, PhysicalSecondaryGeneratorId=backup?.GeneratorId, PhysicalParallelHeatingLoadFraction=preserveRuntime?heatingLoad:null, PhysicalParallelActualOccupancy=preserveRuntime?(heatingHours+dhwHours)/c.CalendarHours:null, CrossClassNominalRatingKw=nominal, CrossClassHeatingSinkCelsius=qh>0?Sink(c.DailyClass):null, CrossClassDhwSinkCelsius=sinkTw, CrossClassQualityFactor=f0, PhysicalHeatingSourceCelsius=physicalServices is null?null:Source(c.DailyClass), PhysicalDhwSourceCelsius=physicalServices is null?null:Source(c.HourlyClass), PhysicalDhwPartLoad=physicalServices is null && referenceCylinderLitres is null?null:plTw,PhysicalModulationDegree=physicalServices?.RuntimePolicy==H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration?degree:null,PhysicalModulationFactor=physicalServices?.RuntimePolicy==H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration?modulationFactor:null });
        }
        // The established degree-day and compressor scheduling operators
        // retain their allocation semantics. Verify both delivered services,
        // never compensate a heat or DHW shortfall with another service.
        EawGeneratorDispatch.RequireBalance(requiredH,0,1e-8,new[]{heat,secondary.Values.Sum()});
        EawGeneratorDispatch.RequireBalance(requiredTw,0,1e-8,new[]{water});
        return new(heat,driveH,heat-driveH,driveTw,water-driveTw,runtime);
    }

    internal static H5056PhysicalHeatPumpPlant.CircuitDispatch CalculateCircuitDispatch(string generatorId,string plantId,
        H5056PhysicalHeatPumpServices services,ClimateResult climate,ClimateResult site,double nominal,double f0,
        double bufferLitres,double cylinderLitres,IReadOnlyList<H5056PhysicalHeatPumpPlant.CircuitInlet> inlets,
        H5056PhysicalHeatPumpPlant.SecondaryOperatingBoundary? secondary)
    {
        if(site.Basis!=ClimateBasis.Site||site.MonthlyDailyTemperatureAmplitudeKelvin is not {} daily||
            site.MonthlyTemperatureAmplitudeKelvin is not {} monthly||string.IsNullOrWhiteSpace(site.ClimateRegionCode)||
            climate.Basis==ClimateBasis.Site&&!site.Equals(climate))
            throw new InvalidOperationException("Multi-circuit HP requires the same resolved regional temperature calendar.");
        var frequency=new H5056HeatPumpTemperatureFrequencyInput(daily,monthly,site.ClimateRegionCode,climate.Basis!=ClimateBasis.Site,
            InterpretationProfileId,"B 8110-5 site amplitudes / "+site.ClimateRegionCode);
        var bins=inlets.ToDictionary(x=>x.CircuitId,x=>BuildTemperatureBins(climate,frequency,x.HeatingDays,true),StringComparer.Ordinal);
        var sourcePower=services.SourceAuxiliary?.ResolvePower(services.SourceKind)
            ??throw new InvalidOperationException("Explicit common source-drive COP boundary required.");
        var intervals=new List<H5056PhysicalHeatPumpPlant.CircuitInterval>();var minima=new List<double>();
        var backup=services.EffectiveBackup;var preserve=backup?.ParallelRuntimePolicy==H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration;
        var secondaryBins=secondary is null?null:BuildTemperatureBins(climate,frequency,secondary.HeatingDays,true);
        var secondaryClasses=new List<H5056PhysicalHeatPumpPlant.SecondaryCircuitClass>();
        var secondaryMonths=new List<H5056BivalentBoilerMonthInput>();
        for(int m=0;m<12;m++)
        {
            var calendar=bins[inlets[0].CircuitId][m].CrossClassHours!;
            var runtime=new List<H5056JointTimebaseDiagnostic.ServiceRuntime>();
            var primaryFraction=new Dictionary<(string Circuit,int Class),double>();
            double Capacity(H5056PhysicalHeatPumpPlant.CircuitInlet inlet,int key,double rating)
                =>H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(services.Family,rating,inlet.SinkCelsius[m],services.SourceTemperature(key));
            foreach(var inlet in inlets)
            {
                var b=bins[inlet.CircuitId][m];
                if(b.CrossClassHours!.Count!=calendar.Count||b.CrossClassHours.Any(x=>calendar.GetValueOrDefault(x.Key)!=x.Value))
                    throw new InvalidOperationException("Competing compressor temperature calendars.");
                var heating=inlet.Service==EawTechnicalService.SpaceHeating;
                var weights=heating?b.HeatingDayCounts.ToDictionary(x=>x.Key,x=>Math.Max(0,inlet.IndoorCelsius-x.Key)*x.Value):
                    b.HourCounts.ToDictionary(x=>x.Key,x=>x.Value);
                var total=weights.Values.Sum();var heat=inlet.RequiredHeat[m];
                if(heat>0&&total<=0)throw new InvalidOperationException("Positive circuit heat has no temperature class: "+inlet.CircuitId);
                var required=new Dictionary<int,double>();
                foreach(var weight in weights.Where(x=>heat>0&&x.Value>0))
                {
                    var q=heat*weight.Value/total;
                    var primary=q;
                    if(heating&&backup is not null&&backup.OwnsHeatingClass(weight.Key))
                    {
                        var split=backup.DispatchHeatingClass(weight.Key,heat,total,b.HeatingDayCounts[weight.Key],
                            inlet.IndoorCelsius,inlet.DailyHeatingHours);
                        primary=split.Primary;
                        secondaryClasses.Add(new(m+1,weight.Key,inlet.CircuitId,split.Secondary));
                    }
                    if(preserve&&heating&&primary<=0)throw new InvalidOperationException("Positive monovalent duration with zero HP heat requires a resolved standby policy.");
                    var reserved=preserve&&heating?q:primary;
                    if(reserved>0)
                    {
                        required.Add(weight.Key,reserved/Capacity(inlet,weight.Key,1));
                        primaryFraction.Add((inlet.CircuitId,weight.Key),primary/reserved);
                    }
                }
                runtime.Add(new(inlet.CircuitId,heating,required));
            }
            if(backup is not null)
            {
                var secondaryRows=secondaryClasses.Where(x=>x.Month==m+1).ToArray();
                var sb=secondaryBins![m];
                var availability=sb.HeatingDayCounts.Where(x=>backup.OwnsHeatingClass(x.Key))
                    .ToDictionary(x=>x.Key,x=>x.Value*secondary!.DailyHeatingHours);
                foreach(var day in secondaryRows.GroupBy(x=>x.DailyClass))
                    EawGeneratorDispatch.RequireCalendar(availability.GetValueOrDefault(day.Key),1e-8,day.Sum(x=>x.Heat)/backup.NominalThermalKw);
                secondaryMonths.Add(new(m+1,calendar.Values.Sum(),secondary!.HeatingDays[m]*secondary.DailyHeatingHours,
                    availability.Values.Sum(),inlets.Where(x=>x.Service==EawTechnicalService.SpaceHeating).Sum(x=>x.RequiredHeat[m]),
                    inlets.Where(x=>x.Service==EawTechnicalService.DomesticHotWater).Sum(x=>x.RequiredHeat[m]),
                    secondaryRows.Sum(x=>x.Heat),secondary.MeanCircuitCelsius[m]));
            }
            var schedule=H5056JointTimebaseDiagnostic.AllocateServices(calendar,runtime,nominal);
            minima.Add(schedule.SharedCalendar.MinimumRatingForUniformPolicy);
            foreach(var cell in schedule.SharedCalendar.Cells)
            {
                var (h,w,_,modulation)=services.ResolveSharedRuntime(cell.HeatingHours,cell.DhwHours,cell.CalendarHours);
                var slices=schedule.Services.Where(x=>x.DailyClass==cell.DailyClass&&x.HourlyClass==cell.HourlyClass&&x.FullPowerHours>0).ToArray();
                double Hours(H5056JointTimebaseDiagnostic.ServiceCell slice)=>slice.FullPowerHours*(slice.Heating?h/cell.HeatingHours:w/cell.DhwHours);
                var occupancy=slices.Sum(s=>Hours(s)*primaryFraction[(s.Id,s.Heating?cell.DailyClass:cell.HourlyClass)])/cell.CalendarHours;
                EawGeneratorDispatch.RequireCalendar(cell.CalendarHours,1e-8,h,w);
                foreach(var slice in slices)
                {
                    var inlet=inlets.Single(x=>x.CircuitId==slice.Id);
                    var hours=slice.FullPowerHours*(slice.Heating?h/cell.HeatingHours:w/cell.DhwHours);
                    var key=slice.Heating?cell.DailyClass:cell.HourlyClass;
                    var capacity=Capacity(inlet,key,nominal);
                    var heat=slice.FullPowerHours*capacity*primaryFraction[(slice.Id,key)];
                    // Table44 heating part load depends on the heating
                    // buffer, not on the existence of an unrelated water
                    // heater. Keep the existing water policy exactly where
                    // a real DHW cylinder is connected to this compressor.
                    var part=slice.Heating
                        ?H5056HeatPumpIntervalEquations.Table44PartLoadFactor(inlet.LargeAreaEmission,occupancy,bufferLitres,nominal)
                        :services.PartLoad(occupancy,inlet.LargeAreaEmission,bufferLitres,cylinderLitres,nominal).Dhw;
                    var energy=H5056HeatPumpIntervalEquations.CalculateEnergy(heat,f0,inlet.SinkCelsius[m],services.SourceTemperature(key),part,modulation);
                    intervals.Add(new(m+1,cell.DailyClass,cell.HourlyClass,slice.Id,inlet.Service,cell.CalendarHours,slice.FullPowerHours,hours,
                        occupancy,inlet.SinkCelsius[m],services.SourceTemperature(key),capacity,part,heat,energy.DriveEnergyKilowattHours,
                        energy.EnvironmentalHeatKilowattHours,H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(sourcePower,hours)));
                }
            }
            foreach(var inlet in inlets)
            {
                var rows=intervals.Where(x=>x.Month==m+1&&x.CircuitId==inlet.CircuitId).ToArray();
                var secondaryHeat=secondaryClasses.Where(x=>x.Month==m+1&&x.CircuitId==inlet.CircuitId).Sum(x=>x.Heat);
                EawGeneratorDispatch.RequireBalance(inlet.RequiredHeat[m],0,1e-8,new[]{rows.Sum(x=>x.DeliveredHeat),secondaryHeat});
                EawGeneratorDispatch.RequireBalance(inlet.RequiredHeat[m]-secondaryHeat,0,1e-8,new[]{rows.Sum(x=>x.CompressorDrive),rows.Sum(x=>x.EnvironmentalHeat)});
                if(inlet.Service==EawTechnicalService.SpaceHeating)
                    foreach(var day in rows.GroupBy(x=>x.DailyClass))
                    {
                        var available=bins[inlet.CircuitId][m].HeatingDayCounts[day.Key]*inlet.DailyHeatingHours;
                        if(day.Sum(x=>x.ActualHours)>=available)throw new InvalidOperationException("Circuit heating duty exceeds resolved calendar: "+inlet.CircuitId);
                    }
            }
        }
        var boiler=backup is null?null:H5056BivalentBoilerOwnershipDiagnostic.Calculate(secondaryMonths,
            H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly,backup.NominalThermalKw,secondary!.ReferenceArea,
            secondary.IndoorCelsius,inlets.Single(x=>x.Service==EawTechnicalService.DomesticHotWater).SinkCelsius[0],
            backup.SharedBufferId is null?0:bufferLitres,services.SecondaryBoiler);
        if(boiler is not null)
            for(int m=0;m<12;m++)EawGeneratorDispatch.RequireBalance(secondaryMonths[m].BoilerUsefulHeatingHeat+boiler[m].HeatingLoss,0,1e-8,
                new[]{boiler[m].PhysicalGaseousHeating,boiler[m].WoodHeating});
        return new(generatorId,plantId,climate.Basis,nominal,intervals.AsReadOnly(),minima.AsReadOnly(),
            "H5056 Tables43–45/Eq128 and Eq256; shared class time-sharing engineering witness; separate physical sink temperatures")
        {SecondaryClasses=backup is null?null:secondaryClasses.AsReadOnly(),SecondaryMonths=boiler,
            SecondaryGeneratorId=backup?.GeneratorId,SecondaryDrive=backup is null?MonthlyValues<EnergyKWh>.Zero:
                H5056AuxiliaryEnergyCalculator.PhysicalBackupDrive(backup,boiler!)};
    }

    private static IReadOnlyList<HeatPumpTemperatureBins> BuildTemperatureBins(
        ClimateResult climate,
        H5056HeatPumpTemperatureFrequencyInput temperatureFrequency,
        IReadOnlyList<double> heatingDays, bool crossClass = false, bool hourlyComparison=false)
    {
        var monthlyMeans = (temperatureFrequency.DiagnosticFrequencyMonthlyMeans ?? climate.MonthlyOutdoorTemperatureCelsius).ToArray();
        var dailyAmplitude = temperatureFrequency.MonthlyDailyTemperatureAmplitudeKelvin.ToArray();
        var monthlyAmplitude = temperatureFrequency.MonthlyTemperatureAmplitudeKelvin.ToArray();
        ValidateTwelve(dailyAmplitude, nameof(temperatureFrequency.MonthlyDailyTemperatureAmplitudeKelvin));
        ValidateTwelve(monthlyAmplitude, nameof(temperatureFrequency.MonthlyTemperatureAmplitudeKelvin));
        // Conditional hourly comparison uses regional means for RK and
        // physical site amplitudes for SK. No historical classes are read.
        if(hourlyComparison)
        {
            if(temperatureFrequency.DiagnosticMeanCentered||temperatureFrequency.DiagnosticFrequencyMonthlyMeans is not null)
                throw new InvalidOperationException("Competing heat pump climate authorities.");
            if(climate.Basis==ClimateBasis.Reference)
            {
                var regions=new At2025ClimateDataRepository().ClimateAmplitudes.Regions;
                if(regions.Count!=7||regions.Select(r=>r.Code).Distinct().Count()!=7)
                    throw new InvalidOperationException("Incomplete reference climate amplitude dataset.");
                for(int m=0;m<12;m++)
                {
                    dailyAmplitude[m]=regions.Average(r=>r.DailyAmplitudeKelvin[m]);
                    monthlyAmplitude[m]=regions.Average(r=>r.MonthlyAmplitudeKelvin[m]);
                }
            }
        }
        var year = temperatureFrequency.DiagnosticMeanCentered
            ? B8110_5SemiSyntheticTemperatureCalculator.MaterializeMeanCenteredDiagnostic(monthlyMeans, dailyAmplitude, monthlyAmplitude)
            : B8110_5SemiSyntheticTemperatureCalculator.Materialize(monthlyMeans, dailyAmplitude, monthlyAmplitude);
        var result = new HeatPumpTemperatureBins[12];
        for (var m = 0; m < 12; m++)
        {
            var dailyBins = new SortedDictionary<int, double>();
            var hourlyBins = new SortedDictionary<int, double>();
            var jointBins = crossClass ? new Dictionary<(int Daily,int Hourly),int>() : null;
            var dailyMeans = year.Months[m].DailyMeanOutdoorTemperatureCelsius;
            var heatingDayScale = dailyMeans.Count == 0 ? 0.0 : Math.Max(0.0, heatingDays[m]) / dailyMeans.Count;
            var dayIndex=0;
            foreach (var dailyMean in dailyMeans)
            {
                // Eq.(133)/(134)/(148)/(151) use daily-mean temperature classes d_Heiz,j.
                var dailyInterval = (int)Math.Round(dailyMean, MidpointRounding.AwayFromZero);
                if(!hourlyComparison) dailyBins[dailyInterval] = dailyBins.TryGetValue(dailyInterval, out var dayCount)
                    ? dayCount + heatingDayScale : heatingDayScale;

                // Moving the amplitude anchor from day one to the monthly
                // line intersection adds one absolute slope to the reduction.
                // Keep the ordinary Annex C calendar unchanged.
                dayIndex++;
                var mean=hourlyComparison
                    ?dailyMean-Math.Abs(year.Months[m].LinearSlopeKelvinPerDay)*
                        Math.Sin(dayIndex/(double)dailyMeans.Count*2*Math.PI)
                    :dailyMean;
                // Eq.(144)/(145) use the duration h_j of the temperature interval over the month.
                for (var hour = 1; hour <= 24; hour++)
                {
                    var t = B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(
                        mean, dailyAmplitude[m], hour);
                    var interval = hourlyComparison?checked((int)Math.Floor(t)):(int)Math.Round(t, MidpointRounding.AwayFromZero);
                    if(hourlyComparison) dailyInterval=interval;
                    hourlyBins[interval] = hourlyBins.TryGetValue(interval, out var count) ? count + 1.0 : 1.0;
                    if(jointBins is not null) jointBins[(dailyInterval,interval)]=jointBins.GetValueOrDefault((dailyInterval,interval))+1;
                }
            }
            if(hourlyComparison)
                foreach(var bin in hourlyBins)
                    dailyBins[bin.Key]=bin.Value/24.0*heatingDayScale;
            result[m] = new HeatPumpTemperatureBins(dailyBins, hourlyBins, jointBins);
        }
        return result;
    }

    private static double Table44SmallSurfacePartLoadFactor(
        double loadFactor,
        double storageVolumeLitres,
        double nominalThermalPowerKilowatts)
    {
        return H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,
            loadFactor, storageVolumeLitres, nominalThermalPowerKilowatts);
    }

    private static double ResolveFlowTemperature(H5056HeatingDistributionDiagnostics distribution, int month, double fallback) =>
        distribution.Months.Count == 12
            ? distribution.Months[month].FlowTemperatureCelsius ?? fallback
            : fallback;

    // Table 44 uses the installed emission category, not the originating preset or circuit temperature.
    private static bool ResolveLargeAreaEmission(H5056EmitterType emitterType, IReadOnlyList<double> requiredHeat)
    {
        if (!Enum.IsDefined(emitterType) || (emitterType == H5056EmitterType.NotApplicable && requiredHeat.Any(q => q > 0)))
            throw new InvalidOperationException("EAW-H5056-B11F: positive space heat requires a resolved emitter for Table44.");
        return emitterType == H5056EmitterType.SurfaceHeating;
    }

    private static double ResolvePositive(double? candidate, double fallback) =>
        candidate is { } value && value > 0.0 && double.IsFinite(value) ? value : fallback;

    private static void ValidateTwelve(IReadOnlyList<double> values, string name)
    {
        if (values.Count != 12) throw new ArgumentException("Exactly 12 monthly values are required.", name);
    }

    private sealed record BivalentLogWoodBoilerLosses(
        IReadOnlyList<double> HeatingLosses,
        IReadOnlyList<double> DhwLosses);

    private sealed record HeatPumpTemperatureBins(
        IReadOnlyDictionary<int, double> HeatingDayCounts,
        IReadOnlyDictionary<int, double> HourCounts, IReadOnlyDictionary<(int Daily,int Hourly),int>? CrossClassHours);


    private readonly record struct ElectricalHeatPumpMonth(
        double DeliveredHeating,
        double ElectricityHeating,
        double EnvironmentalHeating,
        double ElectricityDhw,
        double EnvironmentalDhw, double HeatingRuntimeHours);
}

internal sealed record H5056HeatPumpTemperatureFrequencyInput(
    MonthlyValues<TemperatureDifferenceKelvin> MonthlyDailyTemperatureAmplitudeKelvin,
    MonthlyValues<TemperatureDifferenceKelvin> MonthlyTemperatureAmplitudeKelvin,
    string ClimateRegionCode,
    bool UsesReferenceMonthlyClimateWithSiteAnnexCFrequency,
    string InterpretationProfileId,
    string Source)
{
    internal MonthlyValues<TemperatureCelsius>? DiagnosticFrequencyMonthlyMeans { get; init; }
    internal bool DiagnosticMeanCentered { get; init; }
}

internal sealed record H5056HeatPumpGenerationCalculation(
    MonthlyValues<EnergyKWh> GenerationLossHeating,
    MonthlyValues<EnergyKWh> GenerationLossDhw,
    MonthlyValues<EnergyKWh> EnvironmentalYieldHeating,
    MonthlyValues<EnergyKWh> EnvironmentalYieldDhw,
    MonthlyValues<EnergyKWh> FinalEnergyElectricityHeating,
    MonthlyValues<EnergyKWh> FinalEnergyElectricityDhw,
    MonthlyValues<EnergyKWh> FinalEnergyGaseousHeating,
    MonthlyValues<EnergyKWh> FinalEnergyGaseousDhw,
    MonthlyValues<EnergyKWh> FinalEnergySolidBiogenicHeating,
    MonthlyValues<EnergyKWh> FinalEnergySolidBiogenicDhw,
    MonthlyValues<EnergyKWh> HeatPumpDeliveredHeating,
    MonthlyValues<EnergyKWh> AdditionalGeneratorDeliveredHeating,
    bool SourceClosed,
    string Source)
{
    internal IReadOnlyList<H5056BivalentBoilerMonthReceipt>? PhysicalBackupMonths {get;init;}
    internal IReadOnlyList<H5056ReferenceHeatPumpIntervalReceipt>? ReferenceHeatPumpIntervals { get; init; }
    internal IReadOnlyList<H5056CrossClassReceipt>? ReferenceHeatPumpCrossClassCells { get; init; }
    public IReadOnlyList<H5056BivalentJointCell>? BivalentJointCells { get; init; }
    public IReadOnlyList<H5056BivalentMonthlyDispatchReceipt>? BivalentDispatchTrace { get; init; }
    internal H5056GroundwaterHeatingOnlyAuxiliaryBasis? GroundwaterHeatingOnlyAuxiliaryBasis { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wMonths"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wMonths")] internal IReadOnlyList<HourlyDiagnosticMonth>? HourlyDiagnosticMonths { get; init; }

    public static H5056HeatPumpGenerationCalculation Create(
        IReadOnlyList<double> genH,
        IReadOnlyList<double> genTw,
        IReadOnlyList<double> envH,
        IReadOnlyList<double> envTw,
        IReadOnlyList<double>? electricityH,
        IReadOnlyList<double>? electricityTw,
        IReadOnlyList<double>? gaseousH,
        IReadOnlyList<double>? gaseousTw,
        IReadOnlyList<double>? solidH,
        IReadOnlyList<double>? solidTw,
        IReadOnlyList<double>? hpDeliveredH,
        IReadOnlyList<double>? additionalDeliveredH,
        bool sourceClosed,
        string source)
    {
        static MonthlyValues<EnergyKWh> V(IReadOnlyList<double>? values) =>
            values is null ? MonthlyValues<EnergyKWh>.Zero : new MonthlyValues<EnergyKWh>(values);
        return new(V(genH), V(genTw), V(envH), V(envTw),
            V(electricityH), V(electricityTw), V(gaseousH), V(gaseousTw), V(solidH), V(solidTw),
            V(hpDeliveredH), V(additionalDeliveredH), sourceClosed, source);
    }
}

/// <summary>Validation-only interval evidence; shared denominator is a reconciliation, not source-certified.</summary>
public sealed record H5056ReferenceHeatPumpIntervalReceipt(int Month,int Interval,double Hours,double HeatingHours,double HeatingHeat,double DhwHeat,double HeatingCapacity,double DhwCapacity,double HeatingRuntime,double DhwRuntime,double CommonLoadFactor,double HeatingSink,double DhwSink,double Source,double HeatingPartLoad,double DhwPartLoad,double HeatingDrive,double DhwDrive);

public sealed record H5056CrossClassReceipt(int Month,int DailyClass,int HourlyClass,double CalendarHours,double HeatingHours,double DhwHours,double Occupancy,double PartLoad,double Heat,double Dhw,double HeatingDrive,double DhwDrive,double MinimumUniformRatingKw)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalHeatingSourceCelsius {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalDhwSourceCelsius {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalDhwPartLoad {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalModulationDegree {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalModulationFactor {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalSecondaryHeatKwh {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? PhysicalSecondaryGeneratorId {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalParallelHeatingLoadFraction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? PhysicalParallelActualOccupancy {get;init;}
    // REF6Q: audit-only independent reconstruction inputs, no dispatch changes.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6qNominalRatingKw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6qNominalRatingKw")] public double? CrossClassNominalRatingKw { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6qHeatingSinkCelsius"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6qHeatingSinkCelsius")] public double? CrossClassHeatingSinkCelsius { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6qDhwSinkCelsius"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6qDhwSinkCelsius")] public double? CrossClassDhwSinkCelsius { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6qQualityFactor"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6qQualityFactor")] public double? CrossClassQualityFactor { get; init; }
}
