namespace IVANCALC.Epb.Iso13370;

/// <summary>Auditable scalar equation kernel for EN ISO 13370:2017.</summary>
public static class Iso13370Equations
{
    private const double Pi = Math.PI;

    // Main body Formulae (1)-(20)
    public static double Eq1SteadyStateGroundHeatTransferCoefficient(double area, double u, double perimeter, double psiWf)
    {
        NonNegative(area, nameof(area)); NonNegative(u, nameof(u)); NonNegative(perimeter, nameof(perimeter)); NonNegative(psiWf, nameof(psiWf));
        return area * u + perimeter * psiWf;
    }

    public static double Eq2CharacteristicDimension(double area, double perimeter)
    {
        Positive(area, nameof(area)); Positive(perimeter, nameof(perimeter));
        return area / (0.5 * perimeter);
    }

    public static double Eq3SlabEquivalentThickness(double wallThickness, double lambdaGround, double rSi, double rFloor, double rSe) =>
        EquivalentThickness(wallThickness, lambdaGround, rSi, rFloor, rSe);

    public static double Eq4SlabUValueModerate(double characteristicDimension, double equivalentThickness, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(equivalentThickness, nameof(equivalentThickness)); Positive(lambdaGround, nameof(lambdaGround));
        if (!(equivalentThickness < characteristicDimension)) throw new ArgumentOutOfRangeException(nameof(equivalentThickness), "Formula (4) applies only when df < B.");
        return 2.0 * lambdaGround / (Pi * characteristicDimension + equivalentThickness) * Math.Log(Pi * characteristicDimension / equivalentThickness + 1.0);
    }

    public static double Eq5SlabUValueWellInsulated(double characteristicDimension, double equivalentThickness, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(equivalentThickness, nameof(equivalentThickness)); Positive(lambdaGround, nameof(lambdaGround));
        if (equivalentThickness + 1e-12 < characteristicDimension) throw new ArgumentOutOfRangeException(nameof(equivalentThickness), "Formula (5) applies only when df >= B.");
        return lambdaGround / (0.457 * characteristicDimension + equivalentThickness);
    }

    public static double Eq6SlabUValueWellInsulatedResistance(double rSi, double rFloor, double rSe, double wallThickness, double lambdaGround, double effectiveGroundResistance)
    {
        NonNegative(rSi, nameof(rSi)); NonNegative(rFloor, nameof(rFloor)); NonNegative(rSe, nameof(rSe)); NonNegative(wallThickness, nameof(wallThickness)); Positive(lambdaGround, nameof(lambdaGround)); Positive(effectiveGroundResistance, nameof(effectiveGroundResistance));
        return 1.0 / (rSi + rFloor + rSe + wallThickness / lambdaGround + effectiveGroundResistance);
    }

    public static double Eq7EffectiveGroundResistance(double characteristicDimension, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(lambdaGround, nameof(lambdaGround));
        return 0.457 * characteristicDimension / lambdaGround;
    }

    public static double Eq8SuspendedFloorUValue(double uFloorSuspended, double uGround, double uExternalExchange)
    {
        Positive(uFloorSuspended, nameof(uFloorSuspended)); NonNegative(uGround, nameof(uGround)); NonNegative(uExternalExchange, nameof(uExternalExchange));
        Positive(uGround + uExternalExchange, "uGround+uExternalExchange");
        return 1.0 / (1.0 / uFloorSuspended + 1.0 / (uGround + uExternalExchange));
    }

    public static double Eq9SuspendedGroundEquivalentThickness(double wallThickness, double lambdaGround, double rSi, double rFloorInsulation, double rSe) =>
        EquivalentThickness(wallThickness, lambdaGround, rSi, rFloorInsulation, rSe);

    public static double Eq10SuspendedGroundUValue(double characteristicDimension, double equivalentGroundThickness, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(equivalentGroundThickness, nameof(equivalentGroundThickness)); Positive(lambdaGround, nameof(lambdaGround));
        return 2.0 * lambdaGround / (Pi * characteristicDimension + equivalentGroundThickness) * Math.Log(Pi * characteristicDimension / equivalentGroundThickness + 1.0);
    }

    public static double Eq11UnderfloorExternalExchangeUValue(double height, double wallU, double characteristicDimension, double ventilationOpeningAreaPerPerimeter, double windSpeed, double windShieldingFactor)
    {
        NonNegative(height, nameof(height)); NonNegative(wallU, nameof(wallU)); Positive(characteristicDimension, nameof(characteristicDimension)); NonNegative(ventilationOpeningAreaPerPerimeter, nameof(ventilationOpeningAreaPerPerimeter)); NonNegative(windSpeed, nameof(windSpeed)); NonNegative(windShieldingFactor, nameof(windShieldingFactor));
        return (2.0 * height * wallU + 1450.0 * ventilationOpeningAreaPerPerimeter * windSpeed * windShieldingFactor) / characteristicDimension;
    }

    public static double Eq12BasementFloorEquivalentThickness(double wallThickness, double lambdaGround, double rSi, double rFloorBasement, double rSe) =>
        EquivalentThickness(wallThickness, lambdaGround, rSi, rFloorBasement, rSe);

    public static double Eq13BasementFloorUValueModerate(double characteristicDimension, double equivalentFloorThickness, double basementDepth, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(equivalentFloorThickness, nameof(equivalentFloorThickness)); NonNegative(basementDepth, nameof(basementDepth)); Positive(lambdaGround, nameof(lambdaGround));
        var adjusted = equivalentFloorThickness + 0.5 * basementDepth;
        if (!(adjusted < characteristicDimension)) throw new ArgumentOutOfRangeException(nameof(equivalentFloorThickness), "Formula (13) applies only when df + 0.5z < B.");
        return 2.0 * lambdaGround / (Pi * characteristicDimension + adjusted) * Math.Log(Pi * characteristicDimension / adjusted + 1.0);
    }

    public static double Eq14BasementFloorUValueWellInsulated(double characteristicDimension, double equivalentFloorThickness, double basementDepth, double lambdaGround)
    {
        Positive(characteristicDimension, nameof(characteristicDimension)); Positive(equivalentFloorThickness, nameof(equivalentFloorThickness)); NonNegative(basementDepth, nameof(basementDepth)); Positive(lambdaGround, nameof(lambdaGround));
        var adjusted = equivalentFloorThickness + 0.5 * basementDepth;
        if (adjusted + 1e-12 < characteristicDimension) throw new ArgumentOutOfRangeException(nameof(equivalentFloorThickness), "Formula (14) applies only when df + 0.5z >= B.");
        return lambdaGround / (0.457 * characteristicDimension + equivalentFloorThickness + 0.5 * basementDepth);
    }

    public static double Eq15BasementWallEquivalentThickness(double lambdaGround, double rSi, double rWallBasement, double rSe)
    {
        Positive(lambdaGround, nameof(lambdaGround)); NonNegative(rSi, nameof(rSi)); NonNegative(rWallBasement, nameof(rWallBasement)); NonNegative(rSe, nameof(rSe));
        return lambdaGround * (rSi + rWallBasement + rSe);
    }

    public static double Eq16BasementWallUValue(double basementDepth, double equivalentFloorThickness, double equivalentWallThickness, double lambdaGround)
    {
        Positive(basementDepth, nameof(basementDepth)); Positive(equivalentFloorThickness, nameof(equivalentFloorThickness)); Positive(equivalentWallThickness, nameof(equivalentWallThickness)); Positive(lambdaGround, nameof(lambdaGround));
        var df = Math.Min(equivalentFloorThickness, equivalentWallThickness);
        return (2.0 * lambdaGround / (Pi * basementDepth)) * (1.0 + 0.5 * df / (df + basementDepth)) * Math.Log(basementDepth / equivalentWallThickness + 1.0);
    }

    public static double Eq17WholeHeatedBasementEffectiveUValue(double area, double basementFloorU, double basementDepth, double perimeter, double basementWallU)
    {
        Positive(area, nameof(area)); NonNegative(basementFloorU, nameof(basementFloorU)); NonNegative(basementDepth, nameof(basementDepth)); NonNegative(perimeter, nameof(perimeter)); NonNegative(basementWallU, nameof(basementWallU));
        var denom = area + basementDepth * perimeter; Positive(denom, "area+zP");
        return (area * basementFloorU + basementDepth * perimeter * basementWallU) / denom;
    }

    public static double Eq18HeatedBasementGroundHeatTransferCoefficient(double area, double basementFloorU, double basementDepth, double perimeter, double basementWallU, double psiWf)
    {
        Positive(area, nameof(area)); NonNegative(basementFloorU, nameof(basementFloorU)); NonNegative(basementDepth, nameof(basementDepth)); NonNegative(perimeter, nameof(perimeter)); NonNegative(basementWallU, nameof(basementWallU)); NonNegative(psiWf, nameof(psiWf));
        return area * basementFloorU + basementDepth * perimeter * basementWallU + perimeter * psiWf;
    }

    public static double Eq19UnheatedBasementUValue(double area, double uFloorSuspended, double basementFloorU, double basementDepth, double perimeter, double basementWallBelowGroundU, double wallHeightAboveGround, double wallAboveGroundU, double airSpecificHeatWhPerKgK, double airDensity, double ventilationRateAch, double volume)
    {
        Positive(area, nameof(area)); Positive(uFloorSuspended, nameof(uFloorSuspended)); NonNegative(basementFloorU, nameof(basementFloorU)); NonNegative(basementDepth, nameof(basementDepth)); NonNegative(perimeter, nameof(perimeter)); NonNegative(basementWallBelowGroundU, nameof(basementWallBelowGroundU)); NonNegative(wallHeightAboveGround, nameof(wallHeightAboveGround)); NonNegative(wallAboveGroundU, nameof(wallAboveGroundU)); Positive(airSpecificHeatWhPerKgK, nameof(airSpecificHeatWhPerKgK)); Positive(airDensity, nameof(airDensity)); NonNegative(ventilationRateAch, nameof(ventilationRateAch)); NonNegative(volume, nameof(volume));
        var externalPath = area * basementFloorU + basementDepth * perimeter * basementWallBelowGroundU + wallHeightAboveGround * perimeter * wallAboveGroundU + airSpecificHeatWhPerKgK * airDensity * ventilationRateAch * volume;
        Positive(externalPath, "externalPath");
        return 1.0 / (1.0 / uFloorSuspended + area / externalPath);
    }

    public static double Eq20EffectiveFloorResistance(double u, double rSi)
    {
        Positive(u, nameof(u)); NonNegative(rSi, nameof(rSi)); var r = 1.0 / u - rSi; if (r < 0) throw new ArgumentOutOfRangeException(nameof(u)); return r;
    }

    public static double Procedure75PartlyHeatedBasement(double heatedHeatFlow, double unheatedHeatFlow, double heatedGroundArea, double unheatedGroundArea)
    {
        NonNegative(heatedGroundArea, nameof(heatedGroundArea)); NonNegative(unheatedGroundArea, nameof(unheatedGroundArea));
        var area = heatedGroundArea + unheatedGroundArea; Positive(area, "total ground-contact area");
        return (heatedGroundArea * heatedHeatFlow + unheatedGroundArea * unheatedHeatFlow) / area;
    }

    // Annex C Formulae (C.1)-(C.15)
    public static double C1MonthlyInternalTemperature(double annual, double amplitude, double month, double tau) => MonthlyTemperature(annual, amplitude, month, tau);
    public static double C2MonthlyExternalTemperature(double annual, double amplitude, double month, double tau) => MonthlyTemperature(annual, amplitude, month, tau);

    public static double C3MonthlyHeatFlowSinusoidal(double hg, double annualInternal, double annualExternal, double hPi, double internalAmplitude, double hPe, double externalAmplitude, double month, double tau, double alpha, double beta)
    {
        NonNegative(hg, nameof(hg)); NonNegative(hPi, nameof(hPi)); NonNegative(hPe, nameof(hPe)); NonNegative(internalAmplitude, nameof(internalAmplitude)); NonNegative(externalAmplitude, nameof(externalAmplitude)); Month(month); Month(tau);
        var wi = 2.0 * Pi * (month - tau + alpha) / 12.0;
        var we = 2.0 * Pi * (month - tau - beta) / 12.0;
        return hg * (annualInternal - annualExternal) - hPi * internalAmplitude * Math.Cos(wi) + hPe * externalAmplitude * Math.Cos(we);
    }

    public static double C4MonthlyHeatFlowAverageTemperatures(double u, double area, double perimeter, double psiWf, double annualInternal, double annualExternal, double monthlyInternal, double monthlyExternal, double hPi, double hPe)
    {
        NonNegative(u, nameof(u)); NonNegative(area, nameof(area)); NonNegative(perimeter, nameof(perimeter)); NonNegative(psiWf, nameof(psiWf)); NonNegative(hPi, nameof(hPi)); NonNegative(hPe, nameof(hPe));
        return u * area * (annualInternal - annualExternal) + perimeter * psiWf * (monthlyInternal - monthlyExternal) - hPi * (annualInternal - monthlyInternal) + hPe * (annualExternal - monthlyExternal);
    }

    public static double C5HeatingSeasonAverageHeatFlow(double hg, double annualInternal, double annualExternal, double hPi, double internalAmplitude, double hPe, double externalAmplitude, int months)
    {
        var gamma = C6SeasonalGamma(months); return hg * (annualInternal - annualExternal) - gamma * hPi * internalAmplitude + gamma * hPe * externalAmplitude;
    }

    public static double C6SeasonalGamma(int months)
    {
        if (months is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(months));
        return 12.0 / (months * Pi) * Math.Sin(months * Pi / 12.0);
    }

    public static double C7CoolingSeasonAverageHeatFlow(double hg, double annualInternal, double annualExternal, double hPi, double internalAmplitude, double hPe, double externalAmplitude, int months)
    {
        var gamma = C6SeasonalGamma(months); return hg * (annualInternal - annualExternal) + gamma * hPi * internalAmplitude - gamma * hPe * externalAmplitude;
    }

    public static double C8AnnualAverageHeatFlow(double hg, double annualInternal, double annualExternal) { NonNegative(hg, nameof(hg)); return hg * (annualInternal - annualExternal); }
    public static double C9MaximumMonthlyHeatFlow(double hg, double annualInternal, double annualExternal, double hPe, double externalAmplitude) { NonNegative(hg, nameof(hg)); NonNegative(hPe, nameof(hPe)); NonNegative(externalAmplitude, nameof(externalAmplitude)); return hg * (annualInternal - annualExternal) + hPe * externalAmplitude; }

    public static double C10MonthlyGroundHeatTransferCoefficient(double monthlyHeatFlow, double annualInternal, double annualExternal)
    {
        var d = annualInternal - annualExternal; if (Math.Abs(d) < 1e-12) throw new ArgumentException("Annual temperature difference must not be zero."); return monthlyHeatFlow / d;
    }

    public static double C11HeatingSeasonAdjustedGroundCoefficient(IReadOnlyList<double> monthlyHg, IReadOnlyList<double> monthlyInternal, IReadOnlyList<double> monthlyExternal, double annualInternal, double annualExternal) => SeasonAdjusted(monthlyHg, monthlyInternal, monthlyExternal, annualInternal, annualExternal, "C.11");
    public static double C12CoolingSeasonAdjustedGroundCoefficient(IReadOnlyList<double> monthlyHg, IReadOnlyList<double> monthlyInternal, IReadOnlyList<double> monthlyExternal, double annualInternal, double annualExternal) => SeasonAdjusted(monthlyHg, monthlyInternal, monthlyExternal, annualInternal, annualExternal, "C.12");
    public static double C13TotalHeatTransfer(IEnumerable<double> monthlyHeatTransferJoules) { ArgumentNullException.ThrowIfNull(monthlyHeatTransferJoules); return monthlyHeatTransferJoules.Sum(); }
    public static double C14MonthlyHeatTransferEnergy(double days, double heatFlowWatts) { Positive(days, nameof(days)); return Iso13370Tables.SecondsPerDay * days * heatFlowWatts; }
    public static double C15SeasonHeatTransferEnergy(double days, double averageHeatFlowWatts) { Positive(days, nameof(days)); return Iso13370Tables.SecondsPerDay * days * averageHeatFlowWatts; }

    // Annex D Formulae (D.1)-(D.6)
    public static double D1AdditionalEquivalentThickness(double additionalThermalResistance, double lambdaGround) { NonNegative(additionalThermalResistance, nameof(additionalThermalResistance)); Positive(lambdaGround, nameof(lambdaGround)); return additionalThermalResistance * lambdaGround; }
    public static double D2AdditionalThermalResistance(double edgeInsulationResistance, double edgeInsulationThickness, double lambdaGround) { NonNegative(edgeInsulationResistance, nameof(edgeInsulationResistance)); NonNegative(edgeInsulationThickness, nameof(edgeInsulationThickness)); Positive(lambdaGround, nameof(lambdaGround)); var r = edgeInsulationResistance - edgeInsulationThickness / lambdaGround; if (r < -1e-12) throw new ArgumentOutOfRangeException(nameof(edgeInsulationResistance), "Annex D additional resistance must not be negative."); return Math.Max(0, r); }
    public static double D3GroundHeatTransferWithEdgeInsulation(double area, double u, double perimeter, double psiWf, double psiGroundEdge) { NonNegative(area,nameof(area)); NonNegative(u,nameof(u)); NonNegative(perimeter,nameof(perimeter)); NonNegative(psiWf,nameof(psiWf)); if (psiGroundEdge > 1e-12) throw new ArgumentOutOfRangeException(nameof(psiGroundEdge), "Annex D edge-insulation linear transmittance is non-positive."); return area*u + perimeter*(psiWf+psiGroundEdge); }
    public static double D4SlabUValueWithEdgeInsulation(double uWithoutEdge, double characteristicDimension, double psiGroundEdge) { NonNegative(uWithoutEdge,nameof(uWithoutEdge)); Positive(characteristicDimension,nameof(characteristicDimension)); if (psiGroundEdge > 1e-12) throw new ArgumentOutOfRangeException(nameof(psiGroundEdge)); return uWithoutEdge + 2.0*psiGroundEdge/characteristicDimension; }
    public static double D5HorizontalEdgeInsulationPsi(double width, double floorEquivalentThickness, double additionalEquivalentThickness, double lambdaGround) => EdgePsi(width, floorEquivalentThickness, additionalEquivalentThickness, lambdaGround, 1.0);
    public static double D6VerticalEdgeInsulationPsi(double depth, double floorEquivalentThickness, double additionalEquivalentThickness, double lambdaGround) => EdgePsi(depth, floorEquivalentThickness, additionalEquivalentThickness, lambdaGround, 2.0);

    // Annex E Formulae (E.1)-(E.4)
    public static double E1EdgeRegionHeatFlow(double totalHeatFlow, double edgeArea, double middleArea, double averageEdgeWidth, double floorTotalEquivalentThickness, double characteristicDimension)
    {
        NonNegative(edgeArea,nameof(edgeArea)); NonNegative(middleArea,nameof(middleArea)); Positive(averageEdgeWidth,nameof(averageEdgeWidth)); Positive(floorTotalEquivalentThickness,nameof(floorTotalEquivalentThickness)); Positive(characteristicDimension,nameof(characteristicDimension));
        var ratio = (averageEdgeWidth + floorTotalEquivalentThickness)/(0.5*characteristicDimension + floorTotalEquivalentThickness);
        var denom = middleArea*ratio + edgeArea; Positive(denom,"Annex E denominator");
        return totalHeatFlow*edgeArea/denom;
    }
    public static double E2CentralRegionHeatFlow(double totalHeatFlow, double edgeHeatFlow) => totalHeatFlow-edgeHeatFlow;
    public static double E3EdgeHeatFluxDensity(double edgeHeatFlow, double edgeArea) { Positive(edgeArea,nameof(edgeArea)); return edgeHeatFlow/edgeArea; }
    public static double E4CentralHeatFluxDensity(double centralHeatFlow, double centralArea) { Positive(centralArea,nameof(centralArea)); return centralHeatFlow/centralArea; }
    public static double AnnexEAverageEdgeWidth(double edgeArea, double exposedPerimeter) { NonNegative(edgeArea,nameof(edgeArea)); Positive(exposedPerimeter,nameof(exposedPerimeter)); return edgeArea/exposedPerimeter; }

    // Annex F Formulae (F.1)-(F.3)
    public static double F1VirtualLayerResistance(double u, double rSi, double rFloor, double rGroundHalfMetre) { Positive(u,nameof(u)); NonNegative(rSi,nameof(rSi)); NonNegative(rFloor,nameof(rFloor)); NonNegative(rGroundHalfMetre,nameof(rGroundHalfMetre)); var r=1.0/u-rSi-rFloor-rGroundHalfMetre; if(r<0) throw new ArgumentOutOfRangeException(nameof(u),"Virtual layer resistance is negative."); return r; }
    public static double F2MonthlyVirtualGroundTemperature(double monthlyInternal, double monthlyHeatFlow, double perimeter, double psiWf, double annualInternal, double annualExternal, double area, double u)
    {
        Positive(area,nameof(area)); Positive(u,nameof(u)); NonNegative(perimeter,nameof(perimeter)); NonNegative(psiWf,nameof(psiWf));
        var edgeHeat = perimeter*psiWf*(annualInternal-annualExternal);
        return monthlyInternal - (monthlyHeatFlow-edgeHeat)/(area*u);
    }
    public static double F3TimeStepVirtualGroundTemperature(double internalTemperature, double heatFlowExcludingEdge, double area, double u) { Positive(area,nameof(area)); Positive(u,nameof(u)); return internalTemperature-heatFlowExcludingEdge/(area*u); }
    public static double AnnexFGroundHalfMetreResistance(double lambdaGround) { Positive(lambdaGround,nameof(lambdaGround)); return 0.5/lambdaGround; }
    public static double AnnexFGroundHalfMetreArealHeatCapacity(double volumetricHeatCapacity) { Positive(volumetricHeatCapacity,nameof(volumetricHeatCapacity)); return 0.5*volumetricHeatCapacity; }

    // Annex G Formulae (G.1)-(G.7)
    public static double G1UnderfloorSpaceAverageTemperature(double area, double uFloor, double internalTemp, double ventilationRateM3S, double airSpecificHeatJPerKgK, double airDensity, double ventilationAirTemp, double uGround, double wallHeight, double perimeter, double wallU, double externalTemp)
    {
        Positive(area,nameof(area)); NonNegative(uFloor,nameof(uFloor)); NonNegative(ventilationRateM3S,nameof(ventilationRateM3S)); Positive(airSpecificHeatJPerKgK,nameof(airSpecificHeatJPerKgK)); Positive(airDensity,nameof(airDensity)); NonNegative(uGround,nameof(uGround)); NonNegative(wallHeight,nameof(wallHeight)); NonNegative(perimeter,nameof(perimeter)); NonNegative(wallU,nameof(wallU));
        var floorW=area*uFloor; var ventW=ventilationRateM3S*airSpecificHeatJPerKgK*airDensity; var groundW=area*uGround; var wallW=wallHeight*perimeter*wallU; var denom=floorW+ventW+groundW+wallW; Positive(denom,"G.1 denominator");
        return (floorW*internalTemp + ventW*ventilationAirTemp + (groundW+wallW)*externalTemp)/denom;
    }
    public static double G2DeepUnderfloorGroundUValue(double basementFloorU, double basementDepth, double perimeter, double basementWallU, double area) { NonNegative(basementFloorU,nameof(basementFloorU)); NonNegative(basementDepth,nameof(basementDepth)); NonNegative(perimeter,nameof(perimeter)); NonNegative(basementWallU,nameof(basementWallU)); Positive(area,nameof(area)); return basementFloorU+basementDepth*perimeter*basementWallU/area; }
    public static double G3GeneralSuspendedFloorUValue(double area,double uFloor,double uGround,double wallHeight,double perimeter,double wallU,double ventilationRateM3S,double airSpecificHeatJPerKgK,double airDensity,double internalTemp,double ventilationAirTemp,double externalTemp)
    {
        Positive(area,nameof(area)); Positive(uFloor,nameof(uFloor)); NonNegative(uGround,nameof(uGround)); NonNegative(wallHeight,nameof(wallHeight)); NonNegative(perimeter,nameof(perimeter)); NonNegative(wallU,nameof(wallU)); NonNegative(ventilationRateM3S,nameof(ventilationRateM3S)); Positive(airSpecificHeatJPerKgK,nameof(airSpecificHeatJPerKgK)); Positive(airDensity,nameof(airDensity)); var dT=internalTemp-externalTemp; if(Math.Abs(dT)<1e-12) throw new ArgumentException("Internal/external temperature difference must not be zero.");
        var outside=area*uGround+wallHeight*perimeter*wallU; var vent=ventilationRateM3S*airSpecificHeatJPerKgK*airDensity; var numerator=outside+vent*((internalTemp-ventilationAirTemp)/dT); var denom=area*uFloor+outside+vent; Positive(denom,"G.3 denominator"); return uFloor*numerator/denom;
    }
    public static double G4NaturalUnderfloorVentilationRate(double openingAreaPerPerimeter,double windSpeed,double windShielding,double perimeter) { NonNegative(openingAreaPerPerimeter,nameof(openingAreaPerPerimeter)); NonNegative(windSpeed,nameof(windSpeed)); NonNegative(windShielding,nameof(windShielding)); NonNegative(perimeter,nameof(perimeter)); return 0.59*openingAreaPerPerimeter*windSpeed*windShielding*perimeter; }
    public static double G5SuspendedUMechanicalVentilationFromInside(double uFloor,double uGround,double wallHeight,double wallU,double characteristicDimension,double ventilationRateM3S,double airSpecificHeatJPerKgK,double airDensity,double area)
    { Positive(uFloor,nameof(uFloor)); NonNegative(uGround,nameof(uGround)); NonNegative(wallHeight,nameof(wallHeight)); NonNegative(wallU,nameof(wallU)); Positive(characteristicDimension,nameof(characteristicDimension)); NonNegative(ventilationRateM3S,nameof(ventilationRateM3S)); Positive(airSpecificHeatJPerKgK,nameof(airSpecificHeatJPerKgK)); Positive(airDensity,nameof(airDensity)); Positive(area,nameof(area)); var outside=uGround+2*wallHeight*wallU/characteristicDimension; Positive(outside,"G.5 outside path"); var vf=ventilationRateM3S*airSpecificHeatJPerKgK*airDensity/(area*uFloor); return 1.0/(1.0/uFloor+(1.0+vf)/outside); }
    public static double G6SuspendedUMechanicalVentilationFromOutside(double uFloor,double uGround,double wallHeight,double wallU,double characteristicDimension,double ventilationRateM3S,double airSpecificHeatJPerKgK,double airDensity,double area)
    { Positive(uFloor,nameof(uFloor)); NonNegative(uGround,nameof(uGround)); NonNegative(wallHeight,nameof(wallHeight)); NonNegative(wallU,nameof(wallU)); Positive(characteristicDimension,nameof(characteristicDimension)); NonNegative(ventilationRateM3S,nameof(ventilationRateM3S)); Positive(airSpecificHeatJPerKgK,nameof(airSpecificHeatJPerKgK)); Positive(airDensity,nameof(airDensity)); Positive(area,nameof(area)); var outside=uGround+2*wallHeight*wallU/characteristicDimension+ventilationRateM3S*airSpecificHeatJPerKgK*airDensity/area; Positive(outside,"G.6 outside path"); return 1.0/(1.0/uFloor+1.0/outside); }
    public static double G7SuspendedUUnventilated(double uFloor,double uGround,double wallHeight,double wallU,double characteristicDimension)
    { Positive(uFloor,nameof(uFloor)); NonNegative(uGround,nameof(uGround)); NonNegative(wallHeight,nameof(wallHeight)); NonNegative(wallU,nameof(wallU)); Positive(characteristicDimension,nameof(characteristicDimension)); var outside=uGround+2*wallHeight*wallU/characteristicDimension; Positive(outside,"G.7 outside path"); return 1.0/(1.0/uFloor+1.0/outside); }

    // Annex H Formulae (H.1)-(H.11)
    public static double H1PeriodicPenetrationDepth(double lambdaGround,double volumetricHeatCapacity) { Positive(lambdaGround,nameof(lambdaGround)); Positive(volumetricHeatCapacity,nameof(volumetricHeatCapacity)); return Math.Sqrt(Iso13370Tables.SecondsPerYearAnnexH*lambdaGround/(Pi*volumetricHeatCapacity)); }
    public static double H2SlabInternalPeriodicCoefficient(double area,double lambdaGround,double floorEquivalentThickness,double penetrationDepth) => SlabLikeInternal(area,lambdaGround,floorEquivalentThickness,penetrationDepth);
    public static double H3SlabExternalPeriodicCoefficient(double perimeter,double lambdaGround,double penetrationDepth,double floorEquivalentThickness) { NonNegative(perimeter,nameof(perimeter)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); Positive(floorEquivalentThickness,nameof(floorEquivalentThickness)); return 0.37*perimeter*lambdaGround*Math.Log(penetrationDepth/floorEquivalentThickness+1.0); }
    public static double H4HorizontalEdgeExternalPeriodicCoefficient(double perimeter,double lambdaGround,double penetrationDepth,double floorEquivalentThickness,double additionalEquivalentThickness,double edgeWidth) => EdgePeriodic(perimeter,lambdaGround,penetrationDepth,floorEquivalentThickness,additionalEquivalentThickness,edgeWidth,1.0);
    public static double H5VerticalEdgeExternalPeriodicCoefficient(double perimeter,double lambdaGround,double penetrationDepth,double floorEquivalentThickness,double additionalEquivalentThickness,double edgeDepth) => EdgePeriodic(perimeter,lambdaGround,penetrationDepth,floorEquivalentThickness,additionalEquivalentThickness,edgeDepth,2.0);
    public static double H6SuspendedInternalPeriodicCoefficient(double area,double uFloor,double lambdaGround,double penetrationDepth,double uExternalExchange)
    { Positive(area,nameof(area)); Positive(uFloor,nameof(uFloor)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); NonNegative(uExternalExchange,nameof(uExternalExchange)); var ground=lambdaGround/penetrationDepth; Positive(ground+uExternalExchange,"H.6 ground+Ux"); return area/(1.0/uFloor+1.0/(ground+uExternalExchange)); }
    public static double H7SuspendedExternalPeriodicCoefficient(double area,double perimeter,double uFloor,double lambdaGround,double penetrationDepth,double equivalentGroundThickness,double uExternalExchange)
    { Positive(area,nameof(area)); NonNegative(perimeter,nameof(perimeter)); Positive(uFloor,nameof(uFloor)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); Positive(equivalentGroundThickness,nameof(equivalentGroundThickness)); NonNegative(uExternalExchange,nameof(uExternalExchange)); var num=0.37*perimeter*lambdaGround*Math.Log(penetrationDepth/equivalentGroundThickness+1.0)+uExternalExchange*area; var denom=lambdaGround/penetrationDepth+uExternalExchange+uFloor; Positive(denom,"H.7 denominator"); return uFloor*num/denom; }
    public static double H8HeatedBasementInternalPeriodicCoefficient(double area,double perimeter,double basementDepth,double lambdaGround,double floorEquivalentThickness,double wallEquivalentThickness,double penetrationDepth)
    { return SlabLikeInternal(area,lambdaGround,floorEquivalentThickness,penetrationDepth)+SlabLikeInternal(basementDepth*perimeter,lambdaGround,wallEquivalentThickness,penetrationDepth); }
    public static double H9HeatedBasementExternalPeriodicCoefficient(double perimeter,double basementDepth,double lambdaGround,double penetrationDepth,double floorEquivalentThickness,double wallEquivalentThickness)
    { NonNegative(perimeter,nameof(perimeter)); NonNegative(basementDepth,nameof(basementDepth)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); Positive(floorEquivalentThickness,nameof(floorEquivalentThickness)); Positive(wallEquivalentThickness,nameof(wallEquivalentThickness)); var ex=Math.Exp(-basementDepth/penetrationDepth); return 0.37*perimeter*lambdaGround*(ex*Math.Log(penetrationDepth/floorEquivalentThickness+1.0)+2.0*(1.0-ex)*Math.Log(penetrationDepth/wallEquivalentThickness+1.0)); }
    public static double H10UnheatedBasementInternalPeriodicCoefficient(double area,double perimeter,double basementDepth,double lambdaGround,double penetrationDepth,double wallHeightAbove,double wallUAbove,double ventilationRateAch,double volume,double uFloorSuspended)
    { Positive(area,nameof(area)); NonNegative(perimeter,nameof(perimeter)); NonNegative(basementDepth,nameof(basementDepth)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); NonNegative(wallHeightAbove,nameof(wallHeightAbove)); NonNegative(wallUAbove,nameof(wallUAbove)); NonNegative(ventilationRateAch,nameof(ventilationRateAch)); NonNegative(volume,nameof(volume)); Positive(uFloorSuspended,nameof(uFloorSuspended)); var gw=(area+basementDepth*perimeter)*lambdaGround/penetrationDepth+wallHeightAbove*perimeter*wallUAbove+Iso13370Tables.AnnexHVentilationEquivalentWhPerCubicMetreKelvin*ventilationRateAch*volume; Positive(gw,"H.10 ground wall ventilation"); return 1.0/(1.0/(area*uFloorSuspended)+1.0/gw); }
    public static double H11UnheatedBasementExternalPeriodicCoefficient(double area,double perimeter,double basementDepth,double lambdaGround,double penetrationDepth,double floorEquivalentThickness,double wallHeightAbove,double wallUAbove,double ventilationRateAch,double volume,double uFloorSuspended)
    { Positive(area,nameof(area)); NonNegative(perimeter,nameof(perimeter)); NonNegative(basementDepth,nameof(basementDepth)); Positive(lambdaGround,nameof(lambdaGround)); Positive(penetrationDepth,nameof(penetrationDepth)); Positive(floorEquivalentThickness,nameof(floorEquivalentThickness)); NonNegative(wallHeightAbove,nameof(wallHeightAbove)); NonNegative(wallUAbove,nameof(wallUAbove)); NonNegative(ventilationRateAch,nameof(ventilationRateAch)); NonNegative(volume,nameof(volume)); Positive(uFloorSuspended,nameof(uFloorSuspended)); var vent=Iso13370Tables.AnnexHVentilationEquivalentWhPerCubicMetreKelvin*ventilationRateAch*volume; var num=0.37*perimeter*lambdaGround*(2.0-Math.Exp(-basementDepth/penetrationDepth))*Math.Log(penetrationDepth/floorEquivalentThickness+1.0)+wallHeightAbove*perimeter*wallUAbove+vent; var denom=(area+basementDepth*perimeter)*lambdaGround/penetrationDepth+wallHeightAbove*perimeter*wallUAbove+vent+area*uFloorSuspended; Positive(denom,"H.11 denominator"); return area*uFloorSuspended*num/denom; }

    private static double EquivalentThickness(double wallThickness,double lambdaGround,double rSi,double rConstruction,double rSe)
    { NonNegative(wallThickness,nameof(wallThickness)); Positive(lambdaGround,nameof(lambdaGround)); NonNegative(rSi,nameof(rSi)); NonNegative(rConstruction,nameof(rConstruction)); NonNegative(rSe,nameof(rSe)); return wallThickness+lambdaGround*(rSi+rConstruction+rSe); }
    private static double MonthlyTemperature(double annual,double amplitude,double month,double tau) { NonNegative(amplitude,nameof(amplitude)); Month(month); Month(tau); return annual-amplitude*Math.Cos(2.0*Pi*(month-tau)/12.0); }
    private static double SeasonAdjusted(IReadOnlyList<double> hg,IReadOnlyList<double> ti,IReadOnlyList<double> te,double annualI,double annualE,string id)
    { ArgumentNullException.ThrowIfNull(hg); ArgumentNullException.ThrowIfNull(ti); ArgumentNullException.ThrowIfNull(te); if(hg.Count!=6 || ti.Count!=6 || te.Count!=6) throw new ArgumentException($"Formula ({id}) requires exactly six seasonal months."); foreach(var x in hg) NonNegative(x,nameof(hg)); var denom=6.0*(annualI-annualE); if(Math.Abs(denom)<1e-12) throw new ArgumentException("Annual temperature difference must not be zero."); return hg.Average()*(ti.Zip(te,(a,b)=>a-b).Sum()/denom); }
    private static double EdgePsi(double d,double df,double dp,double lambda,double factor) { Positive(d,nameof(d)); Positive(df,nameof(df)); NonNegative(dp,nameof(dp)); Positive(lambda,nameof(lambda)); return -(lambda/Pi)*(Math.Log(factor*d/df+1.0)-Math.Log(factor*d/(df+dp)+1.0)); }
    private static double SlabLikeInternal(double area,double lambda,double d,double delta) { NonNegative(area,nameof(area)); Positive(lambda,nameof(lambda)); Positive(d,nameof(d)); Positive(delta,nameof(delta)); var ratio=delta/d; return area*lambda/d*Math.Sqrt(2.0/(Math.Pow(1.0+ratio,2.0)+1.0)); }
    private static double EdgePeriodic(double perimeter,double lambda,double delta,double df,double dp,double d,double expFactor) { NonNegative(perimeter,nameof(perimeter)); Positive(lambda,nameof(lambda)); Positive(delta,nameof(delta)); Positive(df,nameof(df)); NonNegative(dp,nameof(dp)); NonNegative(d,nameof(d)); var ex=Math.Exp(-expFactor*d/delta); var edge=Math.Log(delta/(df+dp)+1.0); var centre=Math.Log(delta/df+1.0); return 0.37*perimeter*lambda*((1.0-ex)*edge+ex*centre); }
    private static void Positive(double v,string n) { if(!double.IsFinite(v)||v<=0) throw new ArgumentOutOfRangeException(n,$"{n} must be finite and > 0."); }
    private static void NonNegative(double v,string n) { if(!double.IsFinite(v)||v<0) throw new ArgumentOutOfRangeException(n,$"{n} must be finite and >= 0."); }
    private static void Month(double v) { if(!double.IsFinite(v)||v<1||v>12) throw new ArgumentOutOfRangeException(nameof(v),"Month number must be within [1,12]."); }
}
