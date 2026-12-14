namespace IVANCALC.Eaw.Normative.At2025.H5056_1;
/// <summary>Source-open reference reconstruction only; not a general decentralised equipment rule.</summary>
internal static class H5056InstantaneousBoilerDiagnostic
{
    public static H5056DhwLossInput LocalDhw(H5056DhwLossInput row)
    {
        if (row.StorageType != H5056DhwStorageType.None || row.HasCirculation)
            throw new InvalidOperationException("EAW-H5056-B8D: no storage or circulation allowed.");
        return row with { DistributionAndRiserApplicable = false, SourceTranscribed = false,
            Source = row.Source + "; B8D local branch-only diagnostic (not source-admitted)" };
    }
    public static double DhwServiceTemperature(bool singleFamilyHouse) => singleFamilyHouse ? 55.0 : 60.0;
}
