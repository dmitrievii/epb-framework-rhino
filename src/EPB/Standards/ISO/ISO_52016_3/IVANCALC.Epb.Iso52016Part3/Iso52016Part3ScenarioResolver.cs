namespace IVANCALC.Epb.Iso52016Part3;

public enum Iso52016Part3ScenarioResolutionStatus
{
    NotRequired,
    Resolved,
    Unresolved,
    Unsupported
}

/// <summary>
/// Source-backed A1 Annex-C Table-C.1 scenario resolution. This resolver never invents
/// a scenario that is absent from the checked-in reference table.
/// </summary>
public sealed record Iso52016Part3ScenarioResolution(
    Iso52016Part3ScenarioResolutionStatus Status,
    string? ScenarioId,
    string ElementFamily,
    Iso52016Part3ControlType ControlType,
    string SpaceCategory,
    bool HeatingAvailable,
    bool CoolingAvailable,
    string Reason,
    string SourceReference)
{
    public bool IsResolved => Status is Iso52016Part3ScenarioResolutionStatus.Resolved or Iso52016Part3ScenarioResolutionStatus.NotRequired;
}

public static class Iso52016Part3AdaptiveScenarioResolver
{
    public static Iso52016Part3ScenarioResolution Resolve(
        string elementFamily,
        Iso52016Part3ControlType controlType,
        string spaceCategory,
        bool heatingAvailable,
        bool coolingAvailable)
    {
        if(string.IsNullOrWhiteSpace(elementFamily)) throw new ArgumentException("Element family is required.", nameof(elementFamily));
        if(string.IsNullOrWhiteSpace(spaceCategory)) throw new ArgumentException("Space category is required.", nameof(spaceCategory));

        var family = CanonicalFamily(elementFamily);
        var space = spaceCategory.Trim().ToLowerInvariant() switch
        {
            "residential" or "res" => "residential",
            "office" or "off" => "office",
            var x => throw new ArgumentOutOfRangeException(nameof(spaceCategory), x, "Supported Stage-E reference contexts are residential and office.")
        };

        if(controlType == Iso52016Part3ControlType.Passive)
            return new(Iso52016Part3ScenarioResolutionStatus.NotRequired, null, family, controlType, space, heatingAvailable, coolingAvailable,
                "PASSIVE control does not use an Annex-C Table-C.1 reference-control scenario.", "A1 Annex C / Table C.1");

        if(controlType == Iso52016Part3ControlType.Integrated)
            return new(Iso52016Part3ScenarioResolutionStatus.Unsupported, null, family, controlType, space, heatingAvailable, coolingAvailable,
                "CNTRL_INTEGR has no ISO reference predictive/MPC algorithm in the integrated implementation and remains fail-closed.", "ISO 52016-3 control level; reference algorithm unavailable");

        var control = controlType switch
        {
            Iso52016Part3ControlType.Manual => "MAN",
            Iso52016Part3ControlType.Motorized => "MOT",
            Iso52016Part3ControlType.Automatic => "AUT",
            _ => throw new ArgumentOutOfRangeException(nameof(controlType))
        };

        string? serviceCode;
        if(space == "residential")
        {
            serviceCode = "RES";
        }
        else if(heatingAvailable && coolingAvailable)
        {
            serviceCode = "OFFHECO";
        }
        else if(heatingAvailable && !coolingAvailable)
        {
            serviceCode = "OFFHE";
        }
        else
        {
            serviceCode = null;
        }

        if(serviceCode is null)
            return new(Iso52016Part3ScenarioResolutionStatus.Unresolved, null, family, controlType, space, heatingAvailable, coolingAvailable,
                "A1 Table C.1 contains office heating and office heating+cooling contexts, but no source-backed cooling-only or no-HVAC reference scenario.", "A1 Annex C / Table C.1");

        var prefix = ScenarioPrefix(family);
        var scenarioId = $"{prefix}-{control}-{serviceCode}";
        try
        {
            var row = Iso52016Part3AdaptiveReferenceData.MaterializeRadiationScenario(scenarioId);
            if(row.ElementFamily != family || Iso52016Part3AdaptiveReferenceData.CanonicalSpaceCategory(row.SpaceCategory) != space || row.ControlAbbreviation != control)
                throw new InvalidOperationException("Resolved Table-C.1 row does not match requested family/control/space context.");
            return new(Iso52016Part3ScenarioResolutionStatus.Resolved, scenarioId, family, controlType, space, heatingAvailable, coolingAvailable,
                $"Resolved directly against A1 Table C.1 ({row.SourcePage}).", $"{Iso52016Part3AdaptiveReferenceData.AmendmentEdition}; Table C.1; {row.SourcePage}");
        }
        catch(KeyNotFoundException)
        {
            return new(Iso52016Part3ScenarioResolutionStatus.Unresolved, null, family, controlType, space, heatingAvailable, coolingAvailable,
                $"No A1 Table-C.1 row exists for {prefix}-{control}-{serviceCode}; no ScenarioId was invented.", "A1 Annex C / Table C.1");
        }
    }

    public static string CanonicalFamily(string value) => value.Trim().ToUpperInvariant() switch
    {
        "EXTERNAL_ROLLER_CHROMOGENIC" or "EXTERNAL_OR_INTEGRATED_ROLLER_OR_CHROMOGENIC" => "external_or_integrated_roller_or_chromogenic",
        "INTERNAL_ROLLER_CHROMOGENIC" or "INTERNAL_ROLLER_OR_CHROMOGENIC" => "internal_roller_or_chromogenic",
        "EXTERNAL_SHUTTER" => "external_shutter",
        "EXTERNAL_VENETIAN" or "EXTERNAL_OR_INTEGRATED_VENETIAN" => "external_or_integrated_venetian",
        "INTERNAL_VENETIAN" => "internal_venetian",
        var x when x is "EXTERNAL_OR_INTEGRATED_ROLLER_OR_CHROMOGENIC" or "INTERNAL_ROLLER_OR_CHROMOGENIC" or "EXTERNAL_SHUTTER" or "EXTERNAL_OR_INTEGRATED_VENETIAN" or "INTERNAL_VENETIAN" => x.ToLowerInvariant(),
        var x => throw new ArgumentOutOfRangeException(nameof(value), x, "Unsupported A1 Annex-C adaptive product family.")
    };

    public static string ScenarioPrefix(string canonicalFamily) => canonicalFamily switch
    {
        "external_or_integrated_roller_or_chromogenic" => "ExRoChr",
        "internal_roller_or_chromogenic" => "InRoChr",
        "external_shutter" => "ExShu",
        "external_or_integrated_venetian" => "ExVen",
        "internal_venetian" => "InVen",
        _ => throw new KeyNotFoundException($"No A1 Table-C.1 scenario prefix for adaptive family '{canonicalFamily}'.")
    };
}
