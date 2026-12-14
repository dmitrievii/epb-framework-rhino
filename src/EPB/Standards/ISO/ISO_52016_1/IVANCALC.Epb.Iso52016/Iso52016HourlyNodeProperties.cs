namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// Traceable Clause 6.5.7 node-property equations used by the managed hourly solver.
/// These are deliberately kept as named normative primitives rather than embedded magic numbers.
/// </summary>
public static class Iso52016HourlyNodeProperties
{
    /// <summary>ISO 52016-1 Eq. (43), opaque five-node inter-node conductances [pl1-pl2..pl4-pl5].</summary>
    public static IReadOnlyList<double> OpaqueNodeConductancesEq43(double thermalResistanceSquareMetreKelvinPerWatt)
    {
        Positive(thermalResistanceSquareMetreKelvinPerWatt, nameof(thermalResistanceSquareMetreKelvinPerWatt));
        var r = thermalResistanceSquareMetreKelvinPerWatt;
        return new[] { 6d / r, 3d / r, 3d / r, 6d / r };
    }

    /// <summary>ISO 52016-1 Eqs. (44)-(47), opaque five-node areal heat-capacity distribution.</summary>
    public static IReadOnlyList<double> OpaqueNodeHeatCapacitiesEq44To47(
        double arealHeatCapacityJoulesPerSquareMetreKelvin,
        Iso52016MassDistributionClass massDistributionClass)
    {
        NonNegative(arealHeatCapacityJoulesPerSquareMetreKelvin, nameof(arealHeatCapacityJoulesPerSquareMetreKelvin));
        var k = arealHeatCapacityJoulesPerSquareMetreKelvin;
        return massDistributionClass switch
        {
            Iso52016MassDistributionClass.I => new[] { 0d, 0d, 0d, 0d, k },
            Iso52016MassDistributionClass.E => new[] { k, 0d, 0d, 0d, 0d },
            Iso52016MassDistributionClass.IE => new[] { k / 2d, 0d, 0d, 0d, k / 2d },
            Iso52016MassDistributionClass.D => new[] { k / 8d, k / 4d, k / 4d, k / 4d, k / 8d },
            Iso52016MassDistributionClass.M => new[] { 0d, 0d, k, 0d, 0d },
            _ => throw new ArgumentOutOfRangeException(nameof(massDistributionClass)),
        };
    }

    /// <summary>ISO 52016-1 Eq. (48), strict ground five-node inter-node conductances.</summary>
    public static IReadOnlyList<double> GroundNodeConductancesEq48(
        double effectiveThermalResistanceSquareMetreKelvinPerWatt,
        double groundLayerThermalResistanceSquareMetreKelvinPerWatt)
    {
        Positive(effectiveThermalResistanceSquareMetreKelvinPerWatt, nameof(effectiveThermalResistanceSquareMetreKelvinPerWatt));
        Positive(groundLayerThermalResistanceSquareMetreKelvinPerWatt, nameof(groundLayerThermalResistanceSquareMetreKelvinPerWatt));
        var rc = effectiveThermalResistanceSquareMetreKelvinPerWatt;
        var rgr = groundLayerThermalResistanceSquareMetreKelvinPerWatt;
        return new[] { 2d / rgr, 1d / (rc / 4d + rgr / 2d), 2d / rc, 4d / rc };
    }

    /// <summary>ISO 52016-1 Eq. (49), combined external conductance of the virtual ground layer.</summary>
    public static double VirtualGroundCombinedConductanceEq49(double virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt)
    {
        Positive(virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt, nameof(virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt));
        return 1d / virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt;
    }

    /// <summary>
    /// ISO 52016-1 Eqs. (50a)-(50f). pl1 is the zero-capacity virtual-ground node, pl2 is the fixed
    /// ground layer and the construction capacity is distributed only over pl3..pl5.
    /// </summary>
    public static IReadOnlyList<double> GroundNodeHeatCapacitiesEq50(
        double arealHeatCapacityJoulesPerSquareMetreKelvin,
        double groundArealHeatCapacityJoulesPerSquareMetreKelvin,
        Iso52016MassDistributionClass massDistributionClass)
    {
        NonNegative(arealHeatCapacityJoulesPerSquareMetreKelvin, nameof(arealHeatCapacityJoulesPerSquareMetreKelvin));
        NonNegative(groundArealHeatCapacityJoulesPerSquareMetreKelvin, nameof(groundArealHeatCapacityJoulesPerSquareMetreKelvin));
        var k = arealHeatCapacityJoulesPerSquareMetreKelvin;
        var kg = groundArealHeatCapacityJoulesPerSquareMetreKelvin;
        return massDistributionClass switch
        {
            Iso52016MassDistributionClass.I => new[] { 0d, kg, 0d, 0d, k },
            Iso52016MassDistributionClass.E => new[] { 0d, kg, k, 0d, 0d },
            Iso52016MassDistributionClass.IE => new[] { 0d, kg, k / 2d, 0d, k / 2d },
            Iso52016MassDistributionClass.D => new[] { 0d, kg, k / 4d, k / 2d, k / 4d },
            Iso52016MassDistributionClass.M => new[] { 0d, kg, 0d, k, 0d },
            _ => throw new ArgumentOutOfRangeException(nameof(massDistributionClass)),
        };
    }

    /// <summary>ISO 52016-1 Eq. (51), transparent-element inter-node conductance.</summary>
    public static double TransparentNodeConductanceEq51(double componentThermalResistanceSquareMetreKelvinPerWatt)
    {
        Positive(componentThermalResistanceSquareMetreKelvinPerWatt, nameof(componentThermalResistanceSquareMetreKelvinPerWatt));
        return 1d / componentThermalResistanceSquareMetreKelvinPerWatt;
    }

    /// <summary>ISO 52016-1 Eq. (52), transparent-element nodes have zero heat capacity.</summary>
    public static IReadOnlyList<double> TransparentNodeHeatCapacitiesEq52() => new[] { 0d, 0d };

    private static void Positive(double value, string name)
    {
        if (!(value > 0d) || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Must be finite and > 0.");
    }

    private static void NonNegative(double value, string name)
    {
        if (value < 0d || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Must be finite and >= 0.");
    }
}
