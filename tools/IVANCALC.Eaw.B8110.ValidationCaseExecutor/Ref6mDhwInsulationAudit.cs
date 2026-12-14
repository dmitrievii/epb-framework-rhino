using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.B8110.ValidationCaseExecutor;

// Table 42 says 3/3, but supplies no insulation-era authority for either pipe.
// This diagnostic enumerates the independent Table 10 alternatives without selecting by output.
internal static class Ref6mDhwInsulationAudit
{
    public static (H5056PipeInsulationRatio Distribution, H5056PipeInsulationRatio Riser) Parse(string mode)
    {
        H5056PipeInsulationRatio Resolve(string s) => s switch
        {
            "modern" => H5056PipeInsulationRatio.ThreeThirds,
            "historical" => H5056PipeInsulationRatio.EqualDiameterPre2025,
            _ => throw new ArgumentException("REF6M: explicit Table 10 insulation era required for each pipe.")
        };
        var parts = mode.Split('/');
        if (parts.Length != 2) throw new ArgumentException("REF6M: specify distribution/riser insulation era.");
        return (Resolve(parts[0]), Resolve(parts[1]));
    }
    public static H5056HeatingDhwDefinition Apply(H5056HeatingDhwDefinition definition, string mode)
    {
        if (definition.Preset != H5056HeatingDhwPreset.NwgDistrictHeating60_35)
            throw new ArgumentException("REF6M: diagnostic limited to Table 42 fixture.");
        var (distribution, riser) = Parse(mode);
        var note = "REF6M_DIAGNOSTIC_ONLY: Table 42 3/3; Table 10 era alternatives " + mode + "; no installation evidence";
        var row = H5056DhwLossCatalog.Resolve(definition.Preset) with
        { DistributionInsulation = distribution, RiserInsulation = riser, Source = note, SourceTranscribed = false };
        return definition with { DhwTopology = new H5056DhwPhysicalTopology(row, H5056DhwGeneratorConnection.SharedHeatingGenerator, "REF6M_DIAGNOSTIC_ONLY", note) };
    }
}
