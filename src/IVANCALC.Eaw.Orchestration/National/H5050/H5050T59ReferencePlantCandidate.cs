using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Independently authored T59 reference plant components. An unassigned AP record is
/// not promoted to Ref or Zul by matching an output. DHW heat and HP drive are component values,
/// not a building HEB; recovery into the reference heating balance and backup remain open.</summary>
public sealed record H5050T59ReferencePlantCandidate(string SourceId,string StateAuthority,
    string HeatingOwnerId,string DhwOwnerId,double ChpBaseRatingKw,double ChpShare,
    double HeatingFlowCelsius,double HeatingReturnCelsius,double HeatingDistributionMetres,
    double HeatingRiserMetres,double HeatingBranchMetres,double DhwHeatPumpRatingKw,
    H5056DhwLossInput DhwLossInput,H5056HeatPumpConstructionPeriod DhwConstructionPeriod,
    H5056HeatPumpRuntimePolicy RuntimePolicy,
    H5056ComparisonClimateClasses? ReferenceClasses=null,H5056ComparisonClimateClasses? SiteClasses=null)
{
    public enum HeatingNetworkAuthority { OibPre2025Radiator }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public HeatingNetworkAuthority? ReferenceHeatingNetwork {get;init;}
    public enum DhwConversionAuthority { InstalledTable41, OibReferenceNoDhwModulationCredit }
    // Existing reference quality f0=0.36 (OIB RL6 section 8) and the existing REF5W
    // DHW no-modulation-credit convention. Explicit comparison policy, not source closure.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DhwConversionAuthority? ConversionAuthority {get;init;}
    // Explicit physical charging rating, not a DHW compressor rating or output-fit.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DhwChargingRatingKw {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050AllowableHwbDiagnostic.DesignBenchmark? AllowableBenchmark {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050T59ReferenceGeneration? PhysicalGeneration {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PublishDhwIntervals {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050T59ReferenceMonthlyCarrierSelection? MonthlyCarrierSelection {get;init;}
    public sealed record DhwInterval(int ClassLowerCelsius,double Hours,double RequiredHeat,double SourceCelsius,
        double CapacityKw,double RuntimeHours,double LoadFactor,double PartLoadFactor,double ModulationFactor,double Cop,
        double Drive,double EnvironmentalHeat);
    public sealed record DhwMonth(int Month,double Useful,double Emission,double Distribution,double Storage,
        double Recoverable,double RequiredBeforeAuxiliary,double? DriveCandidate,double? EnvironmentalCandidate,
        double? RuntimeHours,string? ConversionHold)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? StorageChargingAuxiliary {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<DhwInterval>? Intervals {get;init;}
    }
    public sealed record ClimateReceipt(ClimateBasis Basis,IReadOnlyList<DhwMonth> Months)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050T59ReferenceHeating.Receipt? Heating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050T59ReferenceGeneration.Receipt? Generation {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050T59MonthlyCarrierSettlement.Receipt? MonthlyCarrierSettlement {get;init;}
    }
    public sealed record Receipt(H5050T59ReferencePlantCandidate Plant,IReadOnlyList<ClimateReceipt> Climates)
    {
        public bool CompleteHeatingBalance=>false;
        public bool CompleteCarrierSettlement=>false;
        public bool StatutoryAdmission=>false;
    }
    public void Validate()
    {
        if(new[]{SourceId,StateAuthority,HeatingOwnerId,DhwOwnerId}.Any(string.IsNullOrWhiteSpace)||HeatingOwnerId==DhwOwnerId||
            !new[]{"Unassigned","Ref","Zul"}.Contains(StateAuthority)||DhwLossInput is null||string.IsNullOrWhiteSpace(DhwLossInput.Source)||
            new[]{ChpBaseRatingKw,ChpShare,HeatingFlowCelsius,HeatingReturnCelsius,DhwHeatPumpRatingKw}.Any(x=>!double.IsFinite(x)||x<=0)||ChpShare>1||HeatingFlowCelsius<=HeatingReturnCelsius||
            new[]{HeatingDistributionMetres,HeatingRiserMetres,HeatingBranchMetres}.Any(x=>!double.IsFinite(x)||x<0)||
            DhwLossInput.StorageType!=H5056DhwStorageType.IndirectHeatPumpPost1994||DhwLossInput.SystemUnitCount!=1||DhwLossInput.HasCirculation||!DhwLossInput.SingleFamilyHouse||!DhwLossInput.DistributionAndRiserApplicable||DhwLossInput.GrossFloorAreaPerSystemSquareMetres.HasValue||
            (DhwLossInput.CirculationDistributionLengthMetres??0)!=0||(DhwLossInput.CirculationRiserLengthMetres??0)!=0||
            DhwLossInput.StorageVolumeLitres is not double volume||!double.IsFinite(volume)||volume<=0||
            new[]{DhwLossInput.DistributionLengthMetres,DhwLossInput.RiserLengthMetres,DhwLossInput.BranchLengthMetres}.Any(x=>!x.HasValue||!double.IsFinite(x.Value)||x.Value<0)||
            DhwLossInput.StorageHasElectricImmersionHeater||DhwLossInput.StorageHasSolarRegister||DhwLossInput.LocalStorageUnitCount.HasValue||
            DhwLossInput.SourceTranscribed||DhwLossInput.ProjectDeclaredAndValidated||
            !Enum.IsDefined(DhwConstructionPeriod)||!Enum.IsDefined(RuntimePolicy))
            throw new InvalidOperationException("REF12H4: independent CHP/DHW owners and explicit reference topology required; no source-closure claim.");
        if(ReferenceHeatingNetwork.HasValue&&(!Enum.IsDefined(ReferenceHeatingNetwork.Value)||StateAuthority=="Unassigned") || (ReferenceHeatingNetwork.HasValue&&StateAuthority=="Zul")!=AllowableBenchmark.HasValue || AllowableBenchmark.HasValue&&!Enum.IsDefined(AllowableBenchmark.Value))
            throw new InvalidOperationException("REF12H5: Zul requires a separately declared allowable benchmark; Ref/Unassigned cannot supply one.");
        if(ConversionAuthority.HasValue&&(!Enum.IsDefined(ConversionAuthority.Value)||ConversionAuthority==DhwConversionAuthority.OibReferenceNoDhwModulationCredit&&StateAuthority=="Unassigned"))throw new InvalidOperationException("REF12H5 invalid reference conversion authority");
        if(DhwChargingRatingKw is double charging&&(!double.IsFinite(charging)||charging<=0))throw new InvalidOperationException("REF12H5 invalid DHW charging rating");
        PhysicalGeneration?.Validate(this);
        MonthlyCarrierSelection?.Validate(this);
        if((ReferenceClasses is null)!=(SiteClasses is null))throw new InvalidOperationException("REF12H4: both independent climate class declarations or neither required.");
        if(ReferenceClasses is not null){ReferenceClasses.RequireBasis(ClimateBasis.Reference);SiteClasses!.RequireBasis(ClimateBasis.Site);if(ReferenceClasses.SourceId==SiteClasses.SourceId||ReferenceEquals(ReferenceClasses.Hours,SiteClasses.Hours))throw new InvalidOperationException("REF12H4: independent climate provenance required.");ReferenceClasses.CopyHours();SiteClasses.CopyHours();}
    }
    internal ClimateReceipt Calculate(ClimateBasis basis,IReadOnlyList<H5056HeatingPeriodMonthResult> thermal,double gross,double net,CancellationToken token)
    {
        var losses=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhHydrogenFuelCell,DhwLossInput,gross,net,
            thermal.Select(m=>(double)m.CalendarDays).ToArray(),24,thermal.Select(m=>m.MonthlyMeanOutdoorTemperatureCelsius).ToArray(),20);
        var classes=(basis==ClimateBasis.Reference?ReferenceClasses:SiteClasses)?.CopyHours();
        var family=H5056HeatPumpSourceSinkFamily.OutdoorAirToWater;
        var referenceConversion=ConversionAuthority==DhwConversionAuthority.OibReferenceNoDhwModulationCredit;
        var quality=referenceConversion?0.36:H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,DhwConstructionPeriod);
        var months=new List<DhwMonth>();
        for(int i=0;i<12;i++){
            token.ThrowIfCancellationRequested();
            var useful=K.Eq8MonthlyUsefulDhw(21,gross,thermal[i].CalendarDays);
            var required=K.Eq38RequiredDhwEnergy(useful,losses.EmissionLosses[i],losses.DistributionLosses[i],losses.StorageLosses[i],0,0);
            double? drive=null,environment=null,runtime=null;string? hold="Independent hourly climate classes not declared; no HP conversion.";
            List<DhwInterval>? intervals=PublishDhwIntervals&&classes is not null?new():null;
            if(classes is not null){
                try{
                    double el=0,env=0,rt=0;var hours=classes[i].Sum();
                    if(Math.Abs(hours-thermal[i].CalendarDays*24)>1e-8)throw new InvalidOperationException("REF12H4: calendar mismatch");
                    for(int j=0;j<classes[i].Length;j++){
                        var h=classes[i][j];if(h==0)continue;var q=required*h/hours;
                        var source=H5056HeatPumpIntervalEquations.Table45SourceTemperatureCelsius(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,j-30+.5);
                        var cap=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(family,DhwHeatPumpRatingKw,losses.StorageMeanTemperatureCelsius,source);
                        var op=H5056HeatPumpRuntimeCalculator.Resolve(q,cap,h,RuntimePolicy);
                        var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,op.LoadFactor,DhwLossInput.StorageVolumeLitres!.Value,DhwHeatPumpRatingKw);
                        var energy=H5056HeatPumpIntervalEquations.CalculateEnergy(q,quality,losses.StorageMeanTemperatureCelsius,source,pl,referenceConversion?1:op.ModulationFactor);
                        el+=energy.DriveEnergyKilowattHours;env+=energy.EnvironmentalHeatKilowattHours;rt+=op.RuntimeHours;
                        intervals?.Add(new(j-30,h,q,source,cap,op.RuntimeHours,op.LoadFactor,pl,referenceConversion?1:op.ModulationFactor,energy.PartLoadCop,energy.DriveEnergyKilowattHours,energy.EnvironmentalHeatKilowattHours));
                    }
                    if(Math.Abs(el+env-required)>1e-8)throw new InvalidOperationException("REF12H4: HP component balance");
                    drive=el;environment=env;runtime=rt;hold="Component candidate only; DHW auxiliary recovery and reference heating coupling not settled.";
                }catch(InvalidOperationException ex){hold=ex.Message;intervals=null;}
            }
            var row=new DhwMonth(i+1,useful,losses.EmissionLosses[i],losses.DistributionLosses[i],losses.StorageLosses[i],losses.RecoverableLosses[i],required,drive,environment,runtime,hold);
            if(DhwChargingRatingKw is double rating)row=row with {StorageChargingAuxiliary=K.Eq227DhwStorageChargingPumpAuxiliary(net,K.Eq228Or230DhwDailyChargingRuntime(useful,thermal[i].CalendarDays,rating),thermal[i].CalendarDays)};
            if(intervals is not null)row=row with {Intervals=intervals.AsReadOnly()};
            months.Add(row);
        }
        return new(basis,months.AsReadOnly());
    }
}
