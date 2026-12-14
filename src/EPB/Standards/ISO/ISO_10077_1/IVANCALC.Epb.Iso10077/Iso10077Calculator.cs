using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso10077;

public sealed record Iso10077SimplifiedWindowRequest(
    string GlazingType = "double_glazing",
    string EmissivityGroup = "<=0.10",
    double GasGapMillimetres = 16.0,
    string Gas = "argon",
    string FramePreset = "pvc_hollow_profile_three_chambers",
    string FrameFamily = "wood_or_pvc",
    string SpacerType = "thermally_improved",
    double FrameAreaFractionPercent = 30.0,
    double? WholeWindowUOverride = null,
    double? GlazingUOverride = null,
    double? FrameUOverride = null,
    double? PsiGOverride = null,
    double? ProductWidthMetres = null,
    double? ProductHeightMetres = null,
    double? FrameWidthMetres = null,
    string GlazingBarMaterial = "none",
    string GlazingBarConfiguration = "double_glazing",
    double GlazingBarDgbMillimetres = 4.0,
    double GlazingBarLengthMetres = 0.0,
    double? PsiGbOverride = null,
    string ShutterType = "none",
    string ShutterPermeabilityClass = "average");

public static class Iso10077Calculator
{
    public static EpbFenestrationThermalPerformance CalculateSimplifiedWindow(Iso10077SimplifiedWindowRequest input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ValidateFinitePositiveOrNull(input.WholeWindowUOverride, nameof(input.WholeWindowUOverride));
        ValidateFinitePositiveOrNull(input.GlazingUOverride, nameof(input.GlazingUOverride));
        ValidateFinitePositiveOrNull(input.FrameUOverride, nameof(input.FrameUOverride));
        ValidateFiniteNonNegativeOrNull(input.PsiGOverride, nameof(input.PsiGOverride));
        ValidateFiniteNonNegativeOrNull(input.PsiGbOverride, nameof(input.PsiGbOverride));
        if (input.FrameAreaFractionPercent is not (20.0 or 30.0))
            throw new ArgumentOutOfRangeException(nameof(input.FrameAreaFractionPercent), input.FrameAreaFractionPercent, "Simplified Annex-H reference route supports exactly 20% or 30% frame area. Supply width/height/frame width for other product geometry.");
        if (!double.IsFinite(input.GlazingBarLengthMetres) || input.GlazingBarLengthMetres < 0.0)
            throw new ArgumentOutOfRangeException(nameof(input.GlazingBarLengthMetres));
        if (!input.FramePreset.Equals("custom", StringComparison.OrdinalIgnoreCase)
            && !input.FrameFamily.Equals("wood_or_pvc", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The built-in Annex-F Table F.1 frame presets in Phase 7.2 are PVC/PUR presets and must use the WOOD_OR_PVC Annex-G frame family. Select CUSTOM with an explicit Uf override for a metal frame family.");

        var diagnostics = new List<string>();
        var components = new List<EpbFenestrationComponentValue>();
        var glazingSource = Iso10077Standard.Source("6.3.2.2", note: "Glazing thermal input resolved from an explicit override or the informative ISO/TR 52022-2 Annex-A authoring catalogue.");
        double ug;
        string glazingClass;
        if (input.GlazingUOverride is { } explicitUg)
        {
            ug = explicitUg;
            glazingSource = new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Connected Ug override.");
            diagnostics.Add($"Ug={ug:0.###} W/(m²K) from connected override.");
        }
        else if (input.GlazingType.Equals("single_glazing", StringComparison.OrdinalIgnoreCase))
        {
            ug = 5.8;
            glazingSource = Iso10077Standard.Source("Annex H", table: "H.1/H.2", note: "Reference single-glazing Ug=5.8 W/(m²K) used for the simplified authoring catalogue.");
            diagnostics.Add("Single glazing uses the Annex-H reference Ug=5.8 W/(m²K); provide Ug override for another single-glazing product.");
        }
        else
        {
            var row = Iso10077Tables.ResolveInformativeGlazing(input.GlazingType, input.EmissivityGroup, input.GasGapMillimetres, input.Gas);
            ug = row.Ug;
            glazingSource = Iso10077Standard.Tr52022Source(row.SourceTable, $"Informative authoring default for {row.Description}, {row.DimensionsMillimetres}, {row.Gas}; values are derived from the glazing calculation standard and are not themselves normative provisions of the TR.");
            diagnostics.Add($"Ug={ug:0.###} W/(m²K) from {row.SourceTable} informative default ({row.DimensionsMillimetres}, {row.Gas}, emissivity {row.EmissivityGroup}).");
        }
        glazingClass = input.GlazingType.Equals("single_glazing", StringComparison.OrdinalIgnoreCase)
            ? "single_glazing"
            : IsLowE(input.EmissivityGroup, ug) ? "low_e_double_or_triple" : "uncoated_double_or_triple";
        components.Add(new("Ug", "Glazing thermal transmittance", ug, "W/(m²·K)", glazingSource));

        var frameSource = Iso10077Standard.Source("Annex F", table: "F.1");
        double uf;
        if (input.FrameUOverride is { } explicitUf)
        {
            uf = explicitUf;
            frameSource = new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Connected Uf override; may represent measured, declared or externally calculated frame performance.");
            diagnostics.Add($"Uf={uf:0.###} W/(m²K) from connected override.");
        }
        else if (input.FramePreset.Equals("custom", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Frame preset CUSTOM requires a finite positive Uf override. Wood and general metal-frame graphical Annex-F curves are not silently digitized in Phase 7.2.");
        }
        else
        {
            var frame = Iso10077Tables.ResolveFrameDefault(input.FramePreset);
            uf = frame.Uf;
            frameSource = Iso10077Standard.Source("Annex F", table: "F.1", note: $"Approximate frame value: {frame.Type}. Applicability check: {frame.RequiredCheck}.");
            diagnostics.Add($"Uf={uf:0.###} W/(m²K) from EN ISO 10077-1 Annex F Table F.1 ({frame.Type}).");
        }
        components.Add(new("Uf", "Frame thermal transmittance", uf, "W/(m²·K)", frameSource));

        double psiG;
        EpbSourceReference psiGSource;
        if (input.PsiGOverride is { } explicitPsi)
        {
            psiG = explicitPsi;
            psiGSource = Iso10077Standard.ExternalPart2Source("Connected Ψg override / external detailed product value.");
        }
        else
        {
            psiG = Iso10077Tables.ResolvePsiG(input.SpacerType, input.FrameFamily, glazingClass);
            psiGSource = Iso10077Standard.Source("Annex G", table: input.SpacerType.Equals("thermally_improved", StringComparison.OrdinalIgnoreCase) ? "G.2" : "G.1", note: "Standard Ψg value used because no detailed ISO 10077-2 result was supplied.");
        }
        components.Add(new("Psi_g", "Glass-frame linear thermal transmittance", psiG, "W/(m·K)", psiGSource));

        double? psiGb = null;
        EpbSourceReference? psiGbSource = null;
        var hasBars = input.GlazingBarLengthMetres > 0.0;
        if (hasBars)
        {
            if (input.GlazingBarMaterial.Equals("none", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A positive glazing-bar length requires glazing-bar material METAL or PLASTIC.");
            psiGb = input.PsiGbOverride ?? Iso10077Tables.ResolvePsiGb(input.GlazingBarMaterial, input.GlazingBarConfiguration, input.GlazingBarDgbMillimetres, glazingClass);
            psiGbSource = input.PsiGbOverride.HasValue
                ? Iso10077Standard.ExternalPart2Source("Connected Ψgb override.")
                : Iso10077Standard.Source("Annex G", table: input.GlazingBarMaterial.Equals("metal", StringComparison.OrdinalIgnoreCase) ? "G.3" : "G.4");
            components.Add(new("Psi_gb", "Glazing-bar linear thermal transmittance", psiGb.Value, "W/(m·K)", psiGbSource));
        }

        var hasExplicitGeometry = input.ProductWidthMetres.HasValue || input.ProductHeightMetres.HasValue || input.FrameWidthMetres.HasValue;
        if (hasExplicitGeometry && !(input.ProductWidthMetres.HasValue && input.ProductHeightMetres.HasValue && input.FrameWidthMetres.HasValue))
            throw new InvalidOperationException("Custom scalar product geometry requires Width, Height and Frame Width together.");
        if (hasBars && !hasExplicitGeometry && !input.WholeWindowUOverride.HasValue)
            throw new InvalidOperationException("Glazing bars are not included in the Annex-H reference-window lookup. Supply scalar Width, Height and Frame Width (not a 2D profile) or a whole-window Uw override.");

        double uw;
        EpbSourceReference resultSource;
        EpbThermalTransmittanceSourceKind resultKind;
        if (input.WholeWindowUOverride is { } wholeOverride)
        {
            uw = wholeOverride;
            resultSource = new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Connected whole-window Uw override; ISO 10077 component defaults retained for reporting only.");
            resultKind = EpbThermalTransmittanceSourceKind.ProjectOverride;
            diagnostics.Add($"Whole-window Uw={uw:0.###} W/(m²K) from connected override (highest priority).");
        }
        else if (hasExplicitGeometry)
        {
            var (ag, af, lg) = RectangularSingleLightGeometry(input.ProductWidthMetres!.Value, input.ProductHeightMetres!.Value, input.FrameWidthMetres!.Value);
            uw = Iso10077Equations.Eq2WindowU(
                new[] { ag }, new[] { ug }, new[] { af }, new[] { uf }, new[] { lg }, new[] { psiG },
                hasBars ? new[] { input.GlazingBarLengthMetres } : null,
                hasBars ? new[] { psiGb!.Value } : null);
            resultSource = Iso10077Standard.Source("6.4.2.1.1", equation: "(2)", note: "Calculated from explicit scalar product width/height/frame width; no 2D frame model is involved.");
            resultKind = EpbThermalTransmittanceSourceKind.CalculatedByStandard;
            components.Add(new("Ag", "Glazing area", ag, "m²", Iso10077Standard.Source("6.3.1")));
            components.Add(new("Af", "Frame area", af, "m²", Iso10077Standard.Source("6.3.1")));
            components.Add(new("lg", "Glass-frame edge length", lg, "m", Iso10077Standard.Source("6.3.1")));
            diagnostics.Add($"Uw={uw:0.###} W/(m²K) calculated by Eq. (2) from explicit scalar product geometry.");
        }
        else
        {
            var h = Iso10077Tables.ResolveAnnexHReferenceWindow(input.FrameAreaFractionPercent, NormalizeSpacer(input.SpacerType), ug, uf);
            uw = h.Uw;
            resultSource = Iso10077Standard.Source("Annex H", table: h.Table,
                note: $"Exact normative reference-window lookup: vertical 1.23 m × 1.48 m, one sash, frame area {input.FrameAreaFractionPercent:0}%.");
            resultKind = EpbThermalTransmittanceSourceKind.CalculatedByStandard;
            diagnostics.Add($"Uw={uw:0.###} W/(m²K) from exact Annex {h.Table} reference-window table cell (no interpolation).");
        }

        double? deltaR = null;
        double? uws = null;
        if (!input.ShutterType.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            deltaR = Iso10077Tables.ResolveInformativeShutterDeltaR(input.ShutterType, input.ShutterPermeabilityClass);
            uws = Iso10077Equations.Eq6ClosedShutterU(uw, deltaR.Value);
            var shutterSource = Iso10077Standard.Tr52022Source("Table B.2", $"Informative closed-shutter ΔR authoring default for {input.ShutterType}, permeability {input.ShutterPermeabilityClass}.");
            components.Add(new("DeltaR_shutter", "Additional closed-shutter thermal resistance", deltaR.Value, "m²·K/W", shutterSource));
            diagnostics.Add($"Closed-shutter Uws={uws:0.###} W/(m²K), ΔR={deltaR:0.###} m²K/W from ISO/TR 52022-2 Annex-B informative default.");
        }

        var result = new EpbFenestrationThermalPerformance(
            Iso10077Standard.StandardId,
            EpbFenestrationProductKind.Window,
            uw, uws, deltaR, ug, uf, psiG, psiGb,
            resultKind, resultSource, components, diagnostics);
        result.Validate();
        return result;
    }

    public static (double GlazingArea, double FrameArea, double GlassEdgeLength) RectangularSingleLightGeometry(double widthMetres, double heightMetres, double frameWidthMetres)
    {
        if (!(widthMetres > 0.0) || !double.IsFinite(widthMetres)) throw new ArgumentOutOfRangeException(nameof(widthMetres));
        if (!(heightMetres > 0.0) || !double.IsFinite(heightMetres)) throw new ArgumentOutOfRangeException(nameof(heightMetres));
        if (!(frameWidthMetres >= 0.0) || !double.IsFinite(frameWidthMetres)) throw new ArgumentOutOfRangeException(nameof(frameWidthMetres));
        var innerWidth = widthMetres - 2.0 * frameWidthMetres;
        var innerHeight = heightMetres - 2.0 * frameWidthMetres;
        if (!(innerWidth > 0.0) || !(innerHeight > 0.0)) throw new InvalidOperationException("Frame width leaves no positive glazing opening.");
        var gross = widthMetres * heightMetres;
        var glazing = innerWidth * innerHeight;
        return (glazing, gross - glazing, 2.0 * (innerWidth + innerHeight));
    }

    private static bool IsLowE(string emissivityGroup, double ug) => !emissivityGroup.Equals("0.89", StringComparison.OrdinalIgnoreCase) && ug <= 2.0 + 1e-9;
    private static string NormalizeSpacer(string spacer) => spacer.Equals("usual_aluminium_or_steel", StringComparison.OrdinalIgnoreCase) ? "typical" : spacer;
    private static void ValidateFinitePositiveOrNull(double? value, string name) { if (value is { } x && (!(x > 0.0) || !double.IsFinite(x))) throw new ArgumentOutOfRangeException(name); }
    private static void ValidateFiniteNonNegativeOrNull(double? value, string name) { if (value is { } x && (x < 0.0 || !double.IsFinite(x))) throw new ArgumentOutOfRangeException(name); }
}
