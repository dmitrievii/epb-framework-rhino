using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Epb.En16798;

public static class En16798Calculator
{
    public const double MinimumOccupiedOutdoorAirflowLpsPerson = 4d;

    public static EpbVentilationRequirement CalculatePerceivedAirQualityRequirement(
        EpbIndoorEnvironmentCategory category,
        EpbBuildingPollutionClass pollutionClass,
        double numberOfPersons,
        double floorAreaM2,
        bool applyFourLpsPersonHealthFloor = true)
    {
        ValidateCountArea(numberOfPersons, floorAreaM2);
        var qp = En16798Tables.PersonVentilation[category].AirflowPerPersonLpsPerson;
        var qb = En16798Tables.GetBuildingEmissionVentilation(category, pollutionClass);
        var literal = En16798Equations.PerceivedAirQualityTotalVentilationLps(numberOfPersons, qp, floorAreaM2, qb);
        var minimum = MinimumOccupiedOutdoorAirflowLpsPerson * numberOfPersons;
        var value = applyFourLpsPersonHealthFloor ? Math.Max(literal, minimum) : literal;
        var diagnostics = new List<string>
        {
            $"Formula (1): n*qp + A*qB = {literal:0.###} l/s.",
            "This result is a required/design outdoor airflow, not an actual infiltration/natural/mechanical airflow.",
        };
        if (applyFourLpsPersonHealthFloor && value > literal + 1e-12)
            diagnostics.Add($"4 l/(s person) occupied health floor governs: {value:0.###} l/s.");
        return new EpbVentilationRequirement(
            EpbVentilationRequirementMethod.PerceivedAirQualityMethod1,
            value,
            $"Annex-B Category {category}; {pollutionClass}; qp={qp:0.###} l/(s person); qB={qb:0.###} l/(s m2)",
            En16798Standard.Source("6.3.2.2", equation: "Formula (1)", note: "Annex-B default qp/qB selected explicitly."),
            diagnostics);
    }

    public static EpbVentilationRequirement CalculateSubstanceDilutionRequirement(
        double generationRateUgS,
        double indoorGuidelineUgM3,
        double supplyConcentrationUgM3,
        double ventilationEffectiveness)
    {
        var m3s = En16798Equations.SubstanceDilutionVentilationM3s(
            generationRateUgS, indoorGuidelineUgM3, supplyConcentrationUgM3, ventilationEffectiveness);
        return new EpbVentilationRequirement(
            EpbVentilationRequirementMethod.SubstanceDilutionMethod2,
            m3s * 1000d,
            $"Formula (2), steady state; epsilon_v={ventilationEffectiveness:0.###}",
            En16798Standard.Source("6.3.2.3", equation: "Formula (2)", note: "Ventilation effectiveness remains an explicit input; EN 16798-3 owns its default/system semantics."),
            new[]
            {
                "This is a steady-state pollutant-dilution requirement, not an actual airflow model.",
                "Supply concentration must remain lower than the selected indoor guideline value.",
            });
    }

    public static EpbVentilationRequirement CalculatePredefinedOfficeRequirement(
        EpbIndoorEnvironmentCategory category,
        double numberOfPersons,
        double floorAreaM2)
    {
        ValidateCountArea(numberOfPersons, floorAreaM2);
        var row = En16798Tables.PredefinedOfficeVentilation[category];
        var value = En16798Equations.PredefinedDesignVentilationLps(numberOfPersons, row.LpsPerson, floorAreaM2, row.LpsM2);
        return new EpbVentilationRequirement(
            EpbVentilationRequirementMethod.PredefinedFlowMethod3,
            value,
            $"Table B.10: max(n*{row.LpsPerson:0.###}, A*{row.LpsM2:0.###})",
            En16798Standard.AnnexB("Table B.10", "Predefined office ventilation; higher per-person/per-area total selected."),
            new[] { "Requirement only; actual airflow remains owned by the airflow/system model." });
    }

    public static double CalculateResidentialExtractRequirementLps(
        EpbIndoorEnvironmentCategory category,
        int numberOfMainRooms,
        En16798ResidentialExtractRoomType roomType)
    {
        var baseValue = En16798Tables.GetResidentialExtractBaseRate(numberOfMainRooms, roomType);
        var multiplier = En16798Tables.ResidentialExtractCategoryMultiplier[category];
        return En16798Equations.ResidentialExtractAirflowByCategoryLps(baseValue, multiplier);
    }

    public static En16798ZoneOperatingConditions BuildAnnexBDefaultConditions(
        string annexCProfileId,
        EpbIndoorEnvironmentCategory category,
        En16798BuildingSpaceType spaceType,
        EpbThermalConditioningMode thermalMode,
        EpbVentilationRequirementMethod ventilationMethod,
        EpbBuildingPollutionClass pollutionClass,
        double floorAreaM2,
        double numberOfPersons,
        double? pollutantGenerationUgS = null,
        double? pollutantIndoorGuidelineUgM3 = null,
        double? pollutantSupplyConcentrationUgM3 = null,
        double? ventilationEffectiveness = null)
    {
        var profile = En16798Schedules.Get(annexCProfileId);
        var diagnostics = new List<string>
        {
            "Annex B and Annex C are informative defaults. They are not Austrian national Annex-A values.",
            "EN 16798-1 supplies indoor/environmental requirements and schedules; it does not calculate actual natural/mechanical ventilation airflow.",
        };

        En16798DesignTemperatureCriterion? design = null;
        En16798HourlyTemperatureCriterion? hourly = null;
        if (thermalMode == EpbThermalConditioningMode.MechanicallyHeatedAndCooled)
        {
            design = En16798Tables.GetDesignTemperature(spaceType, category);
            hourly = En16798Tables.GetHourlyTemperatureRange(spaceType, category);
        }
        else if (thermalMode == EpbThermalConditioningMode.HeatedWithoutMechanicalCoolingAdaptive)
        {
            diagnostics.Add("Adaptive operative-temperature limits require a running-mean outdoor temperature derived from daily outdoor temperature data; use AdaptiveTemperatureLimits separately.");
        }

        En16798Tables.Humidity.TryGetValue(category, out var humidity);
        if (humidity is null)
            diagnostics.Add($"Table B.16 has no humidity default row for Category {category}; humidity criterion remains unresolved rather than guessed.");

        EpbVentilationRequirement requirement = ventilationMethod switch
        {
            EpbVentilationRequirementMethod.PerceivedAirQualityMethod1 =>
                CalculatePerceivedAirQualityRequirement(category, pollutionClass, numberOfPersons, floorAreaM2),
            EpbVentilationRequirementMethod.PredefinedFlowMethod3 when spaceType == En16798BuildingSpaceType.OfficeOrSimilar =>
                CalculatePredefinedOfficeRequirement(category, numberOfPersons, floorAreaM2),
            EpbVentilationRequirementMethod.PredefinedFlowMethod3 =>
                throw new InvalidOperationException("The built-in Annex-B Method-3 calculator currently resolves the explicit office Table B.10 route. Residential predefined routes are available through the dedicated B.11-B.15 helpers."),
            EpbVentilationRequirementMethod.SubstanceDilutionMethod2 when
                pollutantGenerationUgS.HasValue && pollutantIndoorGuidelineUgM3.HasValue &&
                pollutantSupplyConcentrationUgM3.HasValue && ventilationEffectiveness.HasValue =>
                CalculateSubstanceDilutionRequirement(
                    pollutantGenerationUgS.Value,
                    pollutantIndoorGuidelineUgM3.Value,
                    pollutantSupplyConcentrationUgM3.Value,
                    ventilationEffectiveness.Value),
            EpbVentilationRequirementMethod.SubstanceDilutionMethod2 =>
                throw new InvalidOperationException("Method 2 requires explicit pollutant generation, indoor guideline, supply concentration and ventilation effectiveness."),
            _ => throw new ArgumentOutOfRangeException(nameof(ventilationMethod)),
        };

        if (profile.LightingGainWm2 is null)
            diagnostics.Add("Selected Annex-C profile has no lighting power density. The value remains missing; illuminance is not converted to W/m2.");

        return new En16798ZoneOperatingConditions(
            profile, category, thermalMode, design, hourly, humidity, requirement,
            En16798CriterionSource.AnnexBInformativeDefault,
            diagnostics,
            En16798Standard.Source("7", note: "Generic M1-6 indoor/environmental conditions using explicit Annex-B/C informative defaults.", evidence: IVANCALC.Epb.Core.Provenance.EpbSourceEvidenceStatus.InformativeDefault));
    }

    public static En16798AdaptiveTemperatureResult AdaptiveTemperatureLimits(
        IReadOnlyList<double> previousDailyMeanOutdoorTemperaturesC,
        EpbIndoorEnvironmentCategory category,
        double alpha = 0.8d)
    {
        var running = En16798Equations.RunningMeanOutdoorTemperatureC(previousDailyMeanOutdoorTemperaturesC, alpha);
        return En16798Equations.AdaptiveTemperatureLimits(running, category);
    }

    private static void ValidateCountArea(double numberOfPersons, double floorAreaM2)
    {
        if (!double.IsFinite(numberOfPersons) || numberOfPersons < 0d)
            throw new ArgumentOutOfRangeException(nameof(numberOfPersons));
        if (!double.IsFinite(floorAreaM2) || floorAreaM2 < 0d)
            throw new ArgumentOutOfRangeException(nameof(floorAreaM2));
    }
}
