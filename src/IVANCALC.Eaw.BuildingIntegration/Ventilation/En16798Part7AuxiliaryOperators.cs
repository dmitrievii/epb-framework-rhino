using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Additional selected EN 16798-7:2017-12 physical operators transcribed from the
/// user-provided audited Python reference. No Annex B values are applied implicitly.
/// These pure functions do not create an alternative air/energy ledger.
/// </summary>
public static class En16798Part7AuxiliaryOperators
{
    private static double V(double x, string name, bool positive = false, bool nonnegative = false)
    {
        if (!double.IsFinite(x) || positive && x <= 0 || nonnegative && x < 0)
            throw new ArgumentOutOfRangeException(name);
        return x;
    }
    private static double P(double x, string n) => V(x,n,positive:true);
    private static double N(double x, string n) => V(x,n,nonnegative:true);

    public static double RequiredOutdoorM3H(double controlFactor,double systemFactor,double effectiveness,double designM3H)
        => N(controlFactor,nameof(controlFactor))*N(systemFactor,nameof(systemFactor))/P(effectiveness,nameof(effectiveness))*N(designM3H,nameof(designM3H));

    public static double VentilationSupplyTemperatureC(double zoneTemperatureC,double heatEnergyKWh,double heatingEmissionLossKWh,
        double coolingEnergyKWh,double coolingEmissionLossKWh,double densityKgM3,double specificHeatKWhKgK,
        double supplyM3H,double intervalHours)
        => V(zoneTemperatureC,nameof(zoneTemperatureC)) +
           (N(heatEnergyKWh,nameof(heatEnergyKWh))+N(heatingEmissionLossKWh,nameof(heatingEmissionLossKWh))-
           N(coolingEnergyKWh,nameof(coolingEnergyKWh))-N(coolingEmissionLossKWh,nameof(coolingEmissionLossKWh))) /
           (P(densityKgM3,nameof(densityKgM3))*P(specificHeatKWhKgK,nameof(specificHeatKWhKgK))*
            P(supplyM3H,nameof(supplyM3H))*P(intervalHours,nameof(intervalHours)));

    public static double DistributedMechanicalM3H(double operationSignal,double requiredM3H)
    {
        if (operationSignal != 0d && operationSignal != 1d) throw new ArgumentOutOfRangeException(nameof(operationSignal));
        return operationSignal * V(requiredM3H,nameof(requiredM3H));
    }

    public static double OutdoorAirPortionM3H(double fraction,double supplyM3H)
    {
        if (N(fraction,nameof(fraction))>1d) throw new ArgumentOutOfRangeException(nameof(fraction));
        return fraction*N(supplyM3H,nameof(supplyM3H));
    }

    // EN 16798-7 window free-opening and single-sided airflow operators; source equations 35–44.
    public static double FreeWindowAreaM2(double openingFraction,double maximumAreaM2)
    {
        if (N(openingFraction,nameof(openingFraction))>1d) throw new ArgumentOutOfRangeException(nameof(openingFraction));
        return openingFraction*N(maximumAreaM2,nameof(maximumAreaM2));
    }

    public static double WindowEffectiveStackHeightM(IReadOnlyList<double> midHeightM,IReadOnlyList<double> freeHeightM)
    {
        ArgumentNullException.ThrowIfNull(midHeightM); ArgumentNullException.ThrowIfNull(freeHeightM);
        if (midHeightM.Count==0 || midHeightM.Count!=freeHeightM.Count)
            throw new ArgumentException("Window height arrays must have equal, nonzero length.");
        var top=double.NegativeInfinity;
        var bottom=double.PositiveInfinity;
        for (var i=0; i<midHeightM.Count;i++)
        {
            var h=N(midHeightM[i],nameof(midHeightM));
            var f=N(freeHeightM[i],nameof(freeHeightM));
            top=Math.Max(top,h+f/2);
            bottom=Math.Min(bottom,h-f/2);
        }
        return top-bottom;
    }

    public static (double InflowM3H,double OutflowM3H) SingleSidedWindowM3H(
        double referenceDensity,double outdoorDensity,double zoneDensity,double totalOpenAreaM2,
        double windCoefficient,double siteWind10MS,double stackCoefficient,double effectiveStackHeightM,
        double zoneTemperatureK,double outdoorTemperatureK)
    {
        var driver=Math.Max(N(windCoefficient,nameof(windCoefficient))*Math.Pow(N(siteWind10MS,nameof(siteWind10MS)),2),
            N(stackCoefficient,nameof(stackCoefficient))*N(effectiveStackHeightM,nameof(effectiveStackHeightM))*
            Math.Abs(P(zoneTemperatureK,nameof(zoneTemperatureK))-P(outdoorTemperatureK,nameof(outdoorTemperatureK))));
        var q=3600*P(referenceDensity,nameof(referenceDensity))*N(totalOpenAreaM2,nameof(totalOpenAreaM2))/2*Math.Sqrt(driver);
        return (q/P(outdoorDensity,nameof(outdoorDensity)),-q/P(zoneDensity,nameof(zoneDensity)));
    }

    public static (double InflowM3H,double OutflowM3H) CrossWindowM3H(
        double referenceDensity,double outdoorDensity,double zoneDensity,double dischargeCoefficient,
        double equivalentAreaM2,double siteWind10MS,double windMaximumMS,double deltaWindCp,
        double totalOpenAreaM2,double stackCoefficient,double effectiveStackHeightM,
        double zoneTemperatureK,double outdoorTemperatureK)
    {
        var wind=N(dischargeCoefficient,nameof(dischargeCoefficient))*N(equivalentAreaM2,nameof(equivalentAreaM2))*
            Math.Min(N(siteWind10MS,nameof(siteWind10MS)),N(windMaximumMS,nameof(windMaximumMS)))*
            Math.Sqrt(N(deltaWindCp,nameof(deltaWindCp)));
        var stack=N(totalOpenAreaM2,nameof(totalOpenAreaM2))/2*Math.Sqrt(
            N(stackCoefficient,nameof(stackCoefficient))*N(effectiveStackHeightM,nameof(effectiveStackHeightM))*
            Math.Abs(P(zoneTemperatureK,nameof(zoneTemperatureK))-P(outdoorTemperatureK,nameof(outdoorTemperatureK))));
        var q=3600*P(referenceDensity,nameof(referenceDensity))*Math.Max(wind,stack);
        return (q/P(outdoorDensity,nameof(outdoorDensity)),-q/P(zoneDensity,nameof(zoneDensity)));
    }

    public static double CrossWindowEquivalentAreaCandidateM2(IReadOnlyList<double> orientationAreasM2,
        double totalAreaM2)
    {
        ArgumentNullException.ThrowIfNull(orientationAreasM2);
        if(orientationAreasM2.Count!=4) throw new ArgumentException("Exactly four orientation areas are required.");
        var total=N(totalAreaM2,nameof(totalAreaM2));
        double sum=0d;
        foreach(var raw in orientationAreasM2)
        {
            var a=N(raw,nameof(orientationAreasM2));
            if(a<=0)continue;
            var b=total-a;
            if(b>0)sum+=1/Math.Sqrt(1/(a*a)+1/(b*b));
        }
        return sum/4d;
    }

    public static double LeakageCoefficient(double measuredAirtightnessM3HPerM2,double referenceAreaM2,
        double referencePressurePa,double exponent)
        => N(measuredAirtightnessM3HPerM2,nameof(measuredAirtightnessM3HPerM2))*
           N(referenceAreaM2,nameof(referenceAreaM2))/Math.Pow(P(referencePressurePa,nameof(referencePressurePa)),P(exponent,nameof(exponent)));

    // EN 16798-7, pressure components for a natural/hybrid duct: these are only
    // individual physical operators; an independent network pressure-loss model is mandatory.
    public static double NaturalDuctTransferLossPa(double signedM3H,double coefficientM3HPerPaPowN,double exponent)
    {
        var q=V(signedM3H,nameof(signedM3H));
        var c=P(coefficientM3HPerPaPowN,nameof(coefficientM3HPerPaPowN));
        var n=P(exponent,nameof(exponent));
        return q==0?0:-Math.Sign(q)*Math.Pow(Math.Abs(q)/c,1/n);
    }

    public static double NaturalDuctCowlNoWindPa(double signedM3H,double lossFactor,double densityKgM3,double areaM2)
    {
        var q=V(signedM3H,nameof(signedM3H));
        return -0.5*Math.Sign(q)*N(lossFactor,nameof(lossFactor))*P(densityKgM3,nameof(densityKgM3))*
               Math.Pow(Math.Abs(q)/(3600*P(areaM2,nameof(areaM2))),2);
    }

    public static double NaturalDuctCowlWindPa(double signedM3H,double totalCowlFactor,double densityKgM3,double siteWindMS)
        => -0.5*Math.Sign(V(signedM3H,nameof(signedM3H)))*V(totalCowlFactor,nameof(totalCowlFactor))*
           P(densityKgM3,nameof(densityKgM3))*Math.Pow(N(siteWindMS,nameof(siteWindMS)),2);

    public static double NaturalDuctPressureResidualPa(double deviceLossPa,double networkLossPa,double cowlLossPa,
        double zoneReferencePressurePa,double stackHeightM,double outdoorDensityKgM3,double indoorDensityKgM3,
        double gravityMS2=9.81)
        => V(deviceLossPa,nameof(deviceLossPa))+V(networkLossPa,nameof(networkLossPa))+
           V(cowlLossPa,nameof(cowlLossPa))-(V(zoneReferencePressurePa,nameof(zoneReferencePressurePa))+
           N(stackHeightM,nameof(stackHeightM))*P(gravityMS2,nameof(gravityMS2))*
           (P(outdoorDensityKgM3,nameof(outdoorDensityKgM3))-P(indoorDensityKgM3,nameof(indoorDensityKgM3))));

    public static double CombustionM3H(double activeBinary,double applianceFactor,double fuelFlowLSKw,double firingPowerKw)
    {
        if(activeBinary!=0 && activeBinary!=1)throw new ArgumentOutOfRangeException(nameof(activeBinary));
        return 3.6*activeBinary*N(applianceFactor,nameof(applianceFactor))*
               N(fuelFlowLSKw,nameof(fuelFlowLSKw))*N(firingPowerKw,nameof(firingPowerKw));
    }

    public sealed record OperatingState(string StateId,double WindSpeedMS,double Weight,bool Occupied);
    /// <summary>Five caller-provided wind speeds, each with occupied and unoccupied monthly weights.</summary>
    public static IReadOnlyList<OperatingState> MonthlyStates(
        IReadOnlyList<double> fiveWindSpeedsMS,IReadOnlyList<double> occupiedWeights,
        IReadOnlyList<double> unoccupiedWeights,double weightTolerance)
    {
        ArgumentNullException.ThrowIfNull(fiveWindSpeedsMS);
        ArgumentNullException.ThrowIfNull(occupiedWeights);
        ArgumentNullException.ThrowIfNull(unoccupiedWeights);
        if(fiveWindSpeedsMS.Count!=5||occupiedWeights.Count!=5||unoccupiedWeights.Count!=5)
            throw new ArgumentException("EN 16798-7 monthly minimum: five wind states and two occupancy states.");
        P(weightTolerance,nameof(weightTolerance));
        var states=new List<OperatingState>(10);
        for(var i=0;i<5;i++)
        {
            var wind=N(fiveWindSpeedsMS[i],nameof(fiveWindSpeedsMS));
            states.Add(new($"occupied_wind_{i+1}",wind,N(occupiedWeights[i],nameof(occupiedWeights)),true));
        }
        for(var i=0;i<5;i++)
            states.Add(new($"unoccupied_wind_{i+1}",N(fiveWindSpeedsMS[i],nameof(fiveWindSpeedsMS)),
                N(unoccupiedWeights[i],nameof(unoccupiedWeights)),false));
        if(Math.Abs(states.Sum(s=>s.Weight)-1)>weightTolerance)
            throw new InvalidOperationException("HOLD: monthly operating-state weights do not sum to unity.");
        return new ReadOnlyCollection<OperatingState>(states);
    }
    public static double WeightedMonthlyAverage(IReadOnlyList<OperatingState> states,
        IReadOnlyDictionary<string,double> actualStateFlowsM3H,double weightTolerance)
    {
        ArgumentNullException.ThrowIfNull(states);ArgumentNullException.ThrowIfNull(actualStateFlowsM3H);
        P(weightTolerance,nameof(weightTolerance));
        if(states.Count==0||Math.Abs(states.Sum(x=>x.Weight)-1)>weightTolerance)
            throw new InvalidOperationException("HOLD: invalid normalized operating states.");
        double sum=0;
        foreach(var s in states)
        {
            if(!actualStateFlowsM3H.TryGetValue(s.StateId,out var q))
                throw new InvalidOperationException("HOLD: missing named monthly-state airflow " + s.StateId);
            sum+=s.Weight*V(q,nameof(actualStateFlowsM3H));
        }
        return sum;
    }
    // Eq. (4): pressure difference across a path.
    public static double PathPressureDifferencePa(double exteriorPa,double interiorPa)
        => V(exteriorPa,nameof(exteriorPa))-V(interiorPa,nameof(interiorPa));

    // Eq. (8): emission-loss correction; no zero denominator silently repaired.
    public static double VentilationEmissionLossKWh(double requiredKWh,double controlTemperatureDifferenceK,
        double zoneTemperatureC,double correctedOutdoorTemperatureC)
    {
        var den=V(zoneTemperatureC,nameof(zoneTemperatureC))-V(correctedOutdoorTemperatureC,nameof(correctedOutdoorTemperatureC));
        if(den==0)throw new ArgumentOutOfRangeException(nameof(zoneTemperatureC));
        return N(requiredKWh,nameof(requiredKWh))*V(controlTemperatureDifferenceK,nameof(controlTemperatureDifferenceK))/den;
    }

    // Eqs. (10)-(17), (21)-(22): operational sign conventions, zero means off.
    public static double BalancedSupplyM3H(double requiredM3H) => N(requiredM3H,nameof(requiredM3H));
    public static double BalancedExtractM3H(double requiredM3H) => -N(requiredM3H,nameof(requiredM3H));
    public static double ExtractOnlySupplyM3H() => 0d;
    public static double ExtractOnlyExtractM3H(double requiredM3H) => -N(requiredM3H,nameof(requiredM3H));
    public static double SupplyOnlySupplyM3H(double requiredM3H) => N(requiredM3H,nameof(requiredM3H));
    public static double SupplyOnlyExtractM3H() => 0d;
    public static double NaturalModeMechanicalSupplyM3H() => 0d;
    public static double NaturalModeMechanicalExtractM3H() => 0d;
    public static double BalancedLoadControlledExtractM3H(double supplyM3H) => -N(supplyM3H,nameof(supplyM3H));
    public static double NonbalancedLoadControlledExtractM3H() => 0d;

    // Eqs. (20)/(23): only a nonzero heating/cooling load requires a nonzero
    // signed temperature differential; preserve the signed denominator of the audited reference.
    private static double LoadFlow(double energyKWh,double densityKgM3,double specificHeatKWhKgK,
        double deltaTemperatureK,double intervalHours)
    {
        var energy=N(energyKWh,nameof(energyKWh));
        if(energy==0)return 0;
        var dt=V(deltaTemperatureK,nameof(deltaTemperatureK));
        if(dt==0)throw new ArgumentOutOfRangeException(nameof(deltaTemperatureK));
        return energy/(P(densityKgM3,nameof(densityKgM3))*P(specificHeatKWhKgK,nameof(specificHeatKWhKgK))*
                      dt*P(intervalHours,nameof(intervalHours)));
    }
    public static double LoadControlledSupplyM3H(double operationSignal,double heatingKWh,double coolingKWh,
        double densityKgM3,double specificHeatKWhKgK,double supplyTemperatureC,double zoneTemperatureK,
        double hours,double requiredSupplyM3H,double zeroCOffsetK)
    {
        if(operationSignal!=0&&operationSignal!=1)throw new ArgumentOutOfRangeException(nameof(operationSignal));
        var tz=P(zoneTemperatureK,nameof(zoneTemperatureK))-P(zeroCOffsetK,nameof(zeroCOffsetK));
        var ts=V(supplyTemperatureC,nameof(supplyTemperatureC));
        return operationSignal*Math.Max(N(requiredSupplyM3H,nameof(requiredSupplyM3H)),
            Math.Max(LoadFlow(heatingKWh,densityKgM3,specificHeatKWhKgK,ts-tz,hours),
                     LoadFlow(coolingKWh,densityKgM3,specificHeatKWhKgK,tz-ts,hours)));
    }
    public static double MaximumDesignSupplyM3H(double designHeatKWh,double designCoolKWh,
        double densityKgM3,double specificHeatKWhKgK,double supplyTemperatureC,double zoneTemperatureK,
        double hours,double designOutdoorM3H,double zeroCOffsetK)
    {
        var tz=P(zoneTemperatureK,nameof(zoneTemperatureK))-P(zeroCOffsetK,nameof(zeroCOffsetK));
        var ts=V(supplyTemperatureC,nameof(supplyTemperatureC));
        return Math.Max(N(designOutdoorM3H,nameof(designOutdoorM3H)),
            Math.Max(LoadFlow(designHeatKWh,densityKgM3,specificHeatKWhKgK,ts-tz,hours),
                     LoadFlow(designCoolKWh,densityKgM3,specificHeatKWhKgK,tz-ts,hours)));
    }

    // Eqs. (26)-(27).
    public static double AirTransferCoefficientM3HPerPaPowN(double dischargeCoefficient,double equivalentAreaCm2,
        double referenceDensityKgM3,double referencePressurePa,double exponent)
        => En16798Part7Method1Expanded.OpeningFlowCoefficient(dischargeCoefficient,equivalentAreaCm2,
            referenceDensityKgM3,referencePressurePa,exponent);
    public static double TotalCowlFactor(double cowlFactor,double roofCp,double heightCorrection)
        => V(cowlFactor,nameof(cowlFactor))+V(roofCp,nameof(roofCp))+V(heightCorrection,nameof(heightCorrection));

    // Eqs. (31)-(34): natural-duct in/out decomposition.
    public static double NaturalDuctInflowPositiveM3H(double signedM3H)
    {
        if(V(signedM3H,nameof(signedM3H))<0)throw new ArgumentOutOfRangeException(nameof(signedM3H));
        return signedM3H;
    }
    public static double NaturalDuctOutflowPositiveM3H(double signedM3H)
    {
        NaturalDuctInflowPositiveM3H(signedM3H);return 0;
    }
    public static double NaturalDuctInflowNegativeM3H(double signedM3H)
    {
        if(V(signedM3H,nameof(signedM3H))>=0)throw new ArgumentOutOfRangeException(nameof(signedM3H));
        return 0;
    }
    public static double NaturalDuctOutflowNegativeM3H(double signedM3H)
    {
        NaturalDuctInflowNegativeM3H(signedM3H);return signedM3H;
    }

    // Eqs. (36)-(39): appliance operation and combustion-path assignments.
    public static double CombustionOnFactor() => 1d;
    public static double CombustionOnInflowM3H() => 0d;
    public static double CombustionOnOutflowM3H(double combustionM3H) => -N(combustionM3H,nameof(combustionM3H));
    public static double CombustionOffFactor() => 0d;

    // Eqs. (41)-(43): simplified window method requires caller-supplied ventilation factor.
    public static double TotalWindowAreaM2(IEnumerable<double> areasM2)
    {
        ArgumentNullException.ThrowIfNull(areasM2);
        return areasM2.Sum(x=>N(x,nameof(areasM2)));
    }
    public static double SimplifiedWindowInflowM3H(double referenceDensity,double outdoorDensity,
        double ventilationFactor,double requiredOutdoorM3H)
        => P(referenceDensity,nameof(referenceDensity))/P(outdoorDensity,nameof(outdoorDensity))*
           N(ventilationFactor,nameof(ventilationFactor))*N(requiredOutdoorM3H,nameof(requiredOutdoorM3H));
    public static double SimplifiedWindowOutflowM3H(double referenceDensity,double indoorDensity,
        double ventilationFactor,double requiredOutdoorM3H)
        => -P(referenceDensity,nameof(referenceDensity))/P(indoorDensity,nameof(indoorDensity))*
           N(ventilationFactor,nameof(ventilationFactor))*N(requiredOutdoorM3H,nameof(requiredOutdoorM3H));

    // Eqs. (49)-(52): orientation grouping and cross-flow effective area.
    public static (double ReferenceAngleDeg,double LowerAngleDeg,double UpperAngleDeg)
        OrientationBin(int i,int j)
    {
        if(i<1||i>2||j<1||j>4)throw new ArgumentOutOfRangeException(nameof(i));
        var angle=(i-1)*45+(j-1)*90;
        return(angle,angle-45,angle+45);
    }
    public static double AccumulateWindowOrientationAreaM2(double previousM2,double lowerAzimuthDeg,
        double windowAzimuthDeg,double upperAzimuthDeg,double windowTiltDeg,double openedAreaM2)
        => N(previousM2,nameof(previousM2)) +
           (V(lowerAzimuthDeg,nameof(lowerAzimuthDeg))<=V(windowAzimuthDeg,nameof(windowAzimuthDeg)) &&
            windowAzimuthDeg<V(upperAzimuthDeg,nameof(upperAzimuthDeg)) &&
            V(windowTiltDeg,nameof(windowTiltDeg))>=60d ? N(openedAreaM2,nameof(openedAreaM2)) : 0d);
    public static double MinimumEquivalentWindowAreaM2(double candidate1M2,double candidate2M2)
        => Math.Min(N(candidate1M2,nameof(candidate1M2)),N(candidate2M2,nameof(candidate2M2)));

    // Eqs. (53)-(54): segment power law and coefficient, shared with Stage-A kernel.
    public static double WindowSegmentAirflowM3H(double fullCoefficient,int divisionCount,double pressureDifferencePa,double exponent)
    {
        if(divisionCount<1)throw new ArgumentOutOfRangeException(nameof(divisionCount));
        return En16798Part7NativeAirflowKernel.LeakageVolumeFlowM3PerHour(
            N(fullCoefficient,nameof(fullCoefficient))/(divisionCount+1d),V(pressureDifferencePa,nameof(pressureDifferencePa)),P(exponent,nameof(exponent)));
    }

    // Eqs. (56)-(57), (60)-(61), (63)-(64): mathematical single physical sign-split operator.
    public static double SumPositive(IEnumerable<double> signedFlowsM3H)
    {
        ArgumentNullException.ThrowIfNull(signedFlowsM3H);
        return signedFlowsM3H.Sum(x=>Math.Max(0,V(x,nameof(signedFlowsM3H))));
    }
    public static double SumNegative(IEnumerable<double> signedFlowsM3H)
    {
        ArgumentNullException.ThrowIfNull(signedFlowsM3H);
        return signedFlowsM3H.Sum(x=>Math.Min(0,V(x,nameof(signedFlowsM3H))));
    }

    // Eqs. (68)-(69): sign-preserving total flow from mass.
    public static double TotalIncomingM3H(double incomingMassKgH,double outdoorDensityKgM3)
        => N(incomingMassKgH,nameof(incomingMassKgH))/P(outdoorDensityKgM3,nameof(outdoorDensityKgM3));
    public static double TotalOutgoingM3H(double outgoingMassKgH,double zoneDensityKgM3)
        => V(outgoingMassKgH,nameof(outgoingMassKgH))/P(zoneDensityKgM3,nameof(zoneDensityKgM3));

    // Annex B informative formulas ONLY, never automatic national selections.
    public static double InformativeSingleLevelStackHeightM(double ductHeightM)
        => N(ductHeightM,nameof(ductHeightM))+2d;
    public static double InformativeMultilevelStackHeightM(double zoneHeightM)
        => N(zoneHeightM,nameof(zoneHeightM))+2d;
    public static double InformativeTotalOpeningCoefficient(IEnumerable<double> coefficients)
        => TotalWindowAreaM2(coefficients); // same summation, different input dimension.
    public static double InformativeFacadeLeakageAllocation(double zoneCoefficient,double facadeArea,double roofArea)
    {
        var total=N(facadeArea,nameof(facadeArea))+N(roofArea,nameof(roofArea));
        if(total<=0)throw new ArgumentOutOfRangeException(nameof(facadeArea));
        return N(zoneCoefficient,nameof(zoneCoefficient))*facadeArea/total;
    }
    public static double InformativeRoofLeakageAllocation(double zoneCoefficient,double facadeArea,double roofArea)
    {
        var total=N(facadeArea,nameof(facadeArea))+N(roofArea,nameof(roofArea));
        if(total<=0)throw new ArgumentOutOfRangeException(nameof(roofArea));
        return N(zoneCoefficient,nameof(zoneCoefficient))*roofArea/total;
    }
}
