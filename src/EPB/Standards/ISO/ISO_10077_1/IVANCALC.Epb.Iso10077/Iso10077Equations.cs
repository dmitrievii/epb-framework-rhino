namespace IVANCALC.Epb.Iso10077;

public static class Iso10077Equations
{
    private static double NonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and >= 0.");
        return value;
    }
    private static double Positive(double value, string name)
    {
        if (!double.IsFinite(value) || !(value > 0.0)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and > 0.");
        return value;
    }
    private static double ProductSum(IReadOnlyList<double>? a, IReadOnlyList<double>? b, string aName, string bName)
    {
        if (a is null && b is null) return 0.0;
        if (a is null || b is null || a.Count != b.Count) throw new ArgumentException($"{aName} and {bName} must both be supplied with the same length.");
        double sum = 0.0;
        for (var i = 0; i < a.Count; i++) sum += NonNegative(a[i], aName) * NonNegative(b[i], bName);
        return sum;
    }
    private static double Sum(IReadOnlyList<double> values, string name)
    {
        ArgumentNullException.ThrowIfNull(values);
        double sum = 0.0;
        foreach (var value in values) sum += NonNegative(value, name);
        return sum;
    }

    /// <summary>ISO 10077-1 Eq. (1), single glazing thermal transmittance.</summary>
    public static double Eq1SingleGlazingU(double externalSurfaceResistance, IReadOnlyList<double> thicknessesMetres,
        IReadOnlyList<double> conductivitiesWattsPerMetreKelvin, double internalSurfaceResistance)
    {
        NonNegative(externalSurfaceResistance, nameof(externalSurfaceResistance));
        NonNegative(internalSurfaceResistance, nameof(internalSurfaceResistance));
        if (thicknessesMetres.Count != conductivitiesWattsPerMetreKelvin.Count || thicknessesMetres.Count == 0)
            throw new ArgumentException("Thickness and conductivity arrays must have the same non-zero length.");
        var resistance = externalSurfaceResistance + internalSurfaceResistance;
        for (var i = 0; i < thicknessesMetres.Count; i++)
            resistance += NonNegative(thicknessesMetres[i], nameof(thicknessesMetres)) / Positive(conductivitiesWattsPerMetreKelvin[i], nameof(conductivitiesWattsPerMetreKelvin));
        return 1.0 / Positive(resistance, "totalResistance");
    }

    /// <summary>ISO 10077-1 Eq. (2), glazed window without opaque panels.</summary>
    public static double Eq2WindowU(IReadOnlyList<double> glazingAreas, IReadOnlyList<double> glazingU,
        IReadOnlyList<double> frameAreas, IReadOnlyList<double> frameU,
        IReadOnlyList<double>? glassEdgeLengths = null, IReadOnlyList<double>? psiG = null,
        IReadOnlyList<double>? glazingBarLengths = null, IReadOnlyList<double>? psiGb = null)
    {
        var area = Sum(glazingAreas, nameof(glazingAreas)) + Sum(frameAreas, nameof(frameAreas));
        if (!(area > 0.0)) throw new ArgumentException("Total glazing + frame area must be > 0.");
        var heat = ProductSum(glazingAreas, glazingU, nameof(glazingAreas), nameof(glazingU))
                 + ProductSum(frameAreas, frameU, nameof(frameAreas), nameof(frameU))
                 + ProductSum(glassEdgeLengths, psiG, nameof(glassEdgeLengths), nameof(psiG))
                 + ProductSum(glazingBarLengths, psiGb, nameof(glazingBarLengths), nameof(psiGb));
        return heat / area;
    }

    /// <summary>ISO 10077-1 Eq. (3), window with glazing and opaque panels.</summary>
    public static double Eq3WindowWithPanelsU(IReadOnlyList<double> glazingAreas, IReadOnlyList<double> glazingU,
        IReadOnlyList<double> frameAreas, IReadOnlyList<double> frameU,
        IReadOnlyList<double> panelAreas, IReadOnlyList<double> panelU,
        IReadOnlyList<double>? glassEdgeLengths = null, IReadOnlyList<double>? psiG = null,
        IReadOnlyList<double>? panelEdgeLengths = null, IReadOnlyList<double>? psiP = null,
        IReadOnlyList<double>? glazingBarLengths = null, IReadOnlyList<double>? psiGb = null)
    {
        var area = Sum(glazingAreas, nameof(glazingAreas)) + Sum(frameAreas, nameof(frameAreas)) + Sum(panelAreas, nameof(panelAreas));
        if (!(area > 0.0)) throw new ArgumentException("Total glazing + frame + panel area must be > 0.");
        var heat = ProductSum(glazingAreas, glazingU, nameof(glazingAreas), nameof(glazingU))
                 + ProductSum(frameAreas, frameU, nameof(frameAreas), nameof(frameU))
                 + ProductSum(panelAreas, panelU, nameof(panelAreas), nameof(panelU))
                 + ProductSum(glassEdgeLengths, psiG, nameof(glassEdgeLengths), nameof(psiG))
                 + ProductSum(panelEdgeLengths, psiP, nameof(panelEdgeLengths), nameof(psiP))
                 + ProductSum(glazingBarLengths, psiGb, nameof(glazingBarLengths), nameof(psiGb));
        return heat / area;
    }

    /// <summary>ISO 10077-1 Eq. (4), two separate windows system.</summary>
    public static double Eq4DoubleWindowSystemU(double outerWindowU, double innerWindowU,
        double internalSurfaceResistanceOfOuterWindow, double externalSurfaceResistanceOfInnerWindow, double cavityResistance)
    {
        var denominator = 1.0 / Positive(outerWindowU, nameof(outerWindowU))
                        - NonNegative(internalSurfaceResistanceOfOuterWindow, nameof(internalSurfaceResistanceOfOuterWindow))
                        + NonNegative(cavityResistance, nameof(cavityResistance))
                        - NonNegative(externalSurfaceResistanceOfInnerWindow, nameof(externalSurfaceResistanceOfInnerWindow))
                        + 1.0 / Positive(innerWindowU, nameof(innerWindowU));
        return 1.0 / Positive(denominator, "combinedResistance");
    }

    /// <summary>ISO 10077-1 Eq. (5), combined glazing in a coupled window.</summary>
    public static double Eq5CombinedGlazingU(double outerGlazingU, double innerGlazingU,
        double internalSurfaceResistanceOfOuterGlazing, double externalSurfaceResistanceOfInnerGlazing, double cavityResistance) =>
        Eq4DoubleWindowSystemU(outerGlazingU, innerGlazingU, internalSurfaceResistanceOfOuterGlazing, externalSurfaceResistanceOfInnerGlazing, cavityResistance);

    /// <summary>ISO 10077-1 Eq. (6), window with closed shutter/blind.</summary>
    public static double Eq6ClosedShutterU(double windowU, double additionalResistance) =>
        1.0 / (1.0 / Positive(windowU, nameof(windowU)) + NonNegative(additionalResistance, nameof(additionalResistance)));

    /// <summary>ISO 10077-1 Eq. (7), fully glazed pedestrian door.</summary>
    public static double Eq7FullyGlazedDoorU(IReadOnlyList<double> glazingAreas, IReadOnlyList<double> glazingU,
        IReadOnlyList<double> frameAreas, IReadOnlyList<double> frameU,
        IReadOnlyList<double>? glassEdgeLengths = null, IReadOnlyList<double>? psiG = null,
        IReadOnlyList<double>? glazingBarLengths = null, IReadOnlyList<double>? psiGb = null) =>
        Eq2WindowU(glazingAreas, glazingU, frameAreas, frameU, glassEdgeLengths, psiG, glazingBarLengths, psiGb);

    /// <summary>ISO 10077-1 Eq. (8), pedestrian door with glazing and/or opaque panels.</summary>
    public static double Eq8DoorWithPanelsU(IReadOnlyList<double> glazingAreas, IReadOnlyList<double> glazingU,
        IReadOnlyList<double> frameAreas, IReadOnlyList<double> frameU,
        IReadOnlyList<double> panelAreas, IReadOnlyList<double> panelU,
        IReadOnlyList<double>? glassEdgeLengths = null, IReadOnlyList<double>? psiG = null,
        IReadOnlyList<double>? panelEdgeLengths = null, IReadOnlyList<double>? psiP = null,
        IReadOnlyList<double>? glazingBarLengths = null, IReadOnlyList<double>? psiGb = null) =>
        Eq3WindowWithPanelsU(glazingAreas, glazingU, frameAreas, frameU, panelAreas, panelU, glassEdgeLengths, psiG, panelEdgeLengths, psiP, glazingBarLengths, psiGb);

    /// <summary>ISO 10077-1 Annex F Eq. (F.1), metal-frame route when Rf is already available.</summary>
    public static double F1MetalFrameU(double rSi, double projectedInteriorArea, double developedInteriorArea,
        double frameResistance, double rSe, double projectedExteriorArea, double developedExteriorArea)
    {
        var denominator = NonNegative(rSi, nameof(rSi)) * NonNegative(projectedInteriorArea, nameof(projectedInteriorArea)) / Positive(developedInteriorArea, nameof(developedInteriorArea))
                        + NonNegative(frameResistance, nameof(frameResistance))
                        + NonNegative(rSe, nameof(rSe)) * NonNegative(projectedExteriorArea, nameof(projectedExteriorArea)) / Positive(developedExteriorArea, nameof(developedExteriorArea));
        return 1.0 / Positive(denominator, "frameResistanceDenominator");
    }

    /// <summary>ISO 10077-1 Annex G Eq. (G.1), thermally improved spacer criterion.</summary>
    public static (double SumDlambdaWattsPerKelvin, bool IsThermallyImproved) G1ImprovedSpacerCriterion(
        IReadOnlyList<double> wallThicknessesMetres, IReadOnlyList<double> conductivitiesWattsPerMetreKelvin)
    {
        if (wallThicknessesMetres.Count != conductivitiesWattsPerMetreKelvin.Count)
            throw new ArgumentException("Spacer wall thickness and conductivity arrays must have equal length.");
        double sum = 0.0;
        for (var i = 0; i < wallThicknessesMetres.Count; i++)
            sum += NonNegative(wallThicknessesMetres[i], nameof(wallThicknessesMetres)) * NonNegative(conductivitiesWattsPerMetreKelvin[i], nameof(conductivitiesWattsPerMetreKelvin));
        return (sum, sum <= 0.007 + 1e-15);
    }

    /// <summary>Clause 6.3.1.5 product area rule.</summary>
    public static double ProductArea(double frameArea, double glazingArea = 0.0, double panelArea = 0.0) =>
        NonNegative(frameArea, nameof(frameArea)) + NonNegative(glazingArea, nameof(glazingArea)) + NonNegative(panelArea, nameof(panelArea));

    /// <summary>Clause 6.3.1.4 frame area is the larger interior/exterior projected frame area.</summary>
    public static double FrameAreaFromProjections(double interiorProjectedArea, double exteriorProjectedArea) =>
        Math.Max(NonNegative(interiorProjectedArea, nameof(interiorProjectedArea)), NonNegative(exteriorProjectedArea, nameof(exteriorProjectedArea)));
}
