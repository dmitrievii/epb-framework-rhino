using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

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
    internal Receipt Calculate(H5050T59ReferencePlantCandidate plant,H5050T59ReferenceHeating.Receipt heating,CancellationToken token,EawCanonicalGeneratorDispatch.Binding? binding=null)
    {
        Validate(plant);
        var loads=heating.Months.Select(m=>new H5056ChpPhysicalDispatch.HeatingLoad(
            m.MonthNumber,m.RequiredHeating,m.HeatingDays*24,m.MeanCircuitCelsius)).ToArray();
        var rows=H5056ChpPhysicalDispatch.DispatchHeatingYear(Chp,PhysicalBackup(Backup),
            ChpHotStandbyDuringHeating,loads,token,binding);
        return new(plant.StateAuthority,SourceId,ControllerSourceId,ChpCarrier,
            Array.AsReadOnly(rows.Select(ProjectMonth).ToArray()));
    }
    // Shared exact REF12H6 allocation: independently declared equipment, no AP output targets.
    internal static Month DispatchMonth(H5056ChpPhysicalDispatch.Equipment equipment, BackupEquipment? backup,
        bool hotStandby,int monthNumber,double q,double h,double meanCircuitCelsius,EawCanonicalGeneratorDispatch.Binding? binding=null)
    {
        // Keep the historical serialized declaration/receipt. Numerical dispatch belongs to H5056.
        return ProjectMonth(H5056ChpPhysicalDispatch.DispatchPriorityHeating(equipment,PhysicalBackup(backup),
            hotStandby,monthNumber,q,h,meanCircuitCelsius,binding));
    }

    internal static H5056ChpPhysicalDispatch.BackupEquipment? PhysicalBackup(BackupEquipment? backup)=>
        backup is null?null:new(backup.OwnerId,backup.SourceId,backup.ThermalRatingKw,
            backup.HigherToLowerRatio,backup.Eta100,backup.Eta30,backup.TestStandbyFraction,backup.AmbientCelsius,backup.AuxiliaryKw);

    internal static Month ProjectMonth(H5056ChpPhysicalDispatch.PriorityMonth physical)=>
        new(physical.MonthNumber,physical.RequiredHeat,physical.HeatingHours,physical.Chp,physical.BackupHeat,
            physical.BackupGasHhv,physical.BackupConversionLoss,physical.BackupRuntimeHours,physical.BackupAuxiliary,
            physical.UnservedHeat,physical.HeatBalanceResidual);
}
