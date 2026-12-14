namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>
/// ÖNORM B 8110-5:2025-10 Annex C semi-synthetic temperature materializer.
/// The resulting temperature series is intended only for temperature-frequency calculations,
/// not as a replacement weather year for dynamic building simulation.
/// </summary>
public static class B8110_5SemiSyntheticTemperatureCalculator
{
    public static IReadOnlyList<int> CalendarDaysPerMonth { get; } = Array.AsReadOnly(new[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 });

    public static B8110_5SemiSyntheticTemperatureYear Materialize(
        IReadOnlyList<double> monthlyMeanOutdoorTemperatureCelsius,
        IReadOnlyList<double> dailyAmplitudeKelvin,
        IReadOnlyList<double> monthlyAmplitudeKelvin)
    {
        return MaterializeCore(monthlyMeanOutdoorTemperatureCelsius, dailyAmplitudeKelvin, monthlyAmplitudeKelvin, false);
    }

    // B12V: independent discrete-mean anchor candidate. Not the printed day-15 route.
    internal static B8110_5SemiSyntheticTemperatureYear MaterializeMeanCenteredDiagnostic(
        IReadOnlyList<double> monthlyMeans, IReadOnlyList<double> dailyAmplitude, IReadOnlyList<double> monthlyAmplitude)
        => MaterializeCore(monthlyMeans, dailyAmplitude, monthlyAmplitude, true);

    private static double Anchor(int month, bool meanCentered) => meanCentered ? (CalendarDaysPerMonth[month] + 1.0) / 2.0 : 15.0;

    private static B8110_5SemiSyntheticTemperatureYear MaterializeCore(
        IReadOnlyList<double> monthlyMeanOutdoorTemperatureCelsius, IReadOnlyList<double> dailyAmplitudeKelvin, IReadOnlyList<double> monthlyAmplitudeKelvin, bool meanCentered)
    {
        ValidateTwelve(monthlyMeanOutdoorTemperatureCelsius, nameof(monthlyMeanOutdoorTemperatureCelsius));
        ValidateTwelve(dailyAmplitudeKelvin, nameof(dailyAmplitudeKelvin));
        ValidateTwelve(monthlyAmplitudeKelvin, nameof(monthlyAmplitudeKelvin));
        for (var i = 0; i < 12; i++)
        {
            EnsureFinite(monthlyMeanOutdoorTemperatureCelsius[i], nameof(monthlyMeanOutdoorTemperatureCelsius));
            EnsureFiniteNonNegative(dailyAmplitudeKelvin[i], nameof(dailyAmplitudeKelvin));
            EnsureFiniteNonNegative(monthlyAmplitudeKelvin[i], nameof(monthlyAmplitudeKelvin));
        }

        var slopes = SolveCyclicMonthlySlopesCore(monthlyMeanOutdoorTemperatureCelsius, meanCentered);
        var months = new B8110_5SemiSyntheticTemperatureMonth[12];
        for (var month = 0; month < 12; month++)
        {
            var days = CalendarDaysPerMonth[month];
            var firstDayBase = monthlyMeanOutdoorTemperatureCelsius[month] + (1.0 - Anchor(month, meanCentered)) * slopes[month];
            var modifiedMonthlyAmplitude =
                monthlyAmplitudeKelvin[month] - Math.Abs(monthlyMeanOutdoorTemperatureCelsius[month] - firstDayBase);
            var dailyMeans = new double[days];
            for (var day = 1; day <= days; day++)
                dailyMeans[day - 1] = meanCentered
                    ? monthlyMeanOutdoorTemperatureCelsius[month] + (day - Anchor(month, true)) * slopes[month] + modifiedMonthlyAmplitude * Math.Sin(day / (double)days * 2.0 * Math.PI)
                    : DailyMeanOutdoorTemperatureCelsius(monthlyMeanOutdoorTemperatureCelsius[month], slopes[month], modifiedMonthlyAmplitude, day, days);

            months[month] = new B8110_5SemiSyntheticTemperatureMonth(
                month + 1,
                days,
                monthlyMeanOutdoorTemperatureCelsius[month],
                slopes[month],
                firstDayBase,
                modifiedMonthlyAmplitude,
                dailyAmplitudeKelvin[month],
                dailyMeans);
        }

        return new B8110_5SemiSyntheticTemperatureYear(months);
    }

    /// <summary>
    /// Linear daily base Td,j described in Annex C before the monthly sine and daily cosine terms.
    /// The monthly line passes through the monthly mean at day 15.
    /// </summary>
    public static double LinearDailyBaseTemperatureCelsius(double monthlyMeanCelsius, double monthlySlopeKelvinPerDay, int dayOfMonth)
    {
        EnsureFinite(monthlyMeanCelsius, nameof(monthlyMeanCelsius));
        EnsureFinite(monthlySlopeKelvinPerDay, nameof(monthlySlopeKelvinPerDay));
        if (dayOfMonth < 1 || dayOfMonth > 31) throw new ArgumentOutOfRangeException(nameof(dayOfMonth));
        return monthlyMeanCelsius + (dayOfMonth - 15.0) * monthlySlopeKelvinPerDay;
    }

    /// <summary>24-hour mean of Annex C equation (C.1); the complete daily cosine sums to zero.</summary>
    public static double DailyMeanOutdoorTemperatureCelsius(
        double monthlyMeanCelsius,
        double monthlySlopeKelvinPerDay,
        double modifiedMonthlyAmplitudeKelvin,
        int dayOfMonth,
        int calendarDaysInMonth)
    {
        EnsureFinite(monthlyMeanCelsius, nameof(monthlyMeanCelsius));
        EnsureFinite(monthlySlopeKelvinPerDay, nameof(monthlySlopeKelvinPerDay));
        EnsureFinite(modifiedMonthlyAmplitudeKelvin, nameof(modifiedMonthlyAmplitudeKelvin));
        if (calendarDaysInMonth is < 28 or > 31) throw new ArgumentOutOfRangeException(nameof(calendarDaysInMonth));
        if (dayOfMonth < 1 || dayOfMonth > calendarDaysInMonth) throw new ArgumentOutOfRangeException(nameof(dayOfMonth));
        var td = LinearDailyBaseTemperatureCelsius(monthlyMeanCelsius, monthlySlopeKelvinPerDay, dayOfMonth);
        return td + modifiedMonthlyAmplitudeKelvin * Math.Sin(dayOfMonth / (double)calendarDaysInMonth * 2.0 * Math.PI);
    }

    /// <summary>Annex C equation (C.1) hourly mean temperature.</summary>
    public static double HourlyMeanOutdoorTemperatureCelsius(
        double dailyMeanBaseWithMonthlyWaveCelsius,
        double dailyAmplitudeKelvin,
        int hourOfDay)
    {
        EnsureFinite(dailyMeanBaseWithMonthlyWaveCelsius, nameof(dailyMeanBaseWithMonthlyWaveCelsius));
        EnsureFiniteNonNegative(dailyAmplitudeKelvin, nameof(dailyAmplitudeKelvin));
        if (hourOfDay is < 1 or > 24) throw new ArgumentOutOfRangeException(nameof(hourOfDay));
        return dailyMeanBaseWithMonthlyWaveCelsius - dailyAmplitudeKelvin * Math.Cos(hourOfDay / 24.0 * 2.0 * Math.PI);
    }

    /// <summary>
    /// Solves the cyclic mean-preserving Annex-C interpolation system:
    /// (MT_i - 15) k_i + 15 k_(i+1) = T_(i+1) - T_i, including December to January.
    /// </summary>
    public static double[] SolveCyclicMonthlySlopes(IReadOnlyList<double> monthlyMeanOutdoorTemperatureCelsius)
        => SolveCyclicMonthlySlopesCore(monthlyMeanOutdoorTemperatureCelsius, false);

    private static double[] SolveCyclicMonthlySlopesCore(IReadOnlyList<double> monthlyMeanOutdoorTemperatureCelsius, bool meanCentered)
    {
        ValidateTwelve(monthlyMeanOutdoorTemperatureCelsius, nameof(monthlyMeanOutdoorTemperatureCelsius));
        const int n = 12;
        var a = new double[n, n + 1];
        for (var i = 0; i < n; i++)
        {
            EnsureFinite(monthlyMeanOutdoorTemperatureCelsius[i], nameof(monthlyMeanOutdoorTemperatureCelsius));
            var next = (i + 1) % n;
            a[i, i] = CalendarDaysPerMonth[i] - Anchor(i, meanCentered);
            a[i, next] += Anchor(next, meanCentered);
            a[i, n] = monthlyMeanOutdoorTemperatureCelsius[next] - monthlyMeanOutdoorTemperatureCelsius[i];
        }

        // Small fixed 12x12 system: partial-pivot Gaussian elimination keeps the implementation
        // deterministic and independent of external numerical libraries.
        for (var col = 0; col < n; col++)
        {
            var pivot = col;
            var max = Math.Abs(a[pivot, col]);
            for (var row = col + 1; row < n; row++)
            {
                var candidate = Math.Abs(a[row, col]);
                if (candidate > max) { max = candidate; pivot = row; }
            }
            if (max < 1e-12) throw new InvalidOperationException("Annex-C cyclic monthly interpolation system is singular.");
            if (pivot != col)
            {
                for (var j = col; j <= n; j++)
                {
                    var temp = a[col, j];
                    a[col, j] = a[pivot, j];
                    a[pivot, j] = temp;
                }
            }
            var diagonal = a[col, col];
            for (var j = col; j <= n; j++) a[col, j] /= diagonal;
            for (var row = 0; row < n; row++)
            {
                if (row == col) continue;
                var factor = a[row, col];
                if (Math.Abs(factor) < 1e-18) continue;
                for (var j = col; j <= n; j++) a[row, j] -= factor * a[col, j];
            }
        }

        var result = new double[n];
        for (var i = 0; i < n; i++) result[i] = a[i, n];
        return result;
    }

    private static void ValidateTwelve(IReadOnlyList<double> values, string name)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != 12) throw new ArgumentException("Exactly 12 monthly values are required.", name);
    }

    private static void EnsureFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }

    private static void EnsureFiniteNonNegative(double value, string name)
    {
        EnsureFinite(value, name);
        if (value < 0.0) throw new ArgumentOutOfRangeException(name, value, "Value must be non-negative.");
    }
}

public sealed record B8110_5SemiSyntheticTemperatureMonth(
    int MonthNumber,
    int CalendarDays,
    double MonthlyMeanOutdoorTemperatureCelsius,
    double LinearSlopeKelvinPerDay,
    double FirstDayLinearBaseTemperatureCelsius,
    double ModifiedMonthlyAmplitudeKelvin,
    double DailyAmplitudeKelvin,
    IReadOnlyList<double> DailyMeanOutdoorTemperatureCelsius);

public sealed record B8110_5SemiSyntheticTemperatureYear(IReadOnlyList<B8110_5SemiSyntheticTemperatureMonth> Months)
{
    public bool IsComplete => Months.Count == 12 && Months.Sum(x => x.DailyMeanOutdoorTemperatureCelsius.Count) == 365;
}
