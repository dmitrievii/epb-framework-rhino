namespace IVANCALC.Epb.Iso52010;

/// <summary>Literal EN ISO 52010-1:2017 Formulae (1) to (43). Angles are degrees unless stated otherwise.</summary>
public static class Iso52010Equations
{
    private const double Eps = 1e-12;
    private static double R(double deg) => deg * Iso52010Tables.Pi / 180d;
    private static double D(double rad) => rad * 180d / Iso52010Tables.Pi;
    private static double Sin(double deg) => Math.Sin(R(deg));
    private static double Cos(double deg) => Math.Cos(R(deg));
    private static double Tan(double deg) => Math.Tan(R(deg));
    private static double Asin(double x) => D(Math.Asin(Math.Clamp(x, -1d, 1d)));
    private static double Acos(double x) => D(Math.Acos(Math.Clamp(x, -1d, 1d)));

    public static double Wrap180(double angleDeg)
    {
        while (angleDeg > 180d) angleDeg -= 360d;
        while (angleDeg < -180d) angleDeg += 360d;
        return angleDeg;
    }

    // Formula (1)
    public static double SolarDeclinationDeg(double earthOrbitDeviationDeg) =>
        0.33281
        - 22.984 * Cos(earthOrbitDeviationDeg)
        - 0.3499 * Cos(2d * earthOrbitDeviationDeg)
        - 0.1398 * Cos(3d * earthOrbitDeviationDeg)
        + 3.7872 * Sin(earthOrbitDeviationDeg)
        + 0.03205 * Sin(2d * earthOrbitDeviationDeg)
        + 0.07187 * Sin(3d * earthOrbitDeviationDeg);

    // Formula (2)
    public static double EarthOrbitDeviationDeg(int dayOfYear)
    {
        ValidateDay(dayOfYear);
        return 360d / 365d * dayOfYear;
    }

    // Formulae (3) to (7)
    public static double EquationOfTimeMinutes(int dayOfYear)
    {
        ValidateDay(dayOfYear);
        var n = (double)dayOfYear;
        if (dayOfYear < 21) return 2.6 + 0.44 * n; // (3)
        if (dayOfYear < 136) return 5.2 + 9.0 * Math.Cos((n - 43.0) * 0.0357); // (4)
        if (dayOfYear < 241) return 1.4 - 5.0 * Math.Cos((n - 135.0) * 0.0449); // (5)
        if (dayOfYear < 336) return -6.3 - 10.0 * Math.Cos((n - 306.0) * 0.036); // (6)
        return 0.45 * (n - 359.0); // (7)
    }

    // Formula (8)
    public static double TimeShiftHours(double timeZoneHours, double longitudeDeg)
    {
        if (timeZoneHours < -12d || timeZoneHours > 12d) throw new ArgumentOutOfRangeException(nameof(timeZoneHours));
        if (longitudeDeg < -180d || longitudeDeg > 180d) throw new ArgumentOutOfRangeException(nameof(longitudeDeg));
        return timeZoneHours - longitudeDeg / 15d;
    }

    // Formula (9)
    public static double SolarTimeHours(double clockHour, double equationOfTimeMinutes, double timeShiftHours)
    {
        if (clockHour < 1d || clockHour > 24d) throw new ArgumentOutOfRangeException(nameof(clockHour));
        return clockHour - equationOfTimeMinutes / 60d - timeShiftHours;
    }

    // Formula (10)
    public static double SolarHourAngleDeg(double solarTimeHours) => Wrap180(180d / 12d * (12.5d - solarTimeHours));

    // Formula (11)
    public static double SolarAltitudeDeg(double declinationDeg, double latitudeDeg, double solarHourAngleDeg)
    {
        ValidateLatitude(latitudeDeg);
        var v = Sin(declinationDeg) * Sin(latitudeDeg) + Cos(declinationDeg) * Cos(latitudeDeg) * Cos(solarHourAngleDeg);
        var a = Asin(v);
        return a < 0.0001 ? 0d : a;
    }

    // Formula (12)
    public static double SolarZenithDeg(double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        return 90d - altitudeDeg;
    }

    // Formulae (13) to (15)
    public static (double SinAux1, double CosAux1, double Aux2Deg) SolarAzimuthAuxiliaries(
        double declinationDeg, double latitudeDeg, double solarHourAngleDeg, double altitudeDeg)
    {
        ValidateLatitude(latitudeDeg);
        ValidateAltitude(altitudeDeg);
        var denominator = Cos(altitudeDeg);
        if (Math.Abs(denominator) < Eps) throw new InvalidOperationException("Solar azimuth is undefined at zenith.");
        var sinAux1 = Cos(declinationDeg) * Sin(180d - solarHourAngleDeg) / denominator; // (13)
        var cosAux1 = (Cos(latitudeDeg) * Sin(declinationDeg) + Sin(latitudeDeg) * Cos(declinationDeg) * Cos(180d - solarHourAngleDeg)) / denominator; // (14)
        var aux2 = Asin(sinAux1); // (15)
        return (sinAux1, cosAux1, aux2);
    }

    // Formula (16)
    public static double SolarAzimuthDeg(double declinationDeg, double latitudeDeg, double solarHourAngleDeg, double altitudeDeg)
    {
        var aux = SolarAzimuthAuxiliaries(declinationDeg, latitudeDeg, solarHourAngleDeg, altitudeDeg);
        if (aux.SinAux1 >= 0d && aux.CosAux1 > 0d) return 180d - aux.Aux2Deg;
        if (aux.CosAux1 < 0d) return aux.Aux2Deg;
        return -(180d + aux.Aux2Deg);
    }

    // Formula (17)
    public static double IncidenceAngleDeg(double declinationDeg, double latitudeDeg, double tiltDeg, double orientationDeg, double solarHourAngleDeg)
    {
        ValidateLatitude(latitudeDeg);
        ValidateTilt(tiltDeg);
        ValidateOrientation(orientationDeg);
        var c =
            Sin(declinationDeg) * Sin(latitudeDeg) * Cos(tiltDeg)
            - Sin(declinationDeg) * Cos(latitudeDeg) * Sin(tiltDeg) * Cos(orientationDeg)
            + Cos(declinationDeg) * Cos(latitudeDeg) * Cos(tiltDeg) * Cos(solarHourAngleDeg)
            + Cos(declinationDeg) * Sin(latitudeDeg) * Sin(tiltDeg) * Cos(orientationDeg) * Cos(solarHourAngleDeg)
            + Cos(declinationDeg) * Sin(tiltDeg) * Sin(orientationDeg) * Sin(solarHourAngleDeg);
        return Acos(c);
    }

    // Formula (18)
    public static double SunSurfaceAzimuthDeg(double solarHourAngleDeg, double surfaceOrientationDeg)
    {
        ValidateOrientation(surfaceOrientationDeg);
        return Wrap180(solarHourAngleDeg - surfaceOrientationDeg);
    }

    // Formula (19)
    public static double SunSurfaceTiltDeg(double surfaceTiltDeg, double solarZenithDeg)
    {
        ValidateTilt(surfaceTiltDeg);
        if (solarZenithDeg < 0d || solarZenithDeg > 180d) throw new ArgumentOutOfRangeException(nameof(solarZenithDeg));
        return Wrap180(surfaceTiltDeg - solarZenithDeg);
    }

    // Formulae (20), (21)
    public static double AirMass(double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        if (altitudeDeg >= 10d) return 1d / Sin(altitudeDeg); // (20)
        return 1d / (Sin(altitudeDeg) + 0.15 * Math.Pow(altitudeDeg + 3.885, -1.253)); // (21)
    }

    // Clause 6.4.2 procedure (unnumbered): convert direct beam on a horizontal plane to direct normal irradiance.
    public static double DirectNormalFromHorizontalBeam(double directHorizontalWm2, double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        var s = Sin(altitudeDeg);
        if (Math.Abs(s) < Eps)
        {
            if (Math.Abs(directHorizontalWm2) < Eps) return 0d;
            throw new InvalidOperationException("Direct-normal conversion from horizontal beam is undefined at zero solar altitude.");
        }
        return directHorizontalWm2 / s;
    }

    // Formula (22)
    public static double DiffuseHorizontalFromGlobalAndBeam(double globalHorizontalWm2, double directNormalWm2, double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        // The algebraic result is deliberately not clipped: Clause 7 allows small negative diffuse values from inconsistent/noisy inputs.
        return globalHorizontalWm2 - directNormalWm2 * Sin(altitudeDeg);
    }

    // Formula (23)
    public static double DiffuseHorizontalMethod1(double clearnessIndex, double globalHorizontalWm2)
    {
        if (!double.IsFinite(clearnessIndex) || clearnessIndex < 0d) throw new ArgumentOutOfRangeException(nameof(clearnessIndex));
        double fraction;
        if (clearnessIndex <= 0.22)
            fraction = 1d - 0.09 * clearnessIndex;
        else if (clearnessIndex <= 0.80)
            fraction = 0.9511 - 0.1604 * clearnessIndex + 4.388 * Math.Pow(clearnessIndex, 2) - 16.638 * Math.Pow(clearnessIndex, 3) + 12.336 * Math.Pow(clearnessIndex, 4);
        else
            fraction = 0.165;
        return globalHorizontalWm2 * fraction;
    }

    // Formula (24). The source prose incorrectly points to Formula (20) for Iext; Formula (27) owns Iext.
    public static double ClearnessIndex(double globalHorizontalWm2, double extraterrestrialIrradianceWm2)
    {
        if (extraterrestrialIrradianceWm2 <= 0d) throw new ArgumentOutOfRangeException(nameof(extraterrestrialIrradianceWm2));
        return globalHorizontalWm2 / extraterrestrialIrradianceWm2;
    }

    // Formula (25)
    public static double DirectNormalFromGlobalAndDiffuse(double globalHorizontalWm2, double diffuseHorizontalWm2, double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        var s = Sin(altitudeDeg);
        if (Math.Abs(s) < Eps) throw new InvalidOperationException("Direct-normal reconstruction is undefined at zero solar altitude.");
        return (globalHorizontalWm2 - diffuseHorizontalWm2) / s;
    }

    // Formula (26)
    public static double DirectIrradiance(double directNormalWm2, double incidenceAngleDeg)
    {
        if (incidenceAngleDeg < 0d || incidenceAngleDeg > 180d) throw new ArgumentOutOfRangeException(nameof(incidenceAngleDeg));
        return Math.Max(0d, directNormalWm2 * Cos(incidenceAngleDeg));
    }

    // Formula (27). Gsol,c is the Table-9 solar constant despite the erroneous quantity description below the printed formula.
    public static double ExtraterrestrialIrradianceWm2(int dayOfYear, double solarConstantWm2 = Iso52010Tables.SolarConstantWm2)
    {
        ValidateDay(dayOfYear);
        if (solarConstantWm2 <= 0d) throw new ArgumentOutOfRangeException(nameof(solarConstantWm2));
        return solarConstantWm2 * (1d + 0.033 * Cos(360d / 365d * dayOfYear));
    }

    // Formula (28)
    public static double PerezA(double incidenceAngleDeg)
    {
        if (incidenceAngleDeg < 0d || incidenceAngleDeg > 180d) throw new ArgumentOutOfRangeException(nameof(incidenceAngleDeg));
        return Math.Max(0d, Cos(incidenceAngleDeg));
    }

    // Formula (29)
    public static double PerezB(double solarZenithDeg)
    {
        if (solarZenithDeg < 0d || solarZenithDeg > 90d) throw new ArgumentOutOfRangeException(nameof(solarZenithDeg));
        return Math.Max(Cos(85d), Cos(solarZenithDeg));
    }

    // Formula (30)
    public static double PerezEpsilon(double diffuseHorizontalWm2, double directNormalWm2, double altitudeDeg, double kRadNeg3 = Iso52010Tables.PerezClearnessKRadNeg3)
    {
        ValidateAltitude(altitudeDeg);
        if (!double.IsFinite(kRadNeg3) || kRadNeg3 <= 0d) throw new ArgumentOutOfRangeException(nameof(kRadNeg3));
        if (diffuseHorizontalWm2 == 0d) return 999d;
        var alphaRad = R(altitudeDeg);
        var term = kRadNeg3 * Math.Pow(alphaRad, 3);
        return (((diffuseHorizontalWm2 + directNormalWm2) / diffuseHorizontalWm2) + term) / (1d + term);
    }

    // Formula (31)
    public static double SkyBrightnessDelta(double airMass, double diffuseHorizontalWm2, double extraterrestrialWm2)
    {
        if (!double.IsFinite(airMass) || airMass < 0d) throw new ArgumentOutOfRangeException(nameof(airMass));
        if (!double.IsFinite(diffuseHorizontalWm2)) throw new ArgumentOutOfRangeException(nameof(diffuseHorizontalWm2));
        if (extraterrestrialWm2 <= 0d) throw new ArgumentOutOfRangeException(nameof(extraterrestrialWm2));
        return airMass * diffuseHorizontalWm2 / extraterrestrialWm2;
    }

    // Formula (32)
    public static double CircumsolarBrightnessF1(double f11, double f12, double f13, double delta, double solarZenithDeg)
    {
        if (!double.IsFinite(delta)) throw new ArgumentOutOfRangeException(nameof(delta));
        if (solarZenithDeg < 0d || solarZenithDeg > 90d) throw new ArgumentOutOfRangeException(nameof(solarZenithDeg));
        return Math.Max(0d, f11 + f12 * delta + f13 * R(solarZenithDeg));
    }

    // Formula (33)
    public static double HorizonBrightnessF2(double f21, double f22, double f23, double delta, double solarZenithDeg)
    {
        if (!double.IsFinite(delta)) throw new ArgumentOutOfRangeException(nameof(delta));
        if (solarZenithDeg < 0d || solarZenithDeg > 90d) throw new ArgumentOutOfRangeException(nameof(solarZenithDeg));
        return f21 + f22 * delta + f23 * R(solarZenithDeg);
    }

    // Formula (34)
    public static double DiffuseIrradiance(double diffuseHorizontalWm2, double f1, double f2, double a, double b, double surfaceTiltDeg)
    {
        if (!double.IsFinite(f1) || f1 < 0d) throw new ArgumentOutOfRangeException(nameof(f1));
        if (!double.IsFinite(a) || a < 0d) throw new ArgumentOutOfRangeException(nameof(a));
        ValidateTilt(surfaceTiltDeg);
        if (!double.IsFinite(b) || b <= 0d) throw new ArgumentOutOfRangeException(nameof(b));
        var term = (1d - f1) * ((1d + Cos(surfaceTiltDeg)) / 2d) + f1 * (a / b) + f2 * Sin(surfaceTiltDeg);
        return diffuseHorizontalWm2 * term;
    }

    // Formula (35)
    public static double GroundReflectedDiffuse(double diffuseHorizontalWm2, double directNormalWm2, double altitudeDeg, double groundReflectivity, double surfaceTiltDeg)
    {
        ValidateAltitude(altitudeDeg);
        ValidateTilt(surfaceTiltDeg);
        if (groundReflectivity < 0d || groundReflectivity > 1d) throw new ArgumentOutOfRangeException(nameof(groundReflectivity));
        var reconstructedGlobal = diffuseHorizontalWm2 + directNormalWm2 * Sin(altitudeDeg);
        return reconstructedGlobal * groundReflectivity * (1d - Cos(surfaceTiltDeg)) / 2d;
    }

    // Formula (36)
    public static double CircumsolarIrradiance(double diffuseHorizontalWm2, double f1, double a, double b)
    {
        if (!double.IsFinite(f1) || f1 < 0d) throw new ArgumentOutOfRangeException(nameof(f1));
        if (!double.IsFinite(a) || a < 0d) throw new ArgumentOutOfRangeException(nameof(a));
        if (!double.IsFinite(b) || b <= 0d) throw new ArgumentOutOfRangeException(nameof(b));
        return diffuseHorizontalWm2 * f1 * a / b;
    }

    // Formula (37)
    public static double TotalDirectIrradiance(double directIrradianceWm2, double circumsolarWm2) => directIrradianceWm2 + circumsolarWm2;

    // Formula (38)
    public static double TotalDiffuseIrradiance(double diffuseIrradianceWm2, double circumsolarWm2, double groundReflectedWm2) =>
        diffuseIrradianceWm2 - circumsolarWm2 + groundReflectedWm2;

    // Formula (39)
    public static double TotalHemisphericalIrradiance(double totalDirectWm2, double totalDiffuseWm2) => totalDirectWm2 + totalDiffuseWm2;

    // Formula (40)
    public static double ShadedTotalIrradiance(double directShadingFactor, double totalDirectWm2, double totalDiffuseWm2)
    {
        if (directShadingFactor < 0d || directShadingFactor > 1d) throw new ArgumentOutOfRangeException(nameof(directShadingFactor));
        return directShadingFactor * totalDirectWm2 + totalDiffuseWm2;
    }

    // Formula (41)
    public static double DirectShadingFactor(double surfaceHeightM, double obstacleShadowHeightM)
    {
        if (surfaceHeightM <= 0d) throw new ArgumentOutOfRangeException(nameof(surfaceHeightM));
        return Math.Max(0d, (surfaceHeightM - obstacleShadowHeightM) / surfaceHeightM);
    }

    // Formula (42)
    public static double ObstacleShadowHeightM(double obstacleHeightM, double surfaceBaseHeightM, double horizontalDistanceM, double altitudeDeg)
    {
        ValidateAltitude(altitudeDeg);
        return Math.Max(0d, obstacleHeightM - surfaceBaseHeightM - horizontalDistanceM * Tan(altitudeDeg));
    }

    // Formula (43)
    public static double GlobalIlluminanceLux(double luminousEfficacyLmW, double totalIrradianceWm2) => luminousEfficacyLmW * totalIrradianceWm2;


    private static void ValidateDay(int day) { if (day < 1 || day > 366) throw new ArgumentOutOfRangeException(nameof(day)); }
    private static void ValidateLatitude(double latitude) { if (latitude < -90d || latitude > 90d) throw new ArgumentOutOfRangeException(nameof(latitude)); }
    private static void ValidateAltitude(double altitude) { if (altitude < 0d || altitude > 90d) throw new ArgumentOutOfRangeException(nameof(altitude)); }
    private static void ValidateTilt(double tilt) { if (tilt < 0d || tilt > 180d) throw new ArgumentOutOfRangeException(nameof(tilt)); }
    private static void ValidateOrientation(double orientation) { if (orientation < -180d || orientation > 180d) throw new ArgumentOutOfRangeException(nameof(orientation)); }
}
