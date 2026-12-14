namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>
/// Source-traceable H 5057-1:2025-10 defaults and characteristic-value data.
/// This production catalog contains only normative input/default data; H 5057-2 output vectors are kept under validation/.
/// </summary>
public static class H5057NormativeDefaults
{
    public const double DefaultVvsSupplyPressurePascal = 1200.0;
    public const double DefaultVvsExtractPressurePascal = 800.0;
    public const double DefaultVvsConstantPressureFraction = 0.40;
    public const double DefaultFanTotalEfficiency = 0.70;
    public const double HumidityToleranceLowerGramsPerKilogram = 6.5;
    public const double HumidityToleranceUpperGramsPerKilogram = 11.5;
    public const double HumidityWithoutToleranceGramsPerKilogram = 9.0;

    // H 5057-1 Table 3: specific monthly energy characteristics for air renewal [Wh/(m3/h)].
    // schedule index: 0=24 h/d, 1=12 h/d (06-18), 2=7 h/d (15-22).
    private static readonly double[,] AirRenewalHeating =
    {
        {6040,2760,1480}, {4410,1900,1020}, {3700,1500,750}, {2960,1160,600},
        {1540,490,270}, {930,250,120}, {700,160,80}, {970,270,150},
        {1780,600,350}, {2750,1130,630}, {4230,1930,1090}, {5500,2580,1420}
    };
    private static readonly double[,] AirRenewalCooling =
    {
        {0,0,0}, {0,0,0}, {0,0,0}, {0,0,0}, {0,0,0}, {100,80,40},
        {190,150,90}, {160,130,80}, {0,0,0}, {0,0,0}, {0,0,0}, {0,0,0}
    };

    public static double AirRenewalHeatingWhPerCubicMetrePerHour(int monthZeroBased, H5057DailySchedule schedule) =>
        AirRenewalHeating[CheckMonth(monthZeroBased), (int)schedule];
    public static double AirRenewalCoolingWhPerCubicMetrePerHour(int monthZeroBased, H5057DailySchedule schedule) =>
        AirRenewalCooling[CheckMonth(monthZeroBased), (int)schedule];

    public static H5057DailySchedule ResolveNearestDailySchedule(double hoursPerDay) =>
        Math.Abs(hoursPerDay - 24.0) <= Math.Abs(hoursPerDay - 12.0) && Math.Abs(hoursPerDay - 24.0) <= Math.Abs(hoursPerDay - 7.0)
            ? H5057DailySchedule.Hours24
            : Math.Abs(hoursPerDay - 12.0) <= Math.Abs(hoursPerDay - 7.0)
                ? H5057DailySchedule.Hours12
                : H5057DailySchedule.Hours7;

    /// <summary>H 5057-1 Table 2 unfavorable range end, W/(m3/s).</summary>
    public static double? DefaultSpecificFanPower(H5057SfpUsageClass usageClass, bool fullClimateSupply, bool extract)
    {
        if (extract)
            return usageClass switch
            {
                H5057SfpUsageClass.RoomSingleUnit => 500.0,
                H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily => 750.0,
                H5057SfpUsageClass.CentralMultiFamily => 1250.0,
                H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres => 3000.0,
                H5057SfpUsageClass.NonResidentialAbove15000SquareMetres => 4500.0,
                _ => null,
            };
        return usageClass switch
        {
            H5057SfpUsageClass.RoomSingleUnit => 500.0,
            H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily => 750.0,
            H5057SfpUsageClass.CentralMultiFamily => fullClimateSupply ? 2000.0 : 1250.0,
            H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres => fullClimateSupply ? 4500.0 : 3000.0,
            // Table 2 states >4500 for a full-climate supply in this class; without an upper limit there is no
            // deterministic conservative numeric default. Return null and force a project/planner value.
            H5057SfpUsageClass.NonResidentialAbove15000SquareMetres => fullClimateSupply ? null : 4500.0,
            _ => null,
        };
    }

    /// <summary>H 5057-1 process-characteristic variant identity (Table 4).</summary>
    public static int ResolveProcessVariant(
        H5057HumidityRequirement humidity,
        H5057HumidifierKind humidifier,
        H5057HeatRecoveryKind recovery,
        double heatRecoveryFraction)
    {
        var supportIndex = RecoverySupportIndex(recovery, heatRecoveryFraction);
        if (humidity == H5057HumidityRequirement.None)
        {
            if (humidifier != H5057HumidifierKind.None || recovery == H5057HeatRecoveryKind.HeatAndMoisture)
                throw new ArgumentException("No-humidity H 5057 variant cannot use a humidifier or moisture recovery.");
            return 1 + supportIndex; // 1..5: no recovery, 45/60/75/90 % heat recovery
        }
        if (humidifier == H5057HumidifierKind.None)
            throw new ArgumentException("A humidity requirement requires an H 5057 humidifier type.");
        var groupStart = (humidity, humidifier) switch
        {
            (H5057HumidityRequirement.WithTolerance, H5057HumidifierKind.Evaporative) => 6,
            (H5057HumidityRequirement.WithoutTolerance, H5057HumidifierKind.Evaporative) => 15,
            (H5057HumidityRequirement.WithTolerance, H5057HumidifierKind.Steam) => 24,
            (H5057HumidityRequirement.WithoutTolerance, H5057HumidifierKind.Steam) => 33,
            _ => throw new ArgumentOutOfRangeException(nameof(humidifier)),
        };
        if (recovery == H5057HeatRecoveryKind.None) return groupStart;
        if (recovery == H5057HeatRecoveryKind.Heat) return groupStart + supportIndex; // +1..+4
        return groupStart + 4 + supportIndex; // heat+moisture: +5..+8
    }

    public static bool IsCatalogMoistureRecoveryCompatible(H5057RltDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.HeatRecoveryKind != H5057HeatRecoveryKind.HeatAndMoisture) return true;
        return definition.HeatRecoveryFraction is { } heat && definition.MoistureRecoveryFraction is { } moisture &&
            double.IsFinite(heat) && double.IsFinite(moisture) && heat >= 0 && heat <= 1 &&
            moisture >= 0 && moisture <= 1 && Math.Abs(heat - moisture) <= 1e-9;
    }

    private static int RecoverySupportIndex(H5057HeatRecoveryKind recovery, double phi)
    {
        if (recovery == H5057HeatRecoveryKind.None) return 0;
        var supports = new[] {0.45, 0.60, 0.75, 0.90};
        for (var i = 0; i < supports.Length; i++)
            if (Math.Abs(phi - supports[i]) <= 1e-9) return i + 1;
        throw new ArgumentOutOfRangeException(nameof(phi), "Table-4 identity requires one of the 45/60/75/90 % support points. Interpolation is performed separately for real recovery fractions.");
    }

    /// <summary>
    /// H 5057-1 Table 6, annual process-conditioning characteristic values for all 41 Table-4 variants.
    /// Index is the one-based H 5057 variant number. Values are Wh/(m3/h), gradients Wh/(K*m3/h).
    /// </summary>
    public static H5057CharacteristicValues AnnualProcessCharacteristic(int variantNumber)
    {
        if (variantNumber is < 1 or > 41) throw new ArgumentOutOfRangeException(nameof(variantNumber));
        var i = variantNumber - 1;
        return new H5057CharacteristicValues(
            QH20[i], GH10[i], GH14[i], GH28[i], GH35[i], GH42[i], GH50[i],
            QSt[i], QC20[i], GC10[i], GC14[i], GC28[i]);
    }

    // Exact Table-6 annual rows, variants 1..41.
    private static readonly double[] QH20 = {14144,7303,5232,3199,1204,19913,12959,10858,8795,6770,10507,7615,4774,1983,25314,18588,16542,14539,12583,13442,9725,6071,2479,14077,7232,5211,3228,1280,7468,5366,3314,1310,13315,7081,5103,3161,1253,7400,5301,3264,1286};
    private static readonly double[] GH10 = {863,655,515,320,120,864,780,734,676,595,756,666,474,198,840,838,842,838,825,812,758,593,248,841,649,224,323,128,671,529,331,131,776,636,503,316,125,665,522,326,129};
    private static readonly double[] GH14 = {949,800,707,523,201,956,881,831,769,692,872,805,679,330,876,890,892,891,885,877,855,768,413,931,799,706,527,213,827,728,542,218,836,783,691,516,209,819,719,534,214};
    private static readonly double[] GH28 = {1144,1160,1172,1184,1197,1082,1135,1155,1175,1195,1140,1161,1183,1204,1049,1066,1076,1086,1095,1098,1126,1156,1185,1057,1112,1131,1151,1170,1156,1175,1195,1215,914,1089,1108,1127,1146,1145,1161,1176,1192};
    private static readonly double[] GH35 = {1156,1170,1179,1188,1196,1115,1145,1156,1167,1178,1147,1159,1171,1182,1081,1094,1101,1108,1115,1117,1133,1149,1165,1086,1117,1123,1138,1149,1161,1171,1182,1193,921,1093,1104,1114,1125,1150,1157,1164,1171};
    private static readonly double[] GH42 = {1145,1154,1160,1166,1172,1112,1133,1140,1148,1155,1134,1142,1150,1158,1083,1093,1098,1103,1107,1109,1120,1131,1141,1083,1103,1076,1118,1126,1147,1154,1161,1169,910,1080,1088,1095,1102,1137,1140,1144,1147};
    private static readonly double[] GH50 = {1124,1131,1136,1140,1144,1097,1112,1117,1123,1128,1113,1119,1124,1130,1071,1079,1082,1086,1089,1090,1098,1106,1114,1067,1083,1026,1093,1099,1126,1131,1136,1141,893,1060,1065,1071,1076,1115,1117,1119,1120};
    private static readonly double[] QSt = {0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,5309,5309,5309,5309,5309,2909,2115,1322,529,11896,11896,11896,11896,11896,6153,4473,2794,1117};
    private static readonly double[] QC20 = {1023,1023,1023,1023,1023,1415,1415,1415,1415,1415,1415,1415,1415,1415,6422,6422,6422,6422,6422,6422,6422,6422,6422,1415,1415,1415,1415,1415,1415,1415,1415,1415,6422,6422,6422,6422,6422,6422,6422,6422,6422};
    private static readonly double[] GC10 = BuildBlocks(523,5,489,9,108,9,489,9,108,9);
    private static readonly double[] GC14 = BuildBlocks(410,5,393,9,179,9,393,9,179,9);
    private static readonly double[] GC28 = BuildBlocks(123,5,153,9,471,9,153,9,471,9);

    // Annex A: monthly night-ventilation days for residential buildings; total 55 days.
    public static readonly int[] AnnexANightVentilationDays = {0,0,0,0,0,10,25,20,0,0,0,0};
    public const double AnnexAHygienicAirChangePerHour = 0.40;
    public const double AnnexANightAirChangePerHour = 1.50;
    public const double AnnexANightHoursPerDay = 8.0;

    private static double[] BuildBlocks(params double[] valueCountPairs)
    {
        var list = new List<double>(41);
        for (var i = 0; i < valueCountPairs.Length; i += 2)
        {
            var value = valueCountPairs[i]; var count = checked((int)valueCountPairs[i + 1]);
            for (var j = 0; j < count; j++) list.Add(value);
        }
        return list.ToArray();
    }

    private static int CheckMonth(int month)
    {
        if (month is < 0 or > 11) throw new ArgumentOutOfRangeException(nameof(month));
        return month;
    }
}
