using IVANCALC.Eaw.Core.TechnicalSystems;
using Graph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Iso52016;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpSourceSemantics;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Recovered T59-AP convention, explicitly selected. Fixed local bare heating branch,
/// independent direct-electric DHW and gas backup. No fuel-cell fuel/electricity admission.
/// The effective auxiliary power is an optional declared AP witness, never a normative default.</summary>
public sealed record H5050T59ApSelection(ZoneId ZoneId,string SourceId,H5050T59ApSelection.EquipmentInput Equipment,
    double SiteDesignTemperatureCelsius)
{
    /// <summary>Explicit AP reporting convention, not a physical fuel type override.
    /// A caller must declare the authority separately from the auxiliary witness.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ApReportedGasAccountingSource {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5050T59ReferencePlantCandidate>? ReferencePlantCandidates {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050InstalledChpSelection? SeparatePhysicalChp {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050T59ActualPhysicalGeneration? ActualPhysicalGeneration {get;init;}
    public sealed record EquipmentInput(double GrossFloorAreaSquareMetres,double NetFloorAreaSquareMetres,
        double ChpBasePowerKilowatts,double ChpShare,double ChpHigherLowerRatio,
        double BackupPowerKilowatts,double BackupHigherLowerRatio,double BackupPumpAreaSquareMetres,
        double HeatingBranchMetres,double HeatingBranchDiameterMillimetres,double DhwBranchMetres,
        double DhwStorageLitres,double DhwStorageTemperatureCelsius,double? ApWitnessAuxiliaryPowerKilowatts=null,
        string? ApWitnessSource=null);
    public sealed record MonthReceipt(int Month,double Hwb,double HeatingEmission,double HeatingDistribution,
        double HeatingMeanTemperature,double HeatingRequired,double HistoricalChpSlot,double BackupHeat,
        double BackupLoss,double BackupRuntime,double HeatingSubtotal,double DirectElectricDhw,
        double CandidateAuxiliaryElectricity,double? WitnessAuxiliaryElectricity,double CandidateHeb,double? WitnessHeb,
        double BackupGasCandidate,double UnallocatedHeatingSubtotal)
    {
        public double? HydrogenImport=>null;
        public double? ChpGeneratedElectricity=>null;
        public bool CompleteCarrierSettlement=>false;
    }
    public sealed record ClimateReceipt(ClimateBasis Basis,IReadOnlyList<MonthReceipt> Months);
    public sealed record CarrierOwnershipMonth(int Month,double BackupGasCandidate,double DhwElectricity,
        double AuxiliaryElectricity,double UnallocatedCompatibilityHeating,double CompatibilityHeb,
        double? HydrogenImport,double? GrossChpElectricity,string AuxiliaryAuthority)
    {
        public bool IsComplete=>false;
    }
    public sealed record CarrierOwnershipClimate(ClimateBasis Basis,IReadOnlyList<CarrierOwnershipMonth> Months);
    public static IReadOnlyList<CarrierOwnershipClimate> DescribeCarrierOwnership(Receipt receipt)=>
        Array.AsReadOnly(receipt.Actual.Select(c=>new CarrierOwnershipClimate(c.Basis,Array.AsReadOnly(c.Months.Select(m=>
            new CarrierOwnershipMonth(m.Month,m.BackupGasCandidate,m.DirectElectricDhw,
                m.WitnessAuxiliaryElectricity??m.CandidateAuxiliaryElectricity,m.UnallocatedHeatingSubtotal,
                m.WitnessHeb??m.CandidateHeb,null,null,m.WitnessAuxiliaryElectricity.HasValue?"AP witness; not physical rating":"Table56 candidate; not AP parity")).ToArray()))).ToArray());

    public sealed record Receipt(string SourceId,string ZoneId,EquipmentInput Equipment,double SiteDesignTemperatureCelsius,IReadOnlyList<ClimateReceipt> Actual,
        string CarrierHold,string ReferenceHold,string AllowableHold)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050ScenarioResult>? ApReportedAccounting {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050T59ReferencePlantCandidate.Receipt>? ReferenceComponents {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050InstalledChpSelection.DispatchReceipt? SeparatePhysicalChp {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050T59ActualPhysicalGeneration.ClimateReceipt>? ActualPhysicalGeneration {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050AllowableHwbDiagnostic.Receipt? AllowableRkBenchmark {get;init;}
        public bool StatutoryAdmission=>false;
        public bool WholeBuildingSettlement=>false;
        public bool CompleteSixStateSettlement=>false;
    }
    /// <summary>One declaration authority for the authoring editor, persistence,
    /// graph binding and calculation. Project-specific applicability is checked
    /// separately during thermal input materialization.</summary>
    private const double InstalledSupply=70,InstalledReturn=55;

    private Graph.LocalPlant Plant(H5056ChpPhysicalDispatch.Equipment chp,H5050T59ReferenceGeneration.BackupEquipment? backup,
        H5056EnergyCarrier fuel,string distribution,string water,double volume,double supply,double ret,string controller,double? waterHp=null)
    {
        var machines=new List<Graph.HeatSource>{new(chp.GeneratorId,"CHP",fuel,chp.NominalThermalKilowatts,chp.SourceId)};
        if(backup is {} boiler)
            machines.Add(new(boiler.OwnerId,"BOILER",H5056EnergyCarrier.NaturalGas,boiler.ThermalRatingKw,boiler.SourceId));
        return new(ZoneId,distribution,supply,ret,machines.AsReadOnly(),water,volume,controller,waterHp);
    }

    public Graph.LocalPlant? InstalledPlant()
    {
        ValidateDeclaration();
        return ActualPhysicalGeneration is {} actual
            ?Plant(actual.Chp,actual.Backup,H5056EnergyCarrier.Hydrogen,actual.DistributionOwnerId,actual.DhwOwnerId,
                Equipment.DhwStorageLitres,InstalledSupply,InstalledReturn,actual.ControllerSourceId)
                with {ElectricCylinder=MaterializeCylinder(Equipment,actual.SourceId)}:null;
    }

    // Only the installed branch, immersion heater and insulated store are
    // declared. No imported calendar, target energy or reference water row.
    private static H5056DhwLossInput MaterializeCylinder(EquipmentInput equipment,string source)
    {
        var row=new H5056DhwLossInput(H5056DhwFittingType.TwoHandle,H5056DhwAccountingType.Individual,
            H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.None,false,
            H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.None,false,false,
            H5056DhwBranchMaterial.SteelOrUnknown,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,
            H5056DhwStorageType.DirectElectricPost1994,true,false,true,H5056PipeLocation.Conditioned,
            1,null,true,false,source,DistributionAndRiserApplicable:false)
            {StorageVolumeLitres=equipment.DhwStorageLitres,BranchLengthMetres=equipment.DhwBranchMetres};
        if(H5056DhwLossCatalog.StorageMeanTemperatureCelsius(row)!=equipment.DhwStorageTemperatureCelsius)
            throw new InvalidOperationException("Electric cylinder temperature differs from the declared storage class.");
        return row;
    }

    private static EawCanonicalGeneratorDispatch.Binding BindPlant(EawCalculationRequest source,Graph.LocalPlant plant,MonthlyServiceGraph? network=null)
    {
        if(network is null)
            _=MonthlyServiceGraph.Bind(source,out network,plant);
        var projection=network.Projection;
        var heat=network.Dispatch.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
        var water=network.Dispatch.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater);
        if(!projection.IsValid||heat.Path.CircuitIds.Single()!=plant.CircuitId||water.RequireSingleGenerator()!=plant.DhwGeneratorId||
            water.Candidates.Single().NominalKw!=plant.DhwHeatPumpKw||
            projection.Model.StorageUnits.Single(s=>s.Id==water.Path.StorageUnitIds.Single()).VolumeLitres!=plant.CylinderLitres)
            throw new InvalidOperationException("Physical heating network or DHW ownership mismatch.");
        return heat;
    }

    public void ValidateDeclaration()=>_=RequireDeclaration();

    private H5050T59ReferencePlantCandidate[] RequireDeclaration()
    {
        var e=Equipment;
        if(e is null||string.IsNullOrWhiteSpace(SourceId)||string.IsNullOrWhiteSpace(ZoneId.Value)||
            !double.IsFinite(SiteDesignTemperatureCelsius)||SiteDesignTemperatureCelsius>=20)
            throw new InvalidOperationException("REF12H2: declared local fuel-cell equipment, zone and site design authority required.");
        var positive=new[]{e.GrossFloorAreaSquareMetres,e.NetFloorAreaSquareMetres,e.ChpBasePowerKilowatts,e.ChpShare,e.ChpHigherLowerRatio,e.BackupPowerKilowatts,e.BackupHigherLowerRatio,e.HeatingBranchMetres,e.HeatingBranchDiameterMillimetres,e.DhwBranchMetres,e.DhwStorageLitres,e.DhwStorageTemperatureCelsius};
        if(positive.Any(x=>!double.IsFinite(x)||x<=0)||e.ChpShare>1||e.ChpHigherLowerRatio<1||e.BackupHigherLowerRatio<1||e.DhwStorageTemperatureCelsius!=65||e.BackupPumpAreaSquareMetres!=0||
            Math.Abs(e.NetFloorAreaSquareMetres-.8*e.GrossFloorAreaSquareMetres)>1e-8||
            (e.ApWitnessAuxiliaryPowerKilowatts is double w&&(!double.IsFinite(w)||w<0||string.IsNullOrWhiteSpace(e.ApWitnessSource)))||
            (e.ApWitnessAuxiliaryPowerKilowatts is null&&!string.IsNullOrWhiteSpace(e.ApWitnessSource)))
            throw new InvalidOperationException("REF12H2: unsupported or unproven physical AP topology/auxiliary input.");
        if(ApReportedGasAccountingSource is not null&&(string.IsNullOrWhiteSpace(ApReportedGasAccountingSource)||!e.ApWitnessAuxiliaryPowerKilowatts.HasValue))
            throw new InvalidOperationException("REF12H3: AP gas accounting requires an explicit reporting source and separate auxiliary witness.");
        var candidates=ReferencePlantCandidates?.ToArray()??Array.Empty<H5050T59ReferencePlantCandidate>();
        if(candidates.Any(c=>c is null)||candidates.Length>2||candidates.Select(c=>c.StateAuthority).Distinct().Count()!=candidates.Length||
            candidates.Select(c=>c.SourceId).Distinct().Count()!=candidates.Length||candidates.SelectMany(c=>new[]{c.HeatingOwnerId,c.DhwOwnerId}).Distinct().Count()!=2*candidates.Length||
            candidates.Any(c=>c.SourceId==SourceId)||candidates.Length>1&&candidates.Any(c=>c.StateAuthority=="Unassigned"))
            throw new InvalidOperationException("REF12H4: distinct reference equipment, state and provenance required.");
        foreach(var c in candidates)c.Validate();
        var ownerIds=candidates.SelectMany(c=>new[]{c.HeatingOwnerId,c.DhwOwnerId}.Concat(c.PhysicalGeneration?.Backup is {} b?new[]{b.OwnerId}:Array.Empty<string>()).Concat(c.MonthlyCarrierSelection is {} m?new[]{m.DistributionOwnerId}:Array.Empty<string>())).ToArray();
        if(ownerIds.Distinct(StringComparer.Ordinal).Count()!=ownerIds.Length)throw new InvalidOperationException("REF12H6: duplicate reference generator owner.");
        if(candidates.Where(c=>c.MonthlyCarrierSelection is not null).Select(c=>c.MonthlyCarrierSelection!.SourceId).Any(s=>new[]{SourceId,ApReportedGasAccountingSource,e.ApWitnessSource}.Contains(s)))
            throw new InvalidOperationException("REF12H39: AP reporting is not independent reference carrier authority.");
        ActualPhysicalGeneration?.Validate(this,ownerIds);
        return candidates;
    }

    // Declare thermal inputs and validate ownership without invoking any solver.
    internal sealed record ThermalInputs(H5050T59ApSelection Owner,EawCalculationRequest Original,
        IReadOnlyList<H5050T59ReferencePlantCandidate> Candidates,IReadOnlyList<EawCalculationRequest> Requests);
    internal ThermalInputs PrepareThermalInputs(EawCalculationRequest request)
    {
        var e=Equipment;
        if(e is null||string.IsNullOrWhiteSpace(SourceId)||!double.IsFinite(SiteDesignTemperatureCelsius)||SiteDesignTemperatureCelsius>=20||
            request.StopAfterBuildingDemandStage!=12||request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||
            request.Project.UseZones.Count!=1||request.Project.UseZones.Single().Id!=ZoneId||request.Project.UseZones.Single().IsCooled||!request.Project.UseZones.Single().IsHeated||request.Project.UseZones.Single().UsageProfileId.Value!="WG_1_2"||
            request.HeatingDhwDefinitions.Count!=1||request.HeatingDhwDefinitions.Single().ZoneId!=ZoneId||
            !H5056ResolvedHeatingEquipment.IsHydrogenFuelCell(request.HeatingDhwDefinitions.Single())||
            request.InstalledChpSelection is not null||request.InstalledPhysicalSelection is not null||request.InstalledCatalogInputs is not null||request.InstalledAirServiceSelection is not null||
            request.ActualReferenceMethod is not null||request.ReferenceComparisonMethod is not null||request.ComparisonReferenceVentilation||request.CatalogActualServicesOnly||
            request.ComparativeReferencePlant is not null||request.ComparativeAllowablePlant is not null||request.EnableApEquivalentRltCoolingComparison||request.EnableApEquivalentH5050Settlement||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled||request.SharedMonthlyPlan is not null||request.ClimateOverride is not null||request.MonthlyEnergyNeedOverride is not null||
            request.SiteDesignTemperature is not null||request.ActivateNativeEn48InNationalCalculate||request.NativeChpCandidates.Count!=0||request.NativeBoilerCandidates.Count!=0||request.NativeHeatPumpCandidates.Count!=0||request.NativeEn48HeatingCandidates.Count!=0||request.NativeDistrictEnergyCandidates.Count!=0||request.NativeSolarThermalPostingsByClimate.Count!=0||request.NativeSharedThermalServicePlansByClimate.Count!=0||request.NativeUnifiedStorageEvidenceByClimate.Count!=0||request.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0||request.NativeUnifiedSharedPlantBindingsByClimate.Count!=0||
            request.ExternalSystemEnergy!=new H5050ExternalSystemEnergy()||request.RltDefinitions.Count!=0||request.CoolingDefinitions.Count!=0||request.PhotovoltaicDefinitions.Count!=0||request.LightingDefinitions.Count!=0||
            request.NativeWindElectricalCandidates.Count!=0||request.NativeElectricalBusEvidence.Count!=0||request.NativeHourlyElectricalBusEvidence.Count!=0||request.NativeAhuElectricalPostings.Count!=0||request.UnifiedVentilationPostings.Count!=0||
            request.PreBalanceTransfers.LightingInputs.Count!=0||request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0||
            request.Project.ExternalBalanceTransfers.ZoneTransfers.Concat(request.PreBalanceTransfers.ExternalBalanceTransfers.ZoneTransfers).Any(t=>t.ZoneId!=ZoneId||t.LightingHeatGains.ToArray().Any(v=>v!=0))||
            request.HeatingDhwDefinitions.Single()!=new H5056HeatingDhwDefinition(ZoneId,request.HeatingDhwDefinitions.Single().Preset,request.HeatingDhwDefinitions.Single().SourceId)||
            request.NativeAcceptedHydronicPumpCandidates.Count!=0||request.NativeAcceptedLuminaireCandidates.Count!=0||request.NativeSharedHeatPumpPlantEvidence.Count!=0||request.NativeR13HvacGraph is not null||request.NativeFrozenPumps.Count!=0||request.NativePumpHourlySources.Count!=0||request.NativePumpHydraulicControls.Count!=0||request.NativeCircuitHydraulicControls.Count!=0||request.NativeR13HvacSourceYears.Count!=0||request.NativeHourlyCircuitSourceYears.Count!=0||request.NativeHourlyPumpThermalRoutings.Count!=0||request.NativeHourlyPumpOperatingPoints.Count!=0||request.NativePumpH5050Bindings.Count!=0||request.NativeElectricDeviceBindings.Count!=0||request.ExternalMonthlyConversionFactors.Count!=0||request.UseOibReferenceBoilerCoefficientsInAllowableScenarios)
            throw new InvalidOperationException("REF12H2: exclusive declared local AP fuel-cell compatibility topology required.");
        _=H505xPhysicalInputBinding.RequireLocalHeating(request,ZoneId);
        if(Math.Abs(e.GrossFloorAreaSquareMetres-request.Project.UseZones.Single().ConditionedGrossFloorAreaSquareMetres)>1e-8)
            throw new InvalidOperationException("REF12H2: declared equipment area differs from the physical project.");
        var candidates=RequireDeclaration();
        // Keep the installed generator in the building model. The recovered
        // comparison convention depends only on the instantaneous DHW network.
        var heating=request.HeatingDhwDefinitions.Single();
        var network=H5056DhwLossCatalog.InstantaneousResidentialNetwork();
        if(ActualPhysicalGeneration is {} actual)
            heating=heating with {DhwTopology=new H5056DhwPhysicalTopology(network,
                H5056DhwGeneratorConnection.IndependentDirectElectric,actual.DhwOwnerId,network.Source).Validate()};
        // Without a declared DHW owner only the thermal network is known.
        // Leave the actual fuel cell in place and withhold energy settlement.
        var requests=H5050MonthlyStateSchedule.InstalledStates(false).Select(state=>
            H5050MonthlyStateSchedule.MaterializeInstalled(request with {
                InstalledT59ApSelection=null,HeatingDhwDefinitions=new[]{heating},
                ThermalDhwNetwork=ActualPhysicalGeneration is null?network:null},state.Scenario)).ToArray();
        return new ThermalInputs(this,request,Array.AsReadOnly(candidates),Array.AsReadOnly(requests));
    }

    // Equipment calculations consume the two independently prepared states. They cannot
    // invoke Calculate, select a second plant, or publish a seed generator ledger.
    internal Receipt Complete(ThermalInputs inputs,IReadOnlyList<EawOrchestrationResult> states,CancellationToken token,MonthlyServiceGraph? installedNetwork=null)
    {
        if(!ReferenceEquals(inputs.Owner,this) || states.Count!=inputs.Requests.Count || states.Count!=2)
            throw new InvalidOperationException("REF16A HF3: T59 thermal-state ownership or coverage mismatch.");
        for(int i=0;i<states.Count;i++)
        {
            var state=states[i];
            if(!ReferenceEquals(state.Request,inputs.Requests[i]) || state.Climate?.Basis!=inputs.Requests[i].ClimateBasis ||
                state.H5050FinalEnergy is not null || state.H5056HeatingDhw is not null)
                throw new InvalidOperationException("REF16A HF3: T59 requires its own thermal-only state, without generator settlement.");
        }
        var request=inputs.Original;
        var e=Equipment;
        var candidates=inputs.Candidates.ToArray();
        var actualPlant=InstalledPlant();
        if(actualPlant is not null&&installedNetwork is null)
            _=MonthlyServiceGraph.Bind(request,out installedNetwork,actualPlant);
        var actualDispatch=actualPlant is null?null:BindPlant(request,actualPlant,installedNetwork);
        var referenceDispatch=candidates.Select(candidate=>{
            if(candidate.PhysicalGeneration is not {} generation||candidate.MonthlyCarrierSelection is not {} carrier)
                return null;
            var fuel=generation.ChpCarrier==H5050EnergyCarrier.Hydrogen?H5056EnergyCarrier.Hydrogen:H5056EnergyCarrier.NaturalGas;
            return BindPlant(request,Plant(generation.Chp,generation.Backup,fuel,carrier.DistributionOwnerId,candidate.DhwOwnerId,
                candidate.DhwLossInput.StorageVolumeLitres!.Value,candidate.HeatingFlowCelsius,candidate.HeatingReturnCelsius,
                generation.ControllerSourceId,candidate.DhwHeatPumpRatingKw));
        }).ToArray();
        var actualPhysical=new List<H5050T59ActualPhysicalGeneration.ClimateReceipt>(2);
        var componentResults=candidates.Select(_=>new List<H5050T59ReferencePlantCandidate.ClimateReceipt>()).ToArray();
        var allowableLt=new double?[candidates.Length];
        H5050AllowableHwbDiagnostic.Receipt? allowableRkBenchmark=null;
        var batch=new H5050MonthlyStateSchedule.Batch();
        ClimateReceipt Run(ClimateBasis basis)
        {
            token.ThrowIfCancellationRequested();
            var run=states.Single(s=>s.Request.ClimateBasis==basis);
            var periods=run.H5056HeatingPeriods?.Zones.SingleOrDefault();
            if(run.Exception is not null||periods is null||periods.ZoneId!=ZoneId||periods.ClimateBasis!=basis||periods.Months.Count!=12||run.Climate is null)
                throw new InvalidOperationException("REF12H2: independent building thermal basis unavailable.");
            var design=basis==ClimateBasis.Site?SiteDesignTemperatureCelsius:run.Climate.NormalOutdoorTemperatureCelsius;
            for(int i=0;i<candidates.Length;i++){
                var c=candidates[i];
                H5050T59ReferencePlantCandidate.ClimateReceipt EvaluateCandidate()
                {
                var water=c.Calculate(basis,periods.Months,e.GrossFloorAreaSquareMetres,e.NetFloorAreaSquareMetres,token);
                if(c.ReferenceHeatingNetwork.HasValue){
                    if(basis==ClimateBasis.Reference&&c.AllowableBenchmark is {} benchmark)
                    {
                        allowableRkBenchmark=H5050AllowableHwbDiagnostic.Calculate(run,benchmark,new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository()),true,"b9a-stop-01");
                        allowableLt[i]=allowableRkBenchmark.Iteration.TransmissionConductanceWattsPerKelvin;
                    }
                    var heating=H5050T59ReferenceHeating.Calculate(c,run,water.Months,allowableLt[i],e.GrossFloorAreaSquareMetres,e.NetFloorAreaSquareMetres,design,token);
                    water=water with {Heating=heating,Generation=c.PhysicalGeneration?.Calculate(c,heating,token,referenceDispatch[i])};
                    if(c.MonthlyCarrierSelection is {} settlement)
                        water=water with {MonthlyCarrierSettlement=H5050T59MonthlyCarrierSettlement.CalculateReference(request.Project,c,water,e.GrossFloorAreaSquareMetres,settlement)};
                }
                return water;
                }
                if(c.StateAuthority=="Unassigned")componentResults[i].Add(EvaluateCandidate());
                else
                {
                    var state=c.StateAuthority=="Ref"?EawReferenceCompatibleState.ReferenceVentilation:EawReferenceCompatibleState.Allowable;
                    componentResults[i].Add(batch.Evaluate(H5050MonthlyStateSchedule.Identity(state,basis),token,EvaluateCandidate,r=>H5050MonthlyStateSchedule.Identity(state,r.Basis)));
                }
            }
            var thermal=ResolvePhysicalService(e,periods.Months,design,token);
            if(ActualPhysicalGeneration is {} generation)
            {
                actualPhysical.Add(batch.Evaluate(H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,basis),token,()=>
                {
                    var plant=installedNetwork?.Plant??throw new InvalidOperationException("Missing connected CHP and DHW network.");
                    var inlets=plant.Resolve(request.HeatingDhwDefinitions.Single(),
                        new MonthlyValues<EnergyKWh>(thermal.Select(m=>m.Load.RequiredHeating)),
                        new MonthlyValues<EnergyKWh>(thermal.Select(m=>m.DhwInlet)),1);
                    var loads=thermal.Select((m,i)=>{
                        var q=inlets.Dhw[i];
                        if(Math.Abs(q+K.Eq54DirectElectricDhwGenerationLoss(q)-m.Load.DirectElectricDhw)>1e-8)
                            throw new InvalidOperationException("Water heater conversion differs from the connected inlet.");
                        return m.Load with {RequiredHeating=inlets.Heating[i]};
                    }).ToArray();
                    var physical=generation.Calculate(basis,loads,token,actualDispatch??throw new InvalidOperationException("Missing CHP binding."))
                        with {ConnectedInlets=inlets};
                    if(generation.MonthlyCarrierSettlementSource is {} settlementSource)
                        physical=physical with {MonthlyCarrierSettlement=H5050T59MonthlyCarrierSettlement.Calculate(request.Project,physical,e.GrossFloorAreaSquareMetres,settlementSource)};
                    return physical;
                },r=>H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,r.Basis)));
            }
            // Retain the independent historical witness, but never feed it into physical dispatch.
            return new ClimateReceipt(basis,DescribeHistoricalAccounting(e,thermal,token));
        }
        var receipt=new Receipt(SourceId,ZoneId.Value,e,SiteDesignTemperatureCelsius,H5050MonthlyStateSchedule.EvaluatePair(ClimateBasis.Reference,token,Run),
            "Historical split slot and witness auxiliary power do not establish physical hydrogen consumption or electricity generation; no H5050 posting.",
            candidates.Any(c=>c.StateAuthority=="Ref"&&c.ReferenceHeatingNetwork.HasValue)?"Independent Ref heating network executed; CHP conversion/carrier settlement remains open.":"Independent reference ventilation/plant not source materialized for this topology.",
            candidates.Any(c=>c.StateAuthority=="Zul"&&c.ReferenceHeatingNetwork.HasValue)?"Independent Zul heating network executed; CHP conversion/carrier settlement remains open.":"Independent maximum allowable plant not source materialized for this topology.");
        if(allowableRkBenchmark is not null)receipt=receipt with {AllowableRkBenchmark=allowableRkBenchmark};
        if(actualPhysical.Count>0)receipt=receipt with {ActualPhysicalGeneration=actualPhysical.AsReadOnly()};
        if(candidates.Length>0)receipt=receipt with {ReferenceComponents=Array.AsReadOnly(candidates.Select((c,i)=>new H5050T59ReferencePlantCandidate.Receipt(c,componentResults[i].AsReadOnly())).ToArray())};
        if(SeparatePhysicalChp is {} physical){
            if(physical.ZoneId!=ZoneId||physical.SourceId==SourceId||physical.SourceId==ApReportedGasAccountingSource||physical.SourceId==e.ApWitnessSource)
                throw new InvalidOperationException("REF12H4: separate physical CHP provenance required.");
            receipt=receipt with {SeparatePhysicalChp=physical.Calculate(request with {InstalledT59ApSelection=null},token)};
        }
        if(ApReportedGasAccountingSource is not null)
            receipt=receipt with {ApReportedAccounting=H5050T59ApReportedAccounting.Settle(request.Project,receipt,ApReportedGasAccountingSource)};
        return receipt;
    }
    private static IReadOnlyList<H5056PhysicalThermalOperation.LocalHydronicMonth> ResolvePhysicalService(
        EquipmentInput e,IReadOnlyList<H5056HeatingPeriodMonthResult> months,double design,CancellationToken token)
    {
        var first=months[0];
        double L=first.HeatTransferHeatingKilowattHours*1000/(first.CalendarDays*24*(20-first.MonthlyMeanOutdoorTemperatureCelsius));
        if(!double.IsFinite(L)||L<=0||!double.IsFinite(design)||design>=20)throw new InvalidOperationException("REF12H2 invalid thermal boundary");
        // Preserve the explicitly recovered legacy equipment convention at
        // materialization only. The physical operator is independent of T59.
        var em=H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.EfhHydrogenFuelCell);
        var equipment=new H5056PhysicalThermalOperation.LocalHydronicDhwEquipment(
            e.GrossFloorAreaSquareMetres,e.NetFloorAreaSquareMetres,21,24,20,
            H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(em.RoomControlType,em.EmitterType,em.HeatingCostAccountingType),
            e.HeatingBranchMetres,H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.None,e.HeatingBranchDiameterMillimetres),
            H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Branch,H5056PipeInsulationRatio.None,false),
            1.3,InstalledSupply,InstalledReturn,H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(H5056DhwFittingType.TwoHandle),0,
            e.DhwBranchMetres,H5056DhwLossCatalog.BranchTemperatureChangeLossWattsPerMetre(H5056DhwBranchMaterial.SteelOrUnknown),
            H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(H5056DhwStorageType.DirectElectricPost1994,e.DhwStorageLitres,e.NetFloorAreaSquareMetres),
            .48+.06,e.DhwStorageTemperatureCelsius);
        var rows=new List<H5056PhysicalThermalOperation.LocalHydronicMonth>(12);
        foreach(var p in months)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(H5056PhysicalThermalOperation.ResolveLocalHydronicDhwMonth(equipment,p.MonthNumber,p.CalendarDays,
                p.HeatTransferHeatingKilowattHours,p.BaseHeatGainsHeatingKilowattHours,
                p.NumericalParameterHeating??throw new InvalidOperationException("Missing numerical thermal parameter"),
                p.TimeConstantHeatingHours,p.MonthlyMeanOutdoorTemperatureCelsius,design,L));
        }
        return rows.AsReadOnly();
    }

 // Nonposting compatibility accounting. This projection has no numerical authority
 // over CHP dispatch, independent DHW delivery or the H5050 physical carrier ledger.
 private static IReadOnlyList<MonthReceipt> DescribeHistoricalAccounting(EquipmentInput e,IReadOnlyList<H5056PhysicalThermalOperation.LocalHydronicMonth> thermal,CancellationToken token)
 {
 var rows=new List<MonthReceipt>(12);
 var full=S.Table68FuelCellFullLoad(e.ChpBasePowerKilowatts*e.ChpShare);
 var boiler=K.Eq325To327BoilerDefaults(e.BackupPowerKilowatts,89,1,84,1,1.8,0);
 var mainPump=K.Table56HydronicPumpPowerKilowatts(e.NetFloorAreaSquareMetres,70,55,false);
 var backupPump=K.Table56HydronicPumpPowerKilowatts(e.BackupPumpAreaSquareMetres,70,55,false);
 var backupFan=K.Table57HeatingBurnerFanPowerKilowatts(e.BackupPowerKilowatts,false,false,true);
 foreach(var m in thermal)
 {
  token.ThrowIfCancellationRequested();
  int month=m.Load.MonthNumber;
  double hwb=m.BuildingHeatingNeed,emH=m.Emission,distH=m.Distribution,mean=m.Load.MeanCircuitCelsius,
      heat=m.Load.RequiredHeating,hours=m.Load.HeatingHours,dhwFinal=m.Load.DirectElectricDhw,baseCalendarHours=m.EquipmentFreeHeatingHours;
  // AP historical slot hypothesis: NOT a physically admitted CHP heat allocation.
  double slot=Math.Min(heat,S.Eq285CombinedLossNonModulating(e.ChpBasePowerKilowatts*e.ChpShare,hours,hours,e.ChpHigherLowerRatio,full.OverallEfficiency,0));
  double back=heat-slot, rt=K.Eq79HeatingBoilerRuntimeHours(back,e.BackupPowerKilowatts);
  double loss=hours>0?K.Eq87Or88ModulatingBoilerLoss(e.BackupPowerKilowatts,hours,K.Eq91Or117LoadFactor(back,hours,e.BackupPowerKilowatts),e.BackupHigherLowerRatio,boiler.Eta100,boiler.Eta30,K.Eq82Or83StandbyLossFraction(boiler.QbbPb,40,20)):0;
  double backAux=K.Eq243HydronicHeatingPumpAuxiliary(backupPump,rt)+K.Eq248Or249HeatingBoilerAuxiliary(backupFan,rt,true);
  double heatFinal=heat+slot+loss;
  // AP auxiliary structure inferred in preceding step, no stored AP monthly energy read.
  // A: no output-derived power, Table56 for both calendar and backup runtime terms.
  double candidateAux=K.Eq243HydronicHeatingPumpAuxiliary(mainPump,baseCalendarHours)+K.Eq243HydronicHeatingPumpAuxiliary(mainPump,rt);
  // B: witness only. The optional caller-declared effective auxiliary power is not an independent physical rating.
  double? witnessAux=e.ApWitnessAuxiliaryPowerKilowatts is double declared ? K.Eq243HydronicHeatingPumpAuxiliary(declared,baseCalendarHours)+K.Eq243HydronicHeatingPumpAuxiliary(mainPump,rt):null;
  double candidate=K.Eq14MonthlyHeatingEnergyDemand(heatFinal,dhwFinal,candidateAux);
  double? witness=witnessAux is double wa?K.Eq14MonthlyHeatingEnergyDemand(heatFinal,dhwFinal,wa):null;
  // Partial carrier attribution only. The gas candidate is computed from the backup heat and loss,
  // never from the entire AP heating subtotal. Keep unresolved CHP energy separate, not hydrogen.
  double gas=back+loss, unresolved=heatFinal-gas;
  if(new[]{candidate,gas,unresolved,dhwFinal,candidateAux}.Any(x=>!double.IsFinite(x)||x<0)||witness is double wh&&!double.IsFinite(wh))
      throw new InvalidOperationException("REF12H2 invalid monthly compatibility balance");
  rows.Add(new(month,hwb,emH,distH,mean,heat,slot,back,loss,rt,heatFinal,dhwFinal,candidateAux,witnessAux,candidate,witness,gas,unresolved));
 }
 return rows.AsReadOnly();
 }
}
