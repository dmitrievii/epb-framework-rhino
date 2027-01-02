using IVANCALC.Eaw.Core.TechnicalSystems;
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
    // Explicit two-point engineering controller. H 5056-1:2025-10 pp. 92-93,
    // Eqs. 286-287 give the 50% break. Physical generation is integrated at
    // declared operating points. The separate Eq. 309 conflict remains open.
    internal static (double Full, double Half) TwoPointHours(double available, double load)
    {
        if (!double.IsFinite(available) || available < 0 || !double.IsFinite(load) || load < 0 || load > 1)
            throw new ArgumentException("Invalid CHP availability or thermal load factor.");
        if (load <= .5) return (0, available * (2 * load));
        var full = available * (2 * load - 1);
        return (full, available - full);
    }

    // The project specifies availability and a
    // proportional service split at the combined inlet. Cold off outside operation.
    public sealed record HeatLed(Equipment Unit,string ZoneId,double CylinderLitres,double HoursPerUsageDay)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool UseDeclaredTwoPointControl { get; init; }

        public Receipt Dispatch(double heating,double water,double days)
        {
            if(string.IsNullOrWhiteSpace(ZoneId)||!double.IsFinite(CylinderLitres)||CylinderLitres<=0||
               !double.IsFinite(HoursPerUsageDay)||HoursPerUsageDay is <=0 or >24||
               new[]{heating,water,days}.Any(x=>!double.IsFinite(x)||x<0)||days>31)
                throw new ArgumentException("Invalid heat-led schedule or service inlet.");
            var total=heating+water;
            var available = days * HoursPerUsageDay;
            var potential = Unit.NominalThermalKilowatts * available;
            if (!double.IsFinite(total) || !double.IsFinite(potential) || Unit.NominalThermalKilowatts <= 0)
                throw new ArgumentException("Invalid heat-led capacity or total demand.");
            var heat = Math.Min(total, potential);
            var space = total > 0 ? heat * (heating / total) : 0;
            if (UseDeclaredTwoPointControl && Unit.Half is null)
                throw new InvalidOperationException("Two-point control requires a declared half-load rating.");
            var (full, half) = UseDeclaredTwoPointControl
                ? TwoPointHours(available, potential > 0 ? heat / potential : 0)
                : (heat / Unit.NominalThermalKilowatts, 0d);
            return Calculate(Unit,new(available,full,half,0,space,heat-space,0));
        }
    }

    public sealed record BackupEquipment(string OwnerId,string SourceId,double ThermalRatingKw,
        double HigherToLowerRatio,double Eta100,double Eta30,double TestStandbyFraction,
        double AmbientCelsius,double AuxiliaryKw);
    public sealed record PriorityMonth(int MonthNumber,double RequiredHeat,double HeatingHours,
        Receipt Chp,double BackupHeat,double BackupGasHhv,double BackupConversionLoss,
        double BackupRuntimeHours,double BackupAuxiliary,double UnservedHeat,double HeatBalanceResidual);

    public sealed record HeatingLoad(int MonthNumber,double RequiredHeat,double HeatingHours,double MeanCircuitCelsius);

    /// <summary>One annual execution boundary for independently materialized CHP plants.
    /// Each row must be the post-loss connected inlet of the current state; neither
    /// reference energy nor an historical carrier receipt is an input.</summary>
    public static IReadOnlyList<PriorityMonth> DispatchHeatingYear(Equipment equipment,BackupEquipment? backup,
        bool hotStandby,IReadOnlyList<HeatingLoad> loads,CancellationToken token,
        EawCanonicalGeneratorDispatch.Binding? binding=null)
    {
        ArgumentNullException.ThrowIfNull(loads);
        var ordered=loads.ToArray();
        if(!ordered.Select(m=>m.MonthNumber).SequenceEqual(Enumerable.Range(1,12)))
            throw new InvalidOperationException("CHP execution requires exactly twelve ordered monthly service inlets.");
        var rows=new List<PriorityMonth>(12);
        foreach(var m in ordered)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(DispatchPriorityHeating(equipment,backup,hotStandby,m.MonthNumber,m.RequiredHeat,
                m.HeatingHours,m.MeanCircuitCelsius,binding));
        }
        return rows.AsReadOnly();
    }

    /// <summary>Heating-only CHP-first dispatch on an explicitly resolved common calendar.
    /// Full-load equivalent dispatch, not hourly adequacy. Preserve any capacity shortfall.</summary>
    public static PriorityMonth DispatchPriorityHeating(Equipment equipment,BackupEquipment? backup,
        bool hotStandby,int monthNumber,double q,double h,double meanCircuitCelsius)
        =>DispatchPriorityHeating(equipment,backup,hotStandby,monthNumber,q,h,meanCircuitCelsius,null);

    public static PriorityMonth DispatchPriorityHeating(Equipment equipment,BackupEquipment? backup,
        bool hotStandby,int monthNumber,double q,double h,double meanCircuitCelsius,EawCanonicalGeneratorDispatch.Binding? binding)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        if(monthNumber is <1 or >12||new[]{q,h}.Any(v=>!double.IsFinite(v)||v<0)||!double.IsFinite(meanCircuitCelsius))
            throw new InvalidOperationException("Physical CHP priority dispatch requires a valid month, heat and calendar.");
        if(backup is {} declared&&(string.IsNullOrWhiteSpace(declared.OwnerId)||declared.OwnerId==equipment.GeneratorId||
            string.IsNullOrWhiteSpace(declared.SourceId)||!double.IsFinite(declared.ThermalRatingKw)||declared.ThermalRatingKw<=0||
            !double.IsFinite(declared.HigherToLowerRatio)||declared.HigherToLowerRatio<1||
            !double.IsFinite(declared.Eta100)||declared.Eta100<=0||declared.Eta100>declared.HigherToLowerRatio||
            !double.IsFinite(declared.Eta30)||declared.Eta30<=0||declared.Eta30>declared.HigherToLowerRatio||
            !double.IsFinite(declared.AmbientCelsius)||new[]{declared.TestStandbyFraction,declared.AuxiliaryKw}.Any(v=>!double.IsFinite(v)||v<0)))
            throw new InvalidOperationException("Physical CHP priority dispatch requires independent valid backup equipment.");
        var capacity=new List<EawGeneratorDispatch.Capacity>{new(equipment.GeneratorId,equipment.NominalThermalKilowatts*h)};
        if(backup is {} secondary)capacity.Add(new(secondary.OwnerId,secondary.ThermalRatingKw*h));
        if(binding is not null)
        {
            if(binding.Path.Service!=EawTechnicalService.SpaceHeating||
               !binding.Candidates.Select(c=>c.GeneratorId).SequenceEqual(capacity.Select(c=>c.GeneratorId))||
               binding.Candidates[0].NominalKw!=equipment.NominalThermalKilowatts||
               (backup is not null&&binding.Candidates[1].NominalKw!=backup.ThermalRatingKw))
                throw new InvalidOperationException("CHP physical owners, order or nameplates disagree with the heating path.");
        }
        var allocation=binding is null?EawGeneratorDispatch.AllocatePriority(q,capacity):binding.AllocatePriority(q,capacity);
        var chpHeat=allocation.DeliveredTo(equipment.GeneratorId);
        var rt=chpHeat/equipment.NominalThermalKilowatts;
        var standby=hotStandby?Math.Max(0,h-rt):0;
        var chp=Calculate(equipment,new(h,rt,0,standby,chpHeat,0,0));
        double backupHeat=backup is null?0:allocation.DeliveredTo(backup.OwnerId),backupLoss=0,backupRuntime=0,backupAux=0;
        if(backup is {} b && backupHeat>0 && h>0)
        {
            backupRuntime=H5056NormativeEquationKernel.Eq79HeatingBoilerRuntimeHours(backupHeat,b.ThermalRatingKw);
            EawGeneratorDispatch.RequireCalendar(h,1e-8,backupRuntime);
            var qbb=H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(b.TestStandbyFraction,Math.Max(40,meanCircuitCelsius),b.AmbientCelsius);
            backupLoss=H5056PhysicalThermalOperation.BoilerLoss(true,b.ThermalRatingKw,h,backupHeat/(h*b.ThermalRatingKw),
                backupRuntime,0,b.HigherToLowerRatio,b.Eta100,b.Eta30,qbb).Total;
            backupAux=H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(b.AuxiliaryKw,backupRuntime);
        }
        var unserved=allocation.UnservedEnergy;
        EawGeneratorDispatch.RequireBalance(q,unserved,1e-8,new[]{chp.HeatingKilowattHours,backupHeat});
        var heatResidual=q-chp.HeatingKilowattHours-backupHeat-unserved;
        if(new[]{q,h,backupHeat,backupLoss,backupRuntime,backupAux,unserved}.Any(x=>!double.IsFinite(x)||x<0)||
            Math.Abs(heatResidual)>1e-8||Math.Abs(chp.BalanceResidual)>1e-8)
            throw new InvalidOperationException("Physical CHP priority monthly balance does not close.");
        return new(monthNumber,q,h,chp,backupHeat,backupHeat+backupLoss,backupLoss,backupRuntime,backupAux,unserved,heatResidual);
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
        EawGeneratorDispatch.RequireCalendar(schedule.CalendarHours,1e-9,operating,schedule.HotStandbyHours);
        double fullHeat=equipment.NominalThermalKilowatts*schedule.FullHours,halfHeat=.5*equipment.NominalThermalKilowatts*schedule.HalfHours;
        double generated=fullHeat+halfHeat,allocated=schedule.HeatingKilowattHours+schedule.DhwKilowattHours+schedule.RejectedHeatKilowattHours;
        EawGeneratorDispatch.RequireBalance(generated,0,1e-9*Math.Max(1,generated),new[]{allocated});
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
