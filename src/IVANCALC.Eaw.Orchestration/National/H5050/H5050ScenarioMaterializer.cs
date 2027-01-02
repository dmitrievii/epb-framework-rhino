using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// H 5050-1 internal six-state materializer reconstructed from the alpha.8 contract and extended in
/// alpha.9 so H 5057, H 5058 and H 5050 equation-(4) BSB are executed inside every state.
/// No H 5050-2 validation target is read by this class.
/// </summary>
internal sealed class H5050ScenarioMaterializer
{
    // The common plant owns its actual energy through the native monthly transaction.
    // Reuse only the existing reference-building and maximum-transmission operators;
    // never re-enter CalculateState's exclusive-zone technical-system calculation.

    public H5050Result Materialize(
        EawCalculationRequest request,
        EawProject effectiveProject,
        BuildingGeometryResult geometry,
        H5059LightingResult? lighting,
        H5056DhwPreBalanceResult? h5056Pre,
        H5057RltResult? h5057Pre,
        IUsageProfileService profiles,
        At2025ClimateDataRepository repository,
        IReadOnlyList<H5058CoolingDefinition>? resolvedCoolingDefinitions = null,
        CancellationToken cancellationToken = default,ICollection<MonthlyServiceConvergence>? convergence=null,
        IDictionary<H5050ScenarioKind,string>? serviceHolds=null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(effectiveProject);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(repository);
        var factorResolver = ResolveConversionFactorResolver(request);
        var physicalCoolingDefinitions = resolvedCoolingDefinitions ?? request.CoolingDefinitions;

        // REF11A: use the same airflow authority as the upstream physical preparation.
        var physicalRltTransfers = request.NationalServices is not null && h5057Pre is not null &&
            request.PreBalanceTransfers.RltAirChangeTransfers.Count==0
            ? H5057RltCalculator.BuildingHeatingTransfers(effectiveProject,request.RltDefinitions,profiles,h5057Pre)
            : h5057Pre?.AirChangeTransfers ?? request.PreBalanceTransfers.RltAirChangeTransfers;
        var resolvedVentilationIds = physicalRltTransfers.Select(x => x.VentilationId).ToHashSet();
        var missingMechanicalAirflow = effectiveProject.VentilationDefinitions.Where(x =>
            x.Mode != VentilationMode.Natural && (!x.MechanicalAirFlowCubicMetresPerHour.HasValue ||
            !double.IsFinite(x.MechanicalAirFlowCubicMetresPerHour.Value) || x.MechanicalAirFlowCubicMetresPerHour.Value <= 0)).ToArray();
        var validationOptions = new IVANCALC.Eaw.Core.Validation.EawProjectValidationOptions(
            AllowNonResidentialMechanicalAirflowToBeResolvedByH5057:
                effectiveProject.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
                missingMechanicalAirflow.Length > 0 && missingMechanicalAirflow.All(x => resolvedVentilationIds.Contains(x.Id)));
        var prepared = EawProjectPreparationService.Prepare(effectiveProject, validationOptions);
        if (!prepared.IsReadyForCalculation)
            throw new InvalidOperationException("The H 5050 scenario set cannot be materialized because the effective project is not calculation-ready.");

        var lightingInputs = BuildLightingInputs(request, lighting);
        // Preserve the installed lighting for Actual and the physical Ref cooling basis.
        var zul = AllowableElectricity.Resolve(request, effectiveProject, profiles, physicalCoolingDefinitions);
        var allowableLightingInputs = zul?.Gains ?? lightingInputs;
        var transmissionOptions = new TransmissionCalculationOptions(
            TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
            request.Policies.ThermalBridgeMethod,
            request.Policies.NegativeLinearBridgePolicy);
        var realTransmission = Require<TransmissionConductanceResult>(
            new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry, transmissionOptions), "transmission");

        // H 5050 §7.2.7 is a calculation-state transform, not a mutation of the physical NWG project.
        // The raw reference monthly Qh remains the B 8110-6-2 Fall-2 oracle quantity; the 3/(V/BGF)
        // normalization is retained separately for downstream H 5050 requirement/reporting semantics.
        var referenceDemandView = ResolveReferenceDemandView(effectiveProject,profiles);
        var referenceDemandProject = referenceDemandView.CalculationProject;
        var referencePrepared = referenceDemandView.IsNwgResidentialAnalogue
            ? EawProjectPreparationService.Prepare(referenceDemandProject, validationOptions)
            : prepared;
        if (!referencePrepared.IsReadyForCalculation)
            throw new InvalidOperationException("The H 5050 §7.2.7 reference-demand calculation view is not calculation-ready.");
        var referenceGeometry = referenceDemandView.IsNwgResidentialAnalogue
            ? Require<BuildingGeometryResult>(new B8110GeometryCalculator().Calculate(referencePrepared), "reference geometry")
            : geometry;
        var referenceTransmission = referenceDemandView.IsNwgResidentialAnalogue
            ? Require<TransmissionConductanceResult>(
                new B8110TransmissionConductanceCalculator().Calculate(referencePrepared, referenceGeometry, transmissionOptions),
                "reference transmission")
            : realTransmission;
        var referenceLightingInputs = referenceDemandView.IsNwgResidentialAnalogue
            ? Array.Empty<ZoneAnnualLightingEnergyInput>()
            : lightingInputs;

        // H 5050 maximum-transmission iteration is performed without recoverable DHW gains.
        // The real/ref/zul gain-state identifier conflict remains explicit in the AT2025 profile; Phase 2
        // does not fabricate a source resolution for it.
        // Eq.(10) must evaluate the H 5050 allowable/reference-demand state on the same
        // usage/shading calculation basis as §7.2.7. For NWG this is the residential-analogue
        // reference-demand view, not the physical OFFICE/EDUCATION/etc. use profile.
        var allowableIterationProject = RemoveRecoverableDhwGains(referenceDemandProject);
        var allowablePrepared = EawProjectPreparationService.Prepare(allowableIterationProject, validationOptions);
        if (!allowablePrepared.IsReadyForCalculation)
            throw new InvalidOperationException("The H 5050 allowable-transmission iteration project is not calculation-ready.");

        // Solve the H 5050 maximum-transmission state once under reference climate + reference ventilation;
        // the same physical L_T,max is then evaluated under site climate for state 6.
        var realVentilationSeed = Require<VentilationConductanceResult>(new B8110VentilationConductanceCalculator(profiles).Calculate(
            prepared, geometry, new VentilationCalculationOptions(nonResidentialRltTransfers: physicalRltTransfers)), "ventilation seed");
        var referenceClimate = ResolveClimate(request, effectiveProject, ClimateBasis.Reference, repository);
        var referenceVentilationForReferenceDemand = H5050ReferenceVentilationCalculator.Resolve(
            realVentilationSeed, effectiveProject, profiles, referenceDemandProject.RegulatoryContext.BuildingCategory);
        // Two distinct Eq.(9) ventilation objects are required for the NWG allowable path.
        // The Eq.(10) iteration is evaluated on the §7.2.7 residential-analogue prepared project,
        // while the final Allowable state is evaluated on the physical project with scaled LT.
        // B 8110-6-1 validates that the ventilation result and prepared-project categories match,
        // so reusing either object across both states is an invalid cross-state shortcut.
        var referenceVentilationForAllowableIteration = H5050ReferenceVentilationCalculator.Resolve(
            realVentilationSeed, effectiveProject, profiles, referenceDemandProject.RegulatoryContext.BuildingCategory);
        var referenceVentilationForAllowableState = H5050ReferenceVentilationCalculator.Resolve(
            realVentilationSeed, effectiveProject, profiles, effectiveProject.RegulatoryContext.BuildingCategory);
        // The direct physical path must retain the assessment benchmark already
        // used by the qualified installed, ordinary gas, air and shared designs.
        // Do not silently fall back to the earlier new-building requirement
        // when the declared design is TightenedNewBuilding. Historical replay
        // and non-national callers retain their original explicit policy.
        var tightenedAllowable=request.NationalServices is not null &&
            H505xPhysicalInputBinding.ResolveAssessmentBenchmark(effectiveProject)==H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding;
        var allowableIteration = SolveMaximumTransmission(
            request, effectiveProject, allowablePrepared, geometry, realTransmission,
            referenceVentilationForAllowableIteration, referenceClimate, referenceLightingInputs, profiles,
            tightenedNewBuilding:tightenedAllowable);
        if (!allowableIteration.Converged)
            throw new InvalidOperationException(
                $"H 5050 Eq.(10) maximum-transmission iteration did not converge: LT={allowableIteration.TransmissionConductanceWattsPerKelvin:G17} W/K; " +
                $"target HWB={allowableIteration.TargetAnnualHeatingDemand:G17}; achieved HWB={allowableIteration.AchievedAnnualHeatingDemand:G17}; " +
                $"absolute residual={allowableIteration.AbsoluteDemandResidual:G17}; relative residual={allowableIteration.RelativeDemandResidual:G17}; " +
                allowableIteration.FailureReason);
        // The residential analogue owns LT,max only. For a heating-only
        // non-residential building with declared natural ventilation, the
        // HEB balance uses the physical monthly air conductances (REF5Y).
        // Keep Eq.9 for RefVent, the HWB iteration and mechanical systems.
        var naturalHeatingBoundary=request.NationalServices is not null &&
            effectiveProject.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
            effectiveProject.VentilationDefinitions.Count>0 &&
            effectiveProject.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural) &&
            request.RltDefinitions.Count==0 && request.PreBalanceTransfers.RltAirChangeTransfers.Count==0 &&
            physicalCoolingDefinitions.Count==0 && effectiveProject.UseZones.All(z=>!z.IsCooled);
        var allowableServiceVentilation=naturalHeatingBoundary
            ? realVentilationSeed : referenceVentilationForAllowableState;
        var allowableScale = allowableIteration.TransmissionConductanceWattsPerKelvin /
                             Math.Max(1e-12, realTransmission.TotalTransmissionConductanceHeatingWattsPerKelvin);
        var allowableTransmission = ScaleTransmission(realTransmission, allowableScale);

        // Complete the paired HP equipment design before claiming either final
        // allowable state. The preparation transaction never posts state energy.
        // Separate direct-electric water and space benchmarks keep distinct
        // owners and independently executed thermal and recovery boundaries.
        EawProject? pairedHpProject=null;
        // Resolve SK weather once. Only installed services inherit a design
        // point supplied solely by their equipment. Keep explicit project NAT.
        var installedOnly=request.NationalServices is not null && request.SiteDesignTemperature is {InstalledOnly:true};
        var allowableSiteClimate=ResolveClimate(installedOnly ? request with {SiteDesignTemperature=null} : request,
            effectiveProject,ClimateBasis.Site,repository);
        var installedSiteClimate=installedOnly ? request.SiteDesignTemperature!.Apply(allowableSiteClimate) : allowableSiteClimate;
        var preparedHpPlants=new Dictionary<(H5050ScenarioKind Kind,bool Space),H5050ReferencePlantReceipt>();
        var rkDenominator=allowableIteration.TargetAnnualHeatingDemand*effectiveProject.Building.ConditionedGrossFloorAreaSquareMetres;
        if(request.NationalServices is not null&&request.ClimateOverride is null&&
           request.HeatingDhwDefinitions.Count==1&&
           StateFirstDependencyHold(request,effectiveProject,physicalCoolingDefinitions) is null&&
           (request.RltDefinitions.Count!=0||request.PreBalanceTransfers.RltAirChangeTransfers.Count==0))
        {
            var plan=request.NationalServices.ReferencePlan(request.HeatingDhwDefinitions.Single(),
                effectiveProject.RegulatoryContext.BuildingCategory);
            if((plan.DirectElectricBenchmark is not null||plan.ReferenceGenerator==H5050ReferenceGenerator.AirWaterHeatPump)&&
               MaterializeIndependentAirBoundary(effectiveProject,allowableServiceVentilation,request.RltDefinitions,profiles) is {} hpProject)
            {
                pairedHpProject=hpProject;

                bool split=plan is {DirectHeatingExpenditure:false,DirectDhwExpenditure:true,
                    DirectElectricBenchmark:{HeatingApplies:false,DhwApplies:true}};
                // Eq70-77 selects the branch from the real envelope in the same climate.
                // Rebuild its physical operands without running or reading an installed plant.
                var boundaries=new Dictionary<ClimateBasis,Func<MonthlyDemandResult,MonthlyDemandResult>>();
                Func<MonthlyDemandResult,MonthlyDemandResult>? Boundary(ClimateBasis basis)
                {
                    if((plan.DirectElectricBenchmark is not {HeatingApplies:true}&&
                        plan.ReferenceGenerator!=H5050ReferenceGenerator.AirWaterHeatPump)||
                       effectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||
                       effectiveProject.UseZones.Count!=1)return null;
                    if(boundaries.TryGetValue(basis,out var cached))return cached;
                    // Use the real envelope with the independent plant's natural air boundary.
                    // Installed heat recovery would suppress shoulder-season classes.
                    var envelope=EawProjectPreparationService.Prepare(hpProject);
                    var airBasis=Require<VentilationConductanceResult>(new B8110VentilationConductanceCalculator(profiles)
                        .Calculate(envelope,geometry,new VentilationCalculationOptions()),"HP natural ventilation");
                    var real=EvaluateAllowableDemand(request,envelope,realTransmission,airBasis,
                        basis==ClimateBasis.Reference?referenceClimate:allowableSiteClimate,lightingInputs,profiles,
                        applyInstalledEmitters:true).Zones.Single();
                    var water=h5056Pre?.Zones.Single(z=>z.ZoneId==real.ZoneId).RecoverableDhwLossesKilowattHours
                        ??throw new InvalidOperationException("Missing real DHW pre-balance for Eq70.");
                    MonthlyDemandResult Apply(MonthlyDemandResult input)
                    {
                        var z=input.Zones.Single();
                        if(z.ZoneId!=real.ZoneId)throw new InvalidOperationException("Eq70 zone mismatch.");
                        var months=Enumerable.Range(0,12).Select(m=>H5050B12LGainBoundary.CalculateForReference(
                            m+1,real.HeatTransferHeating[m],real.HeatGainsHeating[m],real.HeatGainsHeating[m]-water[m],
                            z.HeatTransferHeating[m],z.HeatGainsHeating[m],z.NumericalParameterHeating[m])).ToArray();
                        var heat=new MonthlyValues<EnergyKWh>(months.Select(x=>x.RequiredHeat));
                        var updated=z with {
                            GainLossRatioHeating=new MonthlyValues<DimensionlessFraction>(months.Select(x=>x.AllowableGamma)),
                            UtilizationFactorHeating=new MonthlyValues<DimensionlessFraction>(months.Select(x=>x.Utilization)),
                            HeatingBranchByMonth=months.Select(x=>x.Branch+" H5050 Zul").ToArray(),
                            HeatingDemand=heat,AnnualHeatingDemandKilowattHours=heat.AnnualSum};
                        return input with {Zones=new[]{updated},HeatingDemand=heat,AnnualHeatingDemandKilowattHours=heat.AnnualSum};
                    }
                    boundaries.Add(basis,Apply);
                    return Apply;
                }
                PreparePair(plan,false,split);
                if(split&&plan.ReferenceGenerator==H5050ReferenceGenerator.AirWaterHeatPump)
                    PreparePair(plan with {DirectElectricBenchmark=null,DirectDhwExpenditure=false},true,true);
                void PreparePair(H5050ReferenceEquipmentPlan servicePlan,bool space,bool scoped)
                {
                    H5050ReferencePlantReceipt Run(ClimateBasis basis,double? floor=null,H5050ReferencePlantReceipt? design=null)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var kind=H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Allowable,basis);
                        return IndependentReferencePlant(request,hpProject,allowableTransmission,allowableServiceVentilation,
                            basis==ClimateBasis.Reference?referenceClimate:allowableSiteClimate,allowableLightingInputs,profiles,new[]{servicePlan},
                            basis==ClimateBasis.Reference?rkDenominator:null,stateCooling:physicalCoolingDefinitions,
                            cancellationToken:cancellationToken,serviceScope:scoped?kind+(space?".SPACE":".DHW"):null,
                            pairedCapacityFloor:floor,heatingBoundary:Boundary(basis),hpDesignBasis:design is null?null:(hpProject.UseZones.Single().Id,design));
                    }
                    bool Ready(H5050ReferencePlantReceipt plant)=>plant is {
                        Status:"CALCULATED_CONDITIONAL",ReferenceTechnology:"AirWaterHeatPump",CapacitySizedExecution:true,
                        ConnectedInlets:not null,HeatPumpCapacityDesign:not null,CombinedRatingKw:>0,
                        IndependentRecoveryPasses:>=2,IndependentRecoveryResidualKwh:<=1e-6,
                        IndependentHeatingResidualKwh:<=1e-6};
                    // The RK plant owns the Eq43/76/103 design rating. SK
                    // calculates its own inlets and interval duty at that same
                    // design; only an actual operating-capacity requirement can
                    // extend the common rating, never a second SK design load.
                    var rk=Run(ClimateBasis.Reference);
                    var sk=Run(ClimateBasis.Site,design:Ready(rk)?rk:null);
                    var localRk=rk;
                    var localSk=sk;
                    string? hold=null;
                    if(Ready(rk)&&Ready(sk))
                    {
                        var design=rk;
                        // Re-materialize both independent service networks after
                        // any capacity extension, including rating-dependent
                        // losses. Accept only a common, verified physical rating.
                        for(int attempt=0;attempt<64;attempt++)
                        {
                            var floor=Math.Max(rk.CombinedRatingKw!.Value,sk.CombinedRatingKw!.Value);
                            var sizedRk=rk.CombinedRatingKw==floor?rk:Run(ClimateBasis.Reference,floor,design);
                            var sizedSk=sk.CombinedRatingKw==floor?sk:Run(ClimateBasis.Site,floor,design);
                            if(Ready(sizedRk)&&Ready(sizedSk)&&sizedRk.CombinedRatingKw==floor&&sizedSk.CombinedRatingKw==floor&&
                               sizedRk.ReferenceAreaM2==sizedSk.ReferenceAreaM2&&sizedRk.DhwCirculation==sizedSk.DhwCirculation&&
                               sizedRk.HeatPumpCapacityDesign!.Sizing.DesignCandidateKw==sizedSk.HeatPumpCapacityDesign!.Sizing.DesignCandidateKw&&
                               !ReferenceEquals(sizedRk.ConnectedInlets,sizedSk.ConnectedInlets))
                            {
                                // H 5050-1 §7.5.3 keeps the envelope and ventilation
                                // basis. Each hypothetical plant starts at the same
                                // RK design and grows only for its own interval duty.
                                // Retain the fully executed common-size pair for
                                // capacity verification, separate from settlement.
                                rk=localRk with {CommonCapacityCheck=sizedRk with {PairedHeatPumpCapacityKw=floor}};
                                sk=localSk with {CommonCapacityCheck=sizedSk with {PairedHeatPumpCapacityKw=floor}};
                                break;
                            }
                            if(!Ready(sizedRk)||!Ready(sizedSk)||
                               Math.Max(sizedRk.CombinedRatingKw!.Value,sizedSk.CombinedRatingKw!.Value)<=floor||attempt==63)
                            {
                                hold="Paired reference HP rematerialization incomplete: RK="+sizedRk.Status+"; SK="+sizedSk.Status+
                                    "; "+sizedRk.Detail+" | "+sizedSk.Detail;
                                break;
                            }
                            rk=sizedRk;sk=sizedSk;
                        }
                    }
                    else hold="Paired reference HP preparation incomplete: RK="+rk.Status+"; SK="+sk.Status;
                    if(hold is not null)
                    {
                        rk=rk with {PairedHeatPumpCapacityHold=hold};
                        sk=sk with {PairedHeatPumpCapacityHold=hold};
                    }
                    preparedHpPlants.Add((H5050ScenarioKind.AllowableReferenceClimate,space),rk);
                    preparedHpPlants.Add((H5050ScenarioKind.AllowableSiteClimate,space),sk);
                }
            }
        }

        var inputs = new List<H5050ScenarioInput>(6);
        var stateBatch=new H5050MonthlyStateSchedule.Batch();
        H5050ServiceHoldException? firstHold=null;
        void ExecuteState(H5050ScenarioKind kind,ClimateResult climate,Func<H5050ScenarioInput> calculate)
        {
            ValidateNativeClimate(kind,climate,request.ClimateOverride);
            try
            {
                var result=stateBatch.Evaluate(kind,cancellationToken,calculate,value=>value.Scenario);
                if(request.NationalServices is not null)
                {
                    // After all state-local settlement (including absorption
                    // feedback), use the exact same carrier ledger in charts.
                    var metrics=result.SystemFlowMetrics.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
                    metrics["SYS.HEATING.GENERATOR_FINAL"]=H5050EnergyFlowFactory.GeneratorServiceEnergy(result.Ledger,H5050EnergyUse.SpaceHeating);
                    metrics["SYS.DHW.GENERATOR_FINAL"]=H5050EnergyFlowFactory.GeneratorServiceEnergy(result.Ledger,H5050EnergyUse.DomesticHotWater);
                    result=result with {SystemFlowMetrics=metrics};
                }
                inputs.Add(result);
            }
            catch(H5050ServiceHoldException hold) when(serviceHolds is not null && hold.Scenario==kind &&
                (request.NationalServices is not null || hold is H5050ServiceCapacityHoldException))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if(convergence?.Any(c=>c.Scenario==kind)==true)
                    throw new InvalidOperationException("Held state already supplied a service ledger.",hold);
                firstHold??=hold;
                serviceHolds.Add(kind,hold.Message);
            }
        }
        foreach (var climateBasis in H5050MonthlyStateSchedule.Climates())
        {
            var climate = climateBasis == ClimateBasis.Reference ? referenceClimate : installedSiteClimate;
            var realKind = H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,climateBasis);
            var refKind = H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.ReferenceVentilation,climateBasis);
            var allowableKind = H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Allowable,climateBasis);

            ExecuteState(realKind,climate,()=>CalculateState(
                request, effectiveProject, prepared, geometry, realTransmission, realVentilationSeed,
                climate, lightingInputs, lighting, h5056Pre, h5057Pre, profiles, physicalCoolingDefinitions, realKind,
                H5050ReferenceDemandConventions.CreateReferenceDemandView(effectiveProject) with
                {
                    CalculationProject = effectiveProject,
                    IsNwgResidentialAnalogue = false,
                    ReferenceUsageProfileId = null,
                    ReferenceHeatingShadingFactor = null,
                    ComputedReferenceHeatingDemandHeightFactor = 1.0,
                    AllowableBenchmarkHeightFactor = 1.0,
                    SourceNote = "Real state: no residential-analogue transform."
                },cancellationToken:cancellationToken,convergence:convergence));

            ExecuteState(refKind,climate,()=>CalculateState(
                request, effectiveProject, referencePrepared, referenceGeometry, referenceTransmission,
                referenceVentilationForReferenceDemand, climate, referenceLightingInputs, lighting,
                h5056Pre, h5057Pre, profiles, physicalCoolingDefinitions, refKind, referenceDemandView,
                cancellationToken:cancellationToken,convergence:convergence,
                physicalReferenceCoolingBasis:request.NationalServices is not null&&referenceDemandView.IsNwgResidentialAnalogue
                    ?(realTransmission,referenceVentilationForAllowableState,lightingInputs):null));

            var allowableClimate=climateBasis==ClimateBasis.Reference?referenceClimate:allowableSiteClimate;
            ExecuteState(allowableKind,allowableClimate,()=>CalculateState(
                request, effectiveProject, prepared, geometry, allowableTransmission,
                allowableServiceVentilation, allowableClimate, allowableLightingInputs, zul is null ? lighting : null,
                h5056Pre, h5057Pre, profiles, physicalCoolingDefinitions, allowableKind,
                H5050ReferenceDemandConventions.CreateReferenceDemandView(effectiveProject) with
                {
                    CalculationProject = effectiveProject,
                    IsNwgResidentialAnalogue = false,
                    ReferenceUsageProfileId = null,
                    ReferenceHeatingShadingFactor = null,
                    ComputedReferenceHeatingDemandHeightFactor = 1.0,
                    AllowableBenchmarkHeightFactor = effectiveProject.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                        ? H5050ReferenceDemandConventions.AllowableBenchmarkHeightFactor(
                            effectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,
                            effectiveProject.Building.ConditionedGrossVolumeCubicMetres)
                        : 1.0,
                    SourceNote = "Allowable LT state: gain-state source conflict remains explicit; only the building-specific allowable benchmark height factor is resolved."
                }, climateBasis == ClimateBasis.Reference ? allowableIteration.TargetAnnualHeatingDemand * effectiveProject.Building.ConditionedGrossFloorAreaSquareMetres : null,cancellationToken,convergence,
                rkDesign:request.NationalServices is not null&&request.ClimateOverride is null&&climateBasis==ClimateBasis.Site
                    ?inputs.SingleOrDefault(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate)?.ReferenceRequirementBoundary:null,
                pairedHpProject:pairedHpProject,preparedHpPlants:preparedHpPlants, zul:zul));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if(inputs.Count==0&&firstHold is not null)throw firstHold;
        if(firstHold is not null&&(!Enum.GetValues<H5050ScenarioKind>().All(k=>
            serviceHolds!.ContainsKey(k)!=inputs.Any(x=>x.Scenario==k))||inputs.Count+serviceHolds!.Count!=6))
            throw new InvalidOperationException("Each state must supply exactly one service outcome.");

        // Stage J.3 executes at the ORIGINAL H5050 materialization boundary, before
        // indicator conversion, so this replaces existing national source rows once.
        // It can never re-use SITE receipts for REFERENCE or allowable benchmark states.
        var unified=request.UnifiedVentilationPostings;
        var nativeAhu=request.NativeAhuElectricalPostings;
        if(unified.Count>0 && nativeAhu.Count>0)
            throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: two physical fan posting paths are not allowed");
        if(unified.Count>0)
        {
            if(unified.Select(x=>x.Scenario).Distinct().Count()!=unified.Count ||
               unified.Any(x=>x.Scenario is not
                   (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)))
                throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: duplicate or non-real fan source scenario");
            foreach(var x in unified)
            {
                var index=inputs.FindIndex(y=>y.Scenario==x.Scenario);
                if(index<0)throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: national climate input not materialized");
                inputs[index]=H5050UnifiedVentilationEnergy.Commit(inputs[index],x.Fans).Input;
            }
        }
        if(nativeAhu.Count>0)
        {
            if(nativeAhu.Select(x=>x.Scenario).Distinct().Count()!=nativeAhu.Count ||
               nativeAhu.Any(x=>x.Scenario is not
                   (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)))
                throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: duplicate or non-real scenario physical AHU receipts");
            foreach(var x in nativeAhu)
            {
                var index=inputs.FindIndex(y=>y.Scenario==x.Scenario);
                if(index<0)
                    throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: AHU physical climate not materialized");
                inputs[index]=H5050NativeAhuAtomicPosting.Commit(inputs[index],x.Devices,x.Bindings).Input;
            }
        }
        // A partial energy set cannot supply a compliance comparison.
        var requirements = firstHold is null ? BuildRequirements(request, effectiveProject, geometry, inputs, factorResolver)
            : Array.Empty<H5050RequirementResult>();
        return new H5050FinalEnergyCalculator().CalculateScenarioSet(
            effectiveProject.RegulatoryContext.BuildingCategory,
            geometry.CharacteristicLengthMetres,
            inputs,
            requirements,
            factorResolver);
    }

    // REF11V: bind the independently executed allowable operator to the rows
    // entering the national scenario. The old REF6E candidate is not a substitute.
    // Numerical service/carrier closure does not grant statutory admission.
    internal static H5050ScenarioResult BindIndependentAllowable(
        H5050ScenarioResult state, H5050MaximumReferenceDiagnostic.Receipt reference,
        H5056HeatingDhwDefinition installed, BuildingCategory category)
    {
        if (state.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate) ||
            state.Scenario != reference.Scenario.Scenario || state.IsComplete || reference.StatutoryAdmission ||
            reference.MixedServiceComparison is not null || reference.Heating.Zones.Count != 1 ||
            reference.Definition.ZoneId != installed.ZoneId ||
            !state.HeatingEnergyDemand.ToArray().SequenceEqual(reference.ComparisonHeatingEnergyDemand) ||
            !ReferenceEquals(state.Ledger, reference.CarrierLedger))
            throw new InvalidOperationException("REF11V: independent allowable source identity mismatch.");
        var z = reference.Heating.Zones.Single();
        var flows = state.Ledger.Flows.Where(f => f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary).ToArray();
        if (flows.Length == 0 || flows.Any(f => f.IsExport || f.EnergyKilowattHours.ToArray().Any(v => !double.IsFinite(v) || v < 0)) ||
            Enumerable.Range(0,12).Any(m => Math.Abs(flows.Sum(f => f.EnergyKilowattHours[m])-state.HeatingEnergyDemand[m]) > 1e-6) ||
            state.Ledger.Flows.Any(f => f.Use is H5050EnergyUse.SharedHeatingDhwPlant or H5050EnergyUse.Ventilation))
            throw new InvalidOperationException("REF11V: allowable independent heating/DHW ownership is not closed.");
        var plan = H5050ReferenceEquipmentPlanner.Resolve(installed,category);
        var plant = new H5050ReferencePlantReceipt("INDEPENDENT_LEDGER_SETTLED_NONSTATUTORY",
            "Executed reference plant from the existing reference operator; heating/DHW rows are the rows entering this H5050 state, not an additive ledger. Source and statutory admission remain open.")
        {
            ReferenceTechnology = reference.Definition.GeneratorClassification is { GeneratorKind: H5056GeneratorKind.HeatPump, HeatPumpSourceSinkFamily: H5056HeatPumpSourceSinkFamily.OutdoorAirToWater } ? "AirWaterHeatPump" : reference.Definition.Preset.ToString(),
            RatingAuthority = reference.SiteRating?.Authority ?? "Existing independent reference operator; no new sizing authority asserted.",
            HeatingRatingKw = reference.HeatingPowerKw, DhwRatingKw = reference.DhwPowerKw,
            CombinedRatingKw = reference.CombinedPowerKw,
            Heb = state.HeatingEnergyDemand.ToArray(),
            UsefulHeating = z.UsefulSpaceHeatingDemandKilowattHours.ToArray(),
            UsefulDhw = z.UsefulDhwHeatDemandKilowattHours.ToArray(),
            RecoverableDhw = reference.PreBalance.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray(),
            ElectricityHeating = z.Ledger.GenerationFinalEnergyElectricityHeating.ToArray(),
            ElectricityDhw = z.Ledger.GenerationFinalEnergyElectricityDhw.ToArray(),
            AuxiliaryHeating = z.Ledger.AuxiliaryEnergyHeating.ToArray(),
            AuxiliaryDhw = z.Ledger.AuxiliaryEnergyDhw.ToArray(),
            AllowableHeatingDenominatorKwh = state.Scenario == H5050ScenarioKind.AllowableReferenceClimate ? reference.AllowableBenchmark?.TargetHwb * state.GrossFloorAreaSquareMetres : null,
            ConditionalHeatingLedger = new H5050EnergyCarrierLedger(Array.AsReadOnly(flows)),
        };
        // REF12C: publish resolved physical evidence for the existing local gas operator.
        // No AP data, case numbers or validation targets enter the solver.
        if (category == BuildingCategory.SingleFamilyHouse &&
            H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(installed) &&
            plan.ReferenceGenerator == H5050ReferenceGenerator.GasCondensing &&
            reference.Definition.HeatingDistributionAuthoring is { DesignFlowTemperatureCelsius: double flow, DesignReturnTemperatureCelsius: double ret } distribution &&
            reference.Definition.HeatingEmissionAuthoring is {} emission &&
            reference.Definition.DhwTopology is {} topology && z.DhwLosses is {} loss &&
            reference.Heating.HeatingPeriods?.Zones.SingleOrDefault() is {} periods && z.HeatingGeneration is {} generation &&
            installed.DhwTopology is {} actualDhw)
        {
            var d = topology.LossInput;
            var circulationMatches = d.HasCirculation == actualDhw.LossInput.HasCirculation;
            var definedMatches = reference.Definition.Preset == H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 &&
                reference.Definition.UseOibReferenceBoilerCoefficients &&
                reference.Definition.HeatingStorageAuthoring is null && reference.Definition.StorageTopology.Count == 0 &&
                generation.Months.Count == 12 && generation.Months.All(m => m.Modulating) &&
                flow == plan.FlowCelsius && ret == plan.ReturnCelsius &&
                emission.EmitterType == plan.Emitter && emission.RoomControlType == plan.RoomControl &&
                distribution.DistributionLocation == plan.DistributionPlacement && distribution.RiserLocation == plan.RiserPlacement &&
                distribution.DistributionInsulation == H5056PipeInsulationRatio.EqualDiameterPre2025 &&
                distribution.RiserInsulation == H5056PipeInsulationRatio.EqualDiameterPre2025 &&
                distribution.BranchInsulation == H5056PipeInsulationRatio.OneThird &&
                distribution.DistributionFittingsInsulated == true && distribution.RiserFittingsInsulated == true &&
                distribution.BranchFittingsInsulated == true && distribution.SharedTwoPipeDistribution == false &&
                topology.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator &&
                d.StorageType == plan.DhwStorage && d.StorageLocation == plan.DhwStoragePlacement && d.StorageConnectionsInsulated &&
                d.BranchMaterial == plan.BranchMaterial && d.FittingType == plan.DhwFitting &&
                d.DistributionLocation == plan.DistributionPlacement && d.RiserLocation == plan.RiserPlacement &&
                d.DistributionInsulation == H5056PipeInsulationRatio.EqualDiameterPre2025 &&
                d.RiserInsulation == H5056PipeInsulationRatio.EqualDiameterPre2025 && d.DistributionFittingsInsulated && d.RiserFittingsInsulated &&
                loss.StorageVolumePerSystemLitres > 0 && loss.SystemUnitCount == 1;
            var holds = z.Readiness.OpenFindings.ToList();
            if (!definedMatches) holds.Add("OIB_REFERENCE_DEFINED_TOPOLOGY_MISMATCH");
            if (!circulationMatches) holds.Add("OIB_REFERENCE_INHERITED_CIRCULATION_MISMATCH");
            holds.Add("OIB_REFERENCE_PIPE_INSTALLATION_YEAR_AUTHORITY_OPEN");
            if (!periods.HeatingFractionSourceClosed) holds.Add("H5056_HEATING_FRACTION_RECONCILIATION_OPEN");
            plant = plant with { StorageLitres = loss.StorageVolumePerSystemLitres,
                ReferenceAreaM2 = loss.TotalReferenceFloorAreaSquareMetres, DhwCirculation = d.HasCirculation,
                ExecutedTopology = new H5050ExecutedReferenceTopology(plan.Clause, definedMatches, circulationMatches,
                    periods.HeatingDaysSourceClosed, periods.HeatingFractionSourceClosed, periods.MappingState,
                    Array.AsReadOnly(holds.Distinct().ToArray()), loss.DistributionLengthPerSystemMetres,
                    loss.RiserLengthPerSystemMetres, loss.BranchLengthPerSystemMetres, loss.StorageVolumePerSystemLitres,
                    loss.StorageMeanTemperatureCelsius, flow, ret, reference.Definition.UseOibReferenceBoilerCoefficients,
                    Array.AsReadOnly(periods.Months.Select(m=>m.HeatingFraction).ToArray()),
                    Array.AsReadOnly(periods.Months.Select(m=>m.HeatingDays).ToArray())) };
            if (definedMatches && circulationMatches)
                plan = plan with { DhwCirculation = d.HasCirculation,
                    HoldReason = "Independent reference equipment executed; OIB defined topology and inherited circulation match. Pipe installation year, heating-period/source authority and statutory admission remain open." };
        }
        return state with { SystemFlowMetrics=BuildSystemFlowMetrics(reference.Demand,reference.Heating,reference.NwgAir?.Cooling), ReferenceRequirementBoundary = new H5050ReferenceRequirementBoundary(
            Array.AsReadOnly(new[]{plan}),null,"INDEPENDENT_ALLOWABLE_ENERGY_SETTLED_SOURCE_HOLD") { IndependentPlant=plant } };
    }

    // Common national aggregation for the already executed independent states.
    // No new H5056 solution, no duplicate carrier posting, and no global gate flip.
    internal static H5050Result? MaterializeIndependentPlantSettlement(
        EawOrchestrationResult run, IReadOnlyList<H5050ScenarioResult> states,
        H5050MaximumReferenceDiagnostic.Receipt? reference, string profileId,
        IReadOnlyList<IVANCALC.Eaw.Core.Diagnostics.Diagnostic> diagnostics)
    {
        if (states.Count==0 || run.Request.ExternalMonthlyConversionFactors.Count!=0 ||
            states.Any(s=>s.PhotovoltaicAllocation is not null || s.Ledger.Flows.Any(f=>f.IsExport ||
                f.Use is H5050EnergyUse.OnSiteGeneration or H5050EnergyUse.Export or H5050EnergyUse.PhotovoltaicTechnicalGeneration)))
            return null; // PV/other conversion route remains untouched
        var inputs=states.Select(s=>new H5050ScenarioInput(s.Scenario,s.Ledger,s.HeatingEnergyDemand,
            s.CoolingEnergyDemand,s.LightingEnergyDemand,s.HouseholdOrOperationalElectricity,s.GrossFloorAreaSquareMetres,
            false,s.CompletenessNote,s.BuildingDemandState,s.TechnicalEnergyState)
            {SystemFlowMetrics=s.SystemFlowMetrics,ReferenceRequirementBoundary=s.ReferenceRequirementBoundary}).ToArray();
        var requirements=new List<H5050RequirementResult>();
        var actual=states.SingleOrDefault(x=>x.Scenario==H5050ScenarioKind.RealReferenceClimate);
        var zul=states.SingleOrDefault(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
        // Equation 80 uses the RK pair; never invent a missing SK state or apply
        // the same calculated limit to other measures/compensation paths.
        if(actual is not null && zul?.ReferenceRequirementBoundary?.IndependentPlant?.ConditionalHeatingLedger is not null &&
            reference?.AllowableBenchmark is {} benchmark &&
            run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding)
        {
            var measure=benchmark.Benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation
                ? OibBuildingMeasure.MajorRenovation : OibBuildingMeasure.NewBuilding;
            requirements.Add(new H5050RequirementResult(measure,OibCompliancePath.Path1DesignReferenceDemand,
                benchmark.TargetHwb,0,zul.FinalEnergyKilowattHoursPerSquareMetreYear,zul.PrimaryEnergyKilowattHoursPerSquareMetreYear,
                false,false,false,false,false,
                "REF11V independent RK equipment ledger; explicitly selected "+benchmark.Benchmark+
                "; numerical EEB/PEB comparison only. HWB/other compliance checks are not admitted; no statutory limit.")
                {NormativeLimitAvailable=false,ReferenceRequirementBoundary=zul.ReferenceRequirementBoundary});
        }
        var settled=new H5050FinalEnergyCalculator().CalculateScenarioSet(run.EffectiveProject.RegulatoryContext.BuildingCategory,
            run.Geometry!.CharacteristicLengthMetres,inputs,requirements);
        foreach(var old in states)
        {
            var fresh=settled.Scenarios.Single(x=>x.Scenario==old.Scenario);
            foreach(var pair in new[]{(old.FinalEnergyDemand,fresh.FinalEnergyDemand),(old.PrimaryEnergyDemand,fresh.PrimaryEnergyDemand),
                (old.PrimaryEnergyRenewable,fresh.PrimaryEnergyRenewable),(old.PrimaryEnergyNonRenewable,fresh.PrimaryEnergyNonRenewable),
                (old.CarbonDioxideEquivalentKilograms,fresh.CarbonDioxideEquivalentKilograms),(old.CompensationOnlyFinalEnergyDemand,fresh.CompensationOnlyFinalEnergyDemand),
                (old.CompensationOnlyPrimaryEnergyDemand,fresh.CompensationOnlyPrimaryEnergyDemand)})
                if(!pair.Item1.ToArray().SequenceEqual(pair.Item2.ToArray()))
                    throw new InvalidOperationException("REF11V: national carrier reaggregation changed an independent result.");
        }
        // Preserve the original source-specific metadata of the reconciled states.
        return settled with { Scenarios=Array.AsReadOnly(states.OrderBy(x=>x.Scenario).ToArray()),
            Diagnostics=diagnostics,ExecutionProfileId=profileId };
    }

    /// <summary>Post two independently converged installed-plant states using the common
    /// national carrier factory and indicator kernel. No reference or allowable result is
    /// fabricated from actual states. No Part 2 target is read.</summary>
    internal static H5050Result MaterializeAnnexCActualPair(EawOrchestrationResult first,
        EawOrchestrationResult second, IUsageProfileService profiles)
    {
        var ordered = new[]{first,second}.OrderBy(x=>x.Request.ClimateBasis==ClimateBasis.Reference?0:1).ToArray();
        if (ordered[0].Request.ClimateBasis!=ClimateBasis.Reference || ordered[1].Request.ClimateBasis!=ClimateBasis.Site ||
            !ReferenceEquals(first.Request.Project,second.Request.Project))
            throw new InvalidOperationException("REF8E: two independent actual climate calculations of the same installed building required.");
        var diagnostics = new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
        H5050ScenarioInput MaterializeActual(EawOrchestrationResult run)
        {
            var plant=run.Request.HeatingDhwDefinitions.Single().AnnexCProjectPlant!;
            if(run.AnnexCProjectClosure is null || run.Exception is not null ||
                run.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                throw new InvalidOperationException("REF8E: missing converged actual balance.");
            var project=run.EffectiveProject;
            var h5056=run.H5056HeatingDhw!;
            var zone=h5056.Zones.Single();
            var demand=run.MonthlyDemand!;
            var household=new H5050HouseholdElectricityCalculator().Calculate(project,profiles);
            var external=new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:household);
            var weights=project.UseZones.Single().ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray();
            var ledger=H5050EnergyFlowFactory.Build(project,h5056,null,external,weights,diagnostics);
            var carrier=plant.NationalSupplyClass switch {
                H5056DistrictSupplyClass.NonRenewable=>H5050EnergyCarrier.DistrictHeatNonRenewable,
                H5056DistrictSupplyClass.Renewable=>H5050EnergyCarrier.DistrictHeatRenewable,
                H5056DistrictSupplyClass.Chp=>H5050EnergyCarrier.DistrictHeatChp,
                _=>throw new InvalidOperationException("REF8E: undeclared district supply class.") };
            // Preserve service-specific thermal rows, attach the declared supply class once.
            ledger=ledger with {Flows=ledger.Flows.Select(f=>f.Carrier==H5050EnergyCarrier.DistrictHeatNonRenewable
                ?f with {Carrier=carrier,SourceId=f.SourceId+"; declared district supply class: "+plant.NationalSupplyEvidenceId}:f).ToArray()};
            var balance=zone.FinalBalance!;
            for(int m=0;m<12;m++)
            {
                double Total(H5050EnergyUse use,H5050EnergyCarrier c)=>ledger.Flows.Where(f=>!f.IsExport && f.Use==use && f.Carrier==c).Sum(f=>f.EnergyKilowattHours[m]);
                void RequireClose(double a,double b){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-6)
                    throw new InvalidOperationException($"REF8E: carrier ownership mismatch in month {m+1}.");}
                RequireClose(Total(H5050EnergyUse.SpaceHeating,carrier),balance.HeatingComponentKilowattHours[m]);
                RequireClose(Total(H5050EnergyUse.DomesticHotWater,carrier),balance.DhwComponentKilowattHours[m]);
                RequireClose(Total(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity),zone.Ledger.AuxiliaryEnergyHeating[m]+zone.Ledger.AuxiliaryEnergyDhw[m]);
                RequireClose(Total(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity),household[m]);
                RequireClose(ledger.Flows.Where(f=>!f.IsExport).Sum(f=>f.EnergyKilowattHours[m]),zone.HeatingEnergyDemandKilowattHours[m]+household[m]);
            }
            var kind=run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate;
            var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
            var zero=MonthlyValues<EnergyKWh>.Zero;
            var rawHwb=demand.AnnualHeatingDemandKilowattHours/area;
            var state=new H5050BuildingDemandStateResult(kind,demand.HeatingDemand,demand.CoolingDemand,
                rawHwb,rawHwb,demand.AnnualCoolingDemandKilowattHours/area,null,
                run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin,run.Ventilation!.TotalConductanceHeating[0],
                null,1,1,false,true,null,"Actual installed MFH; independently converged Annex C recovery for this climate.");
            return new H5050ScenarioInput(kind,ledger,zone.HeatingEnergyDemandKilowattHours,zero,zero,household,area,false,
                "REF8E provisional actual state; supply class declared, not independently verified; H5056 Annex C qualification and four reference/allowable states open.",
                state,new H5050TechnicalEnergyStateResult(zone.HeatingEnergyDemandKilowattHours,zone.HeatingTechnologyEnergyDemandKilowattHours,zero,zero,zero,zero));
        }
        var inputs=ordered.Select(MaterializeActual).ToArray();
        if(diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
            throw new InvalidOperationException("REF8E: national carrier factory failed: "+string.Join("; ",diagnostics.Select(x=>x.Message)));
        var result=new H5050FinalEnergyCalculator().CalculateScenarioSet(first.EffectiveProject.RegulatoryContext.BuildingCategory,
            first.Geometry!.CharacteristicLengthMetres,inputs,factorResolver:ResolveConversionFactorResolver(first.Request));
        return result with {SourceSurfaceClosed=false,H5050_2NumericallyAccepted=false,Diagnostics=diagnostics.ToArray(),
            ExecutionProfileId="REF8E_ANNEXC_ACTUAL_RK_SK_PROVISIONAL"};
    }

    internal static void ValidateNativeClimate(H5050ScenarioKind kind,ClimateResult climate,ClimateResult? overrideClimate)
    {
        ArgumentNullException.ThrowIfNull(climate);
        // The documented non-certifying Stage-H bridge uses one explicit
        // EPW climate for both labels. Preserve that input by identity,
        // without treating the override as an independent RK/SK climate.
        if(overrideClimate is not null
            ? !ReferenceEquals(climate,overrideClimate)
            : H5050MonthlyStateSchedule.ClimateOf(kind)!=climate.Basis)
            throw new InvalidOperationException("Native monthly state climate does not match the prepared scenario.");
    }

    private static H5050ScenarioInput CalculateState(
        EawCalculationRequest request,
        EawProject project,
        PreparedEawProject prepared,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        ClimateResult climate,
        IReadOnlyList<ZoneAnnualLightingEnergyInput> lightingInputs,
        H5059LightingResult? lighting,
        H5056DhwPreBalanceResult? h5056Pre,
        H5057RltResult? h5057Pre,
        IUsageProfileService profiles,
        IReadOnlyList<H5058CoolingDefinition> coolingDefinitions,
        H5050ScenarioKind kind,
        H5050ReferenceDemandView demandView, double? denominator = null,CancellationToken cancellationToken=default,
        ICollection<MonthlyServiceConvergence>? convergence=null,
        (TransmissionConductanceResult Transmission,VentilationConductanceResult Ventilation,
            IReadOnlyList<ZoneAnnualLightingEnergyInput> Lighting)? physicalReferenceCoolingBasis=null,
        H5050ReferenceRequirementBoundary? rkDesign=null,EawProject? pairedHpProject=null,
        IReadOnlyDictionary<(H5050ScenarioKind Kind,bool Space),H5050ReferencePlantReceipt>? preparedHpPlants=null, AllowableElectricity? zul=null,
        bool installedComparison=false)
    {
        // Select the state's equipment before executing any installed thermal
        // or generator operator. An admitted independent plant supplies both
        // the demand (including its own recoverable DHW gains) and final energy.
        H5050ReferenceRequirementBoundary? preparedReference=null;
        EawProject? stateProject=null;
        string? stateFirstHold=null;
        if(request.NationalServices is not null &&
           kind is (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))
        {
            stateFirstHold=installedComparison?"INSTALLED_EQUIPMENT_COMPARISON":
                StateFirstDependencyHold(request,project,coolingDefinitions);
            if(stateFirstHold is null)
            {
                if(HasIndirectProcessPlant(request,project,coolingDefinitions))
                    stateProject=project with {VentilationDefinitions=request.Project.VentilationDefinitions};
                else if(request.RltDefinitions.Count!=0||request.PreBalanceTransfers.RltAirChangeTransfers.Count==0)
                    stateProject=pairedHpProject??MaterializeIndependentAirBoundary(project,ventilation,request.RltDefinitions,profiles);
                if(stateProject is null)
                    stateFirstHold="AIR_BOUNDARY: "+string.Join("; ",project.VentilationDefinitions.Select(v=>
                        $"{v.Id.Value}: {v.Mode}, flow={v.MechanicalAirFlowCubicMetresPerHour}, fraction={v.MechanicalVentilatedVolumeFraction}, night={v.NightVentilationAvailable}"))+"; "+string.Join("; ",request.RltDefinitions.Select(d=>
                        $"{d.VentilationId.Value}: {d.SystemKind}/{d.Conditioning}, heater={d.AirHeating?.Topology}, frost={d.FrostProtection?.ControlKind}, humidifier={d.Humidifier?.Kind}/{d.Humidifier?.Requirement}, shared={d.SharedFanOwner is not null}, passive={IsPassiveAirRenewal(d)}"))+
                        "; reference zones="+string.Join(",",ventilation.Zones.Select(z=>$"{z.ZoneId.Value}:{z.Mode}/{z.MechanicallyVentilatedVolumeCubicMetres:R}/{z.EffectiveHeatRecoveryTemperatureEfficiency:R}"));
            }
        }
        if(stateProject is not null)
        {
            preparedReference=H5050ReferenceRequirementBoundary.Evaluate(request.HeatingDhwDefinitions
                .Select(x=>request.NationalServices!.ReferencePlan(x,project.RegulatoryContext.BuildingCategory)).ToArray());
            preparedReference=PrepareReferenceServices(preparedReference,stateProject,false,coolingDefinitions);
            if(preparedReference.Plans.Count==1 &&
               (preparedReference.Plans[0].DirectElectricBenchmark is null ||
                preparedReference.Plans[0].DirectHeatingExpenditure&&preparedReference.Plans[0].DirectDhwExpenditure))
            {
                var plant=preparedReference.IndependentPlant!;
                if(plant is {Status:"CALCULATED_CONDITIONAL",ConnectedInlets:not null,
                    ConditionalHeatingLedger:not null,Heb:{Length:12},IndependentHeatingTechnology:not null,
                    IndependentSystemFlows:not null,IndependentDemand:not null,IndependentHeatingResult:not null,IndependentProject:not null})
                {
                    if(ReplacesInstalledSolar(request,project)||HasIndirectProcessPlant(request,project,coolingDefinitions))
                    {
                        // Only the validation consumer requests this separate run.
                        // No installed recovery, collector credit or drive crosses
                        // into the independent reference state or its convergence list.
                        var installedAudit=new Lazy<H5056CoupledPlant.Inlets>(()=>
                        {
                            var audit=new List<MonthlyServiceConvergence>();
                            _=CalculateState(request,project,prepared,geometry,transmission,ventilation,climate,
                                lightingInputs,lighting,h5056Pre,h5057Pre,profiles,coolingDefinitions,kind,
                                demandView,denominator,cancellationToken,audit,physicalReferenceCoolingBasis,
                                zul:zul,installedComparison:true);
                            var row=audit.Single();
                            if(row.Scenario!=kind||row.Passes is <2 or >60||row.CarrierRows<=0||
                               !double.IsFinite(row.ServiceResidualKwh+row.RecoveryResidualKwh)||
                               row.ServiceResidualKwh is <0 or >1e-6||row.RecoveryResidualKwh is <0 or >1e-6||
                               row.ServiceRecovery.Count!=12||row.CalculatedRecovery.Count!=12||row.BuildingRecovery.Count!=12||
                               Enumerable.Range(0,12).Any(m=>!double.IsFinite(row.ServiceRecovery[m]+row.CalculatedRecovery[m])||
                                   Math.Abs(row.ServiceRecovery[m]-row.CalculatedRecovery[m])>1e-6||
                                   row.BuildingRecovery[m]!=(row.ExcludedByReferenceView?0:row.ServiceRecovery[m])))
                                throw new InvalidOperationException("Installed comparison failed to converge.");
                            return row.Inlets;
                        });
                        plant=HasIndirectProcessPlant(request,project,coolingDefinitions)
                            ?plant with {InstalledProcessComparison=installedAudit}
                            :plant with {InstalledSolarComparison=installedAudit};
                    }
                    return MaterializeStateFirst(request,stateProject,geometry,transmission,ventilation,climate,lighting,profiles,
                        kind,demandView,preparedReference,plant with {IndependentNaturalAirProjected=!HasIndirectProcessPlant(request,project,coolingDefinitions)&&project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural)},coolingDefinitions,zul);
                }
                stateFirstHold="REFERENCE_PLANT: "+plant.Status+"; "+(plant.ConditionalHeatingLedgerHold??plant.Detail);
            }
            else
            {
                var commonRecovery=ResolveMixedCommonThermalState(preparedReference);
                if(commonRecovery is double residual&&
                   preparedReference.IndependentPlant is {} waterPlant)
                    return MaterializeStateFirst(request,stateProject,geometry,transmission,ventilation,climate,lighting,profiles,
                        kind,demandView,preparedReference,waterPlant with {IndependentNaturalAirProjected=project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural)},coolingDefinitions,zul,residual);
                stateFirstHold="REFERENCE_SERVICE_ALLOCATION_OR_COMMON_RECOVERY: "+string.Join(", ",preparedReference.Plans.Select(p=>
                    $"{p.ZoneId}:{p.ReferenceGenerator}/{p.DirectHeatingExpenditure}/{p.DirectDhwExpenditure}"));
            }
        }

        // Resolve the independent services once per climate, before installed heat runs.
        // A combined HP benchmark may own only the direct-electric expenditure.
        // Its full HEB never substitutes for the other plant's space heat.
        H5050ReferenceRequirementBoundary PrepareReferenceServices(H5050ReferenceRequirementBoundary boundary,
            EawProject basis,bool resolvedAir,IReadOnlyList<H5058CoolingDefinition>? cold)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool split=request.NationalServices is not null&&boundary.Plans.Count==1&&
                boundary.Plans[0] is {DirectHeatingExpenditure:false,DirectDhwExpenditure:true,
                    DirectElectricBenchmark:{HeatingApplies:false,DhwApplies:true}};
            var benchmark=cold is not null&&preparedHpPlants is not null&&preparedHpPlants.TryGetValue((kind,false),out var pairedBenchmark)
                ?pairedBenchmark:IndependentReferencePlant(request,basis,transmission,ventilation,climate,lightingInputs,
                profiles,boundary.Plans,denominator,allowResolvedAirflow:resolvedAir,stateCooling:cold,cancellationToken:cancellationToken,
                serviceScope:split?kind+".DHW":null,
                fixedRkDesign:!split&&boundary.Plans.Count==1&&boundary.Plans[0].ReferenceGenerator is
                    (H5050ReferenceGenerator.GasCondensing or H5050ReferenceGenerator.Pellet or H5050ReferenceGenerator.DistrictExchanger or H5050ReferenceGenerator.GasHeatPumpSameTechnology)
                    &&rkDesign?.IndependentPlant is {IndependentHeatingPosted:true} executedRk?executedRk:null);
            var evaluated=boundary with {IndependentPlant=benchmark};
            if(!split||boundary.Plans[0] is not {ReferenceGenerator:not null} spacePlan)return evaluated;
            if(spacePlan.ReferenceGenerator==H5050ReferenceGenerator.ChpSameTechnology)
                return evaluated with {IndependentSpacePlant=new("CHP_SOURCE_HOLD",
                    "CHP requires an independent controller, part-load authority and backup dispatch. No HP space-energy substitution.")};
            var heatingPlan=spacePlan with {DirectElectricBenchmark=null,DirectDhwExpenditure=false};
            var replacement=spacePlan.ReferenceGenerator is H5050ReferenceGenerator.GasCondensing or H5050ReferenceGenerator.Pellet;
            var priorSpace=rkDesign?.IndependentSpacePlant;
            var space=cold is not null&&preparedHpPlants is not null&&preparedHpPlants.TryGetValue((kind,true),out var pairedSpace)
                ?pairedSpace:IndependentReferencePlant(request,basis,transmission,ventilation,climate,lightingInputs,
                profiles,new[]{heatingPlan},denominator,allowResolvedAirflow:resolvedAir,stateCooling:cold,cancellationToken:cancellationToken,
                serviceScope:kind+".SPACE",selectedWaterRecovery:replacement?benchmark.OwnedWaterRecovery:null,
                fixedRkDesign:replacement&&priorSpace?.IndependentAuxiliaryAuthority?.ReplacementDrive==true?priorSpace:null);
            if(space.ConnectedInlets is {} h&&benchmark.ConnectedInlets is {} w&&
               (h.FixedHeatingOwner==w.WaterOwner||h.TankId==w.TankId))
                throw new InvalidOperationException("Independent reference services share an equipment identity.");
            // Recompute the space benchmark using the already converged
            // selected water owner's recovery, even when the hypothetical
            // space benchmark cylinder has different losses. Water remains
            // the sole feedback owner; no second DHW ledger is posted.
            var waterRecovery=benchmark.OwnedWaterRecovery;
            if(cold is not null&&waterRecovery is not null&&space.SelectedWaterRecovery is null&&space.ConnectedInlets is not null&&
               space.RecoverableDhw is {Length:12} spaceOwnRecovery&&
               Enumerable.Range(0,12).Any(m=>Math.Abs(spaceOwnRecovery[m]-waterRecovery.Values[m])>MonthlyHeatRecovery.ToleranceKwh))
            {
                var coupledSpace=IndependentReferencePlant(request,basis,transmission,ventilation,climate,lightingInputs,
                    profiles,new[]{heatingPlan},denominator,allowResolvedAirflow:resolvedAir,stateCooling:cold,
                    cancellationToken:cancellationToken,serviceScope:kind+".SPACE",
                    pairedCapacityFloor:space.CommonCapacityCheck is null?null:space.CombinedRatingKw,selectedWaterRecovery:waterRecovery,
                    hpDesignBasis:space.CommonCapacityCheck is not null?(basis.UseZones.Single().Id,space):null);
                if(coupledSpace.SelectedWaterRecovery is not null&&coupledSpace.ConditionalHeatingLedger is not null&&
                   (space.CommonCapacityCheck is null||coupledSpace.CombinedRatingKw==space.CombinedRatingKw))
                    space=coupledSpace with {CommonCapacityCheck=space.CommonCapacityCheck};
                else evaluated=evaluated with {MixedRecoveryHold="Selected water feedback re-execution: "+coupledSpace.Detail};
            }
            var selected=H5050MonthlyServiceSettlement.SelectReferencePair(spacePlan,space,benchmark);
            if(selected is null&&space.Status=="TECHNOLOGY_HOLD"&&cold is not null&&
                spacePlan.ReferenceGenerator is (H5050ReferenceGenerator.Pellet or H5050ReferenceGenerator.GasCondensing)&&
                benchmark.ConnectedInlets is not null)
            {
                var mixedDesign=CommonSpaceDesign.FromExecutedAlternatives(rkDesign,spacePlan);
                var alternatives=new List<H5050ReferenceRequirementBoundary.AgeAlternative>();
                foreach(var age in Enum.GetValues<H5056AuxiliaryComponentAge>())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var trial=IndependentReferencePlant(request,basis,transmission,ventilation,climate,lightingInputs,
                        profiles,new[]{heatingPlan},denominator,allowResolvedAirflow:resolvedAir,stateCooling:cold,
                        cancellationToken:cancellationToken,serviceScope:kind+".SPACE",studyAge:age,mixedDesign:mixedDesign,
                        selectedWaterRecovery:waterRecovery);
                    alternatives.Add(new(age,trial,H5050MonthlyServiceSettlement.SelectReferencePair(spacePlan,trial,benchmark)));
                }
                // Do not select or average alternative ages. Water is evaluated
                // once and is identical across both independent heating studies.
                evaluated=evaluated with {AgeAlternatives=alternatives.AsReadOnly()};
            }
            return evaluated with {IndependentSpacePlant=space,
                IndependentConventionalPlant=spacePlan.ReferenceGenerator is H5050ReferenceGenerator.AirWaterHeatPump or
                    H5050ReferenceGenerator.GasHeatPumpSameTechnology?null:space,
                SelectedThermalServices=selected};
        }

        // Rebuild every demand-dependent service together. Only the converged
        // pass leaves this state. Static geometry and climatic inputs stay fixed.
        double[][]? previousServices=null;
        (H5050EnergyUse,H5050EnergyCarrier,bool)[]? previousRows=null;
        for(int pass=1;pass<=MonthlyHeatRecovery.PassLimit;pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(EvaluatePass(pass) is {} settledState)return settledState;
        }
        throw new InvalidOperationException(kind+" coupled monthly services failed to converge.");

        H5050ScenarioInput? EvaluatePass(int iteration)
        {
        var heatTransfer = Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(
            prepared, climate, transmission, ventilation,
            new MonthlyHeatLossCalculationOptions(request.Policies.HeatingTransmissionPolicy, true)), "heat transfer");
        var annexAApplication = H5056AnnexASurfaceHeatingCoupling.Apply(heatTransfer, transmission, climate, request.HeatingDhwDefinitions);
        var annexAErrors = annexAApplication.Diagnostics.Where(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).ToArray();
        if (annexAErrors.Length > 0)
            throw new InvalidOperationException($"H 5050 scenario Annex-A coupling is blocked: {string.Join(" | ", annexAErrors.Select(x => x.Code + ":" + x.Message))}");
        heatTransfer = annexAApplication.HeatTransfer;
        var internalGains = Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(
            prepared, lightingInputs, new InternalHeatGainCalculationOptions(request.Policies.LightingRoomLoadFactorPolicy, true, true, request.Policies.InternalGainTimeBasis)), "internal gains");
        var solarGains = Require<SolarHeatGainResult>(new B8110SolarHeatGainCalculator().Calculate(prepared, climate, opaqueSolarInputs: request.OpaqueSolarInputs), "solar gains");
        var totalGains = Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(
            prepared, climate, transmission, internalGains, solarGains,
            new TotalHeatGainCalculationOptions(request.Policies.ReversedFlowGainPolicy, request.Policies.InternalGainBasis, true)), "total gains");
        var storage = Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(prepared, transmission, ventilation), "thermal storage");
        var demand = Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(prepared, heatTransfer, totalGains, storage,
            new MonthlyDemandCalculationOptions(request.Policies.CoolingBalancePolicy, request.Policies.ZeroGainRatioPolicy, true, 1e-12)), "monthly demand");
        if (request.MonthlyEnergyNeedOverride is not null &&
            kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)
        {
            // Stage-H bridge rule: only the two physical/real H 5050 states inherit the ISO 52016
            // hourly useful-energy aggregate. Reference-ventilation and allowable states remain the
            // Austrian monthly benchmark calculations so requirement/reference semantics are not
            // overwritten by the compatibility bridge.
            demand = At2025EawCalculationOrchestrator.ApplyMonthlyEnergyNeedOverride(
                demand, prepared.Project, request.MonthlyEnergyNeedOverride);
        }

        var rawHwb = demand.AnnualHeatingDemandKilowattHours / Math.Max(1e-12, geometry.ConditionedGrossFloorAreaSquareMetres);
        // H5050-1 §7.2.7 is a residential-analogue HWB calculation,
        // not an authorization to replace the physical NWG cooling profile.
        // Recompute physical cooling on the same climate and reference-air
        // boundary, using the original building, lighting and shading.
        var coolingDemand=demand;
        if(physicalReferenceCoolingBasis is {} physical)
        {
            if(!demandView.IsNwgResidentialAnalogue||project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding||
                kind is not (H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate))
                throw new InvalidOperationException("Independent NWG cooling basis belongs to a different scenario.");
            var resolved=(h5057Pre?.AirChangeTransfers??request.PreBalanceTransfers.RltAirChangeTransfers)
                .Select(x=>x.VentilationId).ToHashSet();
            var missing=project.VentilationDefinitions.Where(v=>v.Mode!=VentilationMode.Natural&&
                (!v.MechanicalAirFlowCubicMetresPerHour.HasValue||!double.IsFinite(v.MechanicalAirFlowCubicMetresPerHour.Value)||
                 v.MechanicalAirFlowCubicMetresPerHour.Value<=0)).ToArray();
            var physicalPrepared=EawProjectPreparationService.Prepare(project,
                new IVANCALC.Eaw.Core.Validation.EawProjectValidationOptions(
                    AllowNonResidentialMechanicalAirflowToBeResolvedByH5057:missing.Length>0&&missing.All(v=>resolved.Contains(v.Id))));
            if(!physicalPrepared.IsReadyForCalculation)
                throw new InvalidOperationException("NWG physical cooling project is not calculation-ready.");
            coolingDemand=EvaluateAllowableDemand(request,physicalPrepared,physical.Transmission,physical.Ventilation,
                climate,physical.Lighting,profiles);
        }
        var rawKb = coolingDemand.AnnualCoolingDemandKilowattHours / Math.Max(1e-12, geometry.ConditionedGrossFloorAreaSquareMetres);
        var h5050ReferenceHwb = demandView.IsNwgResidentialAnalogue
            ? rawHwb * demandView.ComputedReferenceHeatingDemandHeightFactor
            : rawHwb;

        double? externalCoolingSpecific = null;
        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
            (kind == H5050ScenarioKind.RealReferenceClimate || kind == H5050ScenarioKind.RealSiteClimate) &&
            prepared.Project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
        {
            // Eq.(108) constructs a derived cooling view; it must retain the upstream
            // physical NWG airflow authority, not require a fictitious installed flow.
            var resolvedRltIds = (h5057Pre?.AirChangeTransfers ?? request.PreBalanceTransfers.RltAirChangeTransfers)
                .Select(x => x.VentilationId).ToHashSet();
            var missingFlows = prepared.Project.VentilationDefinitions.Where(v => v.Mode != VentilationMode.Natural &&
                (!v.MechanicalAirFlowCubicMetresPerHour.HasValue || !double.IsFinite(v.MechanicalAirFlowCubicMetresPerHour.Value) || v.MechanicalAirFlowCubicMetresPerHour.Value <= 0)).ToArray();
            var allowResolvedAirflow = missingFlows.Length > 0 && missingFlows.All(v => resolvedRltIds.Contains(v.Id));
            var externalCooling = Require<ExternalCoolingDemandResult>(new B8110ExternalCoolingDemandCalculator(profiles).Calculate(
                prepared, climate, geometry, transmission, solarGains,
                new ExternalCoolingDemandCalculationOptions(
                    request.Policies.CoolingBalancePolicy,
                    request.Policies.ZeroGainRatioPolicy,
                    true,
                    1e-12,
                    ExternalCoolingScenarioDefinition.Normative,
                    AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: allowResolvedAirflow)), "external cooling demand");
            externalCoolingSpecific = externalCooling.AnnualCoolingDemandKilowattHours /
                                      Math.Max(1e-12, project.Building.ConditionedGrossVolumeCubicMetres);
        }

        var stateIdentity = H5050ScenarioIdentity.Describe(kind);
        var buildingDemandState = new H5050BuildingDemandStateResult(
            kind,
            demand.HeatingDemand,
            coolingDemand.CoolingDemand,
            rawHwb,
            h5050ReferenceHwb,
            rawKb,
            externalCoolingSpecific,
            transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
            ventilation.TotalConductanceHeating[0],
            demandView.ReferenceUsageProfileId,
            demandView.ComputedReferenceHeatingDemandHeightFactor,
            demandView.AllowableBenchmarkHeightFactor,
            demandView.IsNwgResidentialAnalogue,
            stateIdentity.GainStateSourceResolved,
            stateIdentity.GainStateInterpretationId,
            demandView.SourceNote+(physicalReferenceCoolingBasis.HasValue?
                " NWG cooling independently uses physical usage, lighting and shading with reference ventilation.":""));

        // Keep the residential analogue for the HWB indicator. A connected
        // district exchanger serves the physical building, including its
        // own DHW feedback and lighting, on the same reference-air basis
        // as cooling. The physical calculation above has no Annex A overlay.
        var physicalHeat=physicalReferenceCoolingBasis.HasValue&&request.NationalServices is {} physicalServices&&
            physicalServices.RequireHeating(request) is {SurfaceHeatingEnvelopeAssociations.Count:0} physicalHeating&&
            physicalServices.Plant?.ResolveSharedSecondaryExchanger(physicalHeating) is not null;
        var serviceDemand=physicalHeat?coolingDemand:demand;
        var serviceTransmission=physicalHeat?physicalReferenceCoolingBasis!.Value.Transmission:transmission;
        var serviceVentilation=physicalHeat?physicalReferenceCoolingBasis!.Value.Ventilation:ventilation;
        var h5056Periods = new H5056HeatingPeriodCalculator().Calculate(project, h5056Pre, serviceDemand, climate);
        var periodSchedules = H5056H5057PeriodCoupling.BuildSchedules(project, h5056Periods, profiles, request.RltDefinitions);
        // Heating-only residential fans use building demand before domestic
        // water recovery. Preserve the heating and cylinder calendars.
        if(request.NationalServices is {} localGraph && project.UseZones.Count==1 &&
           project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding &&
           kind is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate) &&
           request.RltDefinitions.Count==1 && IsPassiveAirRenewal(request.RltDefinitions[0]) &&
           request.RltDefinitions[0] is {DailyRltHoursOverride:24,ResidentialMechanicalNightVentilation:false,
               ResidentialAnnualFanBoundaryConfirmed:false,DiagnosticEquipmentIndependentHeatingDays:false} &&
           h5056Periods.ExecutableHeatingPeriodClosed && periodSchedules.Count==1 &&
           localGraph.RequireHeating(request) is {} heater &&
           H5056ActualReferenceMethod.IsInfrared(heater) &&
           H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(heater)==H5056EnergyCarrier.Electricity)
        {
            var zone=project.UseZones.Single();
            var operatingDays=h5056Periods.Zones.Single().Months.Select(H5056H5057PeriodCoupling.EquipmentIndependentHeatingDays).ToArray();
            periodSchedules=new[]{new H5057OperatingPeriodSchedule(zone.Id,H5056HeatingPeriodCalculatorCalendar.CalendarDaysAsDouble,
                zone.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),operatingDays,true,
                "Residential fan based on equipment-independent heating months; conditional.").Validate()};
        }

        // Air renewal has its own operating calendar. For the released
        // residential heating-only fan convention, evaluate the same actual
        // gains with reference ventilation. Never replace H5056 demand/dHeiz.
        var fanCalendar=false;
        if(request.NationalServices is {} fanServices&&h5057Pre is not null&&
           kind is (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)&&
           request.MonthlyEnergyNeedOverride is null&&request.ClimateOverride is null&&
           project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding&&
           project.UseZones.Count==1&&request.RltDefinitions.Count==1&&
           request.RltDefinitions[0] is {ResidentialMechanicalNightVentilation:false,
               ResidentialAnnualFanBoundaryConfirmed:false,DiagnosticEquipmentIndependentHeatingDays:false,
               SourceInputsClosed:true} fan&&IsPassiveAirRenewal(fan)&&
           project.VentilationDefinitions.Count(v=>v.Mode!=VentilationMode.Natural)==1&&
           project.VentilationDefinitions.Any(v=>v.Id==fan.VentilationId&&v.Mode==VentilationMode.Mechanical&&
               v.MechanicalVentilatedVolumeFraction==1)&&
           h5056Periods.ExecutableHeatingPeriodClosed&&h5056Periods.Zones.Count==1&&
           h5056Periods.Zones[0].HeatingDaysSourceClosed&&periodSchedules.Count==1&&
           periodSchedules[0].HeatingDays is not null)
        {
            var installed=fanServices.RequireHeating(request);
            if(installed.BoilerOperation is not null||
               installed.DirectEquipmentRows?.Generation is
                   {Route:H5056HeatingGenerationRoute.CombinedDistrictSecondary,HasDhwStorage:false,SystemUnitCount:1})
            {
                var fanVentilation=H5050ReferenceVentilationCalculator.Resolve(ventilation,project,profiles,
                    project.RegulatoryContext.BuildingCategory);
                var fanLoss=Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(
                    prepared,climate,transmission,fanVentilation,
                    new MonthlyHeatLossCalculationOptions(request.Policies.HeatingTransmissionPolicy,true)),"fan period transfer");
                var fanStorage=Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(
                    prepared,transmission,fanVentilation),"fan period storage");
                var fanDemand=Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(
                    prepared,fanLoss,totalGains,fanStorage,
                    new MonthlyDemandCalculationOptions(request.Policies.CoolingBalancePolicy,
                        request.Policies.ZeroGainRatioPolicy,true,1e-12)),"fan period demand");
                var zone=project.UseZones.Single();
                var days=fanDemand.Zones.Single(z=>z.ZoneId==zone.Id).HeatingDemand.ToArray();
                var calendar=h5056Periods.Zones.Single().Months.Select(m=>(double)m.CalendarDays).ToArray();
                if(days.Length!=12||days.Any(v=>!double.IsFinite(v))||calendar.Length!=12)
                    throw new InvalidOperationException("Incomplete residential fan period.");
                periodSchedules=new[]{new H5057OperatingPeriodSchedule(zone.Id,calendar,
                    zone.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),
                    days.Select((q,i)=>q>1e-12?calendar[i]:0d).ToArray(),
                    h5056Periods.Zones.Single().HeatingDaysSourceClosed,
                    "Actual residential fan calendar with reference ventilation; conditional.").Validate()};
                fanCalendar=true;
            }
        }

        H5057RltResult? h5057 = null;
        if (h5057Pre is not null)
        {
            var rltCalculator = new H5057RltCalculator();
            // Residential fan receipts are climate/period-specific. Never feed an already
            // completed source-open post-balance into the next H5050 scenario as a fresh pre-balance.
            var scenarioRltPre = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding
                ? rltCalculator.CalculatePreBalance(project, request.RltDefinitions, profiles)
                : h5057Pre;
            h5057 = rltCalculator.CompletePostBalance(project, request.NationalServices is null?request.RltDefinitions:
                    request.RltDefinitions.Select(H5057RltCalculator.BindNationalClimate).ToArray(), scenarioRltPre, serviceDemand, climate, profiles, periodSchedules);
        }

        // Solar receipts are climate-specific. The reference/allowable states must
        // not inherit real installed generation simply because the same zone IDs recur.
        IReadOnlyDictionary<ZoneId,H5056En15316Part43NativePosting.Posting>? activeSolarPostings = kind switch
        {
            H5050ScenarioKind.RealReferenceClimate => request.ResolveNativeSolarThermalPostings(ClimateBasis.Reference),
            H5050ScenarioKind.RealSiteClimate => request.ResolveNativeSolarThermalPostings(ClimateBasis.Site),
            _ => null
        };
        // Stage6C7: source-neutral mixed tank receipts must not be mistaken for
        // source-specific solar service credits. The ledger is climate/zone scoped;
        // national carrier replacement is a separate atomic transaction.
        IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>? activeUnifiedStorage = kind switch
        {
            H5050ScenarioKind.RealReferenceClimate => request.ResolveUnifiedStorageEvidence(ClimateBasis.Reference),
            H5050ScenarioKind.RealSiteClimate => request.ResolveUnifiedStorageEvidence(ClimateBasis.Site),
            _ => null
        };
        if(activeUnifiedStorage is not null)
        {
            var physicalIds = new HashSet<string>(StringComparer.Ordinal);
            foreach(var x in activeUnifiedStorage)
            {
                x.Value.Validate();
                if(!physicalIds.Add(x.Value.PhysicalStorageId))
                    throw new InvalidOperationException("EN15316-5-6C7-SHARED: the same physical tank cannot be independently billed by two zones without a verified multi-zone plant ownership ledger");
                if(x.Value.HasMultipleHeatSources && activeSolarPostings is not null &&
                    activeSolarPostings.TryGetValue(x.Key,out var legacySolar) &&
                    legacySolar.Settlements.Any(s => s.StorageOwnerId==x.Value.PhysicalStorageId))
                    throw new InvalidOperationException("EN15316-5-6C7-DOUBLE-POST: mixed tank useful delivery must not be entered a second time as solar-only H5056 heat");
            }
        }
        // Materialize the state-specific heating equipment once. The coupled
        // absorption replay must consume these exact same physical definitions.
        var releasedHeating=request.NationalServices is {} localServices
            ? (IReadOnlyList<H5056HeatingDhwDefinition>)new[]{localServices.RequireHeating(request)}
            : request.HeatingDhwDefinitions;
        var isAllowable = kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
        // The native comparative projection retains the existing service and sizing
        // boundary. For an air/water unit its reference f0 has independent authority.
        // Do not transplant this factor into another source family or an installed run.
        bool UsesComparativeAirWaterQuality(H5056HeatingDhwDefinition definition) =>
            isAllowable && !installedComparison && request.NationalServices is null &&
            definition.PhysicalHeatPumpServices is null &&
            definition.GeneratorClassification is { IndependentProductionGenerator: true,
                GeneratorKind: H5056GeneratorKind.HeatPump, Fuel: H5056EnergyCarrier.Electricity,
                HeatPumpSourceSinkFamily: H5056HeatPumpSourceSinkFamily.OutdoorAirToWater };

        var h5050HeatingDefinitions = releasedHeating
             .Select(x => isAllowable
                ? x.WithoutInstalledBoilerOperation() with { SolarDhwCircuit=null, Cogeneration=null } : x)
             .Select(x => UsesComparativeAirWaterQuality(x) ? x with
             {
                 Overrides = (x.Overrides ?? new H5056SystemOverrides()) with
                 {
                     HeatPumpThermodynamicQualityFactor = OibRl6_2025Requirements.AirWaterReferenceHeatPumpQualityFactor
                 }
             } : x)
             .Select(x => x with { ReconcilePositiveH5050DemandWithZeroHeatingFraction = x.BoilerOperation is null && (request.NationalServices is null || !H5056ActualReferenceMethod.IsCoupledNwgSecondary(x)),
                ActualDhwServiceRating = kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate ? null : x.ActualDhwServiceRating,
                ActualHeatingServiceRating = kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate ? null : x.ActualHeatingServiceRating,
                UseOibReferenceBoilerCoefficients = request.UseOibReferenceBoilerCoefficientsInAllowableScenarios &&
                    (kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate) &&
                    H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(x.Preset) })
            .ToArray();
        H5056HeatingDhwResult? h5056 = null;
        H5056MonthlyServiceNetwork? heatingNetwork = null;
        if (h5056Pre is { Zones.Count: > 0 })
        {
            var nativeEn48 = H5056En48Activation.Resolve(
                request.ActivateNativeEn48InNationalCalculate,
                request.NativeEn48HeatingCandidates, kind,
                h5050HeatingDefinitions, h5056Pre,
                request, activeUnifiedStorage);
            var servicePlant=request.NationalServices?.Plant;
            if(servicePlant is not null && kind is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
               && activeSolarPostings is not {Count:>0} && nativeEn48 is not {Count:>0} && request.RltDefinitions.All(IsPassiveAirRenewal))
                servicePlant=servicePlant.ForInstalledServices(h5050HeatingDefinitions.Single(),project,h5056Periods,geometry.CharacteristicLengthMetres,
                    request.RltDefinitions.Count==0 ? request.NationalServices!.LocalHeatPump : null);
            if(servicePlant is not null&&request.RltDefinitions.Count==0&&
               h5057?.Zones.Any(z=>z.FanFinalEnergyHeating.AnnualSum!=0||z.FanFinalEnergyCooling.AnnualSum!=0)!=true&&
               kind is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)&&
               activeSolarPostings is not {Count:>0}&&nativeEn48 is not {Count:>0}&&
               project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse&&
               project.UseZones.Count==1&&project.VentilationDefinitions.Count==1&&
               project.VentilationDefinitions.Single() is {Mode:VentilationMode.Mechanical,MechanicalVentilatedVolumeFraction:1}&&
               servicePlant.HasLocalSolarBuffer(h5050HeatingDefinitions.Single()))
            {
                var air=H5050ReferenceVentilationCalculator.Resolve(ventilation,project,profiles);
                var balance=EvaluateAllowableDemand(request,prepared,transmission,air,climate,lightingInputs,profiles);
                servicePlant=servicePlant.WithLocalAirRenewal(h5050HeatingDefinitions.Single(),project,profiles,balance);
                fanCalendar=true;
            }
            if (physicalHeat && servicePlant is not null &&
                kind is (H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate) &&
                (coolingDefinitions.Count>0 || request.RltDefinitions.Count>0) &&
                H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(h5050HeatingDefinitions.Single()))
                servicePlant=servicePlant.ForReferenceAirPeriod(h5050HeatingDefinitions.Single());
            heatingNetwork = new H5056MonthlyServiceNetwork(
                project, h5050HeatingDefinitions, h5056Pre, serviceDemand, climate, profiles,
                h5056Periods, serviceTransmission, serviceVentilation, null, h5057, request.RltDefinitions,
                postRltAuxiliary:true, renewablePostings:activeSolarPostings,en48GenerationSources:nativeEn48)
                {Plant=servicePlant,InstalledProcessCalendar=request.NationalServices is not null&&
                    project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&
                    kind is (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)};
            h5056 = heatingNetwork.Calculate();
            H5056En48Activation.VerifyH5056(h5056, nativeEn48);
            var h5056ProductionProfileReady = h5056.Zones.Count > 0
                && h5056.Zones.All(x => x.ExecutionProfileId == H5056ExecutionProfiles.ReconciledProduction.ProfileId)
                && h5056.Zones.All(x => x.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite))
                && h5056.Diagnostics.All(x => x.Severity != IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
            if (!h5056ProductionProfileReady)
            {
                var state = H5050ScenarioIdentity.Describe(kind).Id;
                var details = string.Join(" | ", h5056.Zones.Select(x => $"{x.ZoneId.Value}:profile={x.ExecutionProfileId};finite={x.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite)};legacyClosed={x.CompleteHeatingEnergyDemandCalculated}"));
                var errors = string.Join(" | ", h5056.Diagnostics.Where(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).Select(x => x.Code + ":" + x.Message));
                var message=$"H 5050 scenario '{state}' is blocked because the released H 5056 ReconciledProduction profile did not execute with finite outputs. Zones={details}; errors={errors}. Strict H 5056-2 acceptance and legacy ExactTableRowsClosed flags are intentionally not used as the integrated production gate.";
                // Retain both dependencies when an independent plant was held
                // and the installed calculation cannot publish either.
                if(stateFirstHold is not null)message+=" State-first hold: "+stateFirstHold;
                // The failing scenario owns the RLT source status. The selected climate's
                // top-level RLT receipt may be closed even though a different scenario is open.
                var failed=h5056.Diagnostics.Where(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).ToArray();
                if(h5057 is {SourceSurfaceClosed:false} && failed.Length==1 && failed[0].Code=="EAW-H5056-POST-003" && failed[0].Message.Contains("EAW-H5057-XSTD-015",StringComparison.Ordinal))
                    throw new H5050AirServiceHandoffException(message,kind);
                if(h5056.Zones.Count==0 && failed.Length==1 && h5056.ServiceCapacityHeld)
                    throw new H5050ServiceCapacityHoldException(message,kind);
                if(request.NationalServices is not null&&h5056.Zones.Count==0&&
                   failed.Length==1&&failed[0].Code=="EAW-H5056-POST-003"&&h5056.ServiceSourceHeld)
                    throw new H5050ServiceHoldException(message,kind);
                throw new InvalidOperationException(message);
            }
        }

        var h5058 = new H5058CoolingCalculator().Calculate(project, coolingDefinitions, coolingDemand, h5057, h5056,
            allowConditionalCalendar:request.NationalServices is not null);
        var annexB = H5056AnnexBAbsorptionFeedbackCalculator.ExecuteCoupled(h5058,annexBAdditional =>
        {
            if (request.ActivateNativeEn48InNationalCalculate &&
                request.NativeEn48HeatingCandidates.Any(c=>c.Scenario==kind))
                throw new InvalidOperationException("EN48-6F4R3-ABSORPTION_FEEDBACK_HOLD: must replay H5056 with the same source and complete cooling generation coupling");
            if (h5056 is not {} baseline || heatingNetwork is null)
                throw new InvalidOperationException("EAW-H5056-ANNEXB-001: absorption feedback requires a baseline H5056 calculation.");
            var annexBRerun = heatingNetwork.Calculate(annexBAdditional);
            return (baseline,annexBRerun);
        });
        // ExecuteCoupled returns null exactly when no positive absorption
        // provision exists. Preserve that original scope gate for all later
        // storage and generator atomic carrier posting transactions.
        bool absorptionFeedbackRequired = annexB is not null;
        if (annexB is not null) h5058 = annexB.Cooling;
        var external = request.ExternalSystemEnergy;
        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && external.HouseholdOrOperationalElectricity is null)
        {
            external = external with
            {
                HouseholdOrOperationalElectricity = new H5050OperationalElectricityCalculator().Calculate(project, profiles),
                NwgBsbSourceClosed = true
            };
        }
        // A physical residential project owns HHSB through its resolved B8110-5 usage profiles.
        // Never reinterpret a physical NWG residential-analogue calculation as an authored dwelling.
        // Explicit external electricity remains authoritative; do not post a second HHSB stream.
        if (external.HouseholdOrOperationalElectricity is null &&
            project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding &&
            request.Project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding)
            external = external with { HouseholdOrOperationalElectricity = new H5050HouseholdElectricityCalculator().Calculate(project, profiles) };
        external = external with { H5057FinalEnergyIntegrated = h5057?.IsCalculated ?? true };
        external=TransferCooling(h5058,external,HasUncooledFan(request,project,coolingDefinitions));

        var diagnostics = new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
        if(activeUnifiedStorage is { Count: > 0 })
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-5-6C7-PHYSICAL-AUDIT",
                IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Information,
                "Unified multi-source physical storage receipts verified for "+activeUnifiedStorage.Count+
                " zone(s); distinct physical tank ownership and climate closure checked. " +
                "No secondary solar posting. Legacy carrier rows remain authoritative unless the opt-in Stage6C8 source-exact atomic H5056/H5050 transaction subsequently succeeds."));
        var weights = project.UseZones.Count == 0 ? new double[12] : project.UseZones[0].ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray();
        if (zul is not null) external = zul.Apply(external);
        var ledger = H5050MonthlyServiceSettlement.FromNative(project, h5056, lighting, external, weights, diagnostics);
        if (HasUncooledFan(request,project,coolingDefinitions) && kind is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))
        {
            var id=project.UseZones.Single().Id;
            var fanRow=RequireFan(h5057,request.RltDefinitions.Single(),id);
            var fanRows=ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).ToArray();
            if(Enumerable.Range(0,12).Any(m=>Math.Abs(fanRows.Sum(x=>x.EnergyKilowattHours[m])-
                fanRow.FanFinalEnergyHeating[m])>1e-8))
                throw new InvalidOperationException("Heating fan transfer differs from Eq.244.");
            var outside=kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;
            if(fanRow.FanFinalEnergyCooling.AnnualSum>0)
                ledger=new H5050MonthlyServiceSettlement(ledger.Flows.Append(
                    FanFlow(id,fanRow.FanFinalEnergyCooling,false,outside))).Freeze(ledger);
        }
        // Stage 6C.8: source-exact atomic H5056/H5050 physical storage rebase.
        // The entire candidate is built and independently replayed BEFORE either
        // result is assigned; no partially posted carrier rows or plant losses.
        // The old Stage 6C.7 audit-only path is preserved if no binding is supplied.
        var unifiedAtomic = kind switch
        {
            H5050ScenarioKind.RealReferenceClimate => request.NativeUnifiedStorageAtomicBindingsByClimate
                .GetValueOrDefault(ClimateBasis.Reference),
            H5050ScenarioKind.RealSiteClimate => request.NativeUnifiedStorageAtomicBindingsByClimate
                .GetValueOrDefault(ClimateBasis.Site),
            _ => null
        };
        // Stage6C9: physically undivided heating + DHW plant. Use a single
        // device-carrier receipt for total H5050 energy, never a fictitious
        // service allocation. Keep H5056 service HEB/HTEB marked unresolved.
        // Stage 6E.3: both independent physical climate receipts must be present.
        H5050NativeDistrictEnergyCoupling.ValidateClimatePair(request.NativeDistrictEnergyCandidates);
        H5050NativeEn48HeatingCoupling.ValidateClimatePair(request.NativeEn48HeatingCandidates);
        // Stage 6D.3: do not silently ignore a CHP candidate. Both real climate
        // scenarios need their own physical hourly dispatch, but the same frozen
        // installed generator, electrical bus and tank identity.
        if(request.NativeChpCandidates.Count>0)
        {
            if(request.NativeUnifiedSharedPlantBindingsByClimate.Count==0 ||
                request.NativeChpCandidates.GroupBy(x=>x.GeneratorId,StringComparer.Ordinal).Any(g=>
                    g.Count()!=2 || g.Select(x=>x.Scenario).Distinct().Count()!=2 ||
                    !g.Any(x=>x.Scenario==H5050ScenarioKind.RealReferenceClimate) ||
                    !g.Any(x=>x.Scenario==H5050ScenarioKind.RealSiteClimate) ||
                    g.Select(x=>(x.SystemId,x.ZoneId,x.StorageId,x.FuelCarrier,x.ElectricalBusId))
                        .Distinct().Count()!=1))
                throw new InvalidOperationException("EN44-6D3-CLIMATE: source-verified CHP must be posted by the one shared physical plant, with independent SITE and REFERENCE hourly generation and identical frozen topology");
        }
        if(request.NativeUnifiedSharedPlantBindingsByClimate.Count>0 &&
            kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)
        {
            var maps=request.NativeUnifiedSharedPlantBindingsByClimate;
            if(!maps.TryGetValue(ClimateBasis.Reference,out var referencePlants) ||
                !maps.TryGetValue(ClimateBasis.Site,out var sitePlants) ||
                referencePlants is null || sitePlants is null ||
                referencePlants.Count!=1 || sitePlants.Count!=1 ||
                !referencePlants.Keys.Single().Equals(sitePlants.Keys.Single()) ||
                referencePlants.Values.Single().PhysicalStorageId!=sitePlants.Values.Single().PhysicalStorageId)
                throw new InvalidOperationException("EN15316-5-6C9-CLIMATE: shared plant must have distinct receipts for site and reference climates, with the same physical storage identity");
        }
        var unifiedShared = kind switch
        {
            H5050ScenarioKind.RealReferenceClimate => request.NativeUnifiedSharedPlantBindingsByClimate
                .GetValueOrDefault(ClimateBasis.Reference),
            H5050ScenarioKind.RealSiteClimate => request.NativeUnifiedSharedPlantBindingsByClimate
                .GetValueOrDefault(ClimateBasis.Site),
            _ => null
        };
        bool sharedStoragePostingApplied=false;
        if(unifiedShared is {Count:>0})
        {
            if(unifiedAtomic is {Count:>0} || activeUnifiedStorage is null || h5056 is null ||
                unifiedShared.Count!=1 || activeUnifiedStorage.Count!=1 || absorptionFeedbackRequired ||
                request.NativeSolarThermalPostingsByClimate.Count>0)
                throw new InvalidOperationException("EN15316-5-6C9-SCOPE: concurrent or incomplete source posting; no second solar or boiler dispatch");
            var owned=unifiedShared.Single();
            if(owned.Value.Scenario!=kind ||
                !activeUnifiedStorage.TryGetValue(owned.Key,out var evidence) ||
                request.HeatingDhwDefinitions.Count(x=>x.ZoneId==owned.Key)!=1)
                throw new InvalidOperationException("EN15316-5-6C9-BINDING: zone/climate/plant owner not source-exact");
            var committed=H5056UnifiedStorageSharedPlantClosure.Apply(h5056,ledger,evidence,
                owned.Value,request.HeatingDhwDefinitions.Single(x=>x.ZoneId==owned.Key),
                request.NativeHeatPumpCandidates.Where(x=>x.Scenario==kind).ToArray(),
                request.NativeBoilerCandidates.Where(x=>x.Scenario==kind).ToArray(),
                request.NativeChpCandidates.Where(x=>x.Scenario==kind).ToArray());
            h5056=committed.H5056;
            ledger=committed.H5050;
            sharedStoragePostingApplied=true;
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-5-6C9-UNDIVIDED-PLANT",
                IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                "Shared heating+DHW physical plant settled exactly at generator carrier and tank level. " +
                "National H5056 service-specific generator HEB/HTEB remains unallocated and is NOT claimed source-closed. "+
                committed.Proof));
        }
        bool hydronicStoragePostingApplied=false;
        if(unifiedAtomic is { Count: >0 })
        {
            if(activeUnifiedStorage is null || h5056 is null || unifiedAtomic.Count!=1 ||
                activeUnifiedStorage.Count!=1 || absorptionFeedbackRequired)
                throw new InvalidOperationException("EN15316-5-6C8-ATOMIC-SCOPE: physical plant, H5056 and source candidates cannot be independently posted twice");
            var binding=unifiedAtomic.Single();
            if(binding.Value.Scenario!=kind)
                throw new InvalidOperationException("EN15316-5-6C8-CLIMATE-SCENARIO: source proof belongs to a different climate state");
            if(!activeUnifiedStorage.TryGetValue(binding.Key,out var evidence) ||
                !request.HeatingDhwDefinitions.Any(x=>x.ZoneId==binding.Key))
                throw new InvalidOperationException("EN15316-5-6C8-BINDING: no unique authored zone/storage evidence");
            var definition=request.HeatingDhwDefinitions.Single(x=>x.ZoneId==binding.Key);
            Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> replay = candidate =>
            {
                var ds=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
                var newLedger=H5050EnergyFlowFactory.Build(project,candidate,lighting,external,weights,ds);
                if(ds.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    throw new InvalidOperationException("EN15316-5-6C8-REPLAY-ERROR: rebalanced H5050 contains source errors");
                return newLedger;
            };
            var committed=H5056UnifiedStorageAtomicClosure.Apply(h5056,ledger,evidence,
                binding.Value,definition,replay,
                request.NativeHeatPumpCandidates.Where(x=>x.Scenario==kind).ToArray(),
                request.NativeBoilerCandidates.Where(x=>x.Scenario==kind).ToArray());
            h5056=committed.H5056;
            ledger=committed.H5050;
            hydronicStoragePostingApplied=true;
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-5-6C8-ATOMIC-CLOSED",
                IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Information,
                "Single-service physical multi-source storage was atomically rebased in H5056 and H5050; " +
                "device owners: "+string.Join(",",committed.ReplacedDeviceIds)+"; "+committed.Proof));
        }
        // Stage 6B.5: source-verified physical generation must first close H5056's
        // generator loss / environmental yield / HEB / HTEB / auxiliary ownership.
        // Commit both H5056 and H5050 atomically after an independent factory replay;
        // never run a second source posting over the successful rebased ledger.
        bool heatPumpPostingApplied = false;
        string? heldHeatPumpCrossLedgerPosting = null;
        if (!hydronicStoragePostingApplied && !sharedStoragePostingApplied && h5056 is not null && request.NativeHeatPumpCandidates.Any(c => c.Scenario == kind))
        {
            try
            {
                if (absorptionFeedbackRequired)
                    throw new InvalidOperationException("EN4-6B5-117: absorption cooling feedback requires coupled H5056 rebasing");
                if (request.NativeBoilerCandidates.Any(c => c.Scenario == kind))
                    throw new InvalidOperationException("EN4-6B5-118: concurrent boiler source posting requires unified atomic ownership");
                // Stage6B6: multizone shared generators require a plant-exact, independently
                // audited allocation. All other scenarios retain Stage6B5 single-zone behavior.
                var shared = request.NativeSharedHeatPumpPlantEvidence.Where(e=>e.Scenario==kind).ToArray();
                if (shared.Length>1)
                    throw new InvalidOperationException("EN4-6B6-300: ambiguous multiple shared plant allocations");
                Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> replayFactory = rebased =>
                {
                    var replayDiagnostics = new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
                    var replay = H5050EnergyFlowFactory.Build(project, rebased, lighting,
                        external, weights, replayDiagnostics);
                    if (replayDiagnostics.Any(d => d.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                        throw new InvalidOperationException("EN4-6B6-301: rebuilt H5050 source ledger has error diagnostics");
                    return replay;
                };
                var closed = shared.Length==1
                    ? null
                    : H5056NativeHeatPumpCrossLedgerClosure.Apply(h5056, ledger,
                        request.NativeHeatPumpCandidates, kind, replayFactory);
                var closedShared = shared.Length==1
                    ? H5056SharedHeatPumpCrossLedgerClosure.Apply(h5056, ledger,
                        request.NativeHeatPumpCandidates, shared[0], kind, replayFactory)
                    : null;
                h5056 = closedShared?.H5056 ?? closed!.H5056;
                ledger = closedShared?.H5050 ?? closed!.H5050;
                heatPumpPostingApplied = true;
                diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                    closedShared is null ? "EAW-EN15316-4-2-6B5-REBASED" : "EAW-EN15316-4-2-6B6-SHARED-REBASED",
                    IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Information,
                    (closedShared?.Status ?? closed!.Status) + "; sources=" + string.Join(",",closedShared?.GeneratorPaths ?? closed!.GeneratorPaths)));
            }
            catch (InvalidOperationException ex) when (
                ex.Message.StartsWith("EN4-6B6-",StringComparison.Ordinal) ||
                ex.Message.StartsWith("EN4-6B5-",StringComparison.Ordinal) ||
                ex.Message.StartsWith("EN4-6B4-1",StringComparison.Ordinal))
            {
                heldHeatPumpCrossLedgerPosting = ex.Message;
                diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                    "EAW-EN15316-4-2-6B5-HOLD", IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                    "H5056 cross-ledger physical rebase withheld; original H5056 remains unchanged: " + ex.Message));
            }
        }
        // If 6B.5 holds, neither generator may post partial energy: keep the
        // entire original H5056 and H5050 source state unchanged and source-open.
        // Stage 6A.4: a candidate from a physically valid hourly boiler is not by itself
        // proof that this H5050 scenario owns an exclusive and normatively closed source row.
        // Where evidence is insufficient, retain the ORIGINAL ledger and mark this scenario
        // source-open. Invalid/fabricated inputs and duplicate postings remain hard errors.
        string? heldBoilerPosting = null;
        try
        {
            if (!heatPumpPostingApplied && heldHeatPumpCrossLedgerPosting is null && !hydronicStoragePostingApplied && !sharedStoragePostingApplied)
                ledger = H5050NativeBoilerReplacement.Apply(ledger,
                    h5056?.Zones ?? Array.Empty<H5056ZoneHeatingDhwSystemResult>(),
                    request.NativeBoilerCandidates,kind);
        }
        catch (InvalidOperationException ex) when (
            ex.Message.StartsWith("EN4-6A4-303:",StringComparison.Ordinal) ||
            ex.Message.StartsWith("EN4-6A4-304:",StringComparison.Ordinal) ||
            ex.Message.StartsWith("EN4-6A4-305:",StringComparison.Ordinal) ||
            ex.Message.StartsWith("EN4-6A4-308:",StringComparison.Ordinal) ||
            ex.Message.StartsWith("EN4-6A4-309:",StringComparison.Ordinal))
        {
            heldBoilerPosting = ex.Message;
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-4-1-6A4-HOLD",IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                $"Native boiler posting was withheld for {kind}; original H5056 carrier rows retained. {ex.Message}"));
        }
        // Stage 6B.4: physically verified generation-only electricity and independently
        // certified backup source replace EXISTING H5056 source-exact carrier components.
        // A HOLD retains the entire pre-Stage6B4 ledger; H5050 never sees a partial posting.
        string? heldHeatPumpPosting = null;
        try
        {
            if (!heatPumpPostingApplied && heldHeatPumpCrossLedgerPosting is null && !hydronicStoragePostingApplied && !sharedStoragePostingApplied)
                ledger = H5050NativeHeatPumpReplacement.Apply(ledger,
                    h5056?.Zones ?? Array.Empty<H5056ZoneHeatingDhwSystemResult>(),
                    request.NativeHeatPumpCandidates, kind);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("EN4-6B4-1",StringComparison.Ordinal))
        {
            heldHeatPumpPosting = ex.Message;
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-4-2-6B4-HOLD",IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                $"Heat pump source replacement withheld for {kind}; original H5056 carrier rows retained. {ex.Message}"));
        }
        // WP21-R2D: source-exact pump ownership is attached ONLY to the already
        // posted H5056 auxiliary constituent, after HP/boiler replacement and
        // before the national AC conversion. No extra electricity is added.
        if(request.NativeAcceptedHydronicPumpCandidates.Any(c=>c.Scenario==kind))
        {
            if(heldBoilerPosting is not null || heldHeatPumpPosting is not null ||
               heldHeatPumpCrossLedgerPosting is not null)
                throw new InvalidOperationException("WP21-R2D-PUMP-HOLD:GENERATOR_POSTING_HELD");
            ledger=H5050NativeAcceptedHydronicPumpReplacement.Apply(ledger,
                request.NativeAcceptedHydronicPumpCandidates,kind);
        }
        // WP21-R2D: admit only an independently authored single-luminaire
        // H5059 segment that exactly agrees with the original H5059 monthly
        // electricity. Attach device identity without changing carrier kWh.
        if(request.NativeAcceptedLuminaireCandidates.Any(c=>c.Scenario==kind))
            ledger=H5050NativeAcceptedLightingOwnership.Apply(ledger,
                request.NativeAcceptedLuminaireCandidates,kind);
        // Stage 6F.3 source-exact verification of existing unchanged H5056/H5050 fuel/aux rows.
        // Never allow independent EN48 and EN4/HP/CHP/shared-storage double claims.
        if(request.NativeEn48HeatingCandidates.Any(c=>c.Scenario==kind))
        {
            if(hydronicStoragePostingApplied || sharedStoragePostingApplied || heatPumpPostingApplied ||
               request.NativeBoilerCandidates.Any(c=>c.Scenario==kind) ||
               request.NativeHeatPumpCandidates.Any(c=>c.Scenario==kind) ||
               request.NativeChpCandidates.Any(c=>c.Scenario==kind))
                throw new InvalidOperationException("EN48-6F3-DOUBLE_SOURCE: concurrent source replacements must be physically reconciled before H5050");
            ledger=H5050NativeEn48HeatingCoupling.Apply(ledger,
                h5056?.Zones ?? Array.Empty<H5056ZoneHeatingDhwSystemResult>(),
                request.NativeEn48HeatingCandidates,kind);
            if(request.ActivateNativeEn48InNationalCalculate)
                H5056En48Activation.VerifyH5050(ledger,
                    h5056!,request.NativeEn48HeatingCandidates,kind);
            diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                "EAW-EN15316-4-8-6F3-NATIVE_POSTED",
                IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Information,
                request.ActivateNativeEn48InNationalCalculate
                    ? "EN15316-4-8 typed source injected before H5056; H5050 built from the new H5056 and verified by generator-exact proof."
                    : "EN15316-4-8 monthly hourly fuel/aux validated against unchanged H5056 and H5050 source ledgers; no new carrier rows or unbalanced rebasing."));
        }
        ledger = AppendIndependentPhotovoltaic(request, climate, ledger, diagnostics);
        // Stage 6E.3 LAST ledger mutation: PV assembler rebuilds the record and must not
        // accidentally discard the non-additive district supplier evidence.
        ledger = H5050NativeDistrictEnergyCoupling.Apply(ledger,h5056,
            request.NativeDistrictEnergyCandidates,kind);
        var heating = h5056 is null ? MonthlyValues<EnergyKWh>.Zero : Sum(h5056.Zones.Select(x => x.HeatingEnergyDemandKilowattHours));
        var heatingTechnology = h5056 is null ? MonthlyValues<EnergyKWh>.Zero : Sum(h5056.Zones.Select(x => x.HeatingTechnologyEnergyDemandKilowattHours));
        var cooling = h5058.TotalFinalEnergy;
        var coolingTechnology = cooling;
        var lightingEnergy = lighting is null ? MonthlyValues<EnergyKWh>.Zero : Sum(lighting.Zones.Select(x => x.MonthlyLightingEnergyKilowattHours));
        if (zul is not null) lightingEnergy = zul.Lighting;
        var humidificationEnergy = Sum(ledger.Flows
            .Where(x => !x.IsExport && x.Use == H5050EnergyUse.Humidification)
            .Select(x => x.EnergyKilowattHours));
        var baseElectricity = external.HouseholdOrOperationalElectricity ?? MonthlyValues<EnergyKWh>.Zero;

        // B11C: an executable T46 branch is not source closure. Keep the existing
        // numeric receipt, but expose the actual HP source/auxiliary hold independently
        // of ventilation and the general allowable-equipment gate.
        var groundwaterSourceOpen = h5056?.Zones.Any(x =>
            x.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump &&
            !x.CompleteHeatingEnergyDemandCalculated) == true;
        if(request.NationalServices is not null)
        {
            if(h5056Pre is not {Zones.Count:1}||h5056 is not {Zones.Count:1}||
               h5056.Zones[0].RuntimeSourceEvidence?.ConnectedInlets is not {} connection)
                throw new InvalidOperationException(kind+" missing physical service or generator receipt.");
            var serviceInput=h5056Pre.Zones[0];
            var serviceOutput=h5056.Zones[0];
            var id=serviceInput.ZoneId;
            if(serviceOutput.ZoneId!=id||project.UseZones.Single().Id!=id)
                throw new InvalidOperationException(kind+" changed recovery owner.");
            var applied=serviceInput.RecoverableDhwLossesKilowattHours.ToArray();
            var recovered=serviceOutput.RecoverableDhwLossesKilowattHours;
            var transferred=prepared.Project.ExternalBalanceTransfers.ZoneTransfers.Single(t=>t.ZoneId==id)
                .RecoverableDomesticHotWaterLosses.ToArray();
            if(!transferred.SequenceEqual(demandView.IsNwgResidentialAnalogue?new double[12]:applied))
                throw new InvalidOperationException(kind+" stale or competing building heat transfer.");
            var delta=MonthlyHeatRecovery.MaximumChange(recovered.ToArray(),applied);
            if(physicalHeat&&!project.ExternalBalanceTransfers.ZoneTransfers.Single(t=>t.ZoneId==id)
                .RecoverableDomesticHotWaterLosses.ToArray().SequenceEqual(applied))
                throw new InvalidOperationException(kind+" stale physical network DHW feedback.");
            var serviceVectors=new[]{serviceDemand.HeatingDemand.ToArray(),coolingDemand.CoolingDemand.ToArray(),
                connection.BuildingHeating.ToArray(),connection.BuildingDhw.ToArray(),heating.ToArray(),cooling.ToArray(),
                serviceOutput.Ledger.AuxiliaryEnergyHeating.ToArray(),serviceOutput.Ledger.AuxiliaryEnergyDhw.ToArray()}
                .Concat(ledger.Flows.Select(f=>f.EnergyKilowattHours.ToArray())).ToArray();
            var carrierRows=ledger.Flows.Select(f=>(f.Use,f.Carrier,f.IsExport)).ToArray();
            var change=previousServices is not null&&previousRows is not null&&previousRows.SequenceEqual(carrierRows)
                ?MonthlyHeatRecovery.VectorChange(serviceVectors,previousServices):double.PositiveInfinity;
            if(delta>MonthlyHeatRecovery.ToleranceKwh||change>MonthlyHeatRecovery.ToleranceKwh)
            {
                previousServices=serviceVectors;
                previousRows=carrierRows;
                if(delta>MonthlyHeatRecovery.ToleranceKwh)
                {
                    h5056Pre=h5056Pre with {Zones=new[]{serviceInput with {RecoverableDhwLossesKilowattHours=recovered}}};
                    project=MonthlyHeatRecovery.WithRecoveredWaterHeat(project,id,recovered,kind.ToString());
                    // The NWG residential analogue excludes external DHW and
                    // lighting gains. Never inject the installed transfers into it.
                    if(!demandView.IsNwgResidentialAnalogue)
                        prepared=prepared with {Project=MonthlyHeatRecovery.WithRecoveredWaterHeat(prepared.Project,id,recovered,kind.ToString())};
                }
                return null;
            }
            convergence?.Add(new(kind,iteration,delta,change,carrierRows.Length,connection,
                Array.AsReadOnly(applied),Array.AsReadOnly(recovered.ToArray()),Array.AsReadOnly(transferred),
                demandView.IsNwgResidentialAnalogue));
        }
        var h5056Admission = H5050HeatingSourceAdmission.Evaluate(h5056,request.NationalServices is not null);
        var h5056Closed = h5056Admission.IsClosed;
        var h5057Applicable = project.VentilationDefinitions.Any(x => x.Mode != VentilationMode.Natural);
        var h5057Closed = !h5057Applicable || (external.H5057FinalEnergyIntegrated
            && (h5057?.IsCalculated ?? false)
            && h5057!.ExecutionProfileId == H5057ExecutionProfiles.ReconciledProduction.ProfileId
            && h5057.SourceSurfaceClosed);
        // A positive useful cooling demand requires an H 5058 final-energy route. Without a
        // cooling-system definition the H 5050 result remains fail-closed; final cooling energy,
        // primary energy and CO2 must not be invented or reported as complete.
        var h5058Applicable = coolingDefinitions.Count > 0
            || coolingDemand.AnnualCoolingDemandKilowattHours > 1e-9 || h5058.ResidentialFanOnly.Count>0;
        // Use the very same H5058 allocation receipt as the comparative service route.
        // A physically missing room cooling share is not a new final-energy flow.
        var coolingAllocations = h5058.Zones.Where(z=>z.Eq1To18 is not null)
            .Select(z=>(z.ZoneId,Receipt:H5058CoolingAllocationReceipt.Create(z))).ToArray();
        var coolingCoverageClosed = coolingAllocations.All(x=>x.Receipt.UnallocatedKilowattHours<=1e-8);
        var h5058Closed = !h5058Applicable || (external.H5058FinalEnergyIntegrated && h5058.SourceSurfaceClosed && coolingCoverageClosed);
        var bsbClosed = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding || external.NwgBsbSourceClosed;
        var independentPvClosed = request.PhotovoltaicDefinitions.All(x => x.SourceInputsClosed);
        var referenceCoefficientDiagnostic = request.UseOibReferenceBoilerCoefficientsInAllowableScenarios &&
            (kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate) &&
            request.HeatingDhwDefinitions.Any(x => H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(x.Preset));
        // The current allowable scenario does not yet materialize the complete OIB §8 equipment
        // projection. Do not mark the scenario source-closed just because calculators execute.
        var referenceBoundary = isAllowable ? preparedReference ?? H5050ReferenceRequirementBoundary.Evaluate(request.HeatingDhwDefinitions
            .Select(x => request.NationalServices is null
                ? H5050ReferenceEquipmentPlanner.Resolve(x,project.RegulatoryContext.BuildingCategory)
                : request.NationalServices.ReferencePlan(x,project.RegulatoryContext.BuildingCategory)).ToArray()) : null;
        if (referenceBoundary is not null)
        {
            var resolvedRltIds = (h5057Pre?.AirChangeTransfers ?? request.PreBalanceTransfers.RltAirChangeTransfers).Select(x => x.VentilationId).ToHashSet();
            var missingFlows = project.VentilationDefinitions.Where(v => v.Mode != VentilationMode.Natural &&
                (!v.MechanicalAirFlowCubicMetresPerHour.HasValue || !double.IsFinite(v.MechanicalAirFlowCubicMetresPerHour.Value) || v.MechanicalAirFlowCubicMetresPerHour.Value <= 0)).ToArray();
            var allowResolvedAirflow = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && missingFlows.Length > 0 && missingFlows.All(v => resolvedRltIds.Contains(v.Id));
            if(referenceBoundary.IndependentPlant is null)
                referenceBoundary=PrepareReferenceServices(referenceBoundary,project,allowResolvedAirflow,null);
        }
        var comparativeAirWaterQuality = releasedHeating.Any(UsesComparativeAirWaterQuality);
        var allowableHeatingEquipmentOpen = isAllowable &&
            (comparativeAirWaterQuality || referenceBoundary?.NormativeLimitAvailable != true);
        var sourceClosed = !ledger.Flows.Any(f=>f.UncooledNwgFanOutsideCertificateScope) &&
            !allowableHeatingEquipmentOpen && !referenceCoefficientDiagnostic && h5056Closed && h5057Closed && h5058Closed && bsbClosed && independentPvClosed
            && ledger.PhotovoltaicAllocationSourceClosed
            && heldBoilerPosting is null
            && heldHeatPumpPosting is null
            && heldHeatPumpCrossLedgerPosting is null
            && !sharedStoragePostingApplied // H5056 per-service HEB/HTEB is not normatively attributable
            && diagnostics.All(x => x.Severity != IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);

        var hasBatterySourceGap = h5056?.Zones.Any(x => x.Ledger.ElectricalStoragePresent && !x.Ledger.ElectricalStorageParametersSourceClosed) ?? false;
        var hasMonthlyFactorSourceGap = request.ExternalMonthlyConversionFactors.Count == 0 && request.HeatingDhwDefinitions.Any(x =>
            x.Preset == H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion);
        sourceClosed &= !fanCalendar && !hasMonthlyFactorSourceGap && !hasBatterySourceGap && !groundwaterSourceOpen;
        var classifiedDependencyNote = string.Join(" ", new[]
        {
            hasBatterySourceGap
                ? $"Electrical storage is present: OIB RL6:2025 4.9.4 supplies the legal monthly cap. Physical battery dispatch remains unresolved ({H5056RenewableSpecialRoutes.BatterySourceGapProfileId})."
                : string.Empty,
            hasMonthlyFactorSourceGap
                ? $"{H5050MonthlyConversionFactorCatalog.ProfileId}: twelve monthly conversion-factor rows are not supplied; annual rows remain an explicit non-accepted fallback."
                : string.Empty
        }.Where(x => x.Length > 0));
        var sourceNote = sourceClosed
            ? $"{kind}: all executable H 5056/H 5057/H 5058/BSB production stages are closed."
            : $"{kind}: all production stages executed, but at least one upstream source-closure gate remains open; numerical acceptance is not promoted.";
        if(fanCalendar)sourceNote+=" Residential fan calendar uses reference ventilation with actual gains; applicability remains open.";
        if (comparativeAirWaterQuality)
            sourceNote += " Allowable comparative air/water heat-pump quality uses OIB RL6:2025 §8. Service topology and rating remain comparison inputs.";
        if (classifiedDependencyNote.Length > 0) sourceNote += " Classified source dependency: " + classifiedDependencyNote;
        // Stage5F.1: report the actual failing provenance gate for each materialized
        // scenario. A generic source-open flag cannot identify which upstream model
        // requires an engineering decision; diagnostics never alter the acceptance test.
        if (!sourceClosed)
        {
            var openGates = new List<string>();
            if (allowableHeatingEquipmentOpen) openGates.Add("OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD");
            if (referenceCoefficientDiagnostic) openGates.Add("OIB_REFERENCE_COEFFICIENTS_ONLY_FULL_EQUIPMENT_AND_GAIN_STATE_HOLD");
            if (hasMonthlyFactorSourceGap) openGates.Add("MONTHLY_CONVERSION_FACTORS");
            if (hasBatterySourceGap) openGates.Add("ELECTRICAL_STORAGE_PARAMETERS");
            if (!h5056Closed)
            {
                openGates.Add("H5056_SYSTEM");
                openGates.AddRange(h5056Admission.Findings);
            }
            if (groundwaterSourceOpen) openGates.Add("H5056_GROUNDWATER_SOURCE_BOUNDARY_HOLD");
            if (sharedStoragePostingApplied) openGates.Add("SHARED_STORAGE_H5056_SERVICE_ATTRIBUTION");
            if (!h5057Closed) openGates.Add("H5057_RLT");
            if (!h5058Closed)
            {
                openGates.Add("H5058_COOLING");
                foreach(var allocation in coolingAllocations.Where(x=>x.Receipt.UnallocatedKilowattHours>1e-8))
                    openGates.Add($"H5058_UNALLOCATED_COOLING:{allocation.ZoneId.Value}:{allocation.Receipt.UnallocatedKilowattHours:R} kWh; outside-period={allocation.Receipt.ZeroPeriodUnallocatedKilowattHours:R} kWh");
                foreach (var z in h5058.Zones.Where(z => !z.SourceInputsClosed))
                {
                    var components = new List<string>();
                    if (z.Eq1To18?.SourceInputsClosed == false) components.Add("EQ1_18");
                    if (z.Eq19To25?.SourceInputsClosed == false) components.Add("EQ19_25");
                    if (z.Eq26To31?.SourceInputsClosed == false) components.Add("EQ26_31");
                    if (z.Eq32To60?.SourceInputsClosed == false) components.Add("EQ32_60");
                    if (z.Eq61To64?.SourceInputsClosed == false) components.Add("EQ61_64");
                    openGates.Add($"H5058_ZONE:{z.ZoneId.Value}:{string.Join("+", components)}" +
                        (z.CoverageNote.Contains("Annex B two-pass", StringComparison.Ordinal)
                            ? ":" + z.CoverageNote[z.CoverageNote.LastIndexOf("Annex B two-pass", StringComparison.Ordinal)..]
                            : string.Empty));
                }
            }
            if (heldBoilerPosting is not null) openGates.Add("BOILER_NATIVE_POSTING:" + heldBoilerPosting);
            if (heldHeatPumpPosting is not null) openGates.Add("HP_NATIVE_POSTING:" + heldHeatPumpPosting);
            if (heldHeatPumpCrossLedgerPosting is not null) openGates.Add("HP_H5056_CROSS_LEDGER:" + heldHeatPumpCrossLedgerPosting);
            if (!bsbClosed) openGates.Add("B8110_BSB");
            if (!independentPvClosed || !ledger.PhotovoltaicAllocationSourceClosed) openGates.Add("PV_ALLOCATION");
            if (diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)) openGates.Add("TRANSFER_DIAGNOSTICS");
            sourceNote += " Unclosed upstream gates: " + string.Join(", ", openGates) + ".";
        }

        var conditionalCalendar=h5058.Zones.SelectMany(z=>z.Eq1To18?.ConditionalCalendar??Array.Empty<H5058ConditionalCoolingMonth>()).ToArray();
        if(conditionalCalendar.Length>0)
        {
            sourceClosed=false;
            sourceNote+=" H5058_CONDITIONAL_CALENDAR: "+H5058ConditionalCoolingMonth.ProfileId+
                "; printed zero duration retained in receipt; available operating hours and rated capacity checked; months="+
                string.Join(",",conditionalCalendar.Select(m=>m.Month))+".";
        }
        var systemFlows=BuildSystemFlowMetrics(coolingDemand,h5056,h5058);
        // Residential heating charts retain the H 5056 aggregate (including Eq. 244).
        // NWG charts follow the separate RLT service partition.
        if(request.NationalServices is not null &&
           project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
           h5056?.Zones.Any(z=>z.Ledger.VentilationFanAuxiliaryElectricity.AnnualSum>0)==true)
            systemFlows=ProjectHeatingOwnership(systemFlows,h5056,ledger);
        if(physicalReferenceCoolingBasis.HasValue)
        {
            if(physicalHeat)sourceNote+=" NWG_PHYSICAL_HEATING_BASIS: H5056 shares the physical reference-air balance with H5058. The HWB indicator retains the residential analogue.";
            // Keep the remaining mixed reference-service interpretation open.
            sourceClosed=false;
            sourceNote+=" NWG_PHYSICAL_COOLING_BASIS: H5058 uses the physical profile, not the residential HWB analogue; reference cooling and process-air integration remain subject to source qualification.";
        }
        if(request.NationalServices is not null && isAllowable)
            sourceNote+=" Independent reference service posting held; technical energy is an installed-equipment seed, not a qualified independent allowable result. State-first hold: "+(stateFirstHold??"UNCLASSIFIED")+".";

        return new H5050ScenarioInput(kind, ledger, heating, cooling, lightingEnergy, baseElectricity,
            project.Building.ConditionedGrossFloorAreaSquareMetres, sourceClosed,
            sourceNote,
            buildingDemandState,
            new H5050TechnicalEnergyStateResult(
                heating,
                heatingTechnology,
                cooling,
                coolingTechnology,
                lightingEnergy,
                humidificationEnergy))
        {
            SystemFlowMetrics = systemFlows,
            DistrictCoolingConversionApproval = request.DistrictCoolingConversionApproval,
            ReferenceRequirementBoundary = referenceBoundary,
        };
        }
    }

    private static bool IsHeatingFlow(H5050MonthlyEnergyFlow flow) => flow.Use is
        H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary;

    // The initial state-first lane is determined by service dependencies, not
    // case IDs or generator family. Coupled services must be recalculated on
    // the same independent graph before they can enter this transaction.
    // A single, declared mixed air/water cooling circuit has a physical
    // process-air owner. Keep its flow separate from Eq.9 envelope ventilation.
    private static bool HasIndirectProcessPlant(EawCalculationRequest request,EawProject project,
        IReadOnlyList<H5058CoolingDefinition> cold)
    {
        if(request.NationalServices is null||project.UseZones.Count!=1||
           project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding||
           request.HeatingDhwDefinitions.Count!=1||request.RltDefinitions.Count!=1||
           request.Project.VentilationDefinitions.Count!=1||cold.Count!=1)return false;
        var zone=project.UseZones.Single();
        var vent=request.Project.VentilationDefinitions.Single();
        var air=request.RltDefinitions.Single();
        var machine=cold.Single();
        return zone.IsCooled&&vent.Mode==VentilationMode.Mechanical&&!vent.NightVentilationAvailable&&
            vent.MechanicalAirFlowCubicMetresPerHour is >0&&vent.ZoneIds.Count==1&&vent.ZoneIds.Single()==zone.Id&&
            air.VentilationId==vent.Id&&air is {SystemKind:H5057SystemKind.ConstantVolumeProcess,
                Conditioning:H5057ConditioningKind.HeatingHumidificationCooling,SharedFanOwner:null,
                Humidifier:{Kind:H5057HumidifierKind.Evaporative,SourceInputsClosed:true},
                SourceInputsClosed:true,FrostProtection:null,MonthlyProcessCharacteristics:null,
                AirHeating:{Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true}}&&
            machine is {CoolingTopology:H5058CoolingTopology.CombinedRltAndStatic,
                SystemKind:H5058CoolingSystemKind.RltPlusFanCoilCompression,SourceInputsClosed:true,
                CapacityResolutionMode:H5058CoolingCapacityResolutionMode.Declared,IndependentPumps:null,
                AnnexBSharedHeatGeneratorId:null,FinalEnergyCarrier:H5050EnergyCarrier.Electricity,
                NominalCoolingCapacityKilowatts:>0}&&double.IsFinite(machine.NominalCoolingCapacityKilowatts)&&
            machine.ZoneIds.Count==1&&machine.ZoneIds.Single()==zone.Id&&
            request.NationalServices.ReferencePlan(request.HeatingDhwDefinitions.Single(),project.RegulatoryContext.BuildingCategory)
                is {ReferenceGenerator:H5050ReferenceGenerator.DistrictExchanger,DirectElectricBenchmark:null};
    }

    private static string? StateFirstDependencyHold(EawCalculationRequest request,EawProject project,
        IReadOnlyList<H5058CoolingDefinition> coolingDefinitions)
    {
        if(project.UseZones.Count!=1)return "MULTIZONE_REFERENCE_ALLOCATION";
        if(!CanExecuteIndependentCooling(project,coolingDefinitions)&&!HasIndirectProcessPlant(request,project,coolingDefinitions))return "COOLING_DEPENDENCY";
        if(request.HeatingDhwDefinitions.Any(d=>(H5056ResolvedHeatingEquipment.Services(d)&
            (H5056SystemFeature.Photovoltaics|H5056SystemFeature.ElectricalStorage|H5056SystemFeature.SolarThermal))!=0)
            &&!ReplacesInstalledElectricalRenewables(request,project)&&!ReplacesInstalledSolar(request,project))
            return "RENEWABLE_OR_STORAGE_DEPENDENCY";
        if((request.ExternalSystemEnergy with {HouseholdOrOperationalElectricity=null})!=new H5050ExternalSystemEnergy())
            return "EXTERNAL_SERVICE_ENERGY_DEPENDENCY";
        if(request.DistrictCoolingConversionApproval is not null)return "DISTRICT_COOLING_AUTHORITY";
        if(request.NativeBoilerCandidates.Count!=0||request.NativeHeatPumpCandidates.Count!=0||
           request.NativeAcceptedHydronicPumpCandidates.Count!=0||request.NativeAcceptedLuminaireCandidates.Count!=0||
           request.NativeChpCandidates.Count!=0||request.NativeDistrictEnergyCandidates.Count!=0||
           request.NativeEn48HeatingCandidates.Count!=0||request.ActivateNativeEn48InNationalCalculate)
            return "NATIVE_EQUIPMENT_DEPENDENCY";
        if(request.NativeSolarThermalPostingsByClimate.Count!=0||request.NativeUnifiedStorageEvidenceByClimate.Count!=0||
           request.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0||request.NativeUnifiedSharedPlantBindingsByClimate.Count!=0)
            return "NATIVE_STORAGE_DEPENDENCY";
        if(request.NativeWindElectricalCandidates.Count!=0||request.NativeElectricalBusEvidence.Count!=0||
           request.NativeHourlyElectricalBusEvidence.Count!=0)return "NATIVE_ELECTRICAL_DEPENDENCY";
        if(request.NativeAhuElectricalPostings.Count!=0||request.UnifiedVentilationPostings.Count!=0)
            return "NATIVE_AIR_POSTING_DEPENDENCY";
        return null;
    }

    // A prescribed combined stored boiler replaces the installed thermal
    // service train as a unit. Standalone postings remain guarded separately.
    private static bool ReplacesInstalledSolar(EawCalculationRequest request,EawProject project)
    {
        if(request.NationalServices is null||request.HeatingDhwDefinitions.Count!=1||
           request.PhotovoltaicDefinitions.Count!=0||project.UseZones.Count!=1)return false;
        var installed=request.HeatingDhwDefinitions.Single();
        var features=H5056ResolvedHeatingEquipment.Services(installed);
        if(installed.ZoneId!=project.UseZones.Single().Id||!features.HasFlag(H5056SystemFeature.SolarThermal)||
           (features&(H5056SystemFeature.Photovoltaics|H5056SystemFeature.ElectricalStorage|H5056SystemFeature.Chp))!=0)
            return false;
        return request.NationalServices.ReferencePlan(installed,project.RegulatoryContext.BuildingCategory) is
            {DirectElectricBenchmark:null,ReferenceGenerator:H5050ReferenceGenerator.Pellet or H5050ReferenceGenerator.GasCondensing};
    }

    // The independently prescribed combined electric reference replaces both
    // installed thermal services and their attached electrical renewable
    // equipment. This is the established comparative Zul boundary, not a
    // statement about statutory PV credit or battery dispatch. Standalone PV
    // and separately posted storage/solar sources retain their own authority.
    internal static bool ReplacesInstalledElectricalRenewables(EawCalculationRequest request,EawProject project)
    {
        if(request.NationalServices is null||request.HeatingDhwDefinitions.Count!=1||
           request.PhotovoltaicDefinitions.Count!=0||project.UseZones.Count!=1)return false;
        var installed=request.HeatingDhwDefinitions.Single();
        var features=H5056ResolvedHeatingEquipment.Services(installed);
        if(installed.ZoneId!=project.UseZones.Single().Id||
           !features.HasFlag(H5056SystemFeature.Photovoltaics)||
           (features&(H5056SystemFeature.SolarThermal|H5056SystemFeature.Chp))!=0)return false;
        var plan=H5050ReferenceEquipmentPlanner.ResolveServicePlans(installed,project.RegulatoryContext.BuildingCategory);
        return plan is {ReferenceGenerator:H5050ReferenceGenerator.AirWaterHeatPump,
            DirectHeatingExpenditure:true,DirectDhwExpenditure:true,
            DirectElectricBenchmark:{HeatingApplies:true,DhwApplies:true}};
    }

    // A selected mixed ledger is publishable on a single building thermal
    // state only when BOTH independently converged components have the same
    // recovery, useful service and cooling demand. Different recovered heat
    // needs a genuinely coupled re-solve; never average or add two balances.
    internal static double? ResolveMixedCommonThermalState(H5050ReferenceRequirementBoundary boundary)
    {
        if(boundary.Plans.Count!=1||boundary.AgeAlternatives.Count!=0||
           boundary.Plans[0] is not {DirectHeatingExpenditure:false,DirectDhwExpenditure:true,
               DirectElectricBenchmark:{HeatingApplies:false,DhwApplies:true}}||
           boundary.SelectedThermalServices is null||boundary.IndependentSpacePlant is not {} space||
           boundary.IndependentPlant is not {} water)return null;
        bool Ready(H5050ReferencePlantReceipt p)=>p is {
            Status:"CALCULATED_CONDITIONAL",
            ConnectedInlets:not null,ConditionalHeatingLedger:not null,
            IndependentDemand:{Zones.Count:1},IndependentHeatingResult:{Zones.Count:1},
            IndependentProject:{UseZones.Count:1},UsefulHeating:{Length:12},
            UsefulDhw:{Length:12},RecoverableDhw:{Length:12},
            IndependentAbsorption:null};
        bool Converged(H5050ReferencePlantReceipt p)=>p is {IndependentRecoveryPasses:>=2,
            IndependentRecoveryResidualKwh:>=0 and <=MonthlyHeatRecovery.ToleranceKwh,
            IndependentHeatingResidualKwh:>=0 and <=MonthlyHeatRecovery.ToleranceKwh};
        var selectedRecovery=space.SelectedWaterRecovery;
        if(!Ready(space)||!Ready(water)||!Converged(water)||
           (selectedRecovery is null?!Converged(space):!ReferenceEquals(selectedRecovery,water.OwnedWaterRecovery)||
                (space.ReferenceTechnology is ("GasCondensing" or "Pellet")&&!Converged(space)))||
           space.ReferenceAreaM2!=water.ReferenceAreaM2||
           space.ConnectedInlets!.FixedHeatingOwner==water.ConnectedInlets!.WaterOwner||
           space.ConnectedInlets.TankId==water.ConnectedInlets.TankId||
           space.IndependentProject!.UseZones.Single().Id!=water.IndependentProject!.UseZones.Single().Id)
            return null;
        var spaceTransfers=space.IndependentProject.ExternalBalanceTransfers.ZoneTransfers;
        var waterTransfers=water.IndependentProject.ExternalBalanceTransfers.ZoneTransfers;
        if(spaceTransfers.Count!=1||waterTransfers.Count!=1||
           spaceTransfers.Single().ZoneId!=waterTransfers.Single().ZoneId)return null;
        double Delta(double[] left,double[] right)=>left.Length==12&&right.Length==12&&
            left.Concat(right).All(double.IsFinite)?left.Zip(right,(x,y)=>Math.Abs(x-y)).Max():double.PositiveInfinity;
        var appliedSpaceRecovery=selectedRecovery?.Values.ToArray()??space.RecoverableDhw!;
        var balance=space.IndependentHeatingResult!.Zones.Single().FinalBalance?.ServiceBalanceMonths;
        if(selectedRecovery is not null&&(balance is not {Count:12}||
            Enumerable.Range(0,12).Any(m=>Math.Abs(balance[m].PreBalanceDhwRecovery-appliedSpaceRecovery[m])>MonthlyHeatRecovery.ToleranceKwh||
                Math.Abs(balance[m].FinalDhwRecovery-appliedSpaceRecovery[m])>MonthlyHeatRecovery.ToleranceKwh)))return null;
        var residual=new[]{
            Delta(space.UsefulHeating!,water.UsefulHeating!),Delta(space.UsefulDhw!,water.UsefulDhw!),
            Delta(appliedSpaceRecovery,water.RecoverableDhw!),
            Delta(space.IndependentDemand!.HeatingDemand.ToArray(),water.IndependentDemand!.HeatingDemand.ToArray()),
            Delta(space.IndependentDemand.CoolingDemand.ToArray(),water.IndependentDemand.CoolingDemand.ToArray()),
            Delta(spaceTransfers.Single().RecoverableDomesticHotWaterLosses.ToArray(),waterTransfers.Single().RecoverableDomesticHotWaterLosses.ToArray()),
            Delta(spaceTransfers.Single().LightingHeatGains.ToArray(),waterTransfers.Single().LightingHeatGains.ToArray()),
            Delta(appliedSpaceRecovery,spaceTransfers.Single().RecoverableDomesticHotWaterLosses.ToArray()),
            Delta(water.RecoverableDhw!,waterTransfers.Single().RecoverableDomesticHotWaterLosses.ToArray()),
            Delta(space.RecoverableDhw!,space.IndependentHeatingResult!.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray()),
            Delta(water.RecoverableDhw!,water.IndependentHeatingResult!.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray())
        }.Max();
        return residual<=MonthlyHeatRecovery.ToleranceKwh?residual:null;
    }

    // Absence is a physical property, not object nullability. Authoring and
    // persistence support explicit None sections as well as absent sections.
    // Contradictory active fields remain outside the natural-air projection.
    internal static bool IsPassiveAirRenewal(H5057RltDefinition d)
        =>d.SystemKind==H5057SystemKind.AirRenewal&&d.Conditioning==H5057ConditioningKind.None&&
          d.SharedFanOwner is null&&
          (d.AirHeating is null or {Topology:H5057AirHeatingTopology.None,
              DistributionLossKind:H5057AirDistributionLossKind.InsideConditionedZone,
              EmissionEfficiency:1,TransferEfficiency:.95,ExternalDuctSurfaceAreaSquareMetres:null,DirectSecondStageShare:null})&&
          (d.Humidifier is null or {Kind:H5057HumidifierKind.None,Requirement:H5057HumidityRequirement.None,
              EvaporativeType:null,EvaporativeControl:null,SteamTechnology:null,HumiditySetpointGramsPerKilogram:null})&&
          (d.FrostProtection is null or {ControlKind:H5057FrostPreheaterControlKind.None,
              ExplicitUncontrolledRuntimeHours:null,MonthlyControlledIntervals:null});

    // Residential air renewal can be declared entirely in the building
    // ventilation model. It has no H5057 process, shared fan or coil owner.
    // Match the declared airflow to the complete zone roster before Eq.9.
    internal static bool HasResidentialAirBoundary(EawProject project,IReadOnlyList<H5057RltDefinition> rlt)
    {
        if(project.RegulatoryContext.BuildingCategory is not
           (BuildingCategory.SingleFamilyHouse or BuildingCategory.MultiFamilyHouse)||rlt.Count!=0)
            return false;
        var vents=project.VentilationDefinitions;
        var served=vents.SelectMany(v=>v.ZoneIds).ToArray();
        return served.Length>0&&served.Length==project.UseZones.Count&&
            served.Distinct().Count()==served.Length&&served.ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&
            vents.Select(v=>v.Id).Distinct().Count()==vents.Count&&
            vents.All(v=>v.ZoneIds.Count>0&&v.Mode==VentilationMode.Mechanical&&
                v.MechanicalAirFlowCubicMetresPerHour is double q&&double.IsFinite(q)&&q>0&&
                v.MechanicalVentilatedVolumeFraction is >0 and <=1);
    }

    // Eq.9 supplies the natural-air boundary of Zul. Do not retain the
    // installed fan/heat recovery in the independent thermal project. Process
    // air, shared fan ownership, conditioning and frost heat still need a
    // separate resolved reference service graph; no implicit removal.
    internal static EawProject? MaterializeIndependentAirBoundary(EawProject project,
        VentilationConductanceResult referenceVentilation,IReadOnlyList<H5057RltDefinition> rlt,
        IUsageProfileService profiles)
    {
        if(project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural)&&rlt.Count==0)
            return project;
        // A nonresidential physical air-renewal unit can have the same
        // independently resolved Eq.9 natural boundary. Process coils and
        // active fans without a matching declaration cannot be discarded.
        if(rlt.Any(d=>!IsPassiveAirRenewal(d))||referenceVentilation is null||
           (!HasResidentialAirBoundary(project,rlt)&&
            !project.VentilationDefinitions.Where(v=>v.Mode!=VentilationMode.Natural).Select(v=>v.Id)
               .ToHashSet().SetEquals(rlt.Select(d=>d.VentilationId)))||
           referenceVentilation.Zones.Count!=project.UseZones.Count ||
           referenceVentilation.Zones.Select(z=>z.ZoneId).Distinct().Count()!=project.UseZones.Count ||
           !referenceVentilation.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id)) ||
           referenceVentilation.Zones.Any(z=>z.Mode!=VentilationMode.Natural ||
               z.MechanicallyVentilatedVolumeCubicMetres!=0 || z.EffectiveHeatRecoveryTemperatureEfficiency!=0) ||
           rlt.Select(d=>d.VentilationId).Distinct().Count()!=rlt.Count ||
           rlt.Any(d=>!project.VentilationDefinitions.Any(v=>v.Id==d.VentilationId&&v.Mode!=VentilationMode.Natural)))
            return null;
        var rate=profiles.Resolve(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(project)).HygienicAirChangePerHour;
        if(!double.IsFinite(rate)||rate<=0)return null;
        // Availability in the installed building does not establish night
        // operation in Zul. Check the actual independent Eq.9 monthly rows.
        foreach(var z in referenceVentilation.Zones)
        {
            var area=project.UseZones.Single(x=>x.Id==z.ZoneId).ConditionedGrossFloorAreaSquareMetres;
            var expected=H5050EquationKernel.ReferenceVentilationConductance(rate,area);
            if(!double.IsFinite(expected)||expected<=0||z.TotalSystemTemperatureEfficiencyHeating!=0||
               z.TotalSystemTemperatureEfficiencyCooling!=0||Enumerable.Range(0,12).Any(m=>
                 z.NaturalAirChangeRatesHeating[m]!=rate||z.NaturalAirChangeRatesCooling[m]!=rate||
                 z.MechanicalAirChangeRatesHeating[m]!=0||z.MechanicalAirChangeRatesCooling[m]!=0||
                 z.MechanicalConductanceHeating[m]!=0||z.MechanicalConductanceCooling[m]!=0||
                 z.TotalConductanceHeating[m]!=expected||z.TotalConductanceCooling[m]!=expected))
                return null;
        }
        return H505xPhysicalInputBinding.NaturalVentilationProject(project,false,rate);
    }

    // Resolve only declared cooling machines independent of process air.
    // Absorption needs a second heat-generation pass on the same state.
    internal static bool CanExecuteIndependentCooling(EawProject project,IReadOnlyList<H5058CoolingDefinition> definitions)
    {
        if(definitions.Count==0)return project.UseZones.All(z=>!z.IsCooled);
        var cooled=project.UseZones.Where(z=>z.IsCooled).Select(z=>z.Id).ToHashSet();
        var destinations=definitions.SelectMany(d=>d.ZoneIds).ToArray();
        return destinations.Length==cooled.Count&&destinations.Distinct().Count()==destinations.Length&&
            destinations.All(cooled.Contains)&&definitions.All(d=>
                d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared &&
                d.AnnexBSharedHeatGeneratorId is null && d.IndependentPumps is null &&
                (d.CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly ||
                    d.CoolingTopology==H5058CoolingTopology.Auto&&d.SystemKind==H5058CoolingSystemKind.AirCooledRoomCompression) &&
                (d.SystemKind is (H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression) ||
                    d.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab &&
                    d.FinalEnergyCarrier is (H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable)) &&
                (d.GeneratorMachines is {Count:>0} machines
                    ?machines.All(m=>(d.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab
                        ?(m.SystemKind??d.SystemKind)==d.SystemKind
                        :(m.SystemKind??d.SystemKind) is (H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression))
                        &&double.IsFinite(m.NominalCoolingCapacityKilowatts)&&m.NominalCoolingCapacityKilowatts>0)
                    :double.IsFinite(d.NominalCoolingCapacityKilowatts)&&d.NominalCoolingCapacityKilowatts>0));
    }

    // H5057 air renewal remains a technical service outside the heating
    // period even when no H5058 machine exists. Keep Eq.9 envelope air separate.
    private static H5050ExternalSystemEnergy TransferCooling(H5058CoolingResult cooling,
        H5050ExternalSystemEnergy external,bool uncooledFan)
    {
        // An empty H5058 result would create a fictitious zero cooling
        // carrier via the generic H5050 fallback and invalidate fan scope.
        if (uncooledFan && cooling.Zones.Count==0 && cooling.ResidentialFanOnly.Count==0 &&
            cooling.TotalFinalEnergy.ToArray().All(v=>v==0))
            return external with {H5058FinalEnergyIntegrated=cooling.FinalEnergyIntegrated};
        return new H5058CoolingCalculator().ToH5050Transfer(cooling,external);
    }

    private static bool HasUncooledFan(EawCalculationRequest request,EawProject project,
        IReadOnlyList<H5058CoolingDefinition> cooling) =>
        request.NationalServices is not null && cooling.Count==0 &&
        project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
        project.UseZones.Count==1 && !project.UseZones.Single().IsCooled &&
        request.RltDefinitions.Count==1 && IsPassiveAirRenewal(request.RltDefinitions.Single()) &&
        request.Project.VentilationDefinitions.Count==1 &&
        request.Project.VentilationDefinitions.Single() is {Mode:VentilationMode.Mechanical,NightVentilationAvailable:false} vent &&
        vent.Id==request.RltDefinitions.Single().VentilationId &&
        request.ExternalSystemEnergy.VentilationFinalEnergy is null &&
        request.ExternalSystemEnergy.CoolingFinalEnergy is null &&
        request.ExternalSystemEnergy.CarrierResolvedFlows?.Any(x=>x.Use is H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling)!=true;

    private static H5057ZoneResult RequireFan(H5057RltResult? air,H5057RltDefinition definition,ZoneId zone)
    {
        if(air is not {IsCalculated:true,Zones.Count:1,OperatingPeriods.Count:1} ||
           !definition.SourceInputsClosed || !air.OperatingPeriods.Single().SourceInputsClosed ||
           air.OperatingPeriods.Single().ZoneId!=zone || air.Zones.Single() is not {MonthlyFanReceipts.Count:12} fan ||
           fan.ZoneId!=zone || fan.VentilationId!=definition.VentilationId ||
           Enumerable.Range(0,12).Any(m=>{
               var r=fan.MonthlyFanReceipts[m];
               var h=fan.FanFinalEnergyHeating[m];var c=fan.FanFinalEnergyCooling[m];
               return !double.IsFinite(h+c+r.SupplyEnergy+r.ExtractEnergy)||h<0||c<0||
                   Math.Abs(h+c-r.SupplyEnergy-r.ExtractEnergy)>1e-8;
           }))throw new InvalidOperationException("Unresolved H5057 monthly fan allocation.");
        return fan;
    }

    private static H5050MonthlyEnergyFlow FanFlow(ZoneId zone,MonthlyValues<EnergyKWh> energy,
        bool heating,bool outside=false)
    {
        var path=heating?"HEATING_PERIOD_AIR_TRANSPORT":outside?
            "UNCOOLED_NWG_COOLING_AIR_TRANSPORT":"NON_HEATING_PERIOD_AIR_TRANSPORT";
        return new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,
            energy,"H5057/"+path) {UncooledNwgFanOutsideCertificateScope=outside,
            NativeAuxiliaryComponents=H5050NativeAuxiliaryProvenance.SingleAggregate(
                "H5057",zone.Value,path,"VENTILATION",energy,"Uncooled NWG air renewal")};
    }

    private static H5050ScenarioInput MaterializeStateFirst(EawCalculationRequest request,EawProject project,
        BuildingGeometryResult geometry,TransmissionConductanceResult transmission,VentilationConductanceResult ventilation,
        ClimateResult climate,H5059LightingResult? lighting,IUsageProfileService profiles,H5050ScenarioKind kind,
        H5050ReferenceDemandView demandView,H5050ReferenceRequirementBoundary boundary,H5050ReferencePlantReceipt plant,
        IReadOnlyList<H5058CoolingDefinition> coolingDefinitions,AllowableElectricity? zul,double? mixedRecoveryResidual=null)
    {
        var mixed=mixedRecoveryResidual.HasValue;
        var thermalLedger=mixed?boundary.SelectedThermalServices!:plant.ConditionalHeatingLedger!;
        var space=mixed?boundary.IndependentSpacePlant!:plant;
        var demand=plant.IndependentDemand!;
        var heating=mixed?new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>thermalLedger.Flows.Sum(f=>f.EnergyKilowattHours[m]))):
            new MonthlyValues<EnergyKWh>(plant.Heb!);
        var spaceEnergy=space.IndependentHeatingResult!.Zones.Single().Ledger;
        var waterEnergy=plant.IndependentHeatingResult!.Zones.Single().Ledger;
        var technology=mixed?new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
            H5056NormativeEquationKernel.Eq320MonthlyHeatingTechnologyEnergyDemand(heating[m],demand.HeatingDemand[m],
                plant.UsefulDhw![m],spaceEnergy.HeatPumpEnvironmentalYieldHeating[m],waterEnergy.HeatPumpEnvironmentalYieldDhw[m],
                spaceEnergy.SolarThermalYieldHeating[m]+waterEnergy.SolarThermalYieldDhw[m]))):plant.IndependentHeatingTechnology!;
        var excludeInstalledRenewables=ReplacesInstalledElectricalRenewables(request,project)||ReplacesInstalledSolar(request,project);
        // Only a profile supplied by the displaced installation belongs to
        // Actual / RefVent. Independently supplied project factors stay in force.
        var installedFactors=request.NationalServices?.InstalledElectricityFactors;
        var excludeInstalledFactors=excludeInstalledRenewables && installedFactors is not null &&
            installedFactors.Carrier==H5050EnergyCarrier.Electricity &&
            request.ExternalMonthlyConversionFactors.Count==1 &&
            ReferenceEquals(installedFactors,request.ExternalMonthlyConversionFactors[0]);
        var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
        var zone=project.UseZones.Single();
        var nwg=project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
        var baseElectricity=request.ExternalSystemEnergy.HouseholdOrOperationalElectricity??
            (nwg?new H5050OperationalElectricityCalculator().Calculate(project,profiles):
                new H5050HouseholdElectricityCalculator().Calculate(project,profiles));
        var external=new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:baseElectricity,NwgBsbSourceClosed:nwg);
        var diagnostics=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
        var coolingSolver=new H5058CoolingCalculator();
        // Re-evaluate the independent downstream cooling service using exactly
        // the reference plant's own thermal state and recoverable DHW losses.
        var cooling=plant.IndependentCoolingResult??
            coolingSolver.Calculate(plant.IndependentProject!,coolingDefinitions,demand,null,plant.IndependentHeatingResult,
                allowConditionalCalendar:request.NationalServices is not null);
        if(cooling.Diagnostics.Any(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error) ||
           cooling.ResidentialFanOnly.Count!=0 || cooling.Zones.Any(z=>z.Eq61To64 is null ||
               (z.Eq61To64.MonthlyAbsorptionMachineHeat.AnnualSum>0 && plant.IndependentAbsorption is not {Applies:true}) || z.Eq61To64.MonthlyDistrictCoolingEnergy.AnnualSum>0))
            throw new InvalidOperationException("State-first cooling has unresolved or competing physical services: "+
                string.Join("; ",cooling.Diagnostics.Select(d=>d.Code+":"+d.Message)));
        external=TransferCooling(cooling,external,HasUncooledFan(request,project,coolingDefinitions));
        // H5050 uses the same service factory as Actual. No seed generator,
        // no duplicate heating/cooling or demand-dependent PV allocation.
        if (zul is not null)
        {
            external = zul.Apply(external);
            baseElectricity = external.HouseholdOrOperationalElectricity!;
        }
        var ledger=H5050EnergyFlowFactory.Build(plant.IndependentProject!,mixed?null:plant.IndependentHeatingResult,lighting,external,
            zone.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),diagnostics);
        if(mixed)ledger=new H5050MonthlyServiceSettlement(thermalLedger.Flows.Concat(ledger.Flows)).Freeze(ledger);
        if(diagnostics.Any(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
            throw new InvalidOperationException("Independent reference service ledger is invalid.");
        var humidification=MonthlyValues<EnergyKWh>.Zero;
        if(HasIndirectProcessPlant(request,project,coolingDefinitions))
        {
            var processHeat=plant.IndependentHeatingResult!;
            var partition=ProcessThermalPartition(ledger,processHeat,cooling);
            RequireIndependentServiceRows(partition.Ledger,thermalLedger,partition.Heating,new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
                cooling.TotalFinalEnergy[m]-cooling.Zones.Single().Eq61To64!.MonthlyAirTransportCoolingElectricity[m])));
            humidification=processHeat.Zones.Single().Ledger.HumidificationFinalEnergy;
        }
        else RequireIndependentServiceRows(ledger,thermalLedger,heating,cooling.TotalFinalEnergy);
        if(HasUncooledFan(request,project,coolingDefinitions))
        {
            var physical=plant.IndependentProject! with {VentilationDefinitions=request.Project.VentilationDefinitions};
            var periods=plant.IndependentPeriods??throw new InvalidOperationException("Missing independent fan period.");
            var schedules=H5056H5057PeriodCoupling.BuildSchedules(physical,periods,profiles);
            var definitions=request.RltDefinitions.Select(H5057RltCalculator.BindNationalClimate).ToArray();
            var solver=new H5057RltCalculator();
            var pre=solver.CalculatePreBalance(physical,definitions,profiles);
            var fanRow=RequireFan(solver.CompletePostBalance(physical,definitions,pre,demand,climate,profiles,schedules),
                definitions.Single(),zone.Id);
            var h=fanRow.FanFinalEnergyHeating;
            ledger=new H5050MonthlyServiceSettlement(ledger.Flows.Append(FanFlow(zone.Id,h,true))
                .Append(FanFlow(zone.Id,fanRow.FanFinalEnergyCooling,false))).Freeze(ledger);
            heating=Sum(new[]{heating,h});
            technology=Sum(new[]{technology,h});
            plant=plant with {IndependentFan=fanRow};
        }
        ledger=AppendIndependentPhotovoltaic(request,climate,ledger,diagnostics);
        if(excludeInstalledRenewables&&(ledger.PhotovoltaicElectricalStoragePresent||ledger.PhotovoltaicMaximumCoverageFraction is not null||
            ledger.Flows.Any(f=>f.IsExport)))
            throw new InvalidOperationException("Installed renewable generation entered its independently replaced reference equipment.");
        var zero=MonthlyValues<EnergyKWh>.Zero;
        var coolingEnergy=cooling.TotalFinalEnergy;
        var lightingEnergy=lighting is null?zero:Sum(lighting.Zones.Select(z=>z.MonthlyLightingEnergyKilowattHours));
        if (zul is not null) lightingEnergy = zul.Lighting;
        var identity=H5050ScenarioIdentity.Describe(kind);
        var rawHwb=demand.AnnualHeatingDemandKilowattHours/area;
        var state=new H5050BuildingDemandStateResult(kind,demand.HeatingDemand,demand.CoolingDemand,
            rawHwb,rawHwb,demand.AnnualCoolingDemandKilowattHours/area,null,
            transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,ventilation.TotalConductanceHeating[0],
            demandView.ReferenceUsageProfileId,demandView.ComputedReferenceHeatingDemandHeightFactor,
            demandView.AllowableBenchmarkHeightFactor,demandView.IsNwgResidentialAnalogue,
            identity.GainStateSourceResolved,identity.GainStateInterpretationId,
            demandView.SourceNote+" Independent equipment-specific recovery and demand; allowable sizing benchmark is retained in the reference receipt.");
        var note=kind+": state-first independent heating/DHW ledger; no installed heating seed. "+
            "Unclosed upstream gates: OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD, H5056_SYSTEM."+
            ((demand.AnnualCoolingDemandKilowattHours>1e-9||coolingDefinitions.Count>0)&&
                (!cooling.SourceSurfaceClosed||!cooling.FinalEnergyIntegrated||cooling.Zones.Count==0)?" H5058_COOLING remains source-open.":"")+
            (request.PhotovoltaicDefinitions.Any(p=>!p.SourceInputsClosed)?" PV_ALLOCATION remains source-open.":"")+
            (plant.IndependentFan is not null?" Eq.9 thermal ventilation with independently scheduled H5057 air transport.":
             plant.IndependentNaturalAirProjected?" Eq.9 independent natural-air projection; installed air-renewal fan and recovery excluded from this conditional Zul candidate.":"");
        if(cooling.Zones.Any(z=>z.Eq1To18?.ConditionalCalendar is {Count:>0}))
            note+=" H5058_CONDITIONAL_CALENDAR: "+H5058ConditionalCoolingMonth.ProfileId+"; no normative admission.";
        if(mixed&&space.IndependentAuxiliaryAuthority?.ReplacementDrive==true)
            note+=" Comparative stored boiler drive and design-rated DHW charging circuit. No installed auxiliary age inferred. No statutory admission.";
        if(mixed)note+=" Independent selected RH/TW owners on one verified common thermal state; unselected combined benchmark columns excluded.";
        if(excludeInstalledFactors)note+=" Independent benchmark uses catalogue electricity factors. Installed monthly factors remain on installed services.";
        if(excludeInstalledRenewables)note+=" Installed renewable equipment excluded by the independent combined reference plant; Actual/ReferenceVentilation equipment unchanged.";
        var metrics=BuildSystemFlowMetrics(demand,plant.IndependentHeatingResult,cooling);
        if(mixed)
        {
            var selectedMetrics=metrics.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            foreach(var kv in BuildSystemFlowMetrics(demand,space.IndependentHeatingResult,null)
                .Where(x=>x.Key.StartsWith("SYS.HEATING.",StringComparison.Ordinal)))
                selectedMetrics[kv.Key]=kv.Value;
            selectedMetrics["SYS.HEATING.HEB"]=heating;
            selectedMetrics["SYS.HEATING.HTEB"]=technology;
            metrics=selectedMetrics;
        }
        return new H5050ScenarioInput(kind,ledger,heating,coolingEnergy,lightingEnergy,baseElectricity,area,false,note,state,
            new H5050TechnicalEnergyStateResult(heating,technology,coolingEnergy,coolingEnergy,lightingEnergy,humidification))
        {
            SystemFlowMetrics=metrics,
            ReferenceRequirementBoundary=boundary with {MixedServicesPosted=mixed,MixedCommonRecoveryResidualKwh=mixedRecoveryResidual,
                IndependentPlant=plant with {IndependentHeatingPosted=!mixed,
                InstalledRenewablesExcluded=excludeInstalledRenewables,
                InstalledElectricityFactorsExcluded=excludeInstalledFactors,
                IndependentCoolingExecuted=coolingDefinitions.Count>0,IndependentPvExecuted=request.PhotovoltaicDefinitions.Count>0,
                Detail=plant.Detail+(mixed?" Selected water service posted on the verified common thermal state.":" State-first independent services posted; installed heating was not executed for this state.")+
                    " Explicit PV uses the existing climate-specific technical generation convention. No statutory admission."}}
        };
    }

    // Eq.244 is included in HEB, but its electricity has a distinct
    // ventilation row. Humidification is outside HEB. Validate both physical
    // owners before comparing the remaining thermal partition. The original
    // ledger, including both services, is retained for final settlement.
    private static (H5050EnergyCarrierLedger Ledger,MonthlyValues<EnergyKWh> Heating)
        ProcessThermalPartition(H5050EnergyCarrierLedger ledger,H5056HeatingDhwResult heat,H5058CoolingResult? cooling=null)
    {
        var zone=heat.Zones.Single();
        var fan=zone.Ledger.VentilationFanAuxiliaryElectricity;
        var humid=zone.Ledger.HumidificationFinalEnergy;
        var coldFan=cooling is null?MonthlyValues<EnergyKWh>.Zero:
            cooling.Zones.Single().Eq61To64!.MonthlyAirTransportCoolingElectricity;
        var periods=new[]{fan,coldFan}.Where(v=>v.AnnualSum>0).ToArray();
        var rows=ledger.Flows.Where(f=>f.Use is H5050EnergyUse.Ventilation or H5050EnergyUse.Humidification).ToArray();
        if(rows.Any(f=>f.IsExport||f.Carrier!=H5050EnergyCarrier.Electricity||
             f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))||
           rows.Count(f=>f.Use==H5050EnergyUse.Humidification)>1||
           rows.Count(f=>f.Use==H5050EnergyUse.Ventilation)!=periods.Length||
           rows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Where((f,i)=>
               !f.EnergyKilowattHours.ToArray().SequenceEqual(periods[i].ToArray())).Any()||
           Enumerable.Range(0,12).Any(m=>!double.IsFinite(fan[m]+humid[m])||
             Math.Abs(rows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m])-fan[m]-coldFan[m])>1e-8||
             Math.Abs(rows.Where(f=>f.Use==H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m])-humid[m])>1e-8))
            throw new InvalidOperationException("Process fan or evaporative humidifier has a missing or competing owner.");
        var thermal=new H5050MonthlyServiceSettlement(ledger.Flows.Where(f=>
            f.Use is not (H5050EnergyUse.Ventilation or H5050EnergyUse.Humidification))).Freeze(ledger);
        return (thermal,new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12)
            .Select(m=>zone.HeatingEnergyDemandKilowattHours[m]-fan[m])));
    }

    internal static void RequireIndependentServiceRows(H5050EnergyCarrierLedger ledger,
        H5050EnergyCarrierLedger independentHeating,MonthlyValues<EnergyKWh> expectedHeating,MonthlyValues<EnergyKWh> expectedCooling)
    {
        bool Valid(H5050EnergyCarrierLedger l)=>l.SharedHeatingDhwPlantEvidence.Count==0 &&
            l.DistrictEnergyBoundaryEvidence.Count==0 && l.PhotovoltaicMaximumCoverageFraction is null &&
            !l.PhotovoltaicElectricalStoragePresent && l.PhotovoltaicAllocationSourceClosed &&
            l.Flows.All(f=>!f.IsExport && f.EnergyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0));
        if(!Valid(ledger)||!Valid(independentHeating)||independentHeating.Flows.Count==0||
           independentHeating.Flows.Any(f=>!IsHeatingFlow(f))||
           ledger.Flows.Any(f=>!IsHeatingFlow(f)&&f.Use is not (H5050EnergyUse.HouseholdElectricity or
               H5050EnergyUse.OperationalElectricity or H5050EnergyUse.Lighting or H5050EnergyUse.Cooling)))
            throw new InvalidOperationException("Independent reference service settlement has competing ownership.");
        // Records contain vector objects and provenance collections, so compare
        // the physical carrier/use/source and all twelve values, not reference
        // equality of newly created collections from the common factory.
        var actual=ledger.Flows.Where(IsHeatingFlow).ToArray();
        var expected=independentHeating.Flows.ToArray();
        if(actual.Length!=expected.Length||Enumerable.Range(0,actual.Length).Any(i=>
            actual[i].Use!=expected[i].Use||actual[i].Carrier!=expected[i].Carrier||
            actual[i].SourceId!=expected[i].SourceId||
            !actual[i].EnergyKilowattHours.ToArray().SequenceEqual(expected[i].EnergyKilowattHours.ToArray())))
            throw new InvalidOperationException("Independent reference heating source rows changed during service composition.");
        for(int m=0;m<12;m++)
            if(!double.IsFinite(expectedHeating[m])||expectedHeating[m]<0||
               !double.IsFinite(expectedCooling[m])||expectedCooling[m]<0||
               Math.Abs(actual.Sum(f=>f.EnergyKilowattHours[m])-expectedHeating[m])>1e-6||
               Math.Abs(ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Cooling).Sum(f=>f.EnergyKilowattHours[m])-expectedCooling[m])>1e-6)
                throw new InvalidOperationException("Independent reference monthly heating/cooling carrier partition does not close.");
    }

    // H 5056-1:2025-10 p.84 includes air transport in aggregate auxiliaries.
    // H 5050 posts the same fan under ventilation. Project the settled service boundary.
    private static IReadOnlyDictionary<string, MonthlyValues<EnergyKWh>> ProjectHeatingOwnership(
        IReadOnlyDictionary<string, MonthlyValues<EnergyKWh>> metrics, H5056HeatingDhwResult heat,
        H5050EnergyCarrierLedger ledger)
    {
        var fan = Enumerable.Range(0,12).Select(i=>heat.Zones.Sum(z=>z.Ledger.VentilationFanAuxiliaryElectricity[i])).ToArray();
        var owned = metrics.ToDictionary(pair=>pair.Key,pair=>pair.Value);
        for(int i=0;i<12;i++)
        {
            var ventilation=ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation && !f.IsExport &&
                f.Carrier==H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours[i]);
            if(!double.IsFinite(fan[i]) || fan[i]<0 || fan[i]>ventilation+1e-8 ||
                fan[i]>metrics["SYS.HEATING.AUXILIARY"][i]+1e-8)
                throw new InvalidOperationException("Inconsistent ventilation fan ownership in heating settlement.");
        }
        foreach(var key in new[]{"SYS.HEATING.AUXILIARY","SYS.HEATING.HEB","SYS.HEATING.HTEB"})
            owned[key]=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>metrics[key][i]-fan[i]));
        return owned;
    }

    internal static IReadOnlyDictionary<string, MonthlyValues<EnergyKWh>> BuildSystemFlowMetrics(
        MonthlyDemandResult demand,
        H5056HeatingDhwResult? heatingDhw,
        H5058CoolingResult? cooling)
    {
        var result = new Dictionary<string, MonthlyValues<EnergyKWh>>(StringComparer.Ordinal);
        static MonthlyValues<EnergyKWh> Add(params MonthlyValues<EnergyKWh>[] rows)
        {
            if (rows.Length == 0) return MonthlyValues<EnergyKWh>.Zero;
            return new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i => rows.Sum(x => x[i])));
        }
        static MonthlyValues<EnergyKWh> SumRows(IEnumerable<MonthlyValues<EnergyKWh>> rows)
        {
            var a=rows.ToArray();
            return a.Length==0?MonthlyValues<EnergyKWh>.Zero:Add(a);
        }

        // Heating/DHW: keep each H5056 stage distinct. Final-generation inputs are summed over carriers
        // only for the same service; auxiliaries remain separate so the chart never double counts them as losses.
        if (heatingDhw is { Zones.Count: > 0 })
        {
            var z=heatingDhw.Zones;
            result["SYS.HEATING.USEFUL"] = SumRows(z.Select(x=>x.UsefulSpaceHeatingDemandKilowattHours));
            result["SYS.HEATING.EMISSION_LOSS"] = SumRows(z.Select(x=>x.Ledger.HeatingEmissionLosses));
            result["SYS.HEATING.DISTRIBUTION_LOSS"] = SumRows(z.Select(x=>x.Ledger.HeatingDistributionLosses));
            result["SYS.HEATING.STORAGE_LOSS"] = SumRows(z.Select(x=>x.Ledger.HeatingStorageLosses));
            result["SYS.HEATING.GENERATION_LOSS"] = SumRows(z.Select(x=>x.Ledger.HeatingGenerationLosses));
            result["SYS.HEATING.GENERATOR_FINAL"] = SumRows(z.Select(x=>Add(
                x.Ledger.GenerationFinalEnergyElectricityHeating, x.Ledger.GenerationFinalEnergyGaseousHeating,
                x.Ledger.GenerationFinalEnergySolidBiogenicHeating, x.Ledger.GenerationFinalEnergyHydrogenHeating,
                x.Ledger.GenerationFinalEnergyLiquidFossilHeating)));
            result["SYS.HEATING.AUXILIARY"] = SumRows(z.Select(x=>x.Ledger.AuxiliaryEnergyHeating));
            result["SYS.HEATING.ENVIRONMENTAL_YIELD"] = SumRows(z.Select(x=>x.Ledger.HeatPumpEnvironmentalYieldHeating));
            result["SYS.HEATING.SOLAR_YIELD"] = SumRows(z.Select(x=>x.Ledger.SolarThermalYieldHeating));
            if(z.All(x=>x.RequiredHeatingGeneratorInletKilowattHours is not null))
                result["SYS.HEATING.GENERATOR_USEFUL"]=SumRows(z.Select(x=>x.RequiredHeatingGeneratorInletKilowattHours!));
            result["SYS.HEATING.HEB"] = SumRows(z.Select(x=>x.HeatingEnergyDemandKilowattHours));
            result["SYS.HEATING.HTEB"] = SumRows(z.Select(x=>x.HeatingTechnologyEnergyDemandKilowattHours));

            result["SYS.DHW.USEFUL"] = SumRows(z.Select(x=>x.UsefulDhwHeatDemandKilowattHours));
            result["SYS.DHW.EMISSION_LOSS"] = SumRows(z.Select(x=>x.Ledger.DhwEmissionLosses));
            result["SYS.DHW.DISTRIBUTION_LOSS"] = SumRows(z.Select(x=>x.Ledger.DhwDistributionLosses));
            result["SYS.DHW.STORAGE_LOSS"] = SumRows(z.Select(x=>x.Ledger.DhwStorageLosses));
            result["SYS.DHW.GENERATION_LOSS"] = SumRows(z.Select(x=>x.Ledger.DhwGenerationLosses));
            result["SYS.DHW.GENERATOR_FINAL"] = SumRows(z.Select(x=>Add(
                x.Ledger.GenerationFinalEnergyElectricityDhw, x.Ledger.GenerationFinalEnergyGaseousDhw,
                x.Ledger.GenerationFinalEnergySolidBiogenicDhw, x.Ledger.GenerationFinalEnergyHydrogenDhw,
                x.Ledger.GenerationFinalEnergyLiquidFossilDhw)));
            result["SYS.DHW.AUXILIARY"] = SumRows(z.Select(x=>x.Ledger.AuxiliaryEnergyDhw));
            result["SYS.DHW.ENVIRONMENTAL_YIELD"] = SumRows(z.Select(x=>x.Ledger.HeatPumpEnvironmentalYieldDhw));
            if(z.Any(x=>x.Ledger.HeatLedMonths is not null))
            {
                MonthlyValues<EnergyKWh> Chp(Func<H5056ChpPhysicalDispatch.Receipt,double> select)=>
                    SumRows(z.Where(x=>x.Ledger.HeatLedMonths is not null).Select(x=>new MonthlyValues<EnergyKWh>(x.Ledger.HeatLedMonths!.Select(select))));
                result["SYS.CHP.GROSS_ELECTRICITY"]=Chp(m=>m.GrossElectricityKilowattHours);
                result["SYS.CHP.FUEL_HHV"]=Chp(m=>m.FuelHhvKilowattHours);
                result["SYS.CHP.AUXILIARY"]=Chp(m=>m.AuxiliaryKilowattHours);
                result["SYS.CHP.SPACE"]=Chp(m=>m.HeatingKilowattHours);
                result["SYS.CHP.DHW"]=Chp(m=>m.DhwKilowattHours);
                result["SYS.CHP.LOSS"]=Chp(m=>m.ConversionAndStandbyLossKilowattHours);
            }
            result["SYS.DHW.SOLAR_YIELD"] = SumRows(z.Select(x=>x.Ledger.SolarThermalYieldDhw));
            if(z.All(x=>x.FinalBalance?.ServiceBalanceMonths is {Count:12}))
                result["SYS.DHW.GENERATOR_USEFUL"]=SumRows(z.Select(x=>new MonthlyValues<EnergyKWh>(x.FinalBalance!.ServiceBalanceMonths!.Select(m=>m.RequiredDhw))));
        }

        // Cooling: expose both the demand correction/loss chain and every final-energy auxiliary from
        // H5058 Eq.(61)-(64), so a user can see why e.g. WATER final energy differs from useful cooling.
        if(cooling is null)return result; // no inferred cooling ledger in comparative states
        var cz=cooling.Zones;
        if (cz.Count > 0)
        {
            result["SYS.COOLING.USEFUL"] = SumRows(cz.Select(x=>x.UsefulCoolingDemand));
            result["SYS.COOLING.CORRECTED"] = SumRows(cz.Select(x=>x.Eq1To18?.CorrectedCoolingDemand ?? x.UsefulCoolingDemand));
            // Allocation metrics are useful energy only; never add them to carrier imports.
            var allocations=cz.Where(x=>x.Eq1To18 is not null).Select(H5058CoolingAllocationReceipt.Create).ToArray();
            if(allocations.Length==cz.Count)
            {
                MonthlyValues<EnergyKWh> Allocation(Func<H5058CoolingAllocationMonth,double> selector)=>
                    new(Enumerable.Range(0,12).Select(m=>allocations.Sum(x=>selector(x.Months[m]))));
                result["SYS.COOLING.RLT_ROOM_USEFUL"]=Allocation(x=>x.RltRoom);
                result["SYS.COOLING.STATIC_USEFUL"]=Allocation(x=>x.StaticUseful);
                result["SYS.COOLING.UNALLOCATED"]=Allocation(x=>x.Unallocated);
                result["SYS.COOLING.UNALLOCATED_IN_PERIOD"]=Allocation(x=>x.InPeriodShortfall);
                result["SYS.COOLING.UNALLOCATED_OUTSIDE_PERIOD"]=Allocation(x=>x.OutsidePeriodDemand);
                result["SYS.COOLING.EXCESS_RLT"]=Allocation(x=>x.ExcessRlt);
            }
            result["SYS.COOLING.EMISSION_LOSS"] = SumRows(cz.Select(x=>x.Eq1To18 is { } e ? Add(e.RltAirEmissionLoss,e.RltWaterEmissionLoss,e.StaticEmissionLoss) : MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.DISTRIBUTION_LOSS"] = SumRows(cz.Select(x=>x.Eq1To18 is { } e ? Add(e.RltAirDistributionLoss,e.RltWaterDistributionLoss,e.StaticDistributionLoss) : MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.STORAGE_LOSS"] = SumRows(cz.Select(x=>x.Eq1To18 is { } e ? Add(e.RltStorageLoss,e.StaticStorageLoss) : MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.GENERATOR_USEFUL"] = SumRows(cz.Select(x=>x.Eq1To18?.TotalGeneratorUsefulCooling ?? x.UsefulCoolingDemand));
            result["SYS.COOLING.COMPRESSOR_ELECTRICITY"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyCompressionMachineElectricity ?? MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.ABSORPTION_HEAT"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyAbsorptionMachineHeat ?? MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.DISTRICT"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyDistrictCoolingEnergy ?? MonthlyValues<EnergyKWh>.Zero));
            result["SYS.COOLING.HEAT_REJECTION"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyHeatRejectionElectricity ?? x.HeatRejection));
            result["SYS.COOLING.STATIC_PUMP"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyStaticPumpElectricity ?? x.StaticPump));
            result["SYS.COOLING.RLT_PUMP"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyRltPumpElectricity ?? x.RltPump));
            result["SYS.COOLING.ROOM_FAN"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyRoomFanElectricity ?? x.RoomFan));
            result["SYS.COOLING.AIR_TRANSPORT"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyAirTransportCoolingElectricity ?? x.FanCoolingEnergy));
            result["SYS.COOLING.FINAL"] = cooling.TotalFinalEnergy;
        }
        else
        {
            result["SYS.COOLING.USEFUL"] = demand.CoolingDemand;
            result["SYS.COOLING.FINAL"] = MonthlyValues<EnergyKWh>.Zero;
        }
        if (cooling.ResidentialFanOnly.Count>0)
        {
            result["SYS.COOLING.AIR_TRANSPORT"] = SumRows(cz.Select(x=>x.Eq61To64?.MonthlyAirTransportCoolingElectricity ?? x.FanCoolingEnergy)
                .Concat(cooling.ResidentialFanOnly.Select(x=>x.Electricity)));
            result["SYS.COOLING.FINAL"] = cooling.TotalFinalEnergy;
        }
        return result;
    }

    internal static H5050EnergyCarrierLedger AppendIndependentPhotovoltaic(
        EawCalculationRequest request,
        ClimateResult climate,
        H5050EnergyCarrierLedger ledger,
        List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic> diagnostics)
    {
        if (request.PhotovoltaicDefinitions.Count == 0) return ledger;
        var flows = ledger.Flows.ToList();
        for (var pvIndex = 0; pvIndex < request.PhotovoltaicDefinitions.Count; pvIndex++)
        {
            var pv = request.PhotovoltaicDefinitions[pvIndex].Validate();
            var monthly = new double[12];
            foreach (var surface in pv.Surfaces)
            {
                var irradiation = climate.GetSurface(surface.SurfaceId).MonthlyIrradiationKWhPerSquareMetre;
                // H 5056-1 Eq.(204) supplies the area/peak-power relation.  When an explicit
                // declared total peak power is authored, this homogeneous PV component allocates
                // it to differently oriented surfaces in proportion to active module area.  This
                // preserves the declared total without inventing a second module technology.
                var peakPower = pv.DeclaredPeakPowerKilowatts.HasValue
                    ? pv.DeclaredPeakPowerKilowatts.Value * surface.AreaSquareMetres / pv.TotalAreaSquareMetres
                    : surface.AreaSquareMetres * pv.ModuleEfficiency * 1.0;
                for (var month = 0; month < 12; month++)
                    monthly[month] += H5056NormativeEquationKernel.PhotovoltaicGrossYield(
                        peakPower, irradiation[month], 1.0, pv.SystemPerformanceFactor);
            }
            flows.Add(new H5050MonthlyEnergyFlow(
                H5050EnergyUse.PhotovoltaicTechnicalGeneration,
                H5050EnergyCarrier.Electricity,
                new MonthlyValues<EnergyKWh>(monthly),
                $"Stage D independent PV #{pvIndex + 1}: {pv.TechnologyId}; {pv.InstallationTypeId}; ηPVM={pv.ModuleEfficiency:G17}; fPVA={pv.SystemPerformanceFactor:G17}; PPK={pv.TotalPeakPowerKilowatts:G17} kWp; {pv.SourceNote}",
                true));
        }
        return ledger with {Flows=flows.ToArray()};
    }

    internal static H5050TransmissionIterationResult SolveMaximumTransmission(
        EawCalculationRequest request,
        EawProject project,
        PreparedEawProject prepared,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult realTransmission,
        VentilationConductanceResult referenceVentilation,
        ClimateResult referenceClimate,
        IReadOnlyList<ZoneAnnualLightingEnergyInput> lightingInputs,
        IUsageProfileService profiles, bool tightenedNewBuilding = false)
    {
        var measure = project.RegulatoryContext.AssessmentType == AssessmentType.MajorRenovation
            ? OibBuildingMeasure.MajorRenovation
            : OibBuildingMeasure.NewBuilding;
        var target = OibRl6_2025Requirements.AllowableReferenceHeatingDemandForBuilding(
            project.RegulatoryContext.BuildingCategory,
            measure,
            OibCompliancePath.Path1DesignReferenceDemand,
            geometry.CharacteristicLengthMetres,
            project.Building.ConditionedGrossFloorAreaSquareMetres,
            project.Building.ConditionedGrossVolumeCubicMetres, tightenedNewBuilding);

        var realLt = realTransmission.TotalTransmissionConductanceHeatingWattsPerKelvin;
        if (!double.IsFinite(realLt) || realLt <= 0.0)
            throw new InvalidOperationException("H 5050 Eq.(10) requires a positive real transmission conductance.");
        var lvRef = referenceVentilation.TotalConductanceHeating[0];
        if (Enumerable.Range(1, 11).Any(m => Math.Abs(referenceVentilation.TotalConductanceHeating[m] - lvRef) > 1e-9))
            throw new InvalidOperationException("H 5050 Eq.(9) reference ventilation must be month-invariant before Eq.(10) iteration.");

        double SpecificHwbAtLt(double candidateLt)
        {
            var scale = candidateLt / realLt;
            var t = ScaleTransmission(realTransmission, scale);
            var demand = EvaluateAllowableDemand(request, prepared, t, referenceVentilation, referenceClimate, lightingInputs, profiles);
            return demand.AnnualHeatingDemandKilowattHours / Math.Max(1e-12, project.Building.ConditionedGrossFloorAreaSquareMetres);
        }

        // User-approved absolute tolerance; the evaluator returns specific HWB, not kWh.
        // Applies to native and compatibility routes; does not close equipment-source gaps.
        return H5050EquationKernel.SolveMaximumTransmissionConductanceForSpecificHwb(
            realLt, lvRef, target, SpecificHwbAtLt);
    }

    // Independent certificate reference-demand state, not the equipment demand of the air-service ledger.
    // Reuse the native §7.2.7 preparation and B8110 evaluator. No H5050-2 targets are inputs.
    internal static H5050BuildingDemandStateResult EvaluateNwgReferenceDemand(EawOrchestrationResult run,
        H5050ScenarioKind kind, double? fixedAllowableLt = null)
    {
        var physical=run.EffectiveProject;
        if (physical.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            physical.UseZones.Count!=1 || run.Climate is null || run.Transmission is null || run.Ventilation is null ||
            kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)
            throw new InvalidOperationException("NWG reference demand requires a separate valid climate and reference scenario.");
        var isRk=kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.AllowableReferenceClimate;
        var isZul=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
        if ((run.Climate.Basis==ClimateBasis.Reference)!=isRk || isZul!=fixedAllowableLt.HasValue)
            throw new InvalidOperationException("NWG reference demand climate/envelope authority mismatch.");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var view=ResolveReferenceDemandView(physical,profiles);
        var prepared=EawProjectPreparationService.Prepare(view.CalculationProject with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty});
        if(!prepared.IsReadyForCalculation) throw new InvalidOperationException("NWG residential-analogue reference demand view is not ready.");
        var geometry=Require<BuildingGeometryResult>(new B8110GeometryCalculator().Calculate(prepared),"NWG reference geometry");
        var options=new TransmissionCalculationOptions(TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
            run.Request.Policies.ThermalBridgeMethod,run.Request.Policies.NegativeLinearBridgePolicy);
        var transmission=Require<TransmissionConductanceResult>(new B8110TransmissionConductanceCalculator().Calculate(prepared,geometry,options),"NWG reference transmission");
        if(fixedAllowableLt is {} lt)
            transmission=ScaleTransmission(transmission,lt/transmission.TotalTransmissionConductanceHeatingWattsPerKelvin);
        var vent=H5050ReferenceVentilationCalculator.Resolve(run.Ventilation,physical,profiles,prepared.Project.RegulatoryContext.BuildingCategory);
        var demand=EvaluateAllowableDemand(run.Request,prepared,transmission,vent,run.Climate,Array.Empty<ZoneAnnualLightingEnergyInput>(),profiles);
        var area=physical.Building.ConditionedGrossFloorAreaSquareMetres;
        var raw=demand.AnnualHeatingDemandKilowattHours/area;
        return new(kind,demand.HeatingDemand,demand.CoolingDemand,raw,raw*view.ComputedReferenceHeatingDemandHeightFactor,
            demand.AnnualCoolingDemandKilowattHours/area,null,transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
            vent.TotalConductanceHeating[0],view.ReferenceUsageProfileId,view.ComputedReferenceHeatingDemandHeightFactor,
            view.AllowableBenchmarkHeightFactor,true,false,H5050ReferenceDemandConventions.NwgReferenceInterpretationId,
            "H5050 §7.2.7 residential analogue; Eq.9 ventilation; building only without DHW recovery; fixed RK LT for Zul; comparative, not equipment load or normative admission.");
    }

    // Shared native evaluation for the allowable iteration and fixed-RK-envelope SK evaluation.
    // No system recovery or energy ledger is introduced by this building-only operator.
    internal static MonthlyDemandResult EvaluateAllowableDemand(EawCalculationRequest request,
        PreparedEawProject prepared, TransmissionConductanceResult t, VentilationConductanceResult referenceVentilation,
        ClimateResult referenceClimate, IReadOnlyList<ZoneAnnualLightingEnergyInput> lightingInputs, IUsageProfileService profiles,
        bool applyInstalledEmitters=false)
    {
        var heat = Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(
            prepared, referenceClimate, t, referenceVentilation,
            new MonthlyHeatLossCalculationOptions(request.Policies.HeatingTransmissionPolicy, true)), "allowable heat transfer");
        if(applyInstalledEmitters)
        {
            var coupling=H5056AnnexASurfaceHeatingCoupling.Apply(heat,t,referenceClimate,request.HeatingDhwDefinitions);
            var errors=coupling.Diagnostics.Where(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).ToArray();
            if(errors.Length>0)throw new InvalidOperationException(string.Join(" | ",errors.Select(x=>x.Code+":"+x.Message)));
            heat=coupling.HeatTransfer;
        }
        var internalGains = Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(
            prepared, lightingInputs,
            new InternalHeatGainCalculationOptions(request.Policies.LightingRoomLoadFactorPolicy, true, true, request.Policies.InternalGainTimeBasis)), "allowable internal gains");
        var solar = Require<SolarHeatGainResult>(new B8110SolarHeatGainCalculator().Calculate(
            prepared, referenceClimate, opaqueSolarInputs: request.OpaqueSolarInputs), "allowable solar gains");
        var total = Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(
            prepared, referenceClimate, t, internalGains, solar,
            new TotalHeatGainCalculationOptions(request.Policies.ReversedFlowGainPolicy, request.Policies.InternalGainBasis, true)), "allowable total gains");
        var storage = Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(
            prepared, t, referenceVentilation), "allowable storage");
        var demand = Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(
            prepared, heat, total, storage,
            new MonthlyDemandCalculationOptions(request.Policies.CoolingBalancePolicy, request.Policies.ZeroGainRatioPolicy, true, 1e-12)), "allowable monthly demand");
        return demand;
    }

    // Pump age may affect auxiliary electricity, never the identity of the
    // boiler or tank. Retain only design scalars agreed by every RK execution.
    private sealed record CommonSpaceDesign(string Zone,string Technology,bool Circulation,
        double Area,double Heating,double Water,double Combined)
    {
        internal static CommonSpaceDesign? FromExecutedAlternatives(H5050ReferenceRequirementBoundary? rk,
            H5050ReferenceEquipmentPlan plan)
        {
            if(rk is null||rk.Plans.Count!=1||rk.Plans[0].ZoneId!=plan.ZoneId||
               rk.Plans[0].ReferenceGenerator!=plan.ReferenceGenerator||
               !rk.AgeAlternatives.Select(t=>t.Age).OrderBy(a=>a).SequenceEqual(Enum.GetValues<H5056AuxiliaryComponentAge>()))
                return null;
            CommonSpaceDesign? common=null;
            foreach(var trial in rk.AgeAlternatives)
            {
                var plant=trial.Space;
                if(trial.Services is null||plant.Status!="AUXILIARY_AGE_STUDY"||
                   plant.AuxiliaryAge!=trial.Age.ToString()||plant.ReferenceTechnology is not string technology||
                   technology!=plan.ReferenceGenerator?.ToString()||plant.ConnectedInlets is null||
                   plant.DhwCirculation is not {} circulation||
                   plant.ReferenceAreaM2 is not double area||!double.IsFinite(area)||area<=0||
                   plant.HeatingRatingKw is not double h||!double.IsFinite(h)||h<0||
                   plant.DhwRatingKw is not double w||!double.IsFinite(w)||w<=0||
                   plant.CombinedRatingKw is not double c||!double.IsFinite(c)||c<=0)return null;
                var candidate=new CommonSpaceDesign(plan.ZoneId,technology,circulation,area,h,w,c);
                if(common is not null&&common!=candidate)return null;
                common=candidate;
            }
            return common;
        }
    }

    private static H5050ReferencePlantReceipt IndependentReferencePlant(EawCalculationRequest request,
        EawProject project, TransmissionConductanceResult transmission, VentilationConductanceResult ventilation,
        ClimateResult climate, IReadOnlyList<ZoneAnnualLightingEnergyInput> lightingInputs, IUsageProfileService profiles,
        IReadOnlyList<H5050ReferenceEquipmentPlan> plans, double? denominator, H5056AuxiliaryComponentAge? mixedPelletAge=null, bool allowResolvedAirflow=false,
        IReadOnlyList<H5058CoolingDefinition>? stateCooling=null,CancellationToken cancellationToken=default,string? serviceScope=null,H5056AuxiliaryComponentAge? studyAge=null,
        H5050ReferencePlantReceipt? fixedRkDesign=null,
        H5056SharedReferenceEquipment.ReferenceHeatPumpCapacityDesign? capacitySeed=null,double? pairedCapacityFloor=null,
        H5056SharedReferenceEquipment.OwnedWaterRecovery? selectedWaterRecovery=null,
        CommonSpaceDesign? mixedDesign=null,
        Func<MonthlyDemandResult,MonthlyDemandResult>? heatingBoundary=null,
        (ZoneId Zone,H5050ReferencePlantReceipt Receipt)? hpDesignBasis=null)
    {
        if (project.UseZones.Count != 1 || plans.Count != 1)
            return new("SCOPE_HOLD", "REF6E single-zone aggregate only; shared multi-zone plant requires independent allocation.");
        var category=project.RegulatoryContext.BuildingCategory;
        var efh=category==BuildingCategory.SingleFamilyHouse;
        var plan = plans.Single(); var zone = project.UseZones.Single();
        var technology=plan.DirectElectricBenchmark is not null?H5050ReferenceGenerator.AirWaterHeatPump:plan.ReferenceGenerator;
        var hp=technology==H5050ReferenceGenerator.AirWaterHeatPump;
        var gasHp=technology==H5050ReferenceGenerator.GasHeatPumpSameTechnology;
        var surface=hp||gasHp;
        var mfhHp=hp && category==BuildingCategory.MultiFamilyHouse && plan.DirectElectricBenchmark is {DhwApplies:true, Circulation:true};
        if(hp&&!efh&&!mfhHp) return new("SCOPE_HOLD","REF6F only MFH §8.3 circulating benchmark extension supported.");
        var template=technology switch {
            H5050ReferenceGenerator.AirWaterHeatPump=>H5056HeatingDhwPreset.EfhGroundwaterHeatPump,
            H5050ReferenceGenerator.GasHeatPumpSameTechnology when category==BuildingCategory.MultiFamilyHouse=>H5056HeatingDhwPreset.MfhGasHeatPump,
            H5050ReferenceGenerator.GasCondensing when efh=>H5056HeatingDhwPreset.EfhGasCombination70_55,
            H5050ReferenceGenerator.GasCondensing when category==BuildingCategory.MultiFamilyHouse=>H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
            H5050ReferenceGenerator.Pellet when efh=>H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
            H5050ReferenceGenerator.Pellet when category==BuildingCategory.MultiFamilyHouse=>H5056HeatingDhwPreset.MfhPelletCondensing70_55,
            H5050ReferenceGenerator.DistrictExchanger=>efh?H5056HeatingDhwPreset.EfhDistrictHeating70_55:category==BuildingCategory.MultiFamilyHouse?H5056HeatingDhwPreset.MfhDistrictHeating:H5056HeatingDhwPreset.NwgDistrictHeating60_35,
            _=>(H5056HeatingDhwPreset?)null };
        if (plan.ZoneId != zone.Id.Value || template is null)
            return new("TECHNOLOGY_HOLD", "Unsupported or ambiguous reference generator.");
        var actual=request.HeatingDhwDefinitions.Single(x=>x.ZoneId==zone.Id);
        var mixedEfh=hp && efh && actual.Preset==H5056HeatingDhwPreset.EfhWorstCase && plan.DirectElectricBenchmark is {DhwApplies:true,HeatingApplies:false};
        if (gasHp && (actual.Preset!=H5056HeatingDhwPreset.MfhGasHeatPump || actual.GeneratorClassification is not null))
            return new("TECHNOLOGY_HOLD","REF6G requires source-identified Table20 absorption subtype, not generic gas HP.");
        if (mixedPelletAge.HasValue && (!efh || actual.Preset!=H5056HeatingDhwPreset.EfhWorstCase || technology!=H5050ReferenceGenerator.Pellet || actual.GeneratorClassification is not null))
            return new("TECHNOLOGY_HOLD","REF6G mixed pellet witness restricted to Table4 biomass stove.");
        // Prefer live source-owned attributes in ordinary national Calculate.
        // Historical diagnostics retain their existing legacy provenance and
        // unsupported or incompletely transcribed source rows remain conditional.
        var study=studyAge.HasValue&&!surface&&request.NationalServices is not null&&serviceScope is not null&&
            stateCooling is not null&&!mixedPelletAge.HasValue&&plan.DirectElectricBenchmark is null
            ?H5056ReferenceAuxiliaryOwnership.AgeStudy.Create(actual,template.Value,studyAge.Value):null;
        if(studyAge.HasValue&&study is null)return new("TECHNOLOGY_HOLD","Unverified independent local heating or DHW owner.");
        var auxiliaryAuthority=study is null&&!surface&&request.NationalServices is not null&&!mixedPelletAge.HasValue
            ?H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(actual,template.Value):null;
        if(auxiliaryAuthority is null&&study is null&&!surface&&serviceScope is not null&&
           selectedWaterRecovery is not null&&stateCooling is not null&&request.NationalServices is not null&&
           plan is {DirectHeatingExpenditure:false,DirectDhwExpenditure:false,DirectElectricBenchmark:null}&&
           request.ClimateOverride is null&&!mixedPelletAge.HasValue&&
           (climate.Basis==ClimateBasis.Reference||fixedRkDesign is not null))
            auxiliaryAuthority=H5056ReferenceAuxiliaryOwnership.AttributeAuthority.ForReplacement(actual,template.Value);
        if(study is null && !surface && auxiliaryAuthority is null && (!(mixedPelletAge.HasValue || H5056ReferenceAuxiliaryOwnership.CanMaterializeFrom(actual.Preset,template.Value)) || actual.GeneratorClassification is not null || !H5056ResolvedHeatingEquipment.TryAuxiliaries(actual,out _)))
            return new("TECHNOLOGY_HOLD", "Unspecified auxiliary attributes must be resolved from actual equipment, not another fixture.");
        var actualDhw=actual.DhwTopology?.LossInput;
        if(actualDhw is null && !H5056ResolvedHeatingEquipment.TryDhw(actual,out actualDhw)) return new("TECHNOLOGY_HOLD","Actual DHW attributes are not available.");
        // OIB §8.1/8.2 and §8.3 describe combined reference benchmarks.
        // A service-scoped conventional benchmark owns its own hypothetical
        // cylinder and operating duty, but not the selected DHW expenditure or
        // the selected water owner's building feedback.
        var categoryNetwork=request.NationalServices is not null && stateCooling is not null &&
            serviceScope is null && !surface && plan.DirectElectricBenchmark is null;
        var independentSpaceBenchmark=request.NationalServices is not null && stateCooling is not null &&
            serviceScope is not null && plan is {DirectElectricBenchmark:null,DirectDhwExpenditure:false} &&
            technology is (H5050ReferenceGenerator.GasCondensing or H5050ReferenceGenerator.Pellet) &&
            (study is not null||auxiliaryAuthority is not null);
        // B12I shared design owns a central circulating store, independently
        // of the installed local cylinders. Keep split and untyped cases held.
        var absorptionDesign=gasHp && request.NationalServices is not null && stateCooling is {Count:0} &&
            serviceScope is null && plan.DirectElectricBenchmark is null && request.ClimateOverride is null &&
            (climate.Basis==ClimateBasis.Reference || fixedRkDesign is not null);
        bool circulation=plan.DirectElectricBenchmark?.Circulation ?? plan.DhwCirculation ??
            (categoryNetwork || independentSpaceBenchmark || absorptionDesign ? H5050SharedAllowableDesign.StoredDhwCirculation(category) : actualDhw.HasCirculation);
        if(hp && circulation && !mfhHp) return new("TECHNOLOGY_HOLD","REF6D isolated joint-timebase scope excludes circulating DHW.");
        var district=technology==H5050ReferenceGenerator.DistrictExchanger;
        var pellet=technology==H5050ReferenceGenerator.Pellet;
        H5050ReferencePlantReceipt receipt = new("INPUT", categoryNetwork
            ? "B9 stored reference network with category circulation and inherited accounting; pre-2025 pipe rows; no statutory posting."
            : "OIB §8.1–8.3 pre-2025 pipe row interpretation; unspecified circulation/accounting inherited from actual equipment; no statutory posting.") {ReferenceTechnology=technology.ToString(),DhwCirculation=circulation,RatingAuthority=surface?"Eq43/76/103 candidate only; not HP rating authority":categoryNetwork?"B9 combined stored design Eq43/76/103, comparative only":district?"§8.5.7 Pkom=PTW,WT, Eq43 stored-service candidate":"Eq43/76/103 stored combined boiler default; applicability to modulating reference under review"};
        try
        {
            var profile = zone.ResolveUsageProfile(profiles);
            var owner = absorptionDesign?"B12I_REFERENCE_ONLY:OIB_RL6_2025_SECTION8:INDEPENDENT":gasHp?"REF6G:GAS_ABSORPTION:OIB_8_2_11":hp?(mfhHp?"REF6F:MFH_AIR_WATER:OIB_2025_8_3":"REF6D:OIB_2025_COMBINED_AIR_WATER_CANDIDATE"):"REF6E:STORED_REFERENCE:"+technology;
            if(serviceScope is not null)owner+=":"+serviceScope;
            var flow=surface?40:efh?55:60; var ret=surface?30:efh?45:35;
            var dhw=H5056SharedReferenceEquipment.MaterializeStoredDhw(efh,circulation,actualDhw.AccountingType,actualDhw.UsageCategory,owner);
            if(surface)dhw=dhw with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994};
            var def = new H5056HeatingDhwDefinition(zone.Id,template.Value,owner,new H5056SystemOverrides(
                HeatingFlowTemperatureCelsius:flow,HeatingReturnTemperatureCelsius:ret,HeatPumpThermodynamicQualityFactor:hp ? OibRl6_2025Requirements.AirWaterReferenceHeatPumpQualityFactor : null))
            {
                DhwTopology = new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,owner+":GEN",owner),
                HeatingDistributionAuthoring = H5056SharedReferenceEquipment.MaterializeHeatingAuthoring(flow,ret,owner),
                HeatingEmissionAuthoring = new H5056HeatingEmissionAuthoringDefinition(surface?H5056RoomControlType.ElectronicRoomControlWithOptimization:H5056RoomControlType.ZoneRoomThermostatWithTimeControl,
                    surface?H5056EmitterType.SurfaceHeating:H5056EmitterType.RadiatorOrIndividualHeater,actual.HeatingEmissionAuthoring?.HeatingCostAccountingType ?? H5056HeatingCostAccountingType.Individual,owner),
                GeneratorClassification = hp?new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,owner,null,null)
                    {IndependentProductionGenerator=true,HeatPumpSourceSinkFamily=H5056HeatPumpSourceSinkFamily.OutdoorAirToWater}:null,
                UseOibReferenceBoilerCoefficients=!surface&&!district,
                HeatingStorageAuthoring=pellet?new H5056HeatingStorageAuthoringDefinition(Location:actual.HeatingStorageAuthoring?.Location??H5056PipeLocation.Unconditioned,ConnectionsInsulated:true,AgeClass:H5056HeatingStorageAgeClass.From1994,SizingRoute:H5056HeatingStorageSizingRoute.OtherHeatingSystem,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:owner):null
            };
            var solver = new H5056HeatingDhwCalculator();
            var pre = solver.CalculatePreBalance(project,new[]{def},profiles);
            if(pre.Zones.Count!=1 || pre.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                throw new InvalidOperationException("Independent DHW pre-balance: "+string.Join(" | ",pre.Diagnostics.Select(x=>x.Code+":"+x.Message)));
            var zpre=pre.Zones.Single();
            var h=H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,ventilation.TotalConductanceHeating[0],profile.HeatingSetpointCelsius,climate.NormalOutdoorTemperatureCelsius);
            var w=H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(zpre.ReferenceFloorAreaSquareMetres,profile.DailyDhwHeatDemandWhPerSquareMetre);
            var combined=district&&!categoryNetwork?w:H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(h,w);
            if(hpDesignBasis is {} designBasis)
            {
                var hpDesign=designBasis.Receipt;
                if(!hp||request.NationalServices is null||request.ClimateOverride is not null||
                   hpDesign.ReferenceTechnology!=technology.ToString()||!hpDesign.CapacitySizedExecution||
                   designBasis.Zone!=zone.Id||hpDesign.ConnectedInlets is not {UnitWeight:1}||
                   hpDesign.DhwCirculation!=circulation||
                   hpDesign.ReferenceAreaM2 is not double designArea||Math.Abs(designArea-zpre.ReferenceFloorAreaSquareMetres)>1e-8||
                   hpDesign.HeatingRatingKw is not double designH||!double.IsFinite(designH)||designH<0||
                   hpDesign.DhwRatingKw is not double designW||!double.IsFinite(designW)||designW<=0||
                   hpDesign.HeatPumpCapacityDesign?.Sizing.DesignCandidateKw is not double designRating||
                   H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(designH,designW)!=designRating)
                    throw new InvalidOperationException("Independent HP requires a matching executed reference design basis.");
                h=designH;w=designW;combined=designRating;
                receipt=receipt with {RatingAuthority=receipt.RatingAuthority+
                    "; common RK Eq43/76/103 design, climate-specific interval capacity verification"};
            }
            if(mixedDesign is {} mixed)
            {
                if(study is null||fixedRkDesign is not null||climate.Basis!=ClimateBasis.Site||
                   request.ClimateOverride is not null||mixed.Zone!=zone.Id.Value||
                   mixed.Technology!=technology.ToString()||mixed.Circulation!=circulation||
                   Math.Abs(mixed.Area-zpre.ReferenceFloorAreaSquareMetres)>1e-8)
                    throw new InvalidOperationException("Mixed reference RK design does not match the independent space plant.");
                h=mixed.Heating;w=mixed.Water;combined=mixed.Combined;
                receipt=receipt with {FixedRkDesignRating=true,
                    RatingAuthority=receipt.RatingAuthority+"; RK design common to all pump ages, auxiliary age unresolved"};
            }
            if(fixedRkDesign is {} design)
            {
                // A successfully executed independent RK conventional plant owns
                // the fixed design rating. Recompute all SK monthly inputs and
                // losses on a fresh graph, never carry RK energy or recovery.
                var selectedDesign=independentSpaceBenchmark&&auxiliaryAuthority?.ReplacementDrive==true&&
                    design.IndependentAuxiliaryAuthority is {ReplacementDrive:true} priorDrive&&
                    priorDrive.Reference==template.Value&&priorDrive.ZoneId==zone.Id.Value&&
                    design.SelectedWaterRecovery is not null&&design.IndependentRecoveryPasses>=2&&
                    design.ConnectedInlets is {CylinderCount:1,UnitWeight:1}&&design.Status=="CALCULATED_CONDITIONAL";
                if(request.NationalServices is null||request.ClimateOverride is not null||
                   climate.Basis!=ClimateBasis.Site||(surface&&!absorptionDesign)||study is not null||
                   (serviceScope is not null?!selectedDesign:!design.IndependentHeatingPosted)||design.ReferenceTechnology!=technology.ToString()||
                   design.ConditionalHeatingLedger is null||
                   design.IndependentProject?.UseZones.Single().Id!=zone.Id||
                   design.DhwCirculation!=circulation||
                   design.ReferenceAreaM2 is not double area||Math.Abs(area-zpre.ReferenceFloorAreaSquareMetres)>1e-8||
                   design.HeatingRatingKw is not double rh||!double.IsFinite(rh)||rh<0||
                   design.DhwRatingKw is not double rw||!double.IsFinite(rw)||rw<=0||
                   design.CombinedRatingKw is not double rc||!double.IsFinite(rc)||rc<=0)
                    throw new InvalidOperationException("Independent SK reference requires a matching executed RK design.");
                h=rh;w=rw;combined=rc;
                receipt=receipt with {FixedRkDesignRating=true,
                    RatingAuthority=receipt.RatingAuthority+"; independently executed RK design rating retained for SK"};
            }
            if(!double.IsFinite(combined)||combined<=0||(hp&&combined>400)) throw new InvalidOperationException("Candidate rating outside supported HP range.");
            def = def with { Overrides=def.Overrides! with {NominalHeatingPowerKilowatts=combined,NominalDhwPowerKilowatts=absorptionDesign?null:w,
                    DhwMeanTemperatureCelsius=absorptionDesign?60:def.Overrides!.DhwMeanTemperatureCelsius},GeneratorClassification=def.GeneratorClassification is {} gc?gc with {NominalPowerKilowatts=combined}:null,
                ActualAuxiliaryPreset=surface||auxiliaryAuthority is not null||study is not null?null:actual.Preset,
                ReferenceAgeStudy=study,
                ReferenceAuxiliaryAuthority=auxiliaryAuthority };
            if(capacitySeed is not null)
            {
                if(!hp||request.NationalServices is null||stateCooling is null)
                    throw new InvalidOperationException("Capacity design requires an independently executed reference service boundary.");
                def=H5056SharedReferenceEquipment.ReferenceHeatPumpRating.Bind(def,capacitySeed,
                    serviceScope is not null&&plan.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true}&&
                    plan.ReferenceGenerator is (H5050ReferenceGenerator.GasCondensing or H5050ReferenceGenerator.Pellet));
                combined=def.ReferenceCapacityRating!.NominalKw;
                receipt=receipt with {RatingAuthority=receipt.RatingAuthority+"; capacity-sized independent physical graph"};
            }
            if(!surface) receipt=receipt with {ActualAuxiliaryEquipmentPreset=study is null?actual.Preset.ToString():null,ReferenceAuxiliaryEquipmentPreset=def.Preset.ToString(),
                AuxiliaryAge=(study?.Age ?? mixedPelletAge ?? auxiliaryAuthority?.ComponentAge ?? H5056AuxiliaryEnergyCatalog.Resolve(actual.Preset).ComponentAge).ToString(),
                ActualUnitCount=actualDhw.SystemUnitCount,ReferenceUnitCount=1,IndependentAuxiliaryAuthority=auxiliaryAuthority};
            var conventionalContext=hp?H5056ExecutionContext.Production:gasHp?new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"REF6G independent gas absorption reference") {DiagnosticGasReference=true}:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"REF6E independent stored reference") {DiagnosticStoredReference=true,DiagnosticReferenceOwnership=true,DiagnosticMixedPelletAge=mixedPelletAge};
            if(absorptionDesign)
            {
                conventionalContext=conventionalContext with {
                    DiagnosticGasReference=false,DiagnosticMaximumReferenceEquipment=true,
                    DiagnosticGasAbsorptionReference=true,DiagnosticSharedRating=true,DiagnosticGasAbsorptionDirectInput=true};
                receipt=receipt with {RatingAuthority="Combined RK design Eq43/76/103, shared charging rating; comparison only",
                    Detail="Central circulating indirect storage and shared absorption generator. Statutory interpretation open."};
            }
            if(capacitySeed is not null)
                conventionalContext=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,
                    "Capacity-sized independent reference HP; source-open") {DiagnosticJointTimebase=true,DiagnosticAirSourceOwnership=true,DiagnosticMfhHeatPump=mfhHp};
            if(selectedWaterRecovery is not null)
            {
                if(request.NationalServices is null||stateCooling is null||plan.DirectElectricBenchmark is not null)
                    throw new InvalidOperationException("Selected water feedback requires a separate independent space service.");
                def=selectedWaterRecovery.Bind(def,climate);
            }
            pre=solver.CalculatePreBalance(project,new[]{def},profiles,conventionalContext);
            if(pre.Zones.Count!=1 || pre.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)) throw new InvalidOperationException("Final reference pre-balance failed. "+string.Join(" | ",pre.Diagnostics.Select(x=>x.Code+": "+x.Message)));
            zpre=pre.Zones.Single();
            var previous=project.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x=>x.ZoneId==zone.Id);
            var refProject=project with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{new ZoneExternalBalanceTransfer(zone.Id,zpre.BuildingDhwRecovery,previous?.LightingHeatGains??MonthlyValues<EnergyKWh>.Zero,owner)})};
            receipt=receipt with {Status="PREBALANCE_EXECUTED",HeatingRatingKw=h,DhwRatingKw=w,CombinedRatingKw=combined,StorageLitres=H5056DhwLossCatalog.StorageVolumeLitres(dhw.StorageType,zpre.ReferenceFloorAreaSquareMetres),ReferenceAreaM2=zpre.ReferenceFloorAreaSquareMetres,HeatingBufferLitres=pellet?25*combined:0,AllowableHeatingDenominatorKwh=denominator,UsefulDhw=zpre.UsefulDhwHeatDemandKilowattHours.ToArray(),RecoverableDhw=zpre.RecoverableDhwLossesKilowattHours.ToArray(),PreviousRecoverableDhw=previous?.RecoverableDomesticHotWaterLosses.ToArray()};
            var prepared=EawProjectPreparationService.Prepare(refProject,new IVANCALC.Eaw.Core.Validation.EawProjectValidationOptions(AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: allowResolvedAirflow));
            if(!prepared.IsReadyForCalculation) throw new InvalidOperationException("Reference prepared project not ready.");
            var ht=Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(prepared,climate,transmission,ventilation,new MonthlyHeatLossCalculationOptions(request.Policies.HeatingTransmissionPolicy,true)),"REF6C heat transfer");
            // Apply the same Annex A operator as the ordinary building balance,
            // using the independently materialized reference emitter, not installed equipment.
            if(request.NationalServices is not null)
            {
                var coupling=H5056AnnexASurfaceHeatingCoupling.Apply(ht,transmission,climate,new[]{def});
                var errors=coupling.Diagnostics.Where(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).ToArray();
                if(errors.Length>0)
                    throw new InvalidOperationException("Independent reference Annex-A coupling: "+string.Join(" | ",errors.Select(x=>x.Code+":"+x.Message)));
                ht=coupling.HeatTransfer;
            }
            var ig=Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,lightingInputs,new InternalHeatGainCalculationOptions(request.Policies.LightingRoomLoadFactorPolicy,true,true,request.Policies.InternalGainTimeBasis)),"REF6C internal gains");
            var sg=Require<SolarHeatGainResult>(new B8110SolarHeatGainCalculator().Calculate(prepared,climate,opaqueSolarInputs:request.OpaqueSolarInputs),"REF6C solar gains");
            var gains=Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,climate,transmission,ig,sg,new TotalHeatGainCalculationOptions(request.Policies.ReversedFlowGainPolicy,request.Policies.InternalGainBasis,true)),"REF6C gains");
            var storage=Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(prepared,transmission,ventilation),"REF6C storage");
            var demand=Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(prepared,ht,gains,storage,new MonthlyDemandCalculationOptions(request.Policies.CoolingBalancePolicy,request.Policies.ZeroGainRatioPolicy,true,1e-12)),"REF6C demand");
            if(heatingBoundary is not null)demand=heatingBoundary(demand);
            receipt=receipt with {Status="THERMAL_STATE_EXECUTED",UsefulHeating=demand.HeatingDemand.ToArray()};
            H5056HeatingPeriodResult ServiceCalendar(H5056HeatingPeriodResult input)
            {
                if(!absorptionDesign)return input;
                if(!input.ExecutableHeatingPeriodClosed || input.Zones.Count!=1 || input.Zones[0].Months.Count!=12)
                    throw new InvalidOperationException("Absorption reference requires a complete heating calendar.");
                return input with {Zones=input.Zones.Select(p=>p with {Months=p.Months.Select(m=>m with {
                    HeatingFraction=m.HeatingDays>0?1d:0d,HeatingFractionBranch="Combined absorption service month (comparative)"
                }).ToArray()}).ToArray()};
            }
            var periods=ServiceCalendar(new H5056HeatingPeriodCalculator().Calculate(refProject,pre,demand,climate));
            // Bind after sizing. The installed plant and its climate state
            // cannot supply either generator dispatch or a missing cylinder.
            bool process=stateCooling is not null&&HasIndirectProcessPlant(request,refProject,stateCooling);
            H5056CoupledPlant? referenceNetwork=null;
            if(request.NationalServices is not null)
            {
                var projection=serviceScope is null
                    ?IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{def},rlt:process?request.RltDefinitions:null,cooling:stateCooling)
                    :IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.MaterializeReference(def,serviceScope,stateCooling);
                if(!projection.IsValid)throw new InvalidOperationException("Invalid independent reference service graph.");
                referenceNetwork=new H5056CoupledPlant(projection.Model,zone.Id){CombinedStoredReference=categoryNetwork||independentSpaceBenchmark,
                    IndependentSpaceReference=independentSpaceBenchmark};
            }
            H5057RltResult? processResult=null;
            H5057RltResult? Air(EawProject physical,MonthlyDemandResult loads,H5056HeatingPeriodResult calendar)
            {
                if(!process)return null;
                var airSolver=new H5057RltCalculator();
                var definitions=request.RltDefinitions.Select(H5057RltCalculator.BindNationalClimate).ToArray();
                var schedules=H5056H5057PeriodCoupling.BuildSchedules(physical,calendar,profiles,definitions);
                var air=airSolver.CompletePostBalance(physical,definitions,
                    airSolver.CalculatePreBalance(physical,definitions,profiles),loads,climate,profiles,schedules);
                if(!air.IsCalculated||air.Zones.Count!=1||!air.Zones.Single().SourceInputsClosed||
                   air.Zones.Single().ZoneId!=zone.Id)
                    throw new InvalidOperationException("Incomplete reference air conditioning or fan calendar.");
                return processResult=air;
            }
            H5056HeatingDhwResult ExecuteReference(H5056HeatingDhwDefinition equipment,H5056ExecutionContext context)
                =>new H5056MonthlyServiceNetwork(refProject,new[]{equipment},pre,demand,climate,profiles,
                    periods,transmission,ventilation,context,Air(refProject,demand,periods),
                    process?request.RltDefinitions:null,process){Plant=referenceNetwork}.Calculate();
            var result=ExecuteReference(def,conventionalContext);
            bool failed = result.Zones.Count!=1 || result.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
            if(capacitySeed is not null&&failed)
                throw new InvalidOperationException("Capacity-sized reference HP: "+string.Join(" | ",result.Diagnostics.Select(x=>x.Code+":"+x.Message)));
            if(capacitySeed is null&&(failed || mfhHp || mixedEfh))
            {
                var ordinaryHold=string.Join(" | ",result.Diagnostics.Select(x=>x.Code+":"+x.Message));
                receipt=receipt with {OrdinarySolverHold=ordinaryHold};
                // B11E is a separate scheduling witness with the same independent thermal inputs.
                // Its common timebase and §9 service boundary are not admitted normative policy.
                if(!hp || (failed && !ordinaryHold.Contains("EAW-H5056-HP-SHARED-CAPACITY-001",StringComparison.Ordinal)))
                    throw new InvalidOperationException("Reference H5056: "+ordinaryHold);
                var ctx=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"REF6D isolated joint-timebase witness") {DiagnosticJointTimebase=true, DiagnosticMfhHeatPump=mfhHp};
                // Same definition, same pre-balance, same demand, no other diagnostic overlays.
                result=ExecuteReference(def,ctx);
                receipt=receipt with {CrossClassDiagnostic=true,Status="CROSS_CLASS_ATTEMPT"};
                if(result.Zones.Count!=1 || result.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    throw new InvalidOperationException("Cross-class witness: "+string.Join(" | ",result.Diagnostics.Select(x=>x.Code+":"+x.Message)));
                // Separate receipt: the legacy groundwater template incorrectly owns a Table 58 source-water pump.
                // Only this pump's presence is changed; no A/W fan power is invented.
                var jointOnly=result.Zones.Single();
                receipt=receipt with {JointOnlyHeb=jointOnly.HeatingEnergyDemandKilowattHours.ToArray(),JointOnlySourcePump=jointOnly.AuxiliaryEnergy?.HeatPumpAuxiliary.ToArray(),JointOnlyAuxHeating=jointOnly.Ledger.AuxiliaryEnergyHeating.ToArray()};
                result=ExecuteReference(def,ctx with {DiagnosticAirSourceOwnership=true});
                if(result.Zones.Count!=1 || result.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    throw new InvalidOperationException("Air source ownership witness: "+string.Join(" | ",result.Diagnostics.Select(x=>x.Code+":"+x.Message)));
                receipt=receipt with {AirSourceOwnershipWitness=true,ReferenceMfhHeatPump=mfhHp,ReferenceDhwStorageMeanC=mfhHp?result.Zones.Single().DhwLosses?.StorageMeanTemperatureCelsius:null};
            }
            // All independently published states must close the same physical
            // recovery fixed point used by installed equipment. Diagnostic HP
            // timebases remain excluded; gas absorption recovery is conditional,
            // and does not authorize its carrier ledger or statutory posting.
            if((selectedWaterRecovery is null||independentSpaceBenchmark)&&stateCooling is not null && referenceNetwork is not null &&
                (capacitySeed is not null||!receipt.CrossClassDiagnostic&&!mixedEfh&&!mfhHp))
            {
                var stateRequest=request with {Project=refProject,ClimateBasis=climate.Basis,
                    InstalledServices=null,NationalServices=null,HeatingDhwDefinitions=new[]{def},
                    RltDefinitions=process?request.RltDefinitions:Array.Empty<H5057RltDefinition>(),CoolingDefinitions=stateCooling};
                var stateRun=new EawOrchestrationResult {
                    Request=stateRequest,EffectiveProject=refProject,Prepared=prepared,Climate=climate,
                    Transmission=transmission,Ventilation=ventilation,HeatTransfer=ht,
                    InternalGains=ig,SolarGains=sg,TotalGains=gains,ThermalStorage=storage,
                    MonthlyDemand=demand,H5056DhwPreBalance=pre,H5056HeatingPeriods=periods};
                int passes=0;double residual=double.NaN;double? heatingResidual=null;
                result=MonthlyHeatRecovery.Solve(stateRun,profiles,conventionalContext,climate,periods,result,
                    (prior,output)=>prior with {RecoverableDhwLossesKilowattHours=output.RecoverableDhwLossesKilowattHours},
                    (calendar,_)=>ServiceCalendar(calendar),
                    (pass,error,heatError)=>{passes=pass;residual=error;heatingResidual=heatError;},
                    owner+" state-owned coupled recovery",cancellationToken,referenceNetwork,lightingInputs,heatingBoundary,process?Air:null);
                refProject=stateRun.EffectiveProject;prepared=stateRun.Prepared!;
                // Subsequent conversion witnesses must consume the converged thermal operands,
                // not the initial pre-recovery transfer and ventilation snapshots.
                transmission=stateRun.Transmission!;ventilation=stateRun.Ventilation!;
                pre=stateRun.H5056DhwPreBalance!;zpre=pre.Zones.Single();
                demand=stateRun.MonthlyDemand!;periods=stateRun.H5056HeatingPeriods!;
                receipt=receipt with {UsefulHeating=demand.HeatingDemand.ToArray(),
                    RecoverableDhw=zpre.RecoverableDhwLossesKilowattHours.ToArray(),
                    IndependentRecoveryPasses=passes,IndependentRecoveryResidualKwh=residual,
                    IndependentHeatingResidualKwh=heatingResidual};
            }
            var z=result.Zones.Single(); var l=z.Ledger;
            if(selectedWaterRecovery is not null)
            {
                if(z.FinalBalance?.ServiceBalanceMonths is not {Count:12} selectedMonths||
                   Enumerable.Range(0,12).Any(m=>Math.Abs(selectedMonths[m].PreBalanceDhwRecovery-selectedWaterRecovery.Values[m])>MonthlyHeatRecovery.ToleranceKwh||
                       Math.Abs(selectedMonths[m].FinalDhwRecovery-selectedWaterRecovery.Values[m])>MonthlyHeatRecovery.ToleranceKwh))
                    throw new InvalidOperationException("Space benchmark did not execute on the selected water recovery.");
                receipt=receipt with {SelectedWaterRecovery=selectedWaterRecovery,
                    RecoverableDhw=z.RecoverableDhwLossesKilowattHours.ToArray()};
            }
            if(referenceNetwork is not null)
            {
                var inlet=z.RuntimeSourceEvidence?.ConnectedInlets;
                if(inlet is null||inlet.FixedHeatingOwner!=owner+":GEN"||inlet.WaterOwner!=inlet.FixedHeatingOwner||
                   inlet.CylinderCount!=1||inlet.TankId is null)
                    throw new InvalidOperationException("Missing independently sized generator and cylinder service receipt.");
                receipt=receipt with {ConnectedInlets=inlet};
                if(hp)
                {
                    // Evaluate capacity from the actual independently resolved
                    // generator inlet, not HWB or an installed compressor rating.
                    // Do not change the already executed graph or promote the
                    // design study into a carrier ledger.
                    try
                    {
                        if(z.DhwLosses is not {} losses||z.HeatingDistribution is not {Months.Count:12} circuit||
                           periods.Zones.Single().MonthlyHeatingDays is not {} operatingDays||inlet.UnitWeight!=1)
                            throw new InvalidOperationException("Reference HP capacity requires one resolved central generator and monthly circuit.");
                        var flowTemperatures=circuit.Months.Select(m=>m.FlowTemperatureCelsius??flow).ToArray();
                        var hpCapacityDesign=H5056SharedReferenceEquipment.ResolveReferenceHeatPumpCapacity(refProject,climate,
                            capacitySeed?.Sizing.DesignCandidateKw??combined,profile.HeatingSetpointCelsius,profile.DailyHeatingHours,
                            losses.StorageMeanTemperatureCelsius,operatingDays.ToArray(),flowTemperatures,inlet.Heating,inlet.Dhw,
                            capacitySeed is null?pairedCapacityFloor:combined,losses.StorageVolumePerSystemLitres,
                            new H5056SharedReferenceEquipment.IntervalCircuit(circuit.Months,flow,H5056EmitterType.SurfaceHeating)
                            {HourlyComparison=(mfhHp || efh && stateCooling is not null) && profile.DailyHeatingHours==24});
                        receipt=receipt with {HeatPumpCapacityDesign=hpCapacityDesign};
                        if(capacitySeed is not null)
                        {
                            if(hpCapacityDesign.Sizing.ExecutedNominalKw!=combined||
                               z.ReferenceHeatPumpCrossClassCells is not {} executedCells||
                               !executedCells.SequenceEqual(hpCapacityDesign.Intervals))
                                throw new InvalidOperationException("Capacity-sized reference execution differs from the common verified interval design.");
                            receipt=receipt with {CapacitySizedExecution=true,ReferenceMfhHeatPump=mfhHp,
                                ReferenceDhwStorageMeanC=mfhHp?losses.StorageMeanTemperatureCelsius:null};
                        }
                    }
                    catch(InvalidOperationException ex){receipt=receipt with {HeatPumpCapacityDesign=null,HeatPumpCapacityDesignHold=ex.Message};}
                    catch(ArgumentException ex){receipt=receipt with {HeatPumpCapacityDesign=null,HeatPumpCapacityDesignHold=ex.Message};}
                    if(capacitySeed is not null&&!receipt.CapacitySizedExecution)
                        throw new InvalidOperationException(receipt.HeatPumpCapacityDesignHold??"Capacity execution not verified.");
                    if(capacitySeed is null&&stateCooling is not null&&receipt.HeatPumpCapacityDesign is {} initialDesign)
                    {
                        var sized=IndependentReferencePlant(request,project,transmission,ventilation,climate,lightingInputs,
                            profiles,plans,denominator,mixedPelletAge,allowResolvedAirflow,stateCooling,cancellationToken,serviceScope,studyAge,
                            fixedRkDesign,initialDesign,pairedCapacityFloor,selectedWaterRecovery,heatingBoundary:heatingBoundary,hpDesignBasis:hpDesignBasis);
                        if(sized.CapacitySizedExecution)return sized;
                        receipt=receipt with {CapacitySizedExecutionHold=sized.Detail};
                    }
                }
            }
            if(process)
            {
                if(processResult is null||receipt.IndependentRecoveryPasses<2||!categoryNetwork||
                   receipt.ConnectedInlets is not {CylinderCount:1})
                    throw new InvalidOperationException("Incomplete coupled process and stored district reference.");
                var coldResult=new H5058CoolingCalculator().Calculate(refProject,stateCooling!,demand,processResult,result,
                    allowConditionalCalendar:true);
                receipt=receipt with {IndependentCoolingResult=coldResult,
                    Detail=receipt.Detail+" Independent process coil, fan and static cooling with converged stored DHW."};
            }
            if(stateCooling is not null&&stateCooling.Any(d=>d.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab))
            {
                if(!district||referenceNetwork is null||receipt.ConnectedInlets is not {} before||
                   receipt.IndependentRecoveryPasses<2||stateCooling.Count!=1)
                    throw new InvalidOperationException("Absorption needs a single independently converged district plant.");
                var rawCooling=new H5058CoolingCalculator().Calculate(refProject,stateCooling,demand,null,result,
                    allowConditionalCalendar:request.NationalServices is not null);
                var coupled=H5056AnnexBAbsorptionFeedbackCalculator.ExecuteCoupled(rawCooling,extra=>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if(extra.Count!=1||!extra.TryGetValue(zone.Id,out var provision))
                        throw new InvalidOperationException("Absorption demand has no unique reference zone.");
                    var replay=new H5056MonthlyServiceNetwork(refProject,new[]{def},pre,demand,climate,profiles,
                        periods,transmission,ventilation,conventionalContext,null,null,false){Plant=referenceNetwork}.Calculate(extra);
                    if(replay.Diagnostics.Any(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)||
                       replay.Zones.Single().RuntimeSourceEvidence?.ConnectedInlets is not {} after)
                        throw new InvalidOperationException("Reference absorption heat replay failed: "+string.Join("; ",replay.Diagnostics.Select(d=>d.Message)));
                    H5056AnnexBAbsorptionFeedbackCalculator.RequireSamePlant(before,after,provision);
                    return (result,replay);
                });
                if(coupled?.Diagnostics.Any(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)==true)
                    throw new InvalidOperationException("Reference absorption heat partition failed.");
                receipt=receipt with {IndependentCoolingResult=coupled?.Cooling??rawCooling,IndependentAbsorption=coupled?.Feedback};
            }
            if(!hp)
            {
                receipt=receipt with {ReferenceAuxiliaryPolicy=z.AuxiliaryEnergy?.Source,ReferenceAuxiliaryMonths=z.AuxiliaryEnergy?.Months};
                if(pellet)
                {
                    var alternate=ExecuteReference(def,conventionalContext with {DiagnosticHistoricalEq236=true});
                    if(alternate.Zones.Count==1 && !alternate.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    {
                        var az=alternate.Zones.Single();
                        receipt=receipt with {HistoricalEq236Heb=az.HeatingEnergyDemandKilowattHours.ToArray(),HistoricalEq236DhwBlower=az.AuxiliaryEnergy?.Months.Select(m=>m.DhwBiomassFeedAuxiliaryKilowattHours).ToArray()};
                    }
                    else receipt=receipt with {HistoricalEq236Hold=string.Join(" | ",alternate.Diagnostics.Select(x=>x.Code+":"+x.Message))};
                }
                if(district)
                {
                    var alternate=ExecuteReference(def,conventionalContext with {DiagnosticDistrictDesignRuntime=true});
                    if(alternate.Zones.Count==1 && !alternate.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    {
                        var az=alternate.Zones.Single();
                        receipt=receipt with {DistrictDesignRuntimeHeb=az.HeatingEnergyDemandKilowattHours.ToArray(),DistrictDesignRuntimeMonths=az.AuxiliaryEnergy?.Months};
                    }
                    else receipt=receipt with {DistrictDesignRuntimeHold=string.Join(" | ",alternate.Diagnostics.Select(x=>x.Code+":"+x.Message))};
                    var separate=ExecuteReference(def,conventionalContext with {DiagnosticDistrictSeparateExchangerPump=true});
                    if(separate.Zones.Count==1 && !separate.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                    {
                        var sz=separate.Zones.Single();
                        receipt=receipt with {DistrictSeparatePumpHeb=sz.HeatingEnergyDemandKilowattHours.ToArray(),DistrictSeparatePumpMonths=sz.AuxiliaryEnergy?.Months};
                    }
                    else receipt=receipt with {DistrictSeparatePumpHold=string.Join(" | ",separate.Diagnostics.Select(x=>x.Code+":"+x.Message))};
                    var witnesses=new List<H5050DistrictHydraulicWitness>();
                    // Candidate sizing deliberately independent from the combined DHW rating. Eq76 is not established sizing authority for PH,WT.
                    var hydraulicDef=def with {DistrictHeatingExchangerRatingKw=h};
                    foreach(var topology in new[]{H5056DistrictDhwPumpTopology.StorageOnly,H5056DistrictDhwPumpTopology.ExchangerOnly,H5056DistrictDhwPumpTopology.SeparatePumps})
                    {
                        var candidateContext=conventionalContext with {DiagnosticDistrictTopology=topology};
                        var candidate=ExecuteReference(hydraulicDef,candidateContext);
                        if(candidate.Zones.Count!=1 || candidate.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                            witnesses.Add(new(topology.ToString(),"HOLD",string.Join(" | ",candidate.Diagnostics.Select(x=>x.Code+":"+x.Message)),h,null,null,null,null,null,null,null,null));
                        else
                        {
                            var c=candidate.Zones.Single();
                            witnesses.Add(new(topology.ToString(),"CONDITIONAL",null,h,c.HeatingEnergyDemandKilowattHours.ToArray(),c.AuxiliaryEnergy?.Months,c.RequiredHeatingGeneratorInletKilowattHours?.ToArray(),c.FinalBalance?.ServiceBalanceMonths?.Select(m=>m.RequiredDhw).ToArray(),c.FinalBalance?.HeatingComponentKilowattHours.ToArray(),c.FinalBalance?.DhwComponentKilowattHours.ToArray(),c.Ledger.AuxiliaryEnergyHeating.ToArray(),c.Ledger.AuxiliaryEnergyDhw.ToArray()));
                        }
                    }
                    receipt=receipt with {DistrictWitnesses=witnesses};
                }
            }
            if(!z.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite)) throw new InvalidOperationException("Reference HEB nonfinite.");
            var pair=denominator is >0 && plan.DirectElectricBenchmark is not null && zpre.UsefulDhwHeatDemandKilowattHours.AnnualSum>0 ? H5050ReferenceRequirementBoundary.CalculatePairArithmetic(denominator.Value,zpre.UsefulDhwHeatDemandKilowattHours.AnnualSum,l.GenerationFinalEnergyElectricityHeating.AnnualSum,l.GenerationFinalEnergyElectricityDhw.AnnualSum,l.AuxiliaryEnergyHeating.AnnualSum,l.AuxiliaryEnergyDhw.AnnualSum):null;
            if((mfhHp || mixedEfh) && plan.DirectElectricBenchmark is {} direct)
            {
                // DHW-only benchmark has its own useful demand denominator. Do not invent a
                // space heating denominator for SK or post the combined plant as actual HEB.
                var dhwService=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,zpre.UsefulDhwHeatDemandKilowattHours.AnnualSum,l.GenerationFinalEnergyElectricityDhw.AnnualSum,l.AuxiliaryEnergyDhw.AnnualSum);
                receipt=receipt with {ReferenceDirectHeatingApplies=direct.HeatingApplies,ReferenceDirectDhwApplies=direct.DhwApplies,ApplicableServiceAllowanceKwh=direct.HeatingApplies?pair?.SelectDirectServiceAllowance(direct):dhwService.AllowableElectricityKwh,ReferenceDhwService=dhwService,ReferenceAuxiliaryPolicy=z.AuxiliaryEnergy?.Source,ReferenceAuxiliaryMonths=z.AuxiliaryEnergy?.Months};
            }
            if (gasHp)
            {
                H5050GasAbsorptionWitness Witness(string mode,H5056HeatingDhwResult candidate)
                {
                    if (candidate.Zones.Count!=1 || candidate.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                        return new(mode,"HOLD",string.Join(" | ",candidate.Diagnostics.Select(x=>x.Code+":"+x.Message)),null,null,null,null,null,null,null,null,null,null,null);
                    var c=candidate.Zones.Single(); var cl=c.Ledger;
                    return new(mode,"CONDITIONAL",null,c.RequiredHeatingGeneratorInletKilowattHours?.ToArray(),c.FinalBalance?.ServiceBalanceMonths?.Select(m=>m.RequiredDhw).ToArray(),cl.GenerationFinalEnergyGaseousHeating.ToArray(),cl.GenerationFinalEnergyGaseousDhw.ToArray(),cl.HeatPumpEnvironmentalYieldHeating.ToArray(),cl.HeatPumpEnvironmentalYieldDhw.ToArray(),cl.HeatingGenerationLosses.ToArray(),cl.DhwGenerationLosses.ToArray(),cl.AuxiliaryEnergyHeating.ToArray(),cl.AuxiliaryEnergyDhw.ToArray(),c.HeatingEnergyDemandKilowattHours.ToArray());
                }
                var incremental=conventionalContext with {DiagnosticGasAbsorptionDirectInput=false};
                var inheritedResult=absorptionDesign?ExecuteReference(def,incremental):result;
                var directResult=absorptionDesign?result:ExecuteReference(def,conventionalContext with {DiagnosticGasAbsorptionDirectInput=true});
                // The B13B net sensitivity is explicitly incompatible with a
                // maximum-reference design. Keep all three on the REF6G study.
                var gasWitnesses=new[]{Witness("InheritedIncremental",inheritedResult),Witness("DirectInput",directResult)};
                if(!absorptionDesign)
                {
                    var netResult=ExecuteReference(def,incremental with {DiagnosticGasAbsorptionNetExpenditure=true});
                    gasWitnesses=gasWitnesses.Append(Witness("NetIncremental",netResult)).ToArray();
                }
                if(gasWitnesses.Any(v=>v.Status!="CONDITIONAL")) return receipt with {Status="GAS_WITNESS_HOLD",GasWitnesses=gasWitnesses};
                receipt=receipt with {GasWitnesses=gasWitnesses,ReferenceServiceScope="Same technology gas absorption for H and TW; all §8.5.4 expenditure interpretations remain conditional."};
            }
            if (mixedEfh&&request.NationalServices is null)
            {
                // §8.3.1 applies to TW only. Materialize a distinct biomass combined archetype for RH.
                // Unknown age is a labelled sensitivity; never inherit a pump from the non-hydronic stove.
                var biomassPlan=plan with {ReferenceGenerator=H5050ReferenceGenerator.Pellet,Clause="8.2.4",DirectElectricBenchmark=null};
                var witnesses=new List<H5050MixedServiceWitness>();
                foreach(var age in new[]{H5056AuxiliaryComponentAge.Before2004,H5056AuxiliaryComponentAge.From2004})
                {
                    var p=IndependentReferencePlant(request,project,transmission,ventilation,climate,lightingInputs,profiles,new[]{biomassPlan},denominator,age,allowResolvedAirflow,cancellationToken:cancellationToken,
                        serviceScope:serviceScope is null?null:serviceScope+".HEAT."+age);
                    var hf=p.FuelHeating; var ha=p.AuxiliaryHeating; var te=l.GenerationFinalEnergyElectricityDhw.ToArray(); var ta=l.AuxiliaryEnergyDhw.ToArray();
                    var selected=hf is not null && ha is not null?Enumerable.Range(0,12).Select(i=>hf[i]+ha[i]+te[i]+ta[i]).ToArray():null;
                    witnesses.Add(new(age.ToString(),selected is not null?"CONDITIONAL":"HOLD",selected is null?p.Detail:null,p,hf,ha,te,ta,selected));
                }
                if(witnesses.Any(v=>v.Status!="CONDITIONAL")) return receipt with {Status="MIXED_SERVICE_HOLD",MixedServiceWitnesses=witnesses};
                receipt=receipt with {MixedServiceWitnesses=witnesses,ReferenceServiceScope="Full HEB is the combined A/W benchmark only. TW contribution selected independently; separate biomass RH candidate, never post both full HEBs."};
            }
            // REF11J: retain the independently sized reference candidate's carrier ledger,
            // not the actual equipment rows. Mixed-service witnesses are never promoted.
            H5050EnergyCarrierLedger? candidateLedger=null;
            string? candidateLedgerHold=null;
            // The common service ledger may consume only the converged direct
            // conversion on the declared typed graph. Never select by residual.
            bool DirectBalance(double inlet,double fuel,double environmental,double loss) =>
                double.IsFinite(inlet) && inlet>=0 &&
                fuel>=0 && environmental>=0 && loss>=0 &&
                Math.Abs(fuel+environmental-inlet-loss)<=1e-6;
            var absorptionClosed=absorptionDesign && circulation && receipt.ConnectedInlets is {CylinderCount:1,UnitWeight:1} supply &&
                receipt.IndependentRecoveryPasses>=2 && receipt.IndependentRecoveryResidualKwh<=MonthlyHeatRecovery.ToleranceKwh &&
                receipt.IndependentHeatingResidualKwh<=MonthlyHeatRecovery.ToleranceKwh &&
                Enumerable.Range(0,12).All(i=>
                    DirectBalance(supply.Heating[i],l.GenerationFinalEnergyGaseousHeating[i],l.HeatPumpEnvironmentalYieldHeating[i],l.HeatingGenerationLosses[i]) &&
                    DirectBalance(supply.Dhw[i],l.GenerationFinalEnergyGaseousDhw[i],l.HeatPumpEnvironmentalYieldDhw[i],l.DhwGenerationLosses[i]));
            if(study is not null || (mixedEfh&&(!receipt.CapacitySizedExecution||receipt.OwnedWaterRecovery is null&&receipt.IndependentRecoveryPasses<2)) || (mfhHp&&!receipt.CapacitySizedExecution) || receipt.CrossClassDiagnostic || (gasHp&&!absorptionClosed)||
               hp&&capacitySeed is not null&&!receipt.CapacitySizedExecution)
                candidateLedgerHold="Independent service allocation or diagnostic source authority remains unresolved.";
            else
            {
                try
                {
                    var errors=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
                    var candidate=H5050EnergyFlowFactory.Build(refProject,result,null,
                        new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:MonthlyValues<EnergyKWh>.Zero),
                        profile.MonthlyUsageDays.ToArray(),errors);
                    var expectedHeating=z.HeatingEnergyDemandKilowattHours;
                    if(process)(candidate,expectedHeating)=ProcessThermalPartition(candidate,result);
                    var flows=candidate.Flows.Where(f=>f.Use is not (H5050EnergyUse.HouseholdElectricity or H5050EnergyUse.OperationalElectricity)).ToArray();
                    if(errors.Any(e=>e.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error) || flows.Any(f=>f.IsExport || f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary)) ||
                        Enumerable.Range(0,12).Any(m=>Math.Abs(flows.Sum(f=>f.EnergyKilowattHours[m])-expectedHeating[m])>1e-6))
                        candidateLedgerHold="Independent heating/DHW carrier decomposition is not closed.";
                    else candidateLedger=new H5050EnergyCarrierLedger(flows);
                }
                catch(ArgumentException ex){candidateLedgerHold=ex.Message;}
                catch(InvalidOperationException ex){candidateLedgerHold=ex.Message;}
            }
            if(request.NationalServices is not null&&receipt.CapacitySizedExecution&&
               plan.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true}&&
               receipt.IndependentRecoveryPasses>=2&&receipt.IndependentRecoveryResidualKwh<=MonthlyHeatRecovery.ToleranceKwh&&
               receipt.IndependentHeatingResidualKwh<=MonthlyHeatRecovery.ToleranceKwh)
                receipt=receipt with {OwnedWaterRecovery=H5056SharedReferenceEquipment.OwnedWaterRecovery.Capture(refProject,climate,z)};
            return receipt with {IndependentDemand=candidateLedger is null?null:demand,
                IndependentPeriods=candidateLedger is null?null:periods,
                IndependentHeatingResult=candidateLedger is null?null:result,
                ConditionalDhwLossEvidence=z.DhwLosses,
                IndependentProject=candidateLedger is null?null:refProject,
                IndependentHeatingTechnology=candidateLedger is null?null:z.HeatingTechnologyEnergyDemandKilowattHours,
                IndependentSystemFlows=candidateLedger is null?null:BuildSystemFlowMetrics(demand,result,null),
                ConditionalHeatingLedger=candidateLedger,ConditionalHeatingLedgerHold=candidateLedgerHold,Status=study is not null?"AUXILIARY_AGE_STUDY":receipt.CrossClassDiagnostic?"JOINT_TIMEBASE_CONDITIONAL":"CALCULATED_CONDITIONAL",Detail=receipt.Detail+(gasHp?" Same technology absorption; §8.5.4 expenditure interpretation and candidate rating/auxiliary age remain open.":hp?" Annex A emitter-envelope association, ventilation auxiliary, capacity and joint HP source authority remain open.":" Conventional reference candidate; unspecified attributes, auxiliary ownership and storage boundary remain open."),ElectricityHeating=l.GenerationFinalEnergyElectricityHeating.ToArray(),ElectricityDhw=l.GenerationFinalEnergyElectricityDhw.ToArray(),AuxiliaryHeating=l.AuxiliaryEnergyHeating.ToArray(),AuxiliaryDhw=l.AuxiliaryEnergyDhw.ToArray(),Heb=z.HeatingEnergyDemandKilowattHours.ToArray(),ConditionalServicePair=pair,CrossClassCells=z.ReferenceHeatPumpCrossClassCells,SourcePump=z.AuxiliaryEnergy?.HeatPumpAuxiliary.ToArray(),GeneratorRatingsKw=z.HeatingGeneration?.Months.Select(m=>m.NominalPowerPerSystemKilowatts).ToArray(),GeneratorEta100=z.HeatingGeneration?.Months.Select(m=>m.Eta100).ToArray(),GeneratorEta30=z.HeatingGeneration?.Months.Select(m=>m.Eta30).ToArray(),
                DistrictHeating=district?Enumerable.Range(0,12).Select(i=>z.FinalBalance!.HeatingComponentKilowattHours[i]).ToArray():null,
                DistrictDhw=district?Enumerable.Range(0,12).Select(i=>z.FinalBalance!.DhwComponentKilowattHours[i]).ToArray():null,
                FuelHeating=!hp&&!district?z.FinalBalance!.HeatingComponentKilowattHours.ToArray():null,
                FuelDhw=!hp&&!district?z.FinalBalance!.DhwComponentKilowattHours.ToArray():null,
                RequiredDhw=z.FinalBalance?.ServiceBalanceMonths?.Select(m=>m.RequiredDhw).ToArray(),RequiredHeating=z.RequiredHeatingGeneratorInletKilowattHours?.ToArray(),EnvironmentalHeating=l.HeatPumpEnvironmentalYieldHeating.ToArray(),EnvironmentalDhw=l.HeatPumpEnvironmentalYieldDhw.ToArray(),
                DistributionLengthM=z.DhwLosses?.DistributionLengthPerSystemMetres,RiserLengthM=z.DhwLosses?.RiserLengthPerSystemMetres,BranchLengthM=z.DhwLosses?.BranchLengthPerSystemMetres,ActualHeatingBufferLitres=z.HeatingStorage?.VolumeLitres,ActualStorageLitres=z.DhwLosses?.StorageVolumePerSystemLitres};
        }
        catch(InvalidOperationException ex) { return receipt with {Status=receipt.Status+"_HOLD",Detail=receipt.Detail+" | "+ex.Message}; }
        catch(ArgumentException ex) { return receipt with {Status=receipt.Status+"_HOLD",Detail=receipt.Detail+" | "+ex.Message}; }
    }

    private static EawProject RemoveRecoverableDhwGains(EawProject project)
    {
        var stripped = project.ExternalBalanceTransfers.ZoneTransfers
            .Select(x => x with
            {
                RecoverableDomesticHotWaterLosses = MonthlyValues<EnergyKWh>.Zero,
                SourceId = x.SourceId + "; H5050 allowable-HWB iteration excludes recoverable DHW gains"
            })
            .ToArray();
        return project with { ExternalBalanceTransfers = new ExternalBalanceTransfers(stripped) };
    }

    internal static ClimateResult ResolveClimate(EawCalculationRequest request, EawProject project, ClimateBasis basis, At2025ClimateDataRepository repository)
    {
        // Temporary Stage-H compatibility rule: an explicit bridge climate owns both H 5050 climate
        // branches. Reference/site scenario labels are retained for the six-state H 5050 topology,
        // but both are evaluated against the same EPW-derived monthly package. The final Stage-H
        // result is explicitly non-certifying, so no cadastral/site climate is invented.
        if (request.ClimateOverride is not null) return request.ClimateOverride;

        var surfaces = H5056RenewableSpecialRoutes.EnsureSouth45Surface(
            project.TransparentElements.Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
                .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
                .Concat(request.PhotovoltaicDefinitions.SelectMany(x => x.Surfaces)
                    .Select(x => new SurfaceOrientation(x.SurfaceId, x.AzimuthDegrees, x.TiltDegrees))),
            request.HeatingDhwDefinitions);
        var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
            basis,
            basis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
            basis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
            surfaces));
        return request.SiteDesignTemperature?.Apply(climate) ?? climate;
    }

    private static Func<H5050EnergyCarrier, H5050ConversionFactorProfile>? ResolveConversionFactorResolver(EawCalculationRequest request) =>
        request.ExternalMonthlyConversionFactors.Count > 0
            ? H5050MonthlyConversionFactorCatalog.CreateExternalResolver(request.ExternalMonthlyConversionFactors)
            : request.HeatingDhwDefinitions.Any(x => x.Preset == H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion)
                ? H5050MonthlyConversionFactorCatalog.Resolve
                : null;

    internal static TransmissionConductanceResult ScaleTransmission(TransmissionConductanceResult t, double factor)
    {
        factor = Math.Max(0.0, factor);
        var zones = t.Zones.Select(z => z with
        {
            BaseEnvelopeConductanceHeatingWattsPerKelvin = z.BaseEnvelopeConductanceHeatingWattsPerKelvin * factor,
            BaseEnvelopeConductanceCoolingWattsPerKelvin = z.BaseEnvelopeConductanceCoolingWattsPerKelvin * factor,
            ExplicitLinearBridgeConductanceWattsPerKelvin = z.ExplicitLinearBridgeConductanceWattsPerKelvin * factor,
            ExplicitPointBridgeConductanceWattsPerKelvin = z.ExplicitPointBridgeConductanceWattsPerKelvin * factor,
            AllocatedThermalBridgeConductanceHeatingWattsPerKelvin = z.AllocatedThermalBridgeConductanceHeatingWattsPerKelvin * factor,
            AllocatedThermalBridgeConductanceCoolingWattsPerKelvin = z.AllocatedThermalBridgeConductanceCoolingWattsPerKelvin * factor,
            TotalTransmissionConductanceHeatingWattsPerKelvin = z.TotalTransmissionConductanceHeatingWattsPerKelvin * factor,
            TotalTransmissionConductanceCoolingWattsPerKelvin = z.TotalTransmissionConductanceCoolingWattsPerKelvin * factor,
            ThermalBridgeAllocationMethod = z.ThermalBridgeAllocationMethod + $"; H5050 allowable scale={factor:G17}"
        }).ToArray();
        return t with
        {
            DirectExteriorConductanceHeatingWattsPerKelvin = t.DirectExteriorConductanceHeatingWattsPerKelvin * factor,
            DirectExteriorConductanceCoolingWattsPerKelvin = t.DirectExteriorConductanceCoolingWattsPerKelvin * factor,
            UnconditionedSpaceConductanceHeatingWattsPerKelvin = t.UnconditionedSpaceConductanceHeatingWattsPerKelvin * factor,
            UnconditionedSpaceConductanceCoolingWattsPerKelvin = t.UnconditionedSpaceConductanceCoolingWattsPerKelvin * factor,
            GroundConductanceHeatingWattsPerKelvin = t.GroundConductanceHeatingWattsPerKelvin * factor,
            GroundConductanceCoolingWattsPerKelvin = t.GroundConductanceCoolingWattsPerKelvin * factor,
            BaseEnvelopeConductanceHeatingWattsPerKelvin = t.BaseEnvelopeConductanceHeatingWattsPerKelvin * factor,
            BaseEnvelopeConductanceCoolingWattsPerKelvin = t.BaseEnvelopeConductanceCoolingWattsPerKelvin * factor,
            ExplicitLinearBridgeConductanceWattsPerKelvin = t.ExplicitLinearBridgeConductanceWattsPerKelvin * factor,
            ExplicitPointBridgeConductanceWattsPerKelvin = t.ExplicitPointBridgeConductanceWattsPerKelvin * factor,
            ThermalBridgeConductanceHeatingWattsPerKelvin = t.ThermalBridgeConductanceHeatingWattsPerKelvin * factor,
            ThermalBridgeConductanceCoolingWattsPerKelvin = t.ThermalBridgeConductanceCoolingWattsPerKelvin * factor,
            TotalTransmissionConductanceHeatingWattsPerKelvin = t.TotalTransmissionConductanceHeatingWattsPerKelvin * factor,
            TotalTransmissionConductanceCoolingWattsPerKelvin = t.TotalTransmissionConductanceCoolingWattsPerKelvin * factor,
            MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin = t.MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin * factor,
            MeanThermalTransmittanceCoolingWattsPerSquareMetreKelvin = t.MeanThermalTransmittanceCoolingWattsPerSquareMetreKelvin * factor,
            Zones = zones
        };
    }

    // Conditional NWG comparison convention. B8110 applies the heating half
    // once to the cooling-case lighting input. Height normalization belongs
    // only to the demand-only electricity comparison, never to room gains.
    private sealed record AllowableElectricity(
        IReadOnlyList<ZoneAnnualLightingEnergyInput> Gains, MonthlyValues<EnergyKWh> Lighting,
        double ElectricityScale, bool ScaleProfileElectricity)
    {
        internal static AllowableElectricity? Resolve(EawCalculationRequest request, EawProject project,
            IUsageProfileService profiles, IReadOnlyList<H5058CoolingDefinition> cooling)
        {
            if (request.NationalServices is null ||
                project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding ||
                request.LightingDefinitions.Count == 0 ||
                request.NativeAcceptedLuminaireCandidates.Any(c => c.Scenario is
                    H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))
                return null;

            var scale = request.RltDefinitions.Count == 0 && cooling.Count == 0 &&
                request.PreBalanceTransfers.RltAirChangeTransfers.Count == 0
                ? H5050ReferenceDemandConventions.AllowableBenchmarkHeightFactor(
                    project.Building.ConditionedGrossFloorAreaSquareMetres,
                    project.Building.ConditionedGrossVolumeCubicMetres) : 1.0;
            var inputs = new List<ZoneAnnualLightingEnergyInput>();
            var monthly = new double[12];
            foreach (var zone in project.UseZones)
            {
                var profile = zone.ResolveUsageProfile(profiles);
                if (!(profile.AnnualUsageDays > 0) || !double.IsFinite(profile.AnnualUsageDays))
                    throw new InvalidOperationException("Allowable lighting requires a usage calendar.");
                var density = OibRl6_2025Requirements.NonResidentialLightingRequirementFactor *
                    H5059LightingCatalog.BenchmarkBelEb(profile.Id);
                inputs.Add(new ZoneAnnualLightingEnergyInput(zone.Id, density, 1.0, "ZUL/H5059 benchmark"));
                for (int m = 0; m < 12; m++)
                    monthly[m] += density * zone.ConditionedGrossFloorAreaSquareMetres * scale *
                        profile.MonthlyUsageDays[m] / profile.AnnualUsageDays;
            }
            return new(inputs.AsReadOnly(), new MonthlyValues<EnergyKWh>(monthly), scale,
                request.ExternalSystemEnergy.HouseholdOrOperationalElectricity is null);
        }

        internal H5050ExternalSystemEnergy Apply(H5050ExternalSystemEnergy external)
        {
            var bsb = external.HouseholdOrOperationalElectricity;
            if (ScaleProfileElectricity && ElectricityScale != 1 && bsb is not null)
                bsb = new MonthlyValues<EnergyKWh>(bsb.ToArray().Select(v => v * ElectricityScale));
            var flows = external.CarrierResolvedFlows ?? Array.Empty<H5050MonthlyEnergyFlow>();
            // Preserve all other carriers and the factory's duplicate lighting guard.
            return external with { HouseholdOrOperationalElectricity = bsb,
                CarrierResolvedFlows = flows.Append(new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,
                    H5050EnergyCarrier.Electricity, Lighting, "ZUL/H5059 benchmark")).ToArray() };
        }
    }

    private static IReadOnlyList<ZoneAnnualLightingEnergyInput> BuildLightingInputs(EawCalculationRequest request, H5059LightingResult? lighting)
    {
        if (lighting is null || lighting.Zones.Count == 0) return request.PreBalanceTransfers.LightingInputs;
        var result = new List<ZoneAnnualLightingEnergyInput>();
        foreach (var zoneResult in lighting.Zones)
        {
            var defs = request.LightingDefinitions.Where(x => x.H5059.ZoneId == zoneResult.ZoneId).ToArray();
            var denominator = 0.0;
            for (var i = 0; i < Math.Min(defs.Length, zoneResult.Segments.Count); i++)
                denominator += zoneResult.Segments[i].WeightedBelEbContributionKilowattHoursPerSquareMetreYear / defs[i].B8110RoomLoadFactor;
            var mu = zoneResult.BelEbKilowattHoursPerSquareMetreYear <= 0.0 || denominator <= 0.0 ? 1.0 : zoneResult.BelEbKilowattHoursPerSquareMetreYear / denominator;
            result.Add(new ZoneAnnualLightingEnergyInput(zoneResult.ZoneId, zoneResult.BelEbKilowattHoursPerSquareMetreYear, mu,
                "ÖNORM H 5059-1:2025-10 via H 5050 scenario materializer"));
        }
        return result;
    }

    private static IReadOnlyList<H5050RequirementResult> BuildRequirements(
        EawCalculationRequest request, EawProject project, BuildingGeometryResult geometry, IReadOnlyList<H5050ScenarioInput> inputs,
        Func<H5050EnergyCarrier, H5050ConversionFactorProfile>? factorResolver)
    {
        var calculated = inputs.Select(x => new H5050ScenarioCalculator().Calculate(x, factorResolver)).ToDictionary(x => x.Scenario);
        var actual = calculated[H5050ScenarioKind.RealReferenceClimate];
        var fall2 = calculated[H5050ScenarioKind.ReferenceVentilationReferenceClimate];
        var allowable = calculated[H5050ScenarioKind.AllowableReferenceClimate];
        var actualBuildingDemand = inputs.First(x => x.Scenario == H5050ScenarioKind.RealReferenceClimate).BuildingDemandState
            ?? throw new InvalidOperationException("H 5050 Phase-2 requirement evaluation requires the REAL_RK foundational B 8110 state.");
        var fall2BuildingDemand = inputs.First(x => x.Scenario == H5050ScenarioKind.ReferenceVentilationReferenceClimate).BuildingDemandState
            ?? throw new InvalidOperationException("H 5050 Phase-2 requirement evaluation requires the REFVENT_RK foundational B 8110 state.");

        var rows = new List<H5050RequirementResult>();
        foreach (var measure in Enum.GetValues<OibBuildingMeasure>())
        foreach (var path in Enum.GetValues<OibCompliancePath>())
        {
            var hwbLimit = OibRl6_2025Requirements.AllowableReferenceHeatingDemandForBuilding(
                project.RegulatoryContext.BuildingCategory,
                measure,
                path,
                geometry.CharacteristicLengthMetres,
                project.Building.ConditionedGrossFloorAreaSquareMetres,
                project.Building.ConditionedGrossVolumeCubicMetres);
            var hwbFall2 = fall2BuildingDemand.H5050ReferenceHeatingDemandKilowattHoursPerSquareMetreYear;
            var coolingLimit = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                ? OibRl6_2025Requirements.AllowableExternalCoolingDemand(measure)
                : 0.0;
            var coolingOk = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding ||
                            (actualBuildingDemand.ExternalCoolingDemandKilowattHoursPerCubicMetreYear is { } kbStar &&
                             kbStar <= coolingLimit + 1e-9);
            var actualFinalForPath = path == OibCompliancePath.Path2CompensatedMaximumDemand
                ? actual.CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear
                : actual.FinalEnergyKilowattHoursPerSquareMetreYear;
            var allowableFinalForPath = path == OibCompliancePath.Path2CompensatedMaximumDemand
                ? allowable.CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear
                : allowable.FinalEnergyKilowattHoursPerSquareMetreYear;
            var actualPrimaryForPath = path == OibCompliancePath.Path2CompensatedMaximumDemand
                ? actual.CompensationOnlyPrimaryEnergyKilowattHoursPerSquareMetreYear
                : actual.PrimaryEnergyKilowattHoursPerSquareMetreYear;
            var allowablePrimaryForPath = path == OibCompliancePath.Path2CompensatedMaximumDemand
                ? allowable.CompensationOnlyPrimaryEnergyKilowattHoursPerSquareMetreYear
                : allowable.PrimaryEnergyKilowattHoursPerSquareMetreYear;
            var finalLimit = allowableFinalForPath;
            var primaryLimit = allowablePrimaryForPath;
            var hOk = hwbFall2 <= hwbLimit + 1e-9;
            var limitAvailable = allowable.ReferenceRequirementBoundary?.NormativeLimitAvailable == true && actual.IsComplete && allowable.IsComplete;
            var fOk = limitAvailable && actualFinalForPath <= finalLimit + 1e-9;
            var pOk = limitAvailable && actualPrimaryForPath <= primaryLimit + 1e-9;
            rows.Add(new H5050RequirementResult(
                measure,
                path,
                hwbLimit,
                coolingLimit,
                finalLimit,
                primaryLimit,
                hOk,
                coolingOk,
                fOk,
                pOk,
                limitAvailable && hOk && coolingOk && fOk && pOk,
                "AT2025 Phase 5.7: HWB compliance uses the foundational B 8110 Fall-2 state, not H 5056 HEB. Path 1 uses total lawful PV per Eq.(215)-(220); Path 2 uses only the compensation PV stream per Eq.(209)-(214), so Solargebot cannot improve the compensation proof. NWG computed HWBRef applies §7.2.7 3/(V/BGF); NWG allowable benchmark applies H 5050-2 §6.1 (V/BGF)/3.")
            { NormativeLimitAvailable = limitAvailable, ReferenceRequirementBoundary = allowable.ReferenceRequirementBoundary });
        }
        return rows;
    }

    // Shared §7.2.7 residential-analogue preparation. Only the thermal state is transformed;
    // the physical RLT equipment and process-air ownership remain on the installed project.
    internal static H5050ReferenceDemandView ResolveReferenceDemandView(EawProject effectiveProject,IUsageProfileService profiles)
    {
        var referenceDemandView = H5050ReferenceDemandConventions.CreateReferenceDemandView(effectiveProject);
        var referenceDemandProject = referenceDemandView.CalculationProject;
        if (referenceDemandView.IsNwgResidentialAnalogue)
        {
            // Eq.(9) defines a natural reference ventilation state, not the physical RLT plant.
            // Validate that state as such rather than requiring an invented installed air-flow
            // capacity after changing the building category. Physical equipment remains on
            // effectiveProject and is used by CalculateState for the independent service ledger.
            var referenceAch = profiles.Resolve(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(effectiveProject)).HygienicAirChangePerHour;
            referenceDemandProject=H505xPhysicalInputBinding.NaturalVentilationProject(referenceDemandProject,false,referenceAch);
            referenceDemandView = referenceDemandView with { CalculationProject = referenceDemandProject };
        }
        return referenceDemandView;
    }

    internal static T Require<T>(dynamic calculation, string stage) where T : class
    {
        object? rawResult = calculation.Result;
        var result = rawResult as T;
        var diagnostics = ((IEnumerable<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>)calculation.Diagnostics).ToArray();
        if (result is not null && diagnostics.All(x => x.Severity != IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
            return result;
        var messages = string.Join(" | ", diagnostics.Select(x => x.Code + ":" + x.Message));
        throw new InvalidOperationException($"H 5050 scenario {stage} failed: {messages}");
    }

    private static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var v = new double[12];
        foreach (var x in vectors) for (var i = 0; i < 12; i++) v[i] += x[i];
        return new MonthlyValues<EnergyKWh>(v);
    }
}

/// <summary>Source-open RLT handoff in the actual failing H5050 scenario, not the selected climate.
/// Allows only the existing non-certifying comparative route; never statutory admission.</summary>
internal sealed class H5050AirServiceHandoffException(string message,H5050ScenarioKind scenario)
    :H5050ServiceHoldException(message,scenario) { }

internal class H5050ServiceHoldException(string message,H5050ScenarioKind scenario):InvalidOperationException(message)
{
    public H5050ScenarioKind Scenario {get;}=scenario;
}

internal sealed class H5050ServiceCapacityHoldException(string message, H5050ScenarioKind scenario)
    : H5050ServiceHoldException(message, scenario);
