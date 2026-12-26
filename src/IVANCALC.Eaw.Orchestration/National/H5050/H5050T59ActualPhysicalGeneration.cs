using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Explicit Actual monthly physical dispatch on the independently computed T59 thermal candidate.
/// AP historical slot and witness auxiliary are never dispatched or credited. Not a complete H5050 settlement.</summary>
public sealed record H5050T59ActualPhysicalGeneration(string SourceId,string ControllerSourceId,
    H5056ChpPhysicalDispatch.Equipment Chp,H5050T59ReferenceGeneration.BackupEquipment? Backup,
    bool ChpHotStandbyDuringHeating,string DistributionOwnerId,string DhwOwnerId,double DistributionPumpKilowatts)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? MonthlyCarrierSettlementSource {get;init;}
    public sealed record Month(H5050T59ReferenceGeneration.Month Heating,double DirectElectricDhw,double DistributionAuxiliary)
    {
        public double HydrogenHhv=>Heating.Chp.FuelHhvKilowattHours;
        public double GasHhv=>Heating.BackupGasHhv;
        public double GrossChpElectricity=>Heating.Chp.GrossElectricityKilowattHours;
        public double GrossElectricalDemand=>DirectElectricDhw+DistributionAuxiliary+Heating.BackupAuxiliary+Heating.Chp.AuxiliaryKilowattHours;
    }
    public sealed record ClimateReceipt(ClimateBasis Basis,H5050T59ActualPhysicalGeneration DeclaredInputs,IReadOnlyList<Month> Months)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public H5056CoupledPlant.Inlets? ConnectedInlets {get;init;}
        public bool MonthlyHeatCoverageComplete=>Months.All(m=>m.Heating.UnservedHeat<=1e-8);
        public string Boundary=>"Independent Actual thermal candidate on AP-compatible thermal boundary; explicitly declared CHP-first monthly controller; gross electricity only, no grid/self-use or certificate claim.";
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050T59MonthlyCarrierSettlement.Receipt? MonthlyCarrierSettlement {get;init;}
        public bool WholeBuildingSettlement=>false;
        public bool StatutoryAdmission=>false;
    }
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Nonnegative(double x)=>double.IsFinite(x)&&x>=0;
    public void Validate(H5050T59ApSelection s,IReadOnlyList<string> refOwners)
    {
        var e=s.Equipment;
        var forbidden=new[]{s.SourceId,s.ApReportedGasAccountingSource,e.ApWitnessSource};
        var sources=new[]{SourceId,ControllerSourceId,Chp?.SourceId}.Concat(Backup is {} b0?new[]{b0.SourceId}:Array.Empty<string>());
        var owners=new[]{Chp?.GeneratorId,DistributionOwnerId,DhwOwnerId}.Concat(Backup is {} b1?new[]{b1.OwnerId}:Array.Empty<string>()).ToArray();
        if(s.SeparatePhysicalChp is not null||sources.Any(x=>string.IsNullOrWhiteSpace(x)||forbidden.Contains(x))||
            owners.Any(x=>string.IsNullOrWhiteSpace(x)||refOwners.Contains(x!))||owners.Distinct(StringComparer.Ordinal).Count()!=owners.Length||
            Chp is null||Math.Abs(Chp.NominalThermalKilowatts-e.ChpBasePowerKilowatts*e.ChpShare)>1e-9||
            Math.Abs(Chp.HigherToLowerRatio-e.ChpHigherLowerRatio)>1e-9||!Nonnegative(DistributionPumpKilowatts))
            throw new InvalidOperationException("REF12H37: distinct Actual physical owners and source, explicit matching fuel-cell rating required.");
        if(Backup is {} b && (!Positive(b.ThermalRatingKw)||b.ThermalRatingKw>e.BackupPowerKilowatts+1e-9||
            Math.Abs(b.HigherToLowerRatio-e.BackupHigherLowerRatio)>1e-9||!Positive(b.Eta100)||!Positive(b.Eta30)||
            b.Eta100>b.HigherToLowerRatio||b.Eta30>b.HigherToLowerRatio||!Nonnegative(b.TestStandbyFraction)||
            !double.IsFinite(b.AmbientCelsius)||!Nonnegative(b.AuxiliaryKw)))
            throw new InvalidOperationException("REF12H37: invalid explicit Actual backup equipment.");
        if(MonthlyCarrierSettlementSource is {} settlement && (string.IsNullOrWhiteSpace(settlement)||forbidden.Contains(settlement)))
            throw new InvalidOperationException("REF12H38: explicit independent monthly settlement authority required.");
        _=H5056ChpPhysicalDispatch.Calculate(Chp,new(0,0,0,0,0,0,0));
    }
    internal ClimateReceipt Calculate(ClimateBasis basis,IReadOnlyList<H5056PhysicalThermalOperation.MonthlyServiceLoad> loads,CancellationToken token,EawCanonicalGeneratorDispatch.Binding binding)
    {
        if(loads.Count!=12||!loads.Select(m=>m.MonthNumber).SequenceEqual(Enumerable.Range(1,12)))
            throw new InvalidOperationException("Twelve ordered physical service loads required.");
        var heating=H5056ChpPhysicalDispatch.DispatchHeatingYear(Chp,H5050T59ReferenceGeneration.PhysicalBackup(Backup),
            ChpHotStandbyDuringHeating,loads.Select(m=>new H5056ChpPhysicalDispatch.HeatingLoad(
                m.MonthNumber,m.RequiredHeating,m.HeatingHours,m.MeanCircuitCelsius)).ToArray(),token,binding);
        var rows=loads.Select((m,i)=>new Month(H5050T59ReferenceGeneration.ProjectMonth(heating[i]),
            m.DirectElectricDhw,K.Eq243HydronicHeatingPumpAuxiliary(DistributionPumpKilowatts,m.HeatingHours))).ToArray();
        return new(basis,this,Array.AsReadOnly(rows));
    }
}
