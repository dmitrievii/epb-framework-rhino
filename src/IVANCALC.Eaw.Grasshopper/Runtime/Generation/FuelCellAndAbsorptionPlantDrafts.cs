using System.ComponentModel;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Existing central absorption operator; one aggregate residential zone with independent local cylinders.</summary>
public sealed class GasAbsorptionDraft
{
    public string Source {get;set;}="";
    public double? DesignOutdoorTemperatureCelsius {get;set;}
    public double? NominalThermalKilowatts {get;set;}
    public int? LocalDhwCylinderCount {get;set;}
    public string Build(EawZoneAssignmentPlan plan)
    {
        if(plan.IsPlaceholder||plan.Rows.Count!=1||plan.Rows[0].UseProfileId!="WG_10_PLUS")throw new InvalidOperationException("Central gas absorption starter requires one aggregate WG_10_PLUS zone.");
        if(string.IsNullOrWhiteSpace(Source)||DesignOutdoorTemperatureCelsius is not double nat||NominalThermalKilowatts is not double kw||!double.IsFinite(kw)||kw<=0||LocalDhwCylinderCount is not int count||count<=0)throw new ArgumentException("Declare design temperature, generator capacity, local cylinder count and source.");
        var e=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.MfhGasHeatPump);
        var dhw=e.Dhw! with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageLocation=H5056PipeLocation.Unconditioned,DistributionAndRiserApplicable=false,LocalStorageUnitCount=count,GrossFloorAreaPerSystemSquareMetres=null,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=Source};
        var selection=new H5056InstalledPhysicalSelection(new ZoneId(plan.Rows[0].ZoneId),Source,e,new H5056InstalledCatalogInputs(Source,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,nat),new H5056SystemOverrides(NominalHeatingPowerKilowatts:kw),DhwTopology:new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"ZM-"+Guid.NewGuid().ToString("N"),Source),HeatingDistribution:new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:Source));
        H5056PhysicalOperatorResolution.ValidateBoundRows(selection.Materialize());return InstalledEquipmentAuthoring.Serialize(selection);
    }
}

/// <summary>Historical AP-compatible fuel-cell/backup/electric-DHW contract. Not an independent hydrogen
/// carrier settlement. No default AP witness or reference candidates invented.</summary>
public sealed class FuelCellDraft
{
    public string Source {get;set;}="";
    public double? DesignOutdoorTemperatureCelsius {get;set;}
    public double? GrossFloorAreaSquareMetres {get;set;}
    public double? NetFloorAreaSquareMetres {get;set;}
    public double? ChpBasePowerKilowatts {get;set;}
    public double? ChpShare {get;set;}
    public double? ChpHigherLowerRatio {get;set;}
    public double? BackupPowerKilowatts {get;set;}
    public double? BackupHigherLowerRatio {get;set;}
    [ReadOnly(true)] public double BackupPumpAreaSquareMetres => 0;
    public double? HeatingBranchMetres {get;set;}
    public double? HeatingBranchDiameterMillimetres {get;set;}
    public double? DhwBranchMetres {get;set;}
    public double? DhwStorageLitres {get;set;}
    [ReadOnly(true)] public double DhwStorageTemperatureCelsius =>65;
    [Category("Optional AP reporting — not physical rating")] public double? ApWitnessAuxiliaryPowerKilowatts {get;set;}
    [Category("Optional AP reporting — not physical rating")] public string ApWitnessSource {get;set;}="";
    [Category("Optional AP reporting — not physical rating")] public string ApReportedGasAccountingSource {get;set;}="";
    // Explicit independent engineering authority. No default physical coefficients from AP reporting.
    [Category("Actual physical generation — optional")] public bool DeclareActualPhysicalGeneration {get;set;}
    [Category("Actual physical generation — optional")] public string PhysicalGenerationSource {get;set;}="";
    [Category("Actual physical generation — optional")] public string ControllerSource {get;set;}="";
    [Category("Actual physical generation — optional")] public string ChpPhysicalId {get;set;}="";
    [Category("Actual physical generation — optional")] public string ChpPerformanceSource {get;set;}="";
    [Category("Actual physical generation — optional")] public double? ChpOverallEfficiencyLhv {get;set;}
    [Category("Actual physical generation — optional")] public double? ChpElectricalEfficiencyLhv {get;set;}
    [Category("Actual physical generation — optional")] public double? ChpThermalEfficiencyLhv {get;set;}
    [Category("Actual physical generation — optional")] public double? ChpStandbyFuelKilowatts {get;set;}
    [Category("Actual physical generation — optional")] public double? ChpAuxiliaryKilowatts {get;set;}
    [Category("Actual physical generation — optional")] public bool ChpHotStandbyDuringHeating {get;set;}
    [Category("Actual physical backup — optional")] public bool DeclarePhysicalBackup {get;set;}
    [Category("Actual physical backup — optional")] public string BackupPhysicalId {get;set;}="";
    [Category("Actual physical backup — optional")] public string BackupPerformanceSource {get;set;}="";
    [Category("Actual physical backup — optional")] public double? BackupPhysicalRatingKilowatts {get;set;}
    [Category("Actual physical backup — optional")] public double? BackupEta100 {get;set;}
    [Category("Actual physical backup — optional")] public double? BackupEta30 {get;set;}
    [Category("Actual physical backup — optional")] public double? BackupTestStandbyFraction {get;set;}
    [Category("Actual physical backup — optional")] public double? BackupAmbientCelsius {get;set;}
    [Category("Actual physical backup — optional")] public double? BackupAuxiliaryKilowatts {get;set;}
    [Category("Actual physical generation — optional")] public string DistributionPhysicalId {get;set;}="";
    [Category("Actual physical generation — optional")] public string DhwPhysicalId {get;set;}="";
    [Category("Actual physical generation — optional")] public double? DistributionPumpKilowatts {get;set;}
    [Category("Actual physical generation — optional"),Description("Independent monthly settlement source; blank retains physical dispatch only. Not statutory admission.")] public string MonthlyCarrierSettlementSource {get;set;}="";
    [Category("Independent comparative physical plants"),Description("Expand to declare a separate Ref physical plant. No statutory admission.")]
    public T59ReferenceDraft RefPlant {get;}=new();
    [Category("Independent comparative physical plants"),Description("Expand to declare a separate Zul physical plant. No statutory admission.")]
    public T59ReferenceDraft ZulPlant {get;}=new();
    public string Build(EawZoneAssignmentPlan plan)
    {
        if(plan.IsPlaceholder||plan.Rows.Count!=1||plan.Rows[0].UseProfileId!="WG_1_2")throw new InvalidOperationException("Fuel-cell compatibility starter requires one WG_1_2 zone.");
        double R(double? v,string n)=>v is double x&&double.IsFinite(x)?x:throw new ArgumentException("Declare "+n+".");
        var e=new H5050T59ApSelection.EquipmentInput(R(GrossFloorAreaSquareMetres,"gross floor area"),R(NetFloorAreaSquareMetres,"net floor area"),R(ChpBasePowerKilowatts,"CHP base power"),R(ChpShare,"CHP share"),R(ChpHigherLowerRatio,"CHP heating-value ratio"),R(BackupPowerKilowatts,"backup capacity"),R(BackupHigherLowerRatio,"backup heating-value ratio"),BackupPumpAreaSquareMetres,R(HeatingBranchMetres,"heating branch length"),R(HeatingBranchDiameterMillimetres,"branch diameter"),R(DhwBranchMetres,"DHW branch length"),R(DhwStorageLitres,"DHW cylinder volume"),DhwStorageTemperatureCelsius,ApWitnessAuxiliaryPowerKilowatts,string.IsNullOrWhiteSpace(ApWitnessSource)?null:ApWitnessSource);
        var s=new H5050T59ApSelection(new ZoneId(plan.Rows[0].ZoneId),Source,e,R(DesignOutdoorTemperatureCelsius,"design temperature")){ApReportedGasAccountingSource=string.IsNullOrWhiteSpace(ApReportedGasAccountingSource)?null:ApReportedGasAccountingSource};
        if(DeclarePhysicalBackup&&!DeclareActualPhysicalGeneration)throw new ArgumentException("Physical backup requires an independently declared Actual physical generation contract.");
        if(DeclareActualPhysicalGeneration){
            // Rated thermal output and heating-value ratios share the already declared physical nameplate authority.
            var chp=new H5056ChpPhysicalDispatch.Equipment(ChpPhysicalId,ChpPerformanceSource,e.ChpBasePowerKilowatts*e.ChpShare,
                new H5056ChpEfficiencyPoint(R(ChpOverallEfficiencyLhv,"CHP overall LHV efficiency"),R(ChpElectricalEfficiencyLhv,"CHP electrical LHV efficiency"),R(ChpThermalEfficiencyLhv,"CHP thermal LHV efficiency")),null,e.ChpHigherLowerRatio,R(ChpStandbyFuelKilowatts,"CHP standby fuel power"),R(ChpAuxiliaryKilowatts,"CHP auxiliary power"));
            H5050T59ReferenceGeneration.BackupEquipment? backup=DeclarePhysicalBackup?new(BackupPhysicalId,BackupPerformanceSource,R(BackupPhysicalRatingKilowatts,"backup physical rating"),e.BackupHigherLowerRatio,R(BackupEta100,"backup full-load efficiency"),R(BackupEta30,"backup part-load efficiency"),R(BackupTestStandbyFraction,"backup standby test loss"),R(BackupAmbientCelsius,"backup ambient temperature"),R(BackupAuxiliaryKilowatts,"backup auxiliary power")):null;
            s=s with {ActualPhysicalGeneration=new H5050T59ActualPhysicalGeneration(PhysicalGenerationSource,ControllerSource,chp,backup,ChpHotStandbyDuringHeating,DistributionPhysicalId,DhwPhysicalId,R(DistributionPumpKilowatts,"distribution pump power")){MonthlyCarrierSettlementSource=string.IsNullOrWhiteSpace(MonthlyCarrierSettlementSource)?null:MonthlyCarrierSettlementSource}};
        }
        var candidates=new List<H5050T59ReferencePlantCandidate>();
        if(RefPlant.Enabled)candidates.Add(RefPlant.Build("Ref"));
        if(ZulPlant.Enabled)candidates.Add(ZulPlant.Build("Zul"));
        if(candidates.Count>0)s=s with {ReferencePlantCandidates=candidates.AsReadOnly()};
        _=T59AuthoringRuntime.Attach(plan,s);return T59AuthoringRuntime.Serialize(s);
    }
}

/// <summary>Independent candidate declaration using the already supported REF12H4-H39 topology.
/// No installed-rating fallback, AP result targeting, or statutory admission.</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class T59ReferenceDraft
{
    public bool Enabled {get;set;}
    [Category("Plant")] public string SourceId {get;set;}="";
    [Category("Plant")] public string HeatingOwnerId {get;set;}="";
    [Category("Plant")] public string DhwOwnerId {get;set;}="";
    [Category("Plant")] public double? ChpBaseRatingKw {get;set;}
    [Category("Plant")] public double? ChpShare {get;set;}
    [Category("Plant")] public double? HeatingFlowCelsius {get;set;}
    [Category("Plant")] public double? HeatingReturnCelsius {get;set;}
    [Category("Plant")] public double? HeatingDistributionMetres {get;set;}
    [Category("Plant")] public double? HeatingRiserMetres {get;set;}
    [Category("Plant")] public double? HeatingBranchMetres {get;set;}
    [Category("Plant")] public double? DhwHeatPumpRatingKw {get;set;}
    [Category("Plant")] public double? DhwChargingRatingKw {get;set;}
    [Category("Plant")] public H5056HeatPumpConstructionPeriod? DhwConstructionPeriod {get;set;}
    [Category("Plant")] public H5056HeatPumpRuntimePolicy? RuntimePolicy {get;set;}
    [Category("Plant")] public H5050T59ReferencePlantCandidate.HeatingNetworkAuthority? ReferenceHeatingNetwork {get;set;}
    [Category("Plant")] public H5050T59ReferencePlantCandidate.DhwConversionAuthority? ConversionAuthority {get;set;}
    [Category("Plant")] public H5050AllowableHwbDiagnostic.DesignBenchmark? AllowableBenchmark {get;set;}
    [Category("Plant")] public bool PublishDhwIntervals {get;set;}
    [Category("DHW")] public string DhwSource {get;set;}="";
    [Category("DHW")] public H5056DhwFittingType? FittingType {get;set;}
    [Category("DHW")] public H5056DhwAccountingType? AccountingType {get;set;}
    [Category("DHW")] public H5056PipeLocation? DistributionLocation {get;set;}
    [Category("DHW")] public H5056PipeInsulationRatio? DistributionInsulation {get;set;}
    [Category("DHW")] public bool? DistributionFittingsInsulated {get;set;}
    [Category("DHW")] public H5056PipeLocation? RiserLocation {get;set;}
    [Category("DHW")] public H5056PipeInsulationRatio? RiserInsulation {get;set;}
    [Category("DHW")] public bool? RiserFittingsInsulated {get;set;}
    [Category("DHW")] public H5056DhwBranchMaterial? BranchMaterial {get;set;}
    [Category("DHW")] public bool? StorageConnectionsInsulated {get;set;}
    [Category("DHW")] public H5056PipeLocation? StorageLocation {get;set;}
    [Category("DHW")] public double? DistributionLengthMetres {get;set;}
    [Category("DHW")] public double? RiserLengthMetres {get;set;}
    [Category("DHW")] public double? BranchLengthMetres {get;set;}
    [Category("DHW")] public double? StorageVolumeLitres {get;set;}
    [Category("Independent climate")] public string ReferenceClassesFile {get;set;}="";
    [Category("Independent climate")] public string ReferenceClassesSource {get;set;}="";
    [Category("Independent climate")] public string SiteClassesFile {get;set;}="";
    [Category("Independent climate")] public string SiteClassesSource {get;set;}="";
    [Category("Independent climate")] public ClimateAuthority.Format ReferenceClimateFormat {get;set;}
    [Category("Independent climate")] public ClimateAuthority.Format SiteClimateFormat {get;set;}
    [Category("Physical generation")] public string GenerationSource {get;set;}="";
    [Category("Physical generation")] public string ControllerSource {get;set;}="";
    [Category("Physical generation")] public string ChpPerformanceSource {get;set;}="";
    [Category("Physical generation")] public H5050EnergyCarrier? ChpCarrier {get;set;}
    [Category("Physical generation")] public double? ChpOverallEfficiency {get;set;}
    [Category("Physical generation")] public double? ChpElectricalEfficiency {get;set;}
    [Category("Physical generation")] public double? ChpThermalEfficiency {get;set;}
    [Category("Physical generation")] public double? ChpHigherLowerRatio {get;set;}
    [Category("Physical generation")] public double? ChpStandbyFuelKilowatts {get;set;}
    [Category("Physical generation")] public double? ChpAuxiliaryKilowatts {get;set;}
    [Category("Physical generation")] public bool? ChpHotStandbyDuringHeating {get;set;}
    [Category("Backup")] public bool DeclareBackup {get;set;}
    [Category("Backup")] public string BackupOwnerId {get;set;}="";
    [Category("Backup")] public string BackupSource {get;set;}="";
    [Category("Backup")] public double? BackupRatingKw {get;set;}
    [Category("Backup")] public double? BackupHigherLowerRatio {get;set;}
    [Category("Backup")] public double? BackupEta100 {get;set;}
    [Category("Backup")] public double? BackupEta30 {get;set;}
    [Category("Backup")] public double? BackupTestStandbyFraction {get;set;}
    [Category("Backup")] public double? BackupAmbientCelsius {get;set;}
    [Category("Backup")] public double? BackupAuxiliaryKw {get;set;}
    [Category("Monthly carrier settlement")] public string SettlementSource {get;set;}="";
    [Category("Monthly carrier settlement")] public string DistributionOwnerId {get;set;}="";
    [Category("Monthly carrier settlement")] public double? DistributionPumpKilowatts {get;set;}
    public override string ToString()=>Enabled?"Declared — expand properties":"Not declared — expand to enable";
    public H5050T59ReferencePlantCandidate Build(string state)
    {
        if(!Enabled||state is not ("Ref" or "Zul"))throw new ArgumentException("Enable an independent Ref or Zul declaration.");
        T R<T>(T? value,string name) where T:struct =>value??throw new ArgumentException(state+": declare "+name);
        var rk=ClimateAuthority.Read(ReferenceClassesFile,ReferenceClassesSource,ClimateBasis.Reference,ReferenceClimateFormat);
        var sk=ClimateAuthority.Read(SiteClassesFile,SiteClassesSource,ClimateBasis.Site,SiteClimateFormat);
        ClimateAuthority.RequireIndependent(rk,sk);
        var dhw=new H5056DhwLossInput(R(FittingType,nameof(FittingType)),R(AccountingType,nameof(AccountingType)),R(DistributionLocation,nameof(DistributionLocation)),R(DistributionInsulation,nameof(DistributionInsulation)),R(DistributionFittingsInsulated,nameof(DistributionFittingsInsulated)),R(RiserLocation,nameof(RiserLocation)),R(RiserInsulation,nameof(RiserInsulation)),R(RiserFittingsInsulated,nameof(RiserFittingsInsulated)),false,R(BranchMaterial,nameof(BranchMaterial)),H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,H5056DhwStorageType.IndirectHeatPumpPost1994,false,false,R(StorageConnectionsInsulated,nameof(StorageConnectionsInsulated)),R(StorageLocation,nameof(StorageLocation)),1,null,true,false,DhwSource){DistributionLengthMetres=DistributionLengthMetres,RiserLengthMetres=RiserLengthMetres,BranchLengthMetres=BranchLengthMetres,StorageVolumeLitres=StorageVolumeLitres};
        var rating=R(ChpBaseRatingKw,nameof(ChpBaseRatingKw));var share=R(ChpShare,nameof(ChpShare));
        var chp=new H5056ChpPhysicalDispatch.Equipment(HeatingOwnerId,ChpPerformanceSource,rating*share,new H5056ChpEfficiencyPoint(R(ChpOverallEfficiency,nameof(ChpOverallEfficiency)),R(ChpElectricalEfficiency,nameof(ChpElectricalEfficiency)),R(ChpThermalEfficiency,nameof(ChpThermalEfficiency))),null,R(ChpHigherLowerRatio,nameof(ChpHigherLowerRatio)),R(ChpStandbyFuelKilowatts,nameof(ChpStandbyFuelKilowatts)),R(ChpAuxiliaryKilowatts,nameof(ChpAuxiliaryKilowatts)));
        var backup=DeclareBackup?new H5050T59ReferenceGeneration.BackupEquipment(BackupOwnerId,BackupSource,R(BackupRatingKw,nameof(BackupRatingKw)),R(BackupHigherLowerRatio,nameof(BackupHigherLowerRatio)),R(BackupEta100,nameof(BackupEta100)),R(BackupEta30,nameof(BackupEta30)),R(BackupTestStandbyFraction,nameof(BackupTestStandbyFraction)),R(BackupAmbientCelsius,nameof(BackupAmbientCelsius)),R(BackupAuxiliaryKw,nameof(BackupAuxiliaryKw))):null;
        var candidate=new H5050T59ReferencePlantCandidate(SourceId,state,HeatingOwnerId,DhwOwnerId,rating,share,R(HeatingFlowCelsius,nameof(HeatingFlowCelsius)),R(HeatingReturnCelsius,nameof(HeatingReturnCelsius)),R(HeatingDistributionMetres,nameof(HeatingDistributionMetres)),R(HeatingRiserMetres,nameof(HeatingRiserMetres)),R(HeatingBranchMetres,nameof(HeatingBranchMetres)),R(DhwHeatPumpRatingKw,nameof(DhwHeatPumpRatingKw)),dhw,R(DhwConstructionPeriod,nameof(DhwConstructionPeriod)),R(RuntimePolicy,nameof(RuntimePolicy)),rk,sk){ReferenceHeatingNetwork=R(ReferenceHeatingNetwork,nameof(ReferenceHeatingNetwork)),ConversionAuthority=R(ConversionAuthority,nameof(ConversionAuthority)),DhwChargingRatingKw=DhwChargingRatingKw,AllowableBenchmark=AllowableBenchmark,PhysicalGeneration=new H5050T59ReferenceGeneration(GenerationSource,ControllerSource,R(ChpCarrier,nameof(ChpCarrier)),chp,backup,R(ChpHotStandbyDuringHeating,nameof(ChpHotStandbyDuringHeating))),PublishDhwIntervals=PublishDhwIntervals,MonthlyCarrierSelection=new H5050T59ReferenceMonthlyCarrierSelection(SettlementSource,DistributionOwnerId,R(DistributionPumpKilowatts,nameof(DistributionPumpKilowatts)))};
        candidate.Validate();return candidate;
    }
}
