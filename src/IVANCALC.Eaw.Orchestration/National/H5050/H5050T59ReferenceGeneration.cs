using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Physical, monthly CHP-first reference heating execution. Explicit equipment and
/// controller authority are mandatory: AP reporting is not physical hydrogen evidence.
/// The monthly capacity bound is not an hourly capacity guarantee or statutory admission.</summary>
public sealed record H5050T59ReferenceGeneration(string SourceId,string ControllerSourceId,
    H5050EnergyCarrier ChpCarrier,H5056ChpPhysicalDispatch.Equipment Chp,
    H5050T59ReferenceGeneration.BackupEquipment? Backup,bool ChpHotStandbyDuringHeating)
{
    public sealed record BackupEquipment(string OwnerId,string SourceId,double ThermalRatingKw,
        double HigherToLowerRatio,double Eta100,double Eta30,double TestStandbyFraction,
        double AmbientCelsius,double AuxiliaryKw);
    public sealed record Month(int MonthNumber,double RequiredHeat,double HeatingHours,
        H5056ChpPhysicalDispatch.Receipt Chp,double BackupHeat,double BackupGasHhv,
        double BackupConversionLoss,double BackupRuntimeHours,double BackupAuxiliary,
        double UnservedHeat,double HeatBalanceResidual);
    public sealed record Receipt(string StateAuthority,string SourceId,string ControllerSourceId,
        H5050EnergyCarrier ChpCarrier,IReadOnlyList<Month> Months)
    {
        public bool MonthlyHeatCoverageComplete=>Months.All(x=>x.UnservedHeat<=1e-8);
        public bool StatutoryAdmission=>false;
        public string Boundary=>"CHP-first full-load equivalent monthly dispatch; separate gross electricity, no H5050 credit; no hourly adequacy or AP parity claim.";
    }
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Nonnegative(double x)=>double.IsFinite(x)&&x>=0;
    public void Validate(H5050T59ReferencePlantCandidate plant)
    {
        if(string.IsNullOrWhiteSpace(SourceId)||string.IsNullOrWhiteSpace(ControllerSourceId)||
            SourceId==plant.SourceId||Chp is null||string.IsNullOrWhiteSpace(Chp.SourceId)||Chp.GeneratorId!=plant.HeatingOwnerId||
            ChpCarrier is not (H5050EnergyCarrier.Hydrogen or H5050EnergyCarrier.GaseousFossil)||
            !Positive(Chp.NominalThermalKilowatts)||Math.Abs(Chp.NominalThermalKilowatts-plant.ChpBaseRatingKw*plant.ChpShare)>1e-9||
            plant.ReferenceHeatingNetwork is null||plant.StateAuthority is not ("Ref" or "Zul"))
            throw new InvalidOperationException("REF12H6: independently declared reference generator/controller, matching thermal rating and carrier required.");
        if(Backup is {} b && (string.IsNullOrWhiteSpace(b.OwnerId)||b.OwnerId==plant.HeatingOwnerId||b.OwnerId==plant.DhwOwnerId||
            string.IsNullOrWhiteSpace(b.SourceId)||!Positive(b.ThermalRatingKw)||!Positive(b.HigherToLowerRatio)||b.HigherToLowerRatio<1||
            !Positive(b.Eta100)||!Positive(b.Eta30)||b.Eta100>b.HigherToLowerRatio||b.Eta30>b.HigherToLowerRatio||
            !Nonnegative(b.TestStandbyFraction)||!double.IsFinite(b.AmbientCelsius)||!Nonnegative(b.AuxiliaryKw)))
            throw new InvalidOperationException("REF12H6: explicit positive backup rating, independent owner and physical coefficients required.");
        // Validate source/efficiency domains even for zero heating months.
        _=H5056ChpPhysicalDispatch.Calculate(Chp,new(0,0,0,0,0,0,0));
    }
    internal Receipt Calculate(H5050T59ReferencePlantCandidate plant,H5050T59ReferenceHeating.Receipt heating,CancellationToken token)
    {
        Validate(plant);
        var rows=new List<Month>(12);
        foreach(var m in heating.Months)
        {
            token.ThrowIfCancellationRequested();
            var h=m.HeatingDays*24;
            var q=m.RequiredHeating;
            rows.Add(DispatchMonth(Chp,Backup,ChpHotStandbyDuringHeating,m.MonthNumber,q,h,m.MeanCircuitCelsius));
        }
        return new(plant.StateAuthority,SourceId,ControllerSourceId,ChpCarrier,rows.AsReadOnly());
    }
    // Shared exact REF12H6 allocation: independently declared equipment, no AP output targets.
    internal static Month DispatchMonth(H5056ChpPhysicalDispatch.Equipment equipment, BackupEquipment? backup,
        bool hotStandby,int monthNumber,double q,double h,double meanCircuitCelsius)
    {
        // No output target or arbitrary backup rating: explicit CHP-first
        // physical capacity dispatch, on the independently resolved calendar.
        var capacity=new List<EawGeneratorDispatch.Capacity>{new(equipment.GeneratorId,equipment.NominalThermalKilowatts*h)};
        if(backup is {} secondary)capacity.Add(new(secondary.OwnerId,secondary.ThermalRatingKw*h));
        var allocation=EawGeneratorDispatch.AllocatePriority(q,capacity);
        var chpHeat=allocation.DeliveredTo(equipment.GeneratorId);
        var rt=chpHeat/equipment.NominalThermalKilowatts;
        var standby=hotStandby?Math.Max(0,h-rt):0;
        var chp=H5056ChpPhysicalDispatch.Calculate(equipment,new(h,rt,0,standby,chpHeat,0,0));
        double backupHeat=backup is null?0:allocation.DeliveredTo(backup.OwnerId),backupLoss=0,backupRuntime=0,backupAux=0;
        if(backup is {} b && backupHeat>0 && h>0)
        {
            backupRuntime=K.Eq79HeatingBoilerRuntimeHours(backupHeat,b.ThermalRatingKw);
            EawGeneratorDispatch.RequireCalendar(h,1e-8,backupRuntime);
            // Heating-only modulating boiler, enabled for the heating month with residual heat.
            var qbb=K.Eq82Or83StandbyLossFraction(b.TestStandbyFraction,Math.Max(40,meanCircuitCelsius),b.AmbientCelsius);
            backupLoss=K.Eq87Or88ModulatingBoilerLoss(b.ThermalRatingKw,h,backupHeat/(h*b.ThermalRatingKw),b.HigherToLowerRatio,b.Eta100,b.Eta30,qbb);
            backupAux=K.Eq243HydronicHeatingPumpAuxiliary(b.AuxiliaryKw,backupRuntime);
        }
        var unserved=allocation.UnservedEnergy;
        EawGeneratorDispatch.RequireBalance(q,unserved,1e-8,new[]{chp.HeatingKilowattHours,backupHeat});
        var heatResidual=q-chp.HeatingKilowattHours-backupHeat-unserved;
        if(new[]{q,h,backupHeat,backupLoss,backupRuntime,backupAux,unserved}.Any(x=>!Nonnegative(x))||Math.Abs(heatResidual)>1e-8||Math.Abs(chp.BalanceResidual)>1e-8)
            throw new InvalidOperationException("REF12H6: physical reference monthly balance does not close.");
        return new(monthNumber,q,h,chp,backupHeat,backupHeat+backupLoss,backupLoss,backupRuntime,backupAux,unserved,heatResidual);
    }
}
