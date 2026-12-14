namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Canonical H 5056-1 Table 10 / Table 27 pipe-insulation domain. The two tables carry the
/// same heat-emission rows; keeping them in one catalog prevents DHW/heating semantic drift.
/// </summary>
public static class H5056PipeInsulationCatalog
{
    public static double PipeHeatEmissionWattsPerMetreKelvin(
        H5056PipeInsulationRatio insulation,
        double outsideDiameterMillimetres)
    {
        if (!double.IsFinite(outsideDiameterMillimetres) || outsideDiameterMillimetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(outsideDiameterMillimetres));

        return insulation switch
        {
            H5056PipeInsulationRatio.DoubleDiameter => 0.17,
            H5056PipeInsulationRatio.ThreeThirds => 0.20, // equal pipe diameter, from 2025
            H5056PipeInsulationRatio.OneHalf => 0.30,     // from 2025
            H5056PipeInsulationRatio.UnderPlaster => 0.30,
            H5056PipeInsulationRatio.OneAndHalfDiameterPre2025 => 0.20,
            H5056PipeInsulationRatio.EqualDiameterPre2025 => 0.24,
            H5056PipeInsulationRatio.TwoThirds => 0.30,
            H5056PipeInsulationRatio.OneThird => 0.45,
            H5056PipeInsulationRatio.None => 24.9e-3 * outsideDiameterMillimetres + 3.44e-1,
            _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
        };
    }

    /// <summary>
    /// Tables 11/28 equivalent-length factors are tabulated by thickness bands rather than by
    /// every Table 10/27 historical row. This maps each heat-emission row to its physical band.
    /// </summary>
    public static H5056PipeInsulationRatio EquivalentLengthBand(H5056PipeInsulationRatio insulation) => insulation switch
    {
        H5056PipeInsulationRatio.DoubleDiameter => H5056PipeInsulationRatio.ThreeThirds,
        H5056PipeInsulationRatio.OneAndHalfDiameterPre2025 => H5056PipeInsulationRatio.ThreeThirds,
        H5056PipeInsulationRatio.EqualDiameterPre2025 => H5056PipeInsulationRatio.ThreeThirds,
        H5056PipeInsulationRatio.UnderPlaster => H5056PipeInsulationRatio.TwoThirds,
        _ => insulation,
    };
}
