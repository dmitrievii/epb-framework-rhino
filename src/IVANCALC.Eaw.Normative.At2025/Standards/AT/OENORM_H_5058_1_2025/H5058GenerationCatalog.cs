namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>Direct H 5058-1:2025-10 Tables 7-12 generation selectors.</summary>
public static class H5058GenerationCatalog
{
    public sealed record AnnualPartLoadFactors(double PartLoadFactor, double? HeatRejectionPartLoadFactor, string Source);

    public static double AbsorptionThermalRatio(
        H5058CoolingWaterTemperaturePair coolingWater,
        H5058ChilledWaterTemperaturePair chilledWater,
        H5058HeatingMediumInletTemperature heatingMedium) =>
        (coolingWater, chilledWater, heatingMedium) switch
        {
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C6_0, H5058HeatingMediumInletTemperature.C90) => 0.69,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C6_0, H5058HeatingMediumInletTemperature.C110) => 0.70,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C6_0, H5058HeatingMediumInletTemperature.C130) => 0.71,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C14_8, H5058HeatingMediumInletTemperature.C80) => 0.71,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C14_8, H5058HeatingMediumInletTemperature.C90) => 0.73,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C14_8, H5058HeatingMediumInletTemperature.C110) => 0.72,
            (H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C14_8, H5058HeatingMediumInletTemperature.C130) => 0.73,
            (H5058CoolingWaterTemperaturePair.C40_45, H5058ChilledWaterTemperaturePair.C6_0, H5058HeatingMediumInletTemperature.C130) => 0.70,
            _ => throw new ArgumentException("The selected H 5058-1:2025-10 Table 8 absorption-machine operating point is not permitted.")
        };

    public static AnnualPartLoadFactors WaterCooledPartLoad(
        H5058PartLoadControlKind control,
        bool rltSystem,
        bool heatRecoveryPresent,
        H5058CoolingWaterOperationKind operation)
    {
        var row = WaterRow(control);
        var mode = rltSystem ? (heatRecoveryPresent ? 2 : 1) : 0;
        var column = operation switch
        {
            H5058CoolingWaterOperationKind.ConstantEvaporative => 0,
            H5058CoolingWaterOperationKind.ConstantDry => 1,
            H5058CoolingWaterOperationKind.VariableEvaporative => 2,
            H5058CoolingWaterOperationKind.VariableDry => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), "Table 9 requires an explicit cooling-water operating mode.")
        };
        var value = WaterTable[(row, mode, column)];
        if (value is null)
            throw new ArgumentException("The selected H 5058-1:2025-10 Table 9 part-load combination is blank and therefore not permitted.");
        return new AnnualPartLoadFactors(value.Value.Plv, value.Value.Fr,
            $"ÖNORM H 5058-1:2025-10 Table 9; row={control}; mode={(rltSystem ? (heatRecoveryPresent ? "RLT+WRG" : "RLT-no-WRG") : "static")}; operation={operation}");
    }

    public static AnnualPartLoadFactors WaterCooledWeightedPartLoad(
        H5058PartLoadControlKind control,
        double annualStaticGeneratorUsefulCooling,
        double annualRltGeneratorUsefulCooling,
        bool rltHeatRecoveryPresent,
        H5058CoolingWaterOperationKind operation)
    {
        RequireNonNegative(annualStaticGeneratorUsefulCooling, nameof(annualStaticGeneratorUsefulCooling));
        RequireNonNegative(annualRltGeneratorUsefulCooling, nameof(annualRltGeneratorUsefulCooling));
        var total = annualStaticGeneratorUsefulCooling + annualRltGeneratorUsefulCooling;
        if (total <= 1e-12)
            return new AnnualPartLoadFactors(1.0, null, "ÖNORM H 5058-1:2025-10 Table 9; no annual generator-useful cooling");
        var staticFactors = annualStaticGeneratorUsefulCooling > 1e-12
            ? WaterCooledPartLoad(control, false, false, operation)
            : null;
        var rltFactors = annualRltGeneratorUsefulCooling > 1e-12
            ? WaterCooledPartLoad(control, true, rltHeatRecoveryPresent, operation)
            : null;
        var staticWeight = annualStaticGeneratorUsefulCooling / total;
        var rltWeight = annualRltGeneratorUsefulCooling / total;
        var plv = staticWeight * (staticFactors?.PartLoadFactor ?? 0.0) + rltWeight * (rltFactors?.PartLoadFactor ?? 0.0);
        double? fr = null;
        if ((staticFactors is null || staticFactors.HeatRejectionPartLoadFactor is not null) &&
            (rltFactors is null || rltFactors.HeatRejectionPartLoadFactor is not null))
            fr = staticWeight * (staticFactors?.HeatRejectionPartLoadFactor ?? 0.0) + rltWeight * (rltFactors?.HeatRejectionPartLoadFactor ?? 0.0);
        return new AnnualPartLoadFactors(plv, fr,
            $"ÖNORM H 5058-1:2025-10 Table 9 weighted by annual QC*,kon/QC*,RLT shares ({staticWeight:R}/{rltWeight:R})");
    }

    public static AnnualPartLoadFactors AirCooledPartLoad(
        H5058PartLoadControlKind control,
        bool rltSystem,
        bool heatRecoveryPresent,
        H5058BuildingUseKind buildingUse)
    {
        var row = AirRow(control);
        var mode = rltSystem ? (heatRecoveryPresent ? 2 : 1) : 0;
        if (!AirTable.TryGetValue((row, mode, buildingUse), out var plv))
            throw new ArgumentException("The selected H 5058-1:2025-10 Table 12 part-load combination is blank and therefore not permitted.");
        return new AnnualPartLoadFactors(plv, null,
            $"ÖNORM H 5058-1:2025-10 Table 12; row={control}; mode={(rltSystem ? (heatRecoveryPresent ? "RLT+WRG" : "RLT-no-WRG") : "static")}; use={buildingUse}");
    }

    public static AnnualPartLoadFactors AirCooledWeightedPartLoad(
        H5058PartLoadControlKind control,
        double annualStaticGeneratorUsefulCooling,
        double annualRltGeneratorUsefulCooling,
        bool rltHeatRecoveryPresent,
        H5058BuildingUseKind buildingUse)
    {
        RequireNonNegative(annualStaticGeneratorUsefulCooling, nameof(annualStaticGeneratorUsefulCooling));
        RequireNonNegative(annualRltGeneratorUsefulCooling, nameof(annualRltGeneratorUsefulCooling));
        var total = annualStaticGeneratorUsefulCooling + annualRltGeneratorUsefulCooling;
        if (total <= 1e-12)
            return new AnnualPartLoadFactors(1.0, null, "ÖNORM H 5058-1:2025-10 Table 12; no annual generator-useful cooling");
        var staticFactor = annualStaticGeneratorUsefulCooling > 1e-12
            ? AirCooledPartLoad(control, false, false, buildingUse).PartLoadFactor
            : 0.0;
        var rltFactor = annualRltGeneratorUsefulCooling > 1e-12
            ? AirCooledPartLoad(control, true, rltHeatRecoveryPresent, buildingUse).PartLoadFactor
            : 0.0;
        var staticWeight = annualStaticGeneratorUsefulCooling / total;
        var rltWeight = annualRltGeneratorUsefulCooling / total;
        return new AnnualPartLoadFactors(
            staticWeight * staticFactor + rltWeight * rltFactor,
            null,
            $"ÖNORM H 5058-1:2025-10 Table 12 weighted by annual QC*,kon/QC*,RLT shares ({staticWeight:R}/{rltWeight:R})");
    }

    private static int WaterRow(H5058PartLoadControlKind control) => control switch
    {
        H5058PartLoadControlKind.WaterCooledI => 0,
        H5058PartLoadControlKind.PistonScrollMultistageII => 1,
        H5058PartLoadControlKind.WaterCooledIII => 2,
        H5058PartLoadControlKind.WaterCooledIV => 3,
        H5058PartLoadControlKind.ScrewSlideSingleStageV => 4,
        H5058PartLoadControlKind.WaterCooledVI => 5,
        H5058PartLoadControlKind.LibrAbsorptionVII => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(control), "The selected control kind is not a Table 9 row.")
    };

    private static int AirRow(H5058PartLoadControlKind control) => control switch
    {
        H5058PartLoadControlKind.AirCooledA => 0,
        H5058PartLoadControlKind.AirCooledB => 1,
        H5058PartLoadControlKind.AirCooledC => 2,
        H5058PartLoadControlKind.OnOffSingleZoneD => 3,
        H5058PartLoadControlKind.AirCooledE => 4,
        H5058PartLoadControlKind.AirCooledF => 5,
        H5058PartLoadControlKind.AirCooledG => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(control), "The selected control kind is not a Table 12 row.")
    };

    private readonly record struct Pair(double Plv, double? Fr);

    // Key: (machine/control row 0-6, system mode 0=static,1=RLT no WRG,2=RLT with WRG, operating column 0-3).
    private static readonly IReadOnlyDictionary<(int Row, int Mode, int Column), Pair?> WaterTable = BuildWaterTable();

    private static IReadOnlyDictionary<(int, int, int), Pair?> BuildWaterTable()
    {
        var d = new Dictionary<(int, int, int), Pair?>();
        void Set(int row, int mode, params Pair?[] values)
        {
            if (values.Length != 4) throw new InvalidOperationException();
            for (var c = 0; c < 4; c++) d[(row, mode, c)] = values[c];
        }
        Set(0,0,new(.93,.12),new(.93,.09),null,null); Set(0,1,new(.94,.10),new(.94,.08),null,null); Set(0,2,new(.94,.10),new(.94,.08),null,null);
        Set(1,0,new(1.31,.12),new(1.26,.08),new(1.51,.31),new(1.74,.63)); Set(1,1,new(1.33,.09),new(1.27,.08),new(1.54,.23),new(1.75,.70)); Set(1,2,new(1.33,.10),new(1.27,.08),new(1.53,.25),new(1.74,.71));
        Set(2,0,new(.72,.13),new(.70,.09),new(.84,.33),new(.96,.65)); Set(2,1,new(.62,.10),new(.59,.08),new(.71,.25),new(.81,.72)); Set(2,2,new(.64,.11),new(.61,.08),new(.74,.27),new(.84,.73));
        Set(3,0,new(.49,.13),new(.49,.09),null,null); Set(3,1,new(.38,.10),new(.38,null),null,null); Set(3,2,new(.40,.11),new(.40,null),null,null);
        Set(4,0,new(.88,.12),new(.85,.09),new(1.14,.83),new(1.64,.94)); Set(4,1,new(.72,.09),new(.68,.08),new(.91,.93),new(1.28,.98)); Set(4,2,new(.75,.10),new(.71,.08),new(.95,.93),new(1.32,.99));
        Set(5,0,new(.91,.12),new(.87,.09),new(1.17,.83),new(1.25,.94)); Set(5,1,new(.76,.09),new(.72,.08),new(.97,.93),new(1.01,.98)); Set(5,2,new(.79,.10),new(.75,.08),new(1.00,.93),new(1.04,.99));
        Set(6,0,new(.98,.12),new(.99,.08),new(1.20,.31),new(1.33,.64)); Set(6,1,new(.85,.09),new(.81,.08),new(1.07,.23),new(1.10,.73)); Set(6,2,new(.87,.10),new(.83,.08),new(1.09,.26),new(1.12,.74));
        return d;
    }

    // Key: (control row A-G 0-6, system mode 0=static,1=RLT no WRG,2=RLT with WRG, building use).
    private static readonly IReadOnlyDictionary<(int Row, int Mode, H5058BuildingUseKind Use), double> AirTable = BuildAirTable();

    private static IReadOnlyDictionary<(int, int, H5058BuildingUseKind), double> BuildAirTable()
    {
        var d = new Dictionary<(int, int, H5058BuildingUseKind), double>();
        var uses = Enum.GetValues<H5058BuildingUseKind>();
        void Set(int row, int mode, params double[] values)
        {
            if (values.Length != uses.Length) throw new InvalidOperationException();
            for (var i = 0; i < uses.Length; i++) d[(row, mode, uses[i])] = values[i];
        }
        Set(0,0,1.41,1.43,1.44,1.46,1.46,1.46,1.43,1.46,1.40);
        Set(0,1,1.47,1.48,1.49,1.49,1.49,1.49,1.49,1.48,1.49);
        Set(0,2,1.46,1.47,1.48,1.48,1.48,1.48,1.47,1.48,1.48);
        Set(1,0,1.55,1.58,1.58,1.60,1.60,1.60,1.58,1.60,1.55);
        Set(1,1,1.61,1.61,1.61,1.61,1.61,1.61,1.61,1.61,1.61);
        Set(1,2,1.60,1.60,1.59,1.60,1.60,1.60,1.60,1.60,1.60);
        Set(2,0,1.10,1.06,1.05,1.04,1.04,1.04,1.06,1.04,1.11);
        Set(2,1,1.02,1.01,1.01,1.00,1.00,1.00,1.00,1.01,1.00);
        Set(2,2,1.03,1.01,1.02,1.00,1.00,1.00,1.00,1.01,1.00);
        Set(3,0,1.29,1.31,1.31,1.32,1.32,1.32,1.31,1.32,1.29);
        Set(4,0,.79,.76,.76,.74,.74,.74,.76,.74,.79);
        Set(5,0,1.48,1.49,1.49,1.51,1.51,1.51,1.49,1.51,1.48);
        Set(6,0,1.24,1.15,1.11,1.07,1.07,1.07,1.15,1.07,1.27);
        Set(6,1,1.03,.98,.99,.95,.95,.95,.95,.98,.95);
        Set(6,2,1.07,1.01,1.03,.97,.97,.97,.97,1.01,.97);
        return d;
    }

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name);
    }
}
