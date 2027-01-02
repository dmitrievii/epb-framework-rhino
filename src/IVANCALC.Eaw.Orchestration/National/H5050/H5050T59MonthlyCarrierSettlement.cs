using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Separate monthly engineering ledger; no hourly coincidence, AP parity or statutory claim.</summary>
public static class H5050T59MonthlyCarrierSettlement
{
    public sealed record Month(int MonthNumber,double HydrogenHhv,double GasHhv,double DhwElectricity,
        double DistributionAuxiliary,double BackupAuxiliary,double ChpAuxiliary,double HouseholdElectricity,
        double GrossElectricityDemand,double GrossChpElectricity,double MonthlyDirectUse,double MonthlyGridImport,
        double MonthlyGridExport,double GridImportUpperBound,double GridExportUpperBound,double UnservedHeat,double ElectricityBalanceResidual)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public double DhwChargingAuxiliary {get;init;}
    }
    public sealed record Receipt(string Source,IReadOnlyList<Month> Months,H5050ScenarioResult CandidateIndicators)
    {
        public bool MonthlyHeatCoverageComplete=>Months.All(m=>m.UnservedHeat<=1e-8);
        public bool MonthlyCarrierArithmeticClosed=>true;
        public bool HourlyCoincidenceVerified=>false;
        public bool StatutoryAdmission=>false;
        public string Boundary=>"Declared physical equipment and monthly controller; no PV/battery, H5056 section 16 monthly coincidence convention; candidate factors, not AP measurement or certificate.";
    }
    public const string ProductionProfileId="REF15B4-T59-DeclaredMonthlyPhysical-v1";
    // Publish only the already calculated independent physical ledgers, never the AP witness.
    // This remains a non-statutory engineering result, not a normative admission.
    internal static IReadOnlyList<H5050ScenarioResult>? CompletePhysicalStates(H5050T59ApSelection.Receipt owner)
    {
        if(owner.ActualPhysicalGeneration is not {Count:2} actual || owner.ReferenceComponents is not {Count:2} refs)return null;
        var states=new Dictionary<H5050ScenarioKind,H5050ScenarioResult>();
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8;
        bool Add(Receipt? receipt,string? declared,H5050ScenarioKind kind)
        {
            if(receipt is null||string.IsNullOrWhiteSpace(declared)||receipt.Source!=declared||receipt.Months.Count!=12||!receipt.Months.Select(m=>m.MonthNumber).SequenceEqual(Enumerable.Range(1,12)))return false;
            var s=receipt.CandidateIndicators;
            if(s.Scenario!=kind||s.IsComplete||receipt.StatutoryAdmission||!Near(s.GrossFloorAreaSquareMetres,owner.Equipment.GrossFloorAreaSquareMetres))return false;
            foreach(var m in receipt.Months)
            {
                int i=m.MonthNumber-1;
                double heb=m.HydrogenHhv+m.GasHhv+m.DhwElectricity+m.DhwChargingAuxiliary+m.DistributionAuxiliary+m.BackupAuxiliary+m.ChpAuxiliary;
                if(new[]{m.HydrogenHhv,m.GasHhv,m.DhwElectricity,m.DhwChargingAuxiliary,m.DistributionAuxiliary,m.BackupAuxiliary,m.ChpAuxiliary,m.HouseholdElectricity,m.GrossElectricityDemand,m.GrossChpElectricity,m.MonthlyDirectUse,m.MonthlyGridImport,m.MonthlyGridExport,m.UnservedHeat}.Any(x=>!double.IsFinite(x)||x<0)||
                   !Near(m.UnservedHeat,0)||!Near(m.ElectricityBalanceResidual,0)||!Near(m.MonthlyGridImport+m.MonthlyDirectUse,m.GrossElectricityDemand)||!Near(m.MonthlyGridExport+m.MonthlyDirectUse,m.GrossChpElectricity)||!Near(m.MonthlyDirectUse,Math.Min(m.GrossElectricityDemand,m.GrossChpElectricity))||
                   !Near(m.GrossElectricityDemand,heb-m.HydrogenHhv-m.GasHhv+m.HouseholdElectricity)||!Near(s.HeatingEnergyDemand[i],heb)||!Near(s.TechnicalGridElectricityImport[i],m.MonthlyGridImport)||!Near(s.TechnicalOnSiteElectricityExport[i],m.MonthlyGridExport)||!Near(s.FinalEnergyDemand[i],m.HydrogenHhv+m.GasHhv+m.MonthlyGridImport))return false;
            }
            return states.TryAdd(kind,s);
        }
        foreach(var a in actual)
            if(!a.MonthlyHeatCoverageComplete||!Enum.IsDefined(a.Basis)||!Add(a.MonthlyCarrierSettlement,a.DeclaredInputs.MonthlyCarrierSettlementSource,H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,a.Basis)))return null;
        foreach(var p in refs)
        {
            if(p.Plant.StateAuthority is not ("Ref" or "Zul")||p.Climates.Count!=2||p.Plant.MonthlyCarrierSelection is not {} selection)return null;
            foreach(var c in p.Climates)
            {
                if(!Enum.IsDefined(c.Basis)||c.Heating?.StateAuthority!=p.Plant.StateAuthority||c.Generation?.StateAuthority!=p.Plant.StateAuthority)return null;
                var kind=(p.Plant.StateAuthority,c.Basis) switch
                {
                    ("Ref",ClimateBasis.Reference)=>H5050ScenarioKind.ReferenceVentilationReferenceClimate,
                    ("Ref",ClimateBasis.Site)=>H5050ScenarioKind.ReferenceVentilationSiteClimate,
                    ("Zul",ClimateBasis.Reference)=>H5050ScenarioKind.AllowableReferenceClimate,
                    _=>H5050ScenarioKind.AllowableSiteClimate
                };
                if(!Add(c.MonthlyCarrierSettlement,selection.SourceId,kind))return null;
            }
        }
        return states.Count==6?Array.AsReadOnly(states.OrderBy(x=>x.Key).Select(x=>x.Value).ToArray()):null;
    }
    internal static Receipt Calculate(EawProject project,H5050T59ActualPhysicalGeneration.ClimateReceipt physical,double area,string source)
    {
        if(physical.Months.Count!=12||!physical.Months.Select(m=>m.Heating.MonthNumber).SequenceEqual(Enumerable.Range(1,12)))
            throw new InvalidOperationException("REF12H38: twelve ordered physical months required.");
        var household=new H5050HouseholdElectricityCalculator().Calculate(project,new At2025UsageProfileService(new At2025ClimateDataRepository()));
        var d=physical.DeclaredInputs;
        var rows=physical.Months.Select((m,i)=>MakeMonth(m.Heating,m.DirectElectricDhw,0,m.DistributionAuxiliary,household[i])).ToArray();
        var kind=H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,physical.Basis);
        return WithGenerationFlows(Settle(rows,household,kind,area,source,d.Chp.GeneratorId,d.Backup?.OwnerId??"No backup installed",d.DhwOwnerId,d.DistributionOwnerId),physical.Months.Select(m=>m.Heating).ToArray());
    }
    private static Month MakeMonth(H5050T59ReferenceGeneration.Month heat,double dhw,double charging,double distribution,double household)
    {
        var demand=dhw+distribution+heat.BackupAuxiliary+heat.Chp.AuxiliaryKilowattHours+household+charging;
        var a=H5050OnSiteElectricitySemantics.AllocateMonth(demand,heat.Chp.GrossElectricityKilowattHours,0);
        var import=demand-a.DirectUseKilowattHours;
        var residual=heat.Chp.GrossElectricityKilowattHours+import-demand-a.ExportKilowattHours;
        if(new[]{dhw,charging,distribution,household}.Any(v=>!double.IsFinite(v)||v<0)||!double.IsFinite(residual)||Math.Abs(residual)>1e-8||Math.Abs(heat.Chp.BalanceResidual)>1e-8||Math.Abs(heat.HeatBalanceResidual)>1e-8)
            throw new InvalidOperationException("T59 monthly carrier balance not closed.");
        return new Month(heat.MonthNumber,heat.Chp.FuelHhvKilowattHours,heat.BackupGasHhv,dhw,distribution,heat.BackupAuxiliary,heat.Chp.AuxiliaryKilowattHours,household,demand,heat.Chp.GrossElectricityKilowattHours,a.DirectUseKilowattHours,import,a.ExportKilowattHours,demand,heat.Chp.GrossElectricityKilowattHours,heat.UnservedHeat,residual){DhwChargingAuxiliary=charging};
    }
    internal static Receipt CalculateReference(EawProject project,H5050T59ReferencePlantCandidate plant,H5050T59ReferencePlantCandidate.ClimateReceipt physical,double area,H5050T59ReferenceMonthlyCarrierSelection input)
    {
        input.Validate(plant);
        var generation=physical.Generation??throw new InvalidOperationException("Independent Ref/Zul generation missing.");
        if(generation.StateAuthority!=plant.StateAuthority||generation.ChpCarrier!=H5050EnergyCarrier.Hydrogen||physical.Heating?.StateAuthority!=plant.StateAuthority||physical.Months.Count!=12||generation.Months.Count!=12||!generation.Months.Select(m=>m.MonthNumber).SequenceEqual(Enumerable.Range(1,12))||!physical.Months.Select(m=>m.Month).SequenceEqual(Enumerable.Range(1,12))||physical.Months.Any(m=>!m.DriveCandidate.HasValue||!m.StorageChargingAuxiliary.HasValue))
            throw new InvalidOperationException("Independent ordered Ref/Zul CHP, DHW heat-pump drive and charging auxiliary required.");
        var household=new H5050HouseholdElectricityCalculator().Calculate(project,new At2025UsageProfileService(new At2025ClimateDataRepository()));
        var rows=generation.Months.Select((m,i)=>MakeMonth(m,physical.Months[i].DriveCandidate!.Value,physical.Months[i].StorageChargingAuxiliary!.Value,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(input.DistributionPumpKilowatts,m.HeatingHours),household[i])).ToArray();
        var kind=(plant.StateAuthority,physical.Basis) switch
        {
            ("Ref",ClimateBasis.Reference)=>H5050ScenarioKind.ReferenceVentilationReferenceClimate,
            ("Ref",ClimateBasis.Site)=>H5050ScenarioKind.ReferenceVentilationSiteClimate,
            ("Zul",ClimateBasis.Reference)=>H5050ScenarioKind.AllowableReferenceClimate,
            ("Zul",ClimateBasis.Site)=>H5050ScenarioKind.AllowableSiteClimate,
            _=>throw new InvalidOperationException("Invalid reference state identity.")
        };
        return WithGenerationFlows(Settle(rows,household,kind,area,input.SourceId,plant.HeatingOwnerId,plant.PhysicalGeneration!.Backup?.OwnerId??"No backup installed",plant.DhwOwnerId,input.DistributionOwnerId,reference:true),generation.Months);
    }
    private static Receipt WithGenerationFlows(Receipt receipt,IReadOnlyList<H5050T59ReferenceGeneration.Month> heat)
    {
        MonthlyValues<EnergyKWh> H(Func<H5050T59ReferenceGeneration.Month,double> f)=>new(heat.Select(f));
        MonthlyValues<EnergyKWh> M(Func<Month,double> f)=>new(receipt.Months.Select(f));
        var flows=new Dictionary<string,MonthlyValues<EnergyKWh>>(StringComparer.Ordinal){
            ["SYS.CHP.REQUIRED_HEAT"]=H(x=>x.RequiredHeat),["SYS.CHP.HEAT"]=H(x=>x.Chp.HeatingKilowattHours),
            ["SYS.CHP.HYDROGEN_HHV"]=H(x=>x.Chp.FuelHhvKilowattHours),["SYS.CHP.ELECTRICITY"]=H(x=>x.Chp.GrossElectricityKilowattHours),
            ["SYS.CHP.REJECTED_HEAT"]=H(x=>x.Chp.RejectedHeatKilowattHours),["SYS.CHP.CONVERSION_LOSS"]=H(x=>x.Chp.ConversionAndStandbyLossKilowattHours),
            ["SYS.CHP.BACKUP_HEAT"]=H(x=>x.BackupHeat),["SYS.CHP.BACKUP_GAS_HHV"]=H(x=>x.BackupGasHhv),["SYS.CHP.BACKUP_LOSS"]=H(x=>x.BackupConversionLoss),
            ["SYS.CHP.UNSERVED_HEAT"]=H(x=>x.UnservedHeat),["SYS.CHP.AUXILIARY"]=M(x=>x.ChpAuxiliary),["SYS.CHP.BACKUP_AUXILIARY"]=M(x=>x.BackupAuxiliary),
            ["SYS.CHP.DISTRIBUTION_AUXILIARY"]=M(x=>x.DistributionAuxiliary),["SYS.CHP.DIRECT_USE"]=M(x=>x.MonthlyDirectUse),
            ["SYS.CHP.GRID_IMPORT"]=M(x=>x.MonthlyGridImport),["SYS.CHP.GRID_EXPORT"]=M(x=>x.MonthlyGridExport)
        };
        return receipt with{CandidateIndicators=receipt.CandidateIndicators with{SystemFlowMetrics=flows}};
    }
    private static Receipt Settle(Month[] rows,MonthlyValues<EnergyKWh> household,H5050ScenarioKind kind,double area,string source,string chpOwner,string backupOwner,string dhwOwner,string distributionOwner,bool reference=false)
    {
        MonthlyValues<EnergyKWh> Series(Func<Month,double> f)=>new(rows.Select(f).ToArray());
        var postings=H5050MonthlyServiceSettlement.SelectThermalServices(new H5050MonthlyEnergyFlow[]{
            new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Hydrogen,Series(m=>m.HydrogenHhv),chpOwner),
            new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,Series(m=>m.GasHhv),backupOwner)},
            new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,Series(m=>m.DhwElectricity),dhwOwner),
            new H5050MonthlyEnergyFlow[]{
            new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,Series(m=>m.DistributionAuxiliary),distributionOwner),
            new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,Series(m=>m.BackupAuxiliary),backupOwner),
            new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,Series(m=>m.ChpAuxiliary),chpOwner)});
        postings.PostRange(new H5050MonthlyEnergyFlow[]{
            new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,"H5050 household electricity"),
            new H5050MonthlyEnergyFlow(H5050EnergyUse.OnSiteGeneration,H5050EnergyCarrier.Electricity,Series(m=>m.GrossChpElectricity),chpOwner,true)});
        if(reference)postings.Post(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,Series(m=>m.DhwChargingAuxiliary),dhwOwner+"; DHW charging auxiliary",retainZero:true);
        var ledger=postings.Freeze();
        var heb=Series(m=>m.HydrogenHhv+m.GasHhv+m.DhwElectricity+m.DistributionAuxiliary+m.BackupAuxiliary+m.ChpAuxiliary+m.DhwChargingAuxiliary);
        var result=H5050MonthlyServiceSettlement.Calculate(new(kind,ledger,heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,area,false,(reference?"REF12H39 independent reference candidate monthly physical ledger; not a certificate: ":"REF12H38 candidate monthly physical ledger; not a certificate: ")+source));
        for(int i=0;i<12;i++){
            var m=rows[i];
            if(Math.Abs(result.TechnicalGridElectricityImport[i]-m.MonthlyGridImport)>1e-8||Math.Abs(result.TechnicalOnSiteElectricityExport[i]-m.MonthlyGridExport)>1e-8||Math.Abs(result.FinalEnergyDemand[i]-m.HydrogenHhv-m.GasHhv-m.MonthlyGridImport)>1e-8)
                throw new InvalidOperationException("REF12H38: H5050 carrier ledger disagreement.");
        }
        return new(source,Array.AsReadOnly(rows),result);
    }
}
