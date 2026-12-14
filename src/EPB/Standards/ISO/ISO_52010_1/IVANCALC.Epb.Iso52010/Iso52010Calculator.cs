using IVANCALC.Epb.Core.Climate;

namespace IVANCALC.Epb.Iso52010;

public static class Iso52010Calculator
{
    public static Iso52010ClimateResult Calculate(
        EpbClimateDataset climate,
        EpbSolarSurfaceOrientation surface,
        Iso52010ChoiceSet? choices = null,
        Iso52010DistantShadingGeometry? distantShading = null,
        double? localGroundReflectivity = null)
    {
        choices ??= Iso52010ChoiceSet.AnnexBDefault;
        var diagnostics = new List<string>();
        ValidateChoices(choices);
        ValidateClimate(climate);

        var tz = climate.Metadata?.TimeZoneHours ?? (climate.Samples.Count > 0 ? climate.Samples[0].Timestamp.Offset.TotalHours : 0d);
        var station = new Iso52010Station(climate.Id, climate.Metadata?.StationName, climate.LatitudeDeg, climate.LongitudeDeg, climate.ElevationM, tz, climate.Provenance);

        if (choices.ShadingMethod == Iso52010ShadingMethod.DetailedDirectAndDiffuseExternalIso52016)
            diagnostics.Add("Detailed direct+diffuse shading is an external ISO 52016-1 dependency; ISO 52010-1 6.4.5.3 is not duplicated here.");
        if (choices.IlluminanceMethod == Iso52010IlluminanceMethod.ExternalAlternative)
            diagnostics.Add("Alternative illuminance method requires an explicitly supplied external method; Method 1 is the only native ISO 52010-1 illuminance calculation.");
        if (choices.PerezConstantMode == Iso52010PerezConstantMode.DemoSpreadsheetCompatibility)
            diagnostics.Add($"{Iso52010Standard.SourceIssuePerezK}: validation compatibility mode uses K=1.104; normative Table 9 is K=1.014. Result is not normative production output.");

        var hourly = new List<Iso52010HourlyResult>(climate.Samples.Count);
        foreach (var sample in climate.Samples)
            hourly.Add(CalculateHour(station, climate.Metadata, sample, surface, choices, distantShading, localGroundReflectivity));

        var daily = hourly
            .GroupBy(x => x.SolarPosition.DayOfYear)
            .OrderBy(g => g.Key)
            .Select(g => new Iso52010DailyAggregate(
                g.Key,
                g.Count(),
                g.Sum(x => x.TotalHemisphericalIrradianceWm2) / 1000d,
                g.Sum(x => x.ShadedTotalIrradianceWm2) / 1000d,
                g.Average(x => x.DryBulbTemperatureC),
                g.Any(x => x.RelativeHumidityFraction.HasValue)
                    ? g.Where(x => x.RelativeHumidityFraction.HasValue).Average(x => x.RelativeHumidityFraction!.Value)
                    : null))
            .ToArray();

        var monthly = hourly
            .GroupBy(x => AggregationMonth(x.Timestamp, climate.Metadata?.TimestampMeaning))
            .OrderBy(g => g.Key)
            .Select(g => new Iso52010MonthlyAggregate(
                g.Key,
                g.Count(),
                g.Sum(x => x.TotalHemisphericalIrradianceWm2) / 1000d,
                g.Sum(x => x.ShadedTotalIrradianceWm2) / 1000d,
                g.Average(x => x.DryBulbTemperatureC),
                g.Any(x => x.RelativeHumidityFraction.HasValue)
                    ? g.Where(x => x.RelativeHumidityFraction.HasValue).Average(x => x.RelativeHumidityFraction!.Value)
                    : null))
            .ToArray();

        var warningCount = hourly.Sum(x => x.Warnings.Count);
        if (warningCount > 0) diagnostics.Add($"Clause 7 quality-control warnings: {warningCount} hourly warning(s).");

        // Beam-split Method 2 is only an external dependency when the source hour actually needs a split.
        // If DNI/DHI (or another sufficient pair) is already supplied, the selected split method is not invoked.
        var externalRequired = choices.ShadingMethod == Iso52010ShadingMethod.DetailedDirectAndDiffuseExternalIso52016
            || choices.IlluminanceMethod == Iso52010IlluminanceMethod.ExternalAlternative;
        var status = externalRequired ? Iso52010CalculationStatus.ExternalMethodRequired
            : warningCount > 0 || choices.PerezConstantMode != Iso52010PerezConstantMode.NormativeTable9
                ? Iso52010CalculationStatus.CalculatedWithWarnings
                : Iso52010CalculationStatus.Calculated;

        return new Iso52010ClimateResult(
            status,
            station,
            surface,
            hourly,
            daily,
            monthly,
            hourly.Sum(x => x.TotalHemisphericalIrradianceWm2) / 1000d,
            hourly.Sum(x => x.ShadedTotalIrradianceWm2) / 1000d,
            Iso52010Standard.Source("6.1-6.4.6", note: "Hourly M1-13 climate conversion; Formulae (1)-(43)."),
            diagnostics);
    }

    /// <summary>
    /// Numerically equivalent Annex-B, unshaded ISO 52010 monthly incident irradiation
    /// for multiple exact orientations on one immutable hourly climate. Prepares the
    /// orientation-independent solar/Perez sky terms once per climate hour. This is a
    /// computational reuse of the same Clause 6 equations, NOT angular binning or a
    /// second irradiation model. Returns one 12-month vector for each input orientation.
    /// </summary>
    /// <summary>
    /// Exact ISO 52010 Annex-B hourly irradiation for many distinct orientations.
    /// The solar position, irradiation split, Perez coefficients and ground reflectivity
    /// are resolved once per climate hour. Only surface-dependent transposition is repeated.
    /// No azimuth/tilt quantization, cache-time approximation or changed physics.
    /// Direct/diffuse vectors are materialized only for orientations requiring geometric
    /// beam masking, avoiding three full-year arrays for every ordinary surface.
    /// </summary>
    public static (
        double[][] Total,
        double[]?[] TotalDirect,
        double[]?[] TotalDiffuse,
        Iso52010SolarPosition[] SolarPosition) CalculateHourlySharedSky(
        EpbClimateDataset climate,
        IReadOnlyList<EpbSolarSurfaceOrientation> orientations,
        IReadOnlyList<bool> requireDirectDiffuse)
    {
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(orientations);
        ArgumentNullException.ThrowIfNull(requireDirectDiffuse);
        ValidateClimate(climate);
        if (orientations.Count != requireDirectDiffuse.Count)
            throw new ArgumentException("Hourly shared-sky orientation/split flags must have identical lengths.");
        var choices = Iso52010ChoiceSet.AnnexBDefault;
        ValidateChoices(choices);
        var n = climate.Samples.Count;
        var sun = new Iso52010SolarPosition[n];
        var sky = new (double Dni, double Dhi, double F1, double F2,
            double B, double Reflectivity)[n];
        var timezone = climate.Metadata?.TimeZoneHours ?? climate.Samples[0].Timestamp.Offset.TotalHours;
        var shift = Iso52010Equations.TimeShiftHours(timezone, climate.LongitudeDeg);
        var horizontal = EpbSolarSurfaceOrientation.FromNorthClockwise(0d, 0d);
        for (var i = 0; i < n; ++i)
        {
            var sample = climate.Samples[i];
            ValidateSample(sample);
            var day = sample.DayOfYear ?? sample.Timestamp.DayOfYear;
            var clock = sample.ClockHour ?? InferClockHour(sample.Timestamp,
                climate.Metadata?.TimestampMeaning, new List<string>());
            var rdc = Iso52010Equations.EarthOrbitDeviationDeg(day);
            var declination = Iso52010Equations.SolarDeclinationDeg(rdc);
            var eot = Iso52010Equations.EquationOfTimeMinutes(day);
            var solarTime = Iso52010Equations.SolarTimeHours(clock, eot, shift);
            var hourAngle = Iso52010Equations.SolarHourAngleDeg(solarTime);
            var altitude = Iso52010Equations.SolarAltitudeDeg(declination, climate.LatitudeDeg, hourAngle);
            var zenith = Iso52010Equations.SolarZenithDeg(altitude);
            double? azimuth;
            try { azimuth = Iso52010Equations.SolarAzimuthDeg(declination, climate.LatitudeDeg, hourAngle, altitude); }
            catch (InvalidOperationException) { azimuth = null; }
            var horizontalIncidence = Iso52010Equations.IncidenceAngleDeg(declination,
                climate.LatitudeDeg, horizontal.TiltFromHorizontalDeg,
                horizontal.AzimuthFromSouthEastPositiveDeg, hourAngle);
            var airMass = Iso52010Equations.AirMass(altitude);
            sun[i] = new Iso52010SolarPosition(day, clock, rdc, declination, eot,
                shift, solarTime, hourAngle, altitude, zenith, azimuth,
                horizontalIncidence,
                Iso52010Equations.SunSurfaceAzimuthDeg(hourAngle, horizontal.AzimuthFromSouthEastPositiveDeg),
                Iso52010Equations.SunSurfaceTiltDeg(horizontal.TiltFromHorizontalDeg, zenith), airMass);

            var extraterrestrial = Iso52010Equations.ExtraterrestrialIrradianceWm2(day);
            var irradiance = ResolveIrradiance(sample, altitude, extraterrestrial, choices);
            var epsilon = Iso52010Equations.PerezEpsilon(irradiance.DiffuseHorizontalWm2,
                irradiance.DirectNormalWm2, altitude, Iso52010Tables.PerezClearnessKRadNeg3);
            var coefficients = Iso52010Tables.PerezCoefficients(epsilon);
            var delta = Iso52010Equations.SkyBrightnessDelta(airMass,
                irradiance.DiffuseHorizontalWm2, extraterrestrial);
            var f1 = Iso52010Equations.CircumsolarBrightnessF1(coefficients.F11,
                coefficients.F12, coefficients.F13, delta, zenith);
            var f2 = Iso52010Equations.HorizonBrightnessF2(coefficients.F21,
                coefficients.F22, coefficients.F23, delta, zenith);
            sky[i] = (irradiance.DirectNormalWm2, irradiance.DiffuseHorizontalWm2,
                f1, f2, Iso52010Equations.PerezB(zenith),
                ResolveGroundReflectivity(sample, choices, null));
        }

        var all = new double[orientations.Count][];
        var beams = new double[]?[orientations.Count];
        var diffuseAll = new double[]?[orientations.Count];
        for (var j = 0; j < orientations.Count; ++j)
        {
            var surface = orientations[j];
            var totals = new double[n];
            var directParts = requireDirectDiffuse[j] ? new double[n] : null;
            var diffuseParts = requireDirectDiffuse[j] ? new double[n] : null;
            for (var i = 0; i < n; ++i)
            {
                var solar = sun[i];
                var hour = sky[i];
                var incidence = Iso52010Equations.IncidenceAngleDeg(solar.SolarDeclinationDeg,
                    climate.LatitudeDeg, surface.TiltFromHorizontalDeg,
                    surface.AzimuthFromSouthEastPositiveDeg, solar.SolarHourAngleDeg);
                var directInclined = Iso52010Equations.DirectIrradiance(hour.Dni, incidence);
                var a = Iso52010Equations.PerezA(incidence);
                var diffuseInclined = Iso52010Equations.DiffuseIrradiance(hour.Dhi,
                    hour.F1, hour.F2, a, hour.B, surface.TiltFromHorizontalDeg);
                var reflected = Iso52010Equations.GroundReflectedDiffuse(hour.Dhi,
                    hour.Dni, solar.SolarAltitudeDeg, hour.Reflectivity, surface.TiltFromHorizontalDeg);
                var circumsolar = Iso52010Equations.CircumsolarIrradiance(hour.Dhi, hour.F1, a, hour.B);
                var direct = Iso52010Equations.TotalDirectIrradiance(directInclined, circumsolar);
                var diffuse = Iso52010Equations.TotalDiffuseIrradiance(diffuseInclined, circumsolar, reflected);
                totals[i] = Iso52010Equations.TotalHemisphericalIrradiance(direct, diffuse);
                if (directParts is not null && diffuseParts is not null)
                {
                    directParts[i] = direct;
                    diffuseParts[i] = diffuse;
                }
            }
            all[j] = totals;
            beams[j] = directParts;
            diffuseAll[j] = diffuseParts;
        }
        return (all, beams, diffuseAll, sun);
    }

    public static double[][] CalculateMonthlySharedSky(
        EpbClimateDataset climate,
        IReadOnlyList<EpbSolarSurfaceOrientation> orientations,
        IReadOnlyList<int> monthBySample,
        IReadOnlyList<double> sampleDurationsHours)
    {
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(orientations);
        ArgumentNullException.ThrowIfNull(monthBySample);
        ArgumentNullException.ThrowIfNull(sampleDurationsHours);
        ValidateClimate(climate);
        var choices = Iso52010ChoiceSet.AnnexBDefault;
        ValidateChoices(choices);
        var count = climate.Samples.Count;
        if (monthBySample.Count != count || sampleDurationsHours.Count != count)
            throw new ArgumentException("ISO 52010 shared-sky time basis does not match climate samples.");

        // ValueTuple arrays do not introduce source-defined compiler closure types.
        var sky = new (double Declination, double HourAngle, double Altitude,
            double Zenith, double Dni, double Dhi, double F1, double F2,
            double B, double GroundReflectivity)[count];
        var timezone = climate.Metadata?.TimeZoneHours ?? climate.Samples[0].Timestamp.Offset.TotalHours;
        var shift = Iso52010Equations.TimeShiftHours(timezone, climate.LongitudeDeg);
        for (var i = 0; i < count; ++i)
        {
            var sample = climate.Samples[i];
            ValidateSample(sample);
            if (monthBySample[i] is < 1 or > 12 || !double.IsFinite(sampleDurationsHours[i])
                || sampleDurationsHours[i] <= 0d)
                throw new InvalidOperationException("ISO 52010 shared-sky month/duration evidence is invalid.");
            var day = sample.DayOfYear ?? sample.Timestamp.DayOfYear;
            var clockHour = sample.ClockHour ?? InferClockHour(sample.Timestamp,
                climate.Metadata?.TimestampMeaning, new List<string>());
            var rdc = Iso52010Equations.EarthOrbitDeviationDeg(day);
            var declination = Iso52010Equations.SolarDeclinationDeg(rdc);
            var equationOfTime = Iso52010Equations.EquationOfTimeMinutes(day);
            var solarTime = Iso52010Equations.SolarTimeHours(clockHour, equationOfTime, shift);
            var hourAngle = Iso52010Equations.SolarHourAngleDeg(solarTime);
            var altitude = Iso52010Equations.SolarAltitudeDeg(declination, climate.LatitudeDeg, hourAngle);
            var zenith = Iso52010Equations.SolarZenithDeg(altitude);
            var airMass = Iso52010Equations.AirMass(altitude);
            var extraterrestrial = Iso52010Equations.ExtraterrestrialIrradianceWm2(day);
            var radiation = ResolveIrradiance(sample, altitude, extraterrestrial, choices);
            var epsilon = Iso52010Equations.PerezEpsilon(radiation.DiffuseHorizontalWm2,
                radiation.DirectNormalWm2, altitude, Iso52010Tables.PerezClearnessKRadNeg3);
            var coefficients = Iso52010Tables.PerezCoefficients(epsilon);
            var delta = Iso52010Equations.SkyBrightnessDelta(airMass,
                radiation.DiffuseHorizontalWm2, extraterrestrial);
            var f1 = Iso52010Equations.CircumsolarBrightnessF1(coefficients.F11,
                coefficients.F12, coefficients.F13, delta, zenith);
            var f2 = Iso52010Equations.HorizonBrightnessF2(coefficients.F21,
                coefficients.F22, coefficients.F23, delta, zenith);
            var b = Iso52010Equations.PerezB(zenith);
            var rho = ResolveGroundReflectivity(sample, choices, null);
            sky[i] = (declination, hourAngle, altitude, zenith,
                radiation.DirectNormalWm2, radiation.DiffuseHorizontalWm2, f1, f2, b, rho);
        }

        var result = new double[orientations.Count][];
        for (var j = 0; j < orientations.Count; ++j)
        {
            var surface = orientations[j];
            var monthly = new double[12];
            for (var i = 0; i < count; ++i)
            {
                var hour = sky[i];
                var incidence = Iso52010Equations.IncidenceAngleDeg(hour.Declination,
                    climate.LatitudeDeg, surface.TiltFromHorizontalDeg,
                    surface.AzimuthFromSouthEastPositiveDeg, hour.HourAngle);
                var direct = Iso52010Equations.DirectIrradiance(hour.Dni, incidence);
                var a = Iso52010Equations.PerezA(incidence);
                var diffuse = Iso52010Equations.DiffuseIrradiance(hour.Dhi, hour.F1,
                    hour.F2, a, hour.B, surface.TiltFromHorizontalDeg);
                var reflected = Iso52010Equations.GroundReflectedDiffuse(hour.Dhi,
                    hour.Dni, hour.Altitude, hour.GroundReflectivity, surface.TiltFromHorizontalDeg);
                var circumsolar = Iso52010Equations.CircumsolarIrradiance(hour.Dhi,
                    hour.F1, a, hour.B);
                var totalDirect = Iso52010Equations.TotalDirectIrradiance(direct, circumsolar);
                var totalDiffuse = Iso52010Equations.TotalDiffuseIrradiance(diffuse,
                    circumsolar, reflected);
                var total = Iso52010Equations.TotalHemisphericalIrradiance(totalDirect, totalDiffuse);
                monthly[monthBySample[i] - 1] += Math.Max(0d, total) * sampleDurationsHours[i];
            }
            for (var m = 0; m < 12; ++m) monthly[m] /= 1000d;
            result[j] = monthly;
        }
        return result;
    }

    public static Iso52010HourlyResult CalculateHour(
        Iso52010Station station,
        EpbWeatherDatasetMetadata? metadata,
        EpbWeatherSample sample,
        EpbSolarSurfaceOrientation surface,
        Iso52010ChoiceSet choices,
        Iso52010DistantShadingGeometry? distantShading = null,
        double? localGroundReflectivity = null)
    {
        ValidateChoices(choices);
        ValidateSample(sample);
        var warnings = QualityControl(sample);
        var day = sample.DayOfYear ?? sample.Timestamp.DayOfYear;
        var clockHour = sample.ClockHour ?? InferClockHour(sample.Timestamp, metadata?.TimestampMeaning, warnings);

        var rdc = Iso52010Equations.EarthOrbitDeviationDeg(day);
        var declination = Iso52010Equations.SolarDeclinationDeg(rdc);
        var eqTime = Iso52010Equations.EquationOfTimeMinutes(day);
        var shift = Iso52010Equations.TimeShiftHours(station.TimeZoneHours, station.LongitudeDeg);
        var solarTime = Iso52010Equations.SolarTimeHours(clockHour, eqTime, shift);
        var hourAngle = Iso52010Equations.SolarHourAngleDeg(solarTime);
        var altitude = Iso52010Equations.SolarAltitudeDeg(declination, station.LatitudeDeg, hourAngle);
        var zenith = Iso52010Equations.SolarZenithDeg(altitude);
        double? azimuth;
        try { azimuth = Iso52010Equations.SolarAzimuthDeg(declination, station.LatitudeDeg, hourAngle, altitude); }
        catch (InvalidOperationException) { azimuth = null; warnings.Add("Solar azimuth undefined at zenith."); }
        var incidence = Iso52010Equations.IncidenceAngleDeg(declination, station.LatitudeDeg, surface.TiltFromHorizontalDeg, surface.AzimuthFromSouthEastPositiveDeg, hourAngle);
        var sunSurfaceAz = Iso52010Equations.SunSurfaceAzimuthDeg(hourAngle, surface.AzimuthFromSouthEastPositiveDeg);
        var sunSurfaceTilt = Iso52010Equations.SunSurfaceTiltDeg(surface.TiltFromHorizontalDeg, zenith);
        var mass = Iso52010Equations.AirMass(altitude);
        var extraterrestrial = Iso52010Equations.ExtraterrestrialIrradianceWm2(day);

        var resolved = ResolveIrradiance(sample, altitude, extraterrestrial, choices);
        var directInclined = Iso52010Equations.DirectIrradiance(resolved.DirectNormalWm2, incidence);
        var k = choices.PerezConstantMode == Iso52010PerezConstantMode.DemoSpreadsheetCompatibility
            ? Iso52010Tables.DemoSpreadsheetPerezKRadNeg3
            : Iso52010Tables.PerezClearnessKRadNeg3;
        var epsilon = Iso52010Equations.PerezEpsilon(resolved.DiffuseHorizontalWm2, resolved.DirectNormalWm2, altitude, k);
        var coeff = Iso52010Tables.PerezCoefficients(epsilon);
        var delta = Iso52010Equations.SkyBrightnessDelta(mass, resolved.DiffuseHorizontalWm2, extraterrestrial);
        var f1 = Iso52010Equations.CircumsolarBrightnessF1(coeff.F11, coeff.F12, coeff.F13, delta, zenith);
        var f2 = Iso52010Equations.HorizonBrightnessF2(coeff.F21, coeff.F22, coeff.F23, delta, zenith);
        var a = Iso52010Equations.PerezA(incidence);
        var b = Iso52010Equations.PerezB(zenith);
        var diffuseInclined = Iso52010Equations.DiffuseIrradiance(resolved.DiffuseHorizontalWm2, f1, f2, a, b, surface.TiltFromHorizontalDeg);
        var rho = ResolveGroundReflectivity(sample, choices, localGroundReflectivity);
        var groundReflected = Iso52010Equations.GroundReflectedDiffuse(resolved.DiffuseHorizontalWm2, resolved.DirectNormalWm2, altitude, rho, surface.TiltFromHorizontalDeg);
        var circumsolar = Iso52010Equations.CircumsolarIrradiance(resolved.DiffuseHorizontalWm2, f1, a, b);
        var totalDirect = Iso52010Equations.TotalDirectIrradiance(directInclined, circumsolar);
        var totalDiffuse = Iso52010Equations.TotalDiffuseIrradiance(diffuseInclined, circumsolar, groundReflected);
        var total = Iso52010Equations.TotalHemisphericalIrradiance(totalDirect, totalDiffuse);

        var directShading = 1d;
        if (choices.ShadingMethod == Iso52010ShadingMethod.SimplifiedDirectDistantObjects)
        {
            if (distantShading is null) throw new InvalidOperationException("Simplified distant shading requires explicit shading geometry.");
            ValidateDistantShading(distantShading, choices);
            if (azimuth.HasValue && altitude > 0d)
            {
                var obstacle = SelectObstacle(distantShading.Obstacles, azimuth.Value);
                if (obstacle is not null)
                {
                    var h = Iso52010Equations.ObstacleShadowHeightM(obstacle.ObstacleHeightM, distantShading.SurfaceBaseHeightM, obstacle.HorizontalDistanceM, altitude);
                    directShading = Iso52010Equations.DirectShadingFactor(distantShading.SurfaceHeightM, h);
                }
            }
        }
        else if (choices.ShadingMethod == Iso52010ShadingMethod.DetailedDirectAndDiffuseExternalIso52016)
        {
            warnings.Add("Detailed shading requested: unshaded ISO 52010 output retained; ISO 52016-1 external method is required for shaded direct+diffuse result.");
        }
        var shadedTotal = Iso52010Equations.ShadedTotalIrradiance(directShading, totalDirect, totalDiffuse);

        var illuminance = choices.IlluminanceMethod == Iso52010IlluminanceMethod.DefaultGlobalLuminousEfficacy
            ? Iso52010Equations.GlobalIlluminanceLux(Iso52010Tables.GlobalLuminousEfficacyLmW, total)
            : double.NaN;

        var position = new Iso52010SolarPosition(day, clockHour, rdc, declination, eqTime, shift, solarTime, hourAngle, altitude, zenith, azimuth, incidence, sunSurfaceAz, sunSurfaceTilt, mass);
        return new Iso52010HourlyResult(
            sample.Timestamp, position,
            resolved.DiffuseHorizontalWm2, resolved.DirectNormalWm2, resolved.Source,
            directInclined, diffuseInclined, circumsolar, groundReflected,
            totalDirect, totalDiffuse, total, shadedTotal, directShading, illuminance,
            epsilon, delta, coeff.Index, f1, f2,
            sample.DryBulbTemperatureC, sample.RelativeHumidityFraction, sample.MoistureMixingRatioKgKg,
            sample.WindSpeedMs, sample.WindDirectionDegFromNorth, sample.AtmosphericLongWaveIrradianceWm2,
            warnings);
    }

    public static Iso52010ResolvedIrradiance ResolveIrradiance(EpbWeatherSample sample, double altitudeDeg, double extraterrestrialWm2, Iso52010ChoiceSet choices)
    {
        var ghi = sample.GlobalHorizontalIrradianceWm2;
        var dni = sample.DirectNormalIrradianceWm2;
        var directHorizontal = sample.DirectHorizontalIrradianceWm2;
        var dhi = sample.DiffuseHorizontalIrradianceWm2;

        // Clause 6.4.2 prefers normal-incidence beam. If only beam on the horizontal plane is available, convert it first.
        if (!dni.HasValue && directHorizontal.HasValue)
            dni = Iso52010Equations.DirectNormalFromHorizontalBeam(directHorizontal.Value, altitudeDeg);

        if (dni.HasValue && dhi.HasValue)
            return new(dhi.Value, dni.Value, sample.DirectNormalIrradianceWm2.HasValue ? "provided-DNI+DHI" : "6.4.2:direct-horizontal→DNI + provided-DHI");
        if (dni.HasValue && ghi.HasValue)
            return new(Iso52010Equations.DiffuseHorizontalFromGlobalAndBeam(ghi.Value, dni.Value, altitudeDeg), dni.Value, "Formula22:GHI+DNI→DHI");
        if (dhi.HasValue && ghi.HasValue)
        {
            if (altitudeDeg <= 0d) return new(dhi.Value, 0d, "GHI+DHI at zero altitude→DNI=0");
            return new(dhi.Value, Iso52010Equations.DirectNormalFromGlobalAndDiffuse(ghi.Value, dhi.Value, altitudeDeg), "Formula25:GHI+DHI→DNI");
        }
        if (ghi.HasValue)
        {
            if (choices.BeamSplitMethod == Iso52010BeamSplitMethod.ExternalMethod2)
                throw new InvalidOperationException("Beam-split Method 2 is an explicit external method and no implementation was supplied.");
            if (altitudeDeg <= 0d) return new(ghi.Value, 0d, "GHI-only at zero altitude→all diffuse");
            var kt = Iso52010Equations.ClearnessIndex(ghi.Value, extraterrestrialWm2);
            var estimatedDhi = Iso52010Equations.DiffuseHorizontalMethod1(kt, ghi.Value);
            var estimatedDni = Iso52010Equations.DirectNormalFromGlobalAndDiffuse(ghi.Value, estimatedDhi, altitudeDeg);
            return new(estimatedDhi, estimatedDni, "Formulae23-25:GHI-only default split");
        }
        throw new InvalidOperationException("Hourly weather sample must provide DNI+DHI, GHI+DNI, GHI+DHI, or GHI for default split.");
    }

    private static double ResolveGroundReflectivity(EpbWeatherSample sample, Iso52010ChoiceSet choices, double? localGroundReflectivity)
    {
        var rho = choices.GroundReflectivityMode switch
        {
            Iso52010GroundReflectivityMode.Fixed => choices.FixedGroundReflectivity,
            Iso52010GroundReflectivityMode.WeatherDataset => sample.GroundSolarReflectivity ?? throw new InvalidOperationException("Ground reflectivity is configured from weather data but the hourly sample has no value."),
            Iso52010GroundReflectivityMode.LocalCondition => localGroundReflectivity ?? throw new InvalidOperationException("Local ground-reflectivity mode requires an explicit local value."),
            _ => throw new ArgumentOutOfRangeException(),
        };
        if (rho < 0d || rho > 1d) throw new ArgumentOutOfRangeException(nameof(rho), rho, "Ground solar reflectivity must be in 0..1.");
        return rho;
    }

    private static int AggregationMonth(DateTimeOffset timestamp, EpbWeatherTimestampMeaning? meaning)
    {
        // EPW hour 24 is represented by the following midnight. For interval-end semantics it belongs to the source day/month.
        return meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd
            ? timestamp.AddTicks(-1).Month
            : timestamp.Month;
    }

    private static double InferClockHour(DateTimeOffset timestamp, EpbWeatherTimestampMeaning? meaning, List<string> warnings)
    {
        warnings.Add("ClockHour was not explicit; inferred from timestamp. Supply ClockHour for audit-grade ISO 52010 interval semantics.");
        return meaning switch
        {
            EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd => timestamp.Hour == 0 ? 24d : timestamp.Hour,
            _ => timestamp.Hour + 1d,
        };
    }

    private static Iso52010DistantObstacleSegment? SelectObstacle(IReadOnlyList<Iso52010DistantObstacleSegment> obstacles, double solarAzimuthDeg)
    {
        foreach (var o in obstacles)
        {
            var inRange = o.AzimuthMinDeg <= o.AzimuthMaxDeg
                ? solarAzimuthDeg >= o.AzimuthMinDeg && solarAzimuthDeg <= o.AzimuthMaxDeg
                : solarAzimuthDeg >= o.AzimuthMinDeg || solarAzimuthDeg <= o.AzimuthMaxDeg;
            if (inRange) return o;
        }
        return null;
    }

    private static void ValidateClimate(EpbClimateDataset climate)
    {
        if (!double.IsFinite(climate.LatitudeDeg) || climate.LatitudeDeg < -90d || climate.LatitudeDeg > 90d) throw new ArgumentOutOfRangeException(nameof(climate.LatitudeDeg));
        if (!double.IsFinite(climate.LongitudeDeg) || climate.LongitudeDeg < -180d || climate.LongitudeDeg > 180d) throw new ArgumentOutOfRangeException(nameof(climate.LongitudeDeg));
        if (!double.IsFinite(climate.ElevationM)) throw new ArgumentOutOfRangeException(nameof(climate.ElevationM));
        if (climate.Samples.Count == 0) throw new InvalidOperationException("Climate dataset contains no hourly samples.");
    }

    private static void ValidateChoices(Iso52010ChoiceSet choices)
    {
        if (!double.IsFinite(choices.FixedGroundReflectivity) || choices.FixedGroundReflectivity < 0d || choices.FixedGroundReflectivity > 1d) throw new ArgumentOutOfRangeException(nameof(choices.FixedGroundReflectivity));
        if (choices.SkylineSegmentMaximum < 8 || choices.SkylineSegmentMaximum > 36) throw new ArgumentOutOfRangeException(nameof(choices.SkylineSegmentMaximum));
    }

    private static void ValidateDistantShading(Iso52010DistantShadingGeometry geometry, Iso52010ChoiceSet choices)
    {
        if (!double.IsFinite(geometry.SurfaceBaseHeightM) || geometry.SurfaceBaseHeightM < 0d)
            throw new ArgumentOutOfRangeException(nameof(geometry.SurfaceBaseHeightM), "Table 7 requires surface base height >= 0 m.");
        if (!double.IsFinite(geometry.SurfaceHeightM) || geometry.SurfaceHeightM <= 0d)
            throw new ArgumentOutOfRangeException(nameof(geometry.SurfaceHeightM), "Table 7 requires surface height > 0 m.");
        if (geometry.Obstacles is null) throw new ArgumentNullException(nameof(geometry.Obstacles));
        if (geometry.Obstacles.Count > choices.SkylineSegmentMaximum)
            throw new ArgumentOutOfRangeException(nameof(geometry.Obstacles), $"Annex-A skyline configuration allows at most {choices.SkylineSegmentMaximum} segments.");
        foreach (var obstacle in geometry.Obstacles)
        {
            if (!double.IsFinite(obstacle.AzimuthMinDeg) || obstacle.AzimuthMinDeg < -180d || obstacle.AzimuthMinDeg > 180d
                || !double.IsFinite(obstacle.AzimuthMaxDeg) || obstacle.AzimuthMaxDeg < -180d || obstacle.AzimuthMaxDeg > 180d)
                throw new ArgumentOutOfRangeException(nameof(geometry.Obstacles), "Table 7 obstacle azimuth limits must use the ISO -180..+180 degree convention.");
            if (!double.IsFinite(obstacle.ObstacleHeightM) || obstacle.ObstacleHeightM < 0d)
                throw new ArgumentOutOfRangeException(nameof(geometry.Obstacles), "Table 7 requires obstacle height >= 0 m.");
            if (!double.IsFinite(obstacle.HorizontalDistanceM) || obstacle.HorizontalDistanceM < 0d)
                throw new ArgumentOutOfRangeException(nameof(geometry.Obstacles), "Table 7 requires horizontal obstacle distance >= 0 m.");
        }
    }

    private static void ValidateSample(EpbWeatherSample sample)
    {
        if (!double.IsFinite(sample.DryBulbTemperatureC)) throw new ArgumentOutOfRangeException(nameof(sample.DryBulbTemperatureC));
        static void Finite(double? value, string name)
        {
            if (value.HasValue && !double.IsFinite(value.Value)) throw new ArgumentOutOfRangeException(name, value, "Hourly climatic quantity must be finite when supplied.");
        }
        Finite(sample.RelativeHumidityFraction, nameof(sample.RelativeHumidityFraction));
        Finite(sample.GlobalHorizontalIrradianceWm2, nameof(sample.GlobalHorizontalIrradianceWm2));
        Finite(sample.DirectNormalIrradianceWm2, nameof(sample.DirectNormalIrradianceWm2));
        Finite(sample.DirectHorizontalIrradianceWm2, nameof(sample.DirectHorizontalIrradianceWm2));
        Finite(sample.DiffuseHorizontalIrradianceWm2, nameof(sample.DiffuseHorizontalIrradianceWm2));
        Finite(sample.WindSpeedMs, nameof(sample.WindSpeedMs));
        Finite(sample.WindDirectionDegFromNorth, nameof(sample.WindDirectionDegFromNorth));
        Finite(sample.AtmosphericLongWaveIrradianceWm2, nameof(sample.AtmosphericLongWaveIrradianceWm2));
        Finite(sample.MoistureMixingRatioKgKg, nameof(sample.MoistureMixingRatioKgKg));
        Finite(sample.ClockHour, nameof(sample.ClockHour));
        Finite(sample.GroundSolarReflectivity, nameof(sample.GroundSolarReflectivity));
    }

    private static List<string> QualityControl(EpbWeatherSample sample)
    {
        var w = new List<string>();
        static void Check(List<string> list, double? value, double min, double max, string name)
        {
            if (value.HasValue && (value.Value < min || value.Value > max)) list.Add($"{name}={value.Value:g6} is outside the Clause-6 practical range {min:g6}..{max:g6}.");
        }
        Check(w, sample.GlobalHorizontalIrradianceWm2, 0d, 1300d, "GHI");
        Check(w, sample.DirectNormalIrradianceWm2, 0d, 1300d, "DNI");
        Check(w, sample.DirectHorizontalIrradianceWm2, 0d, 1300d, "DirectHorizontalBeam");
        Check(w, sample.DiffuseHorizontalIrradianceWm2, 0d, 1300d, "DHI");
        Check(w, sample.DryBulbTemperatureC, -50d, 50d, "DryBulbTemperature");
        Check(w, sample.RelativeHumidityFraction, 0d, 1d, "RelativeHumidityFraction");
        Check(w, sample.WindSpeedMs, 0d, 20d, "WindSpeed10m");
        Check(w, sample.WindDirectionDegFromNorth, 0d, 360d, "WindDirection");
        Check(w, sample.AtmosphericLongWaveIrradianceWm2, 0d, 500d, "AtmosphericLongWave");
        Check(w, sample.MoistureMixingRatioKgKg, 0d, 0.05d, "MoistureMixingRatio");
        return w;
    }
}
