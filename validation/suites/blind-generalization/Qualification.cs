using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Epb.Core.TechnicalSystems;

internal sealed class Qualification
{
    private readonly List<string> failures = [];
    public IReadOnlyList<string> Failures => failures;
    public int Checks { get; private set; }
    public double MaxEnergyResidualKwh { get; private set; }

    public void Check(bool condition, string message)
    {
        Checks++;
        if (!condition)
            failures.Add(message);
    }

    // Test-only budget for comparing independently ordered sums. Frozen receipt
    // comparisons run unchanged in the separate historical qualification.
    private void Near(double actual, double expected, string message, bool energy = true)
    {
        var residual = Math.Abs(actual - expected);
        if (energy && double.IsFinite(residual))
            MaxEnergyResidualKwh = Math.Max(MaxEnergyResidualKwh, residual);
        Check(double.IsFinite(residual) && residual <= 1e-8 + 1e-12 * Math.Abs(expected),
            $"{message}: expected {expected:R}, received {actual:R}");
    }

    public void Verify(Observation observation)
    {
        var input = observation.Input;
        var states = observation.States;
        var published = states.Where(s => s.Energy is not null).ToArray();
        if (published.Length == 0)
            return;

        var expectedRoute = observation.District is null ? "Native" : "OrdinarySharedDistrict";
        Check(observation.Route == expectedRoute && observation.CacheHit == false, input.Name + ": cold ordinary result");
        Check(states.Length == 6 && states.Select(s => s.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>()),
            input.Name + ": six distinct requested states");
        Check(observation.Paths.All(p => p.EmittablePath) &&
            observation.Paths.Select(p => (p.Zone, p.Service, p.Emitter)).Distinct().Count() == observation.Paths.Length,
            input.Name + ": unique service paths with physical source identifiers");

        var heatingOwners = observation.Paths.Where(p => p.Service == "SpaceHeating").SelectMany(p => p.Generators).ToHashSet();
        var coolingOwners = observation.Paths.Where(p => p.Service == "SpaceCooling").SelectMany(p => p.Generators).ToHashSet();
        Check(heatingOwners.Count > 0 && !heatingOwners.Overlaps(coolingOwners),
            input.Name + ": separate heating and cooling equipment");

        var area = input.Width * input.Depth * input.Zones;
        var exposedArea = 2 * input.Zones * (input.Width * input.Depth + (input.Width + input.Depth) * input.Height);
        // B 8110-6-1:2025-10 p. 24 Eq. (12), temporary allowance for thermal bridges.
        var transmission = observation.OpaqueUa *
            (1 + Math.Max(.10, .20 * (.75 - observation.OpaqueUa / exposedArea)));
        if (observation.District is { } district)
            Near(district.TransmissionWattsPerKelvin, transmission, input.Name + ": shared district envelope and bridges", energy: false);
        foreach (var state in published)
        {
            var energy = state.Energy!;
            var label = $"{input.Name}/{state.Scenario}";
            Check(energy.Scenario == state.Scenario, label + ": result belongs to requested state");
            if (observation.District is null || energy.BuildingDemandState is not null)
                Check(energy.BuildingDemandState?.Scenario == state.Scenario, label + ": independent demand state");
            Near(energy.GrossFloorAreaSquareMetres, area, label + ": building area", energy: false);
            var actual = state.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;
            if (actual && energy.BuildingDemandState is { } demand)
                Near(demand.TransmissionConductanceHeatingWattsPerKelvin, transmission, label + ": opaque envelope and bridges", energy: false);

            var flows = energy.Ledger.Flows;
            Check(flows.Count > 0 && flows.All(f => !f.IsExport && !string.IsNullOrWhiteSpace(f.SourceId)
                && f.EnergyKilowattHours.ToArray() is { Length: 12 } months && months.All(x => double.IsFinite(x) && x >= 0)),
                label + ": finite monthly imports with service provenance");
            var scoped = flows.Where(f => !f.IsExport && !f.ResidentialCoolingFanOutsideNormativeScope && !f.UncooledNwgFanOutsideCertificateScope).ToArray();
            double annualFinal = 0;
            double annualPrimary = 0;
            for (var month = 0; month < 12; month++)
            {
                var final = scoped.Where(f => f.Use != H5050EnergyUse.Humidification).Sum(f => f.EnergyKilowattHours[month]);
                var primary = scoped.Sum(f => f.EnergyKilowattHours[month] * Factors(f.Carrier).Primary);
                var carbon = scoped.Sum(f => f.EnergyKilowattHours[month] * Factors(f.Carrier).Carbon / 1000);
                Near(energy.FinalEnergyDemand[month], final, $"{label}/{month + 1}: energy ledger");
                Near(energy.PrimaryEnergyDemand[month], primary, $"{label}/{month + 1}: primary conversion");
                Near(energy.CarbonDioxideEquivalentKilograms[month], carbon, $"{label}/{month + 1}: CO2 conversion", energy: false);
                annualFinal += final;
                annualPrimary += primary;

                if (actual && input.Profile == "WG_1_2")
                {
                    // H 5056-1 p. 31 Eq. (8); B 8110-5 p. 13 Table 9.
                    var usefulWater = area * .021 * DateTime.DaysInMonth(2001, month + 1);
                    if (observation.District is null)
                        Near(energy.SystemFlowMetrics["SYS.DHW.USEFUL"][month], usefulWater, $"{label}/{month + 1}: useful DHW");
                }

                if (actual && input.Quality is not null)
                {
                    foreach (var service in new[] { "HEATING", "DHW" })
                    {
                        var metrics = energy.SystemFlowMetrics;
                        Near(metrics[$"SYS.{service}.GENERATOR_FINAL"][month] + metrics[$"SYS.{service}.ENVIRONMENTAL_YIELD"][month],
                            metrics[$"SYS.{service}.GENERATOR_USEFUL"][month], $"{label}/{month + 1}: {service} heat-pump first law");
                    }
                }
            }
            Near(energy.FinalEnergyKilowattHoursPerSquareMetreYear * area, annualFinal, label + ": annual final energy");
            Near(energy.PrimaryEnergyKilowattHoursPerSquareMetreYear * area, annualPrimary, label + ": annual primary energy");
            if (actual && input.Cooling == "NOT_INSTALLED")
                Check(energy.CoolingEnergyDemand.ToArray().All(v => v == 0)
                    && flows.Where(f => f.Use == H5050EnergyUse.Cooling).All(f => f.EnergyKilowattHours.AnnualSum == 0),
                    label + ": no cooling energy without a cooling machine");
        }
    }

    public void VerifySharedDistrict(Observation observation)
    {
        Check(observation.States.Length == 6 && observation.States.All(s => s.Energy is not null && !s.SourceClosed),
            "Shared district publishes six comparative states");
        if (observation.District is not { } district)
        {
            Check(false, "Shared district supplies first-law receipts");
            return;
        }
        Check(district.PublishedLedgerMatches, "Shared district operator and ordinary Calculate carrier ledgers agree");
        Check(district.States.Count == 4 && district.States.Select(s => s.Scenario).Distinct().Count() == 4
            && district.States.Select(s => s.Settlement.GeneratorId).Distinct(StringComparer.Ordinal).Count() == 1,
            "Shared district keeps one exchanger across four independently executed installed states");

        var area = observation.Input.Width * observation.Input.Depth * observation.Input.Zones;
        for (int month = 1; month <= 12; month++)
            Near(district.UsefulWater[month - 1], area * .021 * DateTime.DaysInMonth(2001, month), $"District DHW month {month}");

        bool observedZeroFloor = false;
        foreach (var state in district.States)
        foreach (var month in state.Settlement.Months)
        {
            var zones = state.Settlement.Zones.Where(z => z.Month == month.MonthNumber).ToArray();
            var localNet = zones.Select(z => z.TransferTimesFraction + z.Emission + z.LocalDistribution + z.CommonDistribution
                - z.Utilization * (z.BaseGainsTimesFraction + z.HeatingRecovery + z.DhwRecovery)).ToArray();
            var required = localNet.Sum(q => Math.Max(0, q));
            var final = Math.Max(0, localNet.Sum() + month.HeatingGenerationLoss);
            var label = $"{state.Scenario}/{month.MonthNumber}: district";
            Near(month.RequiredHeating, required, label + " inlet from individual zones");
            Near(month.HeatingEnergy, final, label + " final heating Eq. (15)");
            Near(month.DhwEnergy, month.RequiredDhw + month.DhwGenerationLoss, label + " final DHW Eq. (16)");
            Near(month.Heb, final + month.DhwEnergy + month.HeatingPumpElectricity + month.DhwExchangerElectricity,
                label + " heating energy balance");
            if (localNet.All(q => q < 0))
            {
                observedZeroFloor = true;
                Check(month.RequiredHeating == 0 && month.HeatingEnergy == 0 && month.HeatingGenerationLoss == 0
                    && month.HeatingPumpElectricity == 0 && month.DhwEnergy > 0,
                    label + " zero heating demand with independently settled DHW");
            }
        }
        Check(observedZeroFloor, "Shared district exercises the nonzero-gains zero-heating floor");
        var julyRk = district.States.Single(s => s.Scenario == H5050ScenarioKind.RealReferenceClimate).Settlement.Months[6];
        var julySk = district.States.Single(s => s.Scenario == H5050ScenarioKind.RealSiteClimate).Settlement.Months[6];
        Check(julyRk.HeatingEnergy == 0 && julySk.HeatingEnergy > 0, "Shared district July thermal duty is independent for RK and SK");
        Near(julyRk.DhwEnergy, julySk.DhwEnergy, "Shared district constant July DHW demand survives the RK heating floor");
    }

    public void Compare(IReadOnlyDictionary<string, Observation> results)
    {
        H5050ScenarioResult Energy(string name, H5050ScenarioKind state) =>
            results[name].States.Single(s => s.Scenario == state).Energy
            ?? throw new InvalidOperationException(name + ": missing paired state");
        const H5050ScenarioKind rk = H5050ScenarioKind.RealReferenceClimate;
        const H5050ScenarioKind sk = H5050ScenarioKind.RealSiteClimate;
        double Metric(string name, string metric, H5050ScenarioKind state = rk) =>
            Energy(name, state).SystemFlowMetrics[metric].AnnualSum;
        Check(Energy("boiler-insulated", rk).BuildingDemandState!.RawHeatingDemand.AnnualSum <
            Energy("boiler-light", rk).BuildingDemandState!.RawHeatingDemand.AnnualSum, "Insulation lowers useful heating");
        Check(Metric("boiler-long-main", "SYS.HEATING.DISTRIBUTION_LOSS") > Metric("boiler-local", "SYS.HEATING.DISTRIBUTION_LOSS"),
            "Longer main increases distribution losses");
        Check(Metric("electric-compact", "SYS.HEATING.DISTRIBUTION_LOSS") == 0, "Direct electric has no heated-water distribution loss");
        Check(Metric("district-dhw-loop", "SYS.DHW.DISTRIBUTION_LOSS") > Metric("district-dhw-dead-leg", "SYS.DHW.DISTRIBUTION_LOSS"),
            "Installed DHW circulation increases distribution losses");
        Check(Metric("storage-large", "SYS.DHW.STORAGE_LOSS") > Metric("storage-compact", "SYS.DHW.STORAGE_LOSS"),
            "Larger otherwise identical cylinder increases standby losses");
        Check(Energy("hygienic-recovery", rk).BuildingDemandState!.RawHeatingDemand.AnnualSum <
            Energy("hygienic-extract", rk).BuildingDemandState!.RawHeatingDemand.AnnualSum, "Heat recovery reduces useful heating");
        Check(Energy("cooling-dx", rk).CoolingEnergyDemand.AnnualSum > 0, "Active DX consumes energy under a positive cooling load");
        foreach (var state in new[] { rk, sk })
            Near(Metric("air-source-improved", "SYS.HEATING.GENERATOR_FINAL", state) * .42,
                Metric("air-source", "SYS.HEATING.GENERATOR_FINAL", state) * .36,
                state + ": Table 41 quality factor sensitivity at fixed thermal duty");

        foreach (var state in new[] { H5050ScenarioKind.AllowableReferenceClimate, H5050ScenarioKind.AllowableSiteClimate })
        {
            var baseline = Energy("air-source", state);
            var higherInstalledQuality = Energy("air-source-improved", state);
            Check(baseline.FinalEnergyDemand.ToArray().SequenceEqual(higherInstalledQuality.FinalEnergyDemand.ToArray()),
                state + ": installed f0 cannot affect comparative final energy");
            Check(!baseline.IsComplete && !higherInstalledQuality.IsComplete,
                state + ": reference f0 does not close the equipment and service boundary");
            foreach (var service in new[] { "HEATING", "DHW" })
            {
                var name = $"SYS.{service}.GENERATOR_FINAL";
                Check(baseline.SystemFlowMetrics[name].ToArray().SequenceEqual(higherInstalledQuality.SystemFlowMetrics[name].ToArray()),
                    $"{state}: installed f0 cannot affect {service} compressor energy");
            }
        }

        // Altering site elevation alone changes all three SK results. The RK
        // results retain their reference climate. Test month vectors, not only labels.
        foreach (var (reference, site) in new[]
        {
            (rk, sk),
            (H5050ScenarioKind.ReferenceVentilationReferenceClimate, H5050ScenarioKind.ReferenceVentilationSiteClimate),
            (H5050ScenarioKind.AllowableReferenceClimate, H5050ScenarioKind.AllowableSiteClimate)
        })
        {
            Check(Energy("groundwater", reference).FinalEnergyDemand.ToArray().SequenceEqual(
                Energy("groundwater-altitude", reference).FinalEnergyDemand.ToArray()), reference + ": unaffected by elevation change");
            Check(!Energy("groundwater", site).FinalEnergyDemand.ToArray().SequenceEqual(
                Energy("groundwater-altitude", site).FinalEnergyDemand.ToArray()), site + ": responds to elevation change");
        }
    }

    // The following controls execute isolated equipment operators. They do
    // not contribute a published result to the ordinary campaign.
    public IReadOnlyList<object> VerifyEquipmentControls(IEnumerable<BuildingCase> cases)
    {
        var evidence = new List<object>();
        foreach (var input in cases.Where(c => c.ChpThermal.HasValue))
        {
            double rating = input.ChpThermal!.Value;
            const double runtime = 3;
            double heat = rating * runtime;
            double h = heat * .6;
            double w = heat - h;
            var receipt = H5056ChpPhysicalDispatch.Calculate(
                new(input.Name + ":CHP", "Declared LHV performance", rating, new(.783, .243, .54), null, 1.10, .2, .15),
                new(24, runtime, 0, 4, h, w, 0));
            Near(receipt.FuelHhvKilowattHours, heat / .54 * 1.10 + .8, input.Name + ": CHP fuel");
            Near(receipt.GrossElectricityKilowattHours, heat * .45, input.Name + ": CHP coproduct");
            Near(receipt.AuxiliaryKilowattHours, .45, input.Name + ": CHP auxiliary");
            Near(receipt.HeatingKilowattHours + receipt.DhwKilowattHours, heat, input.Name + ": CHP service allocation");
            Near(receipt.BalanceResidual, 0, input.Name + ": CHP first law");
            // H 5056-1:2025-10, Table 68 and Eqs. (328), (330), (332), (334), PDF pp. 99–100.
            var source = H5056ChpCombinedDiagnostic.Table68(H5056ChpCombinedDiagnostic.Technology.Otto, false, rating);
            double overall = (78 + 3 * Math.Log10(rating)) / 100;
            double thermal = overall * (1 - .278);
            Near(source.Full.ElectricalEfficiency, overall * .278, input.Name + ": Table 68 full-load electrical efficiency");
            Near(source.Full.ThermalEfficiency, thermal, input.Name + ": Table 68 full-load thermal efficiency");
            Near(source.TestStandbyFactor, (.036 - .005 * Math.Log10(rating / thermal)), input.Name + ": Table 68 standby factor");
            Check(source.Half is null, input.Name + ": fixed-speed default has no half-load row");
            evidence.Add(new { input.Name, Scope = "EquipmentControl", Receipt = receipt, NormativeRatingOnly = source });
        }
        foreach (var input in cases.Where(c => c.Bivalence.HasValue))
        {
            var plant = input.CreateBivalentPlant("heating");
            var threshold = input.Bivalence!.Value;
            var mild = GeneratorHourlyDispatcher.Step(plant, new(1, threshold + 2, 8, 0, 0, 40, 0, 0));
            var cold = GeneratorHourlyDispatcher.Step(plant, new(1, threshold - 2, 15, 0, 0, 40, 0, 0));
            Near(mild.HeatingDeliveredKwh, 8, input.Name + ": mild heat balance");
            Near(mild.Units.Single(u => u.Technology == GeneratorTechnology.HeatPump).CarrierInputKwh,
                8 / 3.4, input.Name + ": mild drive");
            Near(cold.HeatingDeliveredKwh, 15, input.Name + ": cold heat balance");
            Near(cold.Units.Single(u => u.Technology == GeneratorTechnology.Boiler).CarrierInputKwh,
                (input.Parallel ? 3 : 15) / .91, input.Name + ": cold backup fuel");
            foreach (var unit in mild.Units.Concat(cold.Units))
                Near(unit.CarrierInputKwh + unit.EnvironmentalHeatKwh, unit.HeatingKwh + unit.ConversionLossKwh,
                    input.Name + ": generator first law");
            evidence.Add(new { input.Name, Scope = "EquipmentControl", Mild = mild, Cold = cold });
        }
        return evidence;
    }

    public IReadOnlyList<object> VerifySolarCollectors(IEnumerable<Observation> cases)
    {
        var evidence = new List<object>();
        var climate = new At2025ClimateService(new At2025ClimateDataRepository());
        double[] x = [.140, .130, .115, .105, .100, .095, .090, .090, .095, .110, .125, .140];
        foreach (var result in cases.Where(r => r.Input.CollectorArea.HasValue))
        {
            var collector = result.SolarCollector;
            if (collector is not { CollectorTypeId: "HIGH_SELECTIVE", HorizonAngleDegrees: 0, CollectorSurfaces.Count: 1 })
            {
                Check(false, result.Input.Name + ": expected the unshaded high-selective collector declaration");
                continue;
            }
            var surface = collector.CollectorSurfaces.Single();
            Near(collector.CollectorAreaSquareMetres, result.Input.CollectorArea!.Value, result.Input.Name + ": aperture");
            var plane = new SurfaceOrientation(new ElementId(surface.GeometrySignature), surface.AzimuthDegrees, surface.TiltDegrees);
            foreach (var basis in new[] { ClimateBasis.Reference, ClimateBasis.Site })
            {
                var irradiation = climate.Resolve(new(basis, 67612, result.Input.Altitude, [plane]))
                    .GetSurface(plane.SurfaceId).MonthlyIrradiationKWhPerSquareMetre.ToArray();
                var horizontal=climate.Resolve(new(basis,67612,result.Input.Altitude,[plane])).MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre;
                var gross = new double[12];
                for (int month = 0; month < gross.Length; month++)
                {
                    // H 5056-1:2025-10, Eqs. (176)–(177), Tables 50–51, PDF pp. 71–72.
                    // This is optical potential on the declared unshaded aperture, before any storage area cap.
                    gross[month] = En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorGrossKWh(
                        collector.CollectorAreaSquareMetres, irradiation[month], 1,
                        collector.CollectorConversionRateEta0, collector.CollectorLinearLossFactorA1WattsPerSquareMetreKelvin,
                        H5056RenewableSpecialRoutes.MonthlySolarOperatingPointX[month]);
                    Near(gross[month], result.Input.CollectorArea.Value * irradiation[month] * (.80 - 3.5 * x[month]),
                        $"{result.Input.Name}/{basis}/{month + 1}: unshaded aperture gross potential");
                }
                foreach(var state in result.States.Where(s=>s.Scenario.ToString().EndsWith(basis+"Climate",StringComparison.Ordinal)))
                {
                    var metrics=state.Energy!.SystemFlowMetrics;
                    var allowable=state.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
                    for(int i=0;i<12;i++)
                    {
                        double Month(string key)=>metrics["SYS.DHW."+key][i];
                        var available=Math.Max(0,.95*gross[i]-.22*(5*30+10*37)*horizontal[i]/horizontal.AnnualSum);
                        var backup=Month("GENERATOR_USEFUL");
                        var delivered=Month("SOLAR_YIELD");
                        Near(delivered,allowable?0:Math.Min(available,backup+delivered),result.Input.Name+"/"+state.Scenario+"/"+i+": DHW cap and loop loss");
                        Near(Month("GENERATOR_FINAL"),backup+Month("GENERATION_LOSS"),result.Input.Name+"/"+state.Scenario+"/"+i+": backup settlement");
                    }
                }
                evidence.Add(new { result.Input.Name, Scope = "UncappedCollectorPotential", ClimateBasis = basis,
                    surface, IrradiationKwhPerSquareMetre = irradiation, GrossKwh = gross });
            }
        }
        return evidence;
    }

    // Independent transcription of the rows exercised here, OIB RL 6
    // September 2025, section 7, PDF page 17. No production table lookup.
    private static (double Primary, double Carbon) Factors(H5050EnergyCarrier carrier) => carrier switch
    {
        H5050EnergyCarrier.Electricity => (1.43, 74),
        H5050EnergyCarrier.GaseousFossil => (1.10, 201),
        H5050EnergyCarrier.LiquidFossil => (1.20, 271),
        H5050EnergyCarrier.SolidBiogenic => (1.13, 9),
        H5050EnergyCarrier.DistrictHeatNonRenewable => (1.19, 118),
        H5050EnergyCarrier.DistrictHeatChp => (.71, 22),
        _ => throw new InvalidOperationException("Independent factor required for " + carrier)
    };
}
