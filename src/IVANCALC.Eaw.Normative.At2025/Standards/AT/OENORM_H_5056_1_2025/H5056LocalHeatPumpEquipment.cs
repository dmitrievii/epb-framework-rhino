namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Explicit physical ratings for local-service comparison; not statutory admission.
/// The 40/30 radiator, fixed sink and binary-month conventions remain applicable.</summary>
public sealed record H5056LocalHeatPumpEquipment(string SourceId, double NominalHeatPumpKilowatts,
    double HeatingBufferLitres, double DhwStorageLitres, double BackupBoilerKilowatts,
    double FanPowerKilowatts)
{
    public H5056LocalHeatPumpEquipment Validate(bool groundwater)
    {
        if (string.IsNullOrWhiteSpace(SourceId) || !double.IsFinite(NominalHeatPumpKilowatts) || NominalHeatPumpKilowatts<=0 ||
            new[]{HeatingBufferLitres,DhwStorageLitres,BackupBoilerKilowatts,FanPowerKilowatts}.Any(x=>!double.IsFinite(x)||x<0) ||
            (groundwater ? HeatingBufferLitres!=0 || DhwStorageLitres!=0 || BackupBoilerKilowatts!=0 :
                HeatingBufferLitres<=0 || DhwStorageLitres<=0 || BackupBoilerKilowatts<=0))
            throw new InvalidOperationException("REF7D: incomplete or incompatible local HP physical ratings.");
        return this;
    }
}
