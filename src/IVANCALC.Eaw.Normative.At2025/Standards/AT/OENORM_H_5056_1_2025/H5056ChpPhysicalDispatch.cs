namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Physical CHP dispatch receipt from declared operating states. Gross electricity is a
/// co-product, never a heat request or an automatic national credit. No missing rating is inferred.</summary>
public static class H5056ChpPhysicalDispatch
{
    public sealed record Equipment(string GeneratorId,string SourceId,double NominalThermalKilowatts,
        H5056ChpEfficiencyPoint Full,H5056ChpEfficiencyPoint? Half,double HigherToLowerRatio,
        double StandbyFuelKilowatts,double AuxiliaryKilowatts);
    public sealed record Schedule(double CalendarHours,double FullHours,double HalfHours,double HotStandbyHours,
        double HeatingKilowattHours,double DhwKilowattHours,double RejectedHeatKilowattHours);
    public sealed record Receipt(string GeneratorId,double FuelHhvKilowattHours,double HeatingKilowattHours,
        double DhwKilowattHours,double RejectedHeatKilowattHours,double GrossElectricityKilowattHours,
        double ConversionAndStandbyLossKilowattHours,double AuxiliaryKilowattHours,double OperatingHours)
    {
        public bool StatutoryAdmission=>false;
        public double BalanceResidual=>FuelHhvKilowattHours-HeatingKilowattHours-DhwKilowattHours-RejectedHeatKilowattHours-GrossElectricityKilowattHours-ConversionAndStandbyLossKilowattHours;
    }
    public static Receipt Calculate(Equipment equipment,Schedule schedule)
    {
        ArgumentNullException.ThrowIfNull(equipment);ArgumentNullException.ThrowIfNull(schedule);
        if(string.IsNullOrWhiteSpace(equipment.SourceId)||string.IsNullOrWhiteSpace(equipment.GeneratorId)||
            !double.IsFinite(equipment.NominalThermalKilowatts)||equipment.NominalThermalKilowatts<=0||
            !double.IsFinite(equipment.HigherToLowerRatio)||equipment.HigherToLowerRatio<1||
            new[]{equipment.StandbyFuelKilowatts,equipment.AuxiliaryKilowatts,schedule.CalendarHours,schedule.FullHours,schedule.HalfHours,schedule.HotStandbyHours,schedule.HeatingKilowattHours,schedule.DhwKilowattHours,schedule.RejectedHeatKilowattHours}.Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("REF7D CHP: missing or invalid physical ratings/schedule.");
        equipment.Full.Validate();equipment.Half?.Validate();
        if(equipment.Full.OverallEfficiency>1||equipment.Half?.OverallEfficiency>1)throw new InvalidOperationException("REF7D CHP: LHV efficiency required.");
        if(schedule.HalfHours>0&&equipment.Half is null)throw new InvalidOperationException("REF7D CHP: declared half-load rating missing.");
        double operating=schedule.FullHours+schedule.HalfHours;
        if(!double.IsFinite(operating)||operating+schedule.HotStandbyHours>schedule.CalendarHours+1e-9)throw new InvalidOperationException("REF7D CHP: runtime exceeds calendar.");
        double fullHeat=equipment.NominalThermalKilowatts*schedule.FullHours,halfHeat=.5*equipment.NominalThermalKilowatts*schedule.HalfHours;
        double generated=fullHeat+halfHeat,allocated=schedule.HeatingKilowattHours+schedule.DhwKilowattHours+schedule.RejectedHeatKilowattHours;
        if(!double.IsFinite(generated)||!double.IsFinite(allocated)||Math.Abs(generated-allocated)>1e-9*Math.Max(1,generated))throw new InvalidOperationException("REF7D CHP: explicit heat allocation does not close.");
        if(equipment.NominalThermalKilowatts*equipment.Full.ElectricalEfficiency/equipment.Full.ThermalEfficiency>50+1e-10 ||
            (equipment.Half is {} half && .5*equipment.NominalThermalKilowatts*half.ElectricalEfficiency/half.ThermalEfficiency>50+1e-10))
            throw new InvalidOperationException("REF7D CHP: Section15 electrical output scope exceeded.");
        double fuel=fullHeat/equipment.Full.ThermalEfficiency*equipment.HigherToLowerRatio+equipment.StandbyFuelKilowatts*schedule.HotStandbyHours;
        double electric=fullHeat*equipment.Full.ElectricalEfficiency/equipment.Full.ThermalEfficiency;
        if(halfHeat>0){fuel+=halfHeat/equipment.Half!.ThermalEfficiency*equipment.HigherToLowerRatio;electric+=halfHeat*equipment.Half.ElectricalEfficiency/equipment.Half.ThermalEfficiency;}
        double loss=fuel-generated-electric,aux=equipment.AuxiliaryKilowatts*operating;
        if(new[]{fuel,electric,loss,aux}.Any(x=>!double.IsFinite(x))||loss< -1e-9)throw new InvalidOperationException("REF7D CHP: nonconserving carrier balance.");
        return new(equipment.GeneratorId,fuel,schedule.HeatingKilowattHours,schedule.DhwKilowattHours,schedule.RejectedHeatKilowattHours,electric,Math.Max(0,loss),aux,operating);
    }
}
