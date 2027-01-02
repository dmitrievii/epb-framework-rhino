using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Annual RK requirement boundary. Null energy means no independent limit is
/// available; a comparative value never grants statutory compliance.</summary>
public sealed record H5050ProductionRequirementBinding(OibBuildingMeasure Measure,OibCompliancePath Path,
    double AllowableHwb,double? AllowableEeb,double? AllowablePeb,bool NormativeLimitAvailable,string Authority)
{
    public H5050ScenarioKind Basis=>H5050ScenarioKind.AllowableReferenceClimate;
    public bool FgeeApplicable=>false;
    // Explicit engineering values do not fill an absent official requirement.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? EngineeringAllowableEeb {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? EngineeringAllowablePeb {get;init;}
}
public sealed record MonthlyServiceConvergence(H5050ScenarioKind Scenario,int Passes,
    double RecoveryResidualKwh,double ServiceResidualKwh,int CarrierRows,
    IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CoupledPlant.Inlets Inlets,
    IReadOnlyList<double> ServiceRecovery,IReadOnlyList<double> CalculatedRecovery,
    IReadOnlyList<double> BuildingRecovery,bool ExcludedByReferenceView);

/// <summary>Live national result from the same Calculate call. No comparative
/// receipt or saved document can create a missing national energy state.</summary>
public sealed record H5050NationalAssessment(H5050SixStateProductionReceipt Receipt,string Stage,
    string? Failure,IReadOnlyList<string> Errors,bool? SourceSurfaceClosed)
{
    public IVANCALC.Eaw.Normative.At2025.H5056_1.H5056DhwPreBalanceResult? WaterPreBalance {get;internal init;}
    public IReadOnlyList<MonthlyServiceConvergence> ConvergedServices {get;internal init;}
        =Array.Empty<MonthlyServiceConvergence>();
}

/// <summary>Unified independent-state view. Never fills missing energy or promotes a candidate.</summary>
public sealed record H5050SixStateProductionReceipt(string Route,IReadOnlyList<H5050SixStateProductionReceipt.State> States)
{
    // Runtime evidence only. Historical receipts cannot certify a new execution.
    [System.Text.Json.Serialization.JsonIgnore]
    public MonthlyServiceGraph? InstalledServiceGraph {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5050NationalAssessment? NationalAssessment {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CoupledPlant.Inlets> ConnectedInlets {get;internal init;}
        =Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CoupledPlant.Inlets>();
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<H5050ScenarioKind,double>? LocalCarrierResiduals {get;internal init;}
    public sealed record State(H5050ScenarioKind Scenario,string Status,string? PlantAuthority,H5050ScenarioResult? PublishedEnergy,IReadOnlyList<double>? HebOnly,H5050ScenarioResult? EquipmentOnly,H5050ScenarioResult? ApReporting,H5050ScenarioResult? PhysicalCandidate,IReadOnlyList<string> Holds)
    {
        public bool SourceClosed=>MonthlyResultAdmitted&&PublishedEnergy?.IsComplete==true;
        // Admission to ordinary MONTHLY result publication is not statutory certification.
        public bool MonthlyResultAdmitted=>PublishedEnergy is not null&&PublishedEnergy.Scenario==Scenario&&Enum.IsDefined(Scenario);
        public string MethodologyAdmission=>!MonthlyResultAdmitted?"NOT_PUBLISHED":
            !SourceClosed&&PublishedReferenceHeatPumpSizing is not null&&PublishedCoolingCoverage is {InPeriodShortfallKilowattHours:>1e-8}?"EQUIPMENT_ENERGY_WITH_SHORTFALL":
            !SourceClosed&&PublishedReferenceHeatPumpSizing is {UsesCapacityExtension:true}?
                (Scenario is H5050ScenarioKind.AllowableSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate?
                    "ENGINEERING_SITE_SIZING_EXTENSION":"ENGINEERING_REFERENCE_SIZING_EXTENSION"):
            Holds.Any(x=>x.StartsWith("REF16C_HF1_VVS_CAPACITY_LIMIT:",StringComparison.Ordinal))?"ENGINEERING_VVS_CAPACITY_LIMITED":Status switch
        {
            "AP_VALIDATED_METHOD_ACCOUNTING"=>"HISTORICALLY_VALIDATED_ACCOUNTING",
            "SITE_REFERENCE_CAPACITY_SIZED"=>"ENGINEERING_SITE_SIZING_EXTENSION",
            "RLT_ENERGY_WITH_UNMET_COOLING"=>"EQUIPMENT_ENERGY_WITH_SHORTFALL",
            "DECLARED_PHYSICAL_ENERGY"=>"DECLARED_PHYSICAL_ENGINEERING",
            _=>SourceClosed?"SOURCE_CLOSED":"COMPARATIVE_METHOD_RESULT"
        };
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050MaximumReferenceDiagnostic.SiteRatingRecovery? PublishedSiteRating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedReferenceEquipment.ReferenceHeatPumpSizingEvidence? PublishedReferenceHeatPumpSizing {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingAllocationReceipt? PublishedCoolingShortfall {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingCoverageReceipt? PublishedCoolingCoverage {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050ScenarioResult? OverCapacityAccountingCandidate { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MixedCapacityDiagnostic? MixedCapacity { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public ZulSiteCapacityAuthorityDiagnostic? ZulSiteCapacityAuthority { get; init; }
    }
    public sealed record MixedCapacityDiagnostic(double DeclaredRatingKw,int OverCapacityIntervals,double MaximumLoadFactor,string? ClimateSourceId);
    /// <summary>Site capacity failure is not HEB or an alternative rating. No AP target is a runtime input.</summary>
    public sealed record ZulSiteCapacityAuthorityDiagnostic(double FixedRkRatingKw,double? LocalSiteDesignCandidateKw,
        int? ObservedOverCapacityIntervals,double? MaximumObservedLoadFactor,string EvidenceScope,
        string RatingAuthority,string? FirstFailure);
    /// <summary>Ordinary engineering Actual view. AP compatibility is selected only
    /// when the explicit AP reporting owner produced a ledger. Physical candidates
    /// are never silently substituted, and IsComplete/admission remains unchanged.</summary>
    public enum ActualAuthority { Published, ApReporting, EquipmentOnly }
    public sealed record ActualEngineeringResult(H5050ScenarioKind Scenario,ActualAuthority Authority,H5050ScenarioResult Energy);
    public IReadOnlyList<ActualEngineeringResult> GetEngineeringActual()
    {
        var results=new List<ActualEngineeringResult>(2);
        foreach(var state in States.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate))
        {
            if(state.PublishedEnergy is {} published)results.Add(new(state.Scenario,state.PublishedCoolingShortfall is null&&state.PublishedCoolingCoverage is not {InPeriodShortfallKilowattHours:>1e-8}?ActualAuthority.Published:ActualAuthority.EquipmentOnly,published));
            else if(state.ApReporting is {} ap)results.Add(new(state.Scenario,ActualAuthority.ApReporting,ap));
            else if(state.EquipmentOnly is {} equipment)results.Add(new(state.Scenario,ActualAuthority.EquipmentOnly,equipment));
        }
        return results.AsReadOnly();
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ProductionRequirementBinding? RkRequirement {get;init;}
    // Count alone is insufficient: duplicate/missing state keys must never appear
    // as a complete six-state assessment, even if each contains an energy ledger.
    private bool ExactScenarioRoster=>States.Count==6&&
        States.Select(x=>x.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>());
    public sealed record ClosureFinding(H5050ScenarioKind? Scenario,string Code,string Authority,string Detail,bool BlocksSourceClosure);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ClosureFinding>? CommonClosureFindings {get;init;}
    public bool AllSixPublished=>ExactScenarioRoster&&States.All(x=>x.MonthlyResultAdmitted);
    public bool AllSixSourceClosed=>ExactScenarioRoster&&States.All(x=>x.SourceClosed)&&
        (CommonClosureFindings is null||CommonClosureFindings.All(x=>!x.BlocksSourceClosure));
    // Independent of statutory certification. Null for routes which have not
    // supplied the underlying physical receipts. Do not change their wire format.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? EngineeringCalculationVerified => CommonClosureFindings is null ? null : VerifyEngineering();

    private bool VerifyEngineering()
    {
        if(!AllSixPublished || CommonClosureFindings is not {} findings ||
           RkRequirement?.EngineeringAllowableEeb is not double annual || !double.IsFinite(annual) || annual<0)
            return false;
        static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-10*Math.Abs(b);
        bool Proof(H5050ScenarioKind kind,string code)=>findings.Any(f=>f.Scenario==kind&&f.Code==code&&!f.BlocksSourceClosure);
        foreach(var state in States)
        {
            var kind=state.Scenario;
            var e=state.PublishedEnergy!;
            var area=e.GrossFloorAreaSquareMetres;
            var coverage=state.PublishedCoolingCoverage;
            if(!double.IsFinite(area)||area<=0||coverage is null||coverage.Months.Count!=12||
               e.Ledger.Flows.Count==0||e.Ledger.Flows.Any(f=>f.IsExport||
                  f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))||
               !Near(e.FinalEnergyDemand.AnnualSum/area,e.FinalEnergyKilowattHoursPerSquareMetreYear))
                return false;
            for(int m=0;m<12;m++)
            {
                var c=coverage.Months[m];
                if(c.Month!=m+1||!Near(c.CorrectedDemand+c.ExcessRlt,c.RltRoom+c.StaticUseful+c.Unallocated)||
                   !Near(c.Unallocated,c.InPeriodShortfall+c.OutsidePeriodDemand)||
                   !Near(e.FinalEnergyDemand[m],e.Ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m]))||
                   !Near(e.FinalEnergyDemand[m],e.HeatingEnergyDemand[m]+e.CoolingEnergyDemand[m]+e.LightingEnergyDemand[m]+e.HouseholdOrOperationalElectricity[m]))
                    return false;
            }
            if(kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)
            {
                if(!state.SourceClosed||!Proof(kind,"REFERENCE_FAN_COMPONENT")||coverage.InPeriodShortfallKilowattHours>1e-8)
                    return false;
                continue;
            }
            if(state.PublishedReferenceHeatPumpSizing is not {} hp ||
               hp.Months.Count!=12 || !hp.Months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)) ||
               hp.Months.Any(x=>!double.IsFinite(x.JointMinimumKw)||!double.IsFinite(x.HeatingDutyMinimumKw)||
                   x.JointMinimumKw<0||x.HeatingDutyMinimumKw<0) ||
               !Near(hp.MinimumRequiredKw,hp.Months.Max(x=>x.RequiredMinimumKw))||
               !(hp.DesignCandidateKw>0&&hp.ExecutedNominalKw>hp.MinimumRequiredKw&&hp.ExecutedNominalKw<=400)||
               !Near(hp.ExecutedNominalKw,Math.Max(hp.DesignCandidateKw,hp.MinimumRequiredKw*(1+1e-8)+1e-9))||
               !Proof(kind,"HP_CAPACITY_CALCULATION")||!Proof(kind,"HP_AUXILIARY_AND_STORAGE")||
               !Proof(kind,"REFERENCE_AIR_EQUATIONS")||!Proof(kind,"REFERENCE_COOLING_EQUIPMENT")||
               !Proof(kind,"REFERENCE_SERVICES_CALCULATED")||
               !e.SystemFlowMetrics.TryGetValue("SYS.COOLING.UNALLOCATED_IN_PERIOD",out var unmet)||
               !Enumerable.Range(0,12).All(m=>Near(unmet[m],coverage.Months[m].InPeriodShortfall)))
                return false;
            if(kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
            {
                if(e.ReferenceRequirementBoundary is not {IndependentPlant:{} plant,IndependentConventionalPlant:{},CalculatedServiceAllowanceKwh:double allowance}||
                   plant.CombinedRatingKw is not double rating||!Near(rating,hp.ExecutedNominalKw)||
                   !e.SystemFlowMetrics.TryGetValue("SYS.DHW.GENERATOR_FINAL",out var drive)||
                   !e.SystemFlowMetrics.TryGetValue("SYS.DHW.AUXILIARY",out var auxiliary)||
                   !Near(allowance,drive.AnnualSum+auxiliary.AnnualSum))return false;
            }
        }
        var rk=H5050ScenarioKind.AllowableReferenceClimate;
        if(!Proof(rk,"ANNUAL_EQ84_VERIFIED"))return false;
        // Only scoped limits with matching underlying evidence can coexist
        // with an engineering result. Unknown findings fail closed.
        foreach(var f in findings.Where(x=>x.BlocksSourceClosure))
        {
            if(f.Scenario is not {} kind)return false;
            var state=States.SingleOrDefault(x=>x.Scenario==kind);
            if(state is null || kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)return false;
            bool separate=f.Code switch
            {
                "HP_RATING_AUTHORITY"=>state.PublishedReferenceHeatPumpSizing is {UsesCapacityExtension:true},
                "COOLING_IN_PERIOD_SHORTFALL"=>state.PublishedCoolingCoverage is {InPeriodShortfallKilowattHours:>1e-8},
                "REFERENCE_REQUIREMENT_BOUNDARY"=>state.PublishedEnergy?.ReferenceRequirementBoundary is {NormativeLimitAvailable:false},
                "ANNUAL_REQUIREMENT_AUTHORITY"=>kind==rk&&RkRequirement?.NormativeLimitAvailable==false,
                _=>false
            };
            if(!separate)return false;
        }
        return true;
    }

    // The existing receipt is the common publication authority for installed plant
    // topologies. No new calculation route and no synthesis of missing states.
    internal static H5050SixStateProductionReceipt FromComparativeStates(
        string route,IReadOnlyDictionary<H5050ScenarioKind,H5050ScenarioResult> energies,
        Func<H5050ScenarioKind,H5050ScenarioResult?,string?> authority,
        Func<H5050ScenarioKind,H5050ScenarioResult?,string> note,string identityError)
    {
        foreach(var pair in energies)
            if(!Enum.IsDefined(pair.Key)||pair.Value is null||pair.Value.Scenario!=pair.Key||pair.Value.IsComplete)
                throw new InvalidOperationException(identityError);
        var states=Enum.GetValues<H5050ScenarioKind>().Select(kind=>{
            energies.TryGetValue(kind,out var e);
            return new State(kind,e is null?"HOLD":"COMPARATIVE_ENERGY",authority(kind,e),e,
                null,null,null,null,Array.AsReadOnly(new[]{note(kind,e)}));
        }).ToArray();
        return new(route,Array.AsReadOnly(states));
    }

    internal static H5050ProductionRequirementBinding ComparativeRkRequirement(
        EawCalculationRequest request,double targetHwb,H5050ScenarioResult? energy,string authority)
    {
        if(energy is not null&&(energy.Scenario!=H5050ScenarioKind.AllowableReferenceClimate||energy.IsComplete))
            throw new InvalidOperationException("Comparative RK requirement must consume its own nonstatutory allowable state.");
        return new(request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation
            ? OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding,
            OibCompliancePath.Path1DesignReferenceDemand,targetHwb,
            energy?.FinalEnergyKilowattHoursPerSquareMetreYear,energy?.PrimaryEnergyKilowattHoursPerSquareMetreYear,
            false,authority);
    }

    internal static H5050SixStateProductionReceipt From(EawOrchestrationResult run)
    {
        if(run.CommonMonthlyActualPair is {} commonPair)
        {
            if(commonPair.Count!=2||commonPair.Any(e=>e.IsComplete)||
                !commonPair.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})||
                (run.H5050FinalEnergy is {} finalResult&&finalResult.ExecutionProfileId!=H5050CommonMonthlyPublication.ProfileId))
                throw new InvalidOperationException("Invalid common monthly Actual candidate pair or competing final posting.");
            var referencePair=run.CommonMonthlyReferencePair??Array.Empty<H5050ScenarioResult>();
            if(referencePair.Any(e=>e.IsComplete||e.Scenario is not (H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate))||
                referencePair.Select(e=>e.Scenario).Distinct().Count()!=referencePair.Count)
                throw new InvalidOperationException("Invalid common reference-ventilation candidate identity or premature admission.");
            var mixed=run.CommonMonthlyMixedReferenceBenchmark;
            var independentRef=new[]{mixed?.IndependentReference?.Reference.Energy,mixed?.IndependentReference?.Site.Energy}.OfType<H5050ScenarioResult>().ToArray();
            if(independentRef.Any(e=>e.IsComplete||e.Scenario is not (H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate))||
                independentRef.Select(e=>e.Scenario).Distinct().Count()!=independentRef.Length)
                throw new InvalidOperationException("Invalid independent real-envelope Ref candidate.");
            var allowablePair=new[]{mixed?.ReferenceAllowable?.Energy,mixed?.SiteAllowable?.Energy}.OfType<H5050ScenarioResult>().ToArray();
            if(allowablePair.Any(e=>e.IsComplete||e.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))||
                allowablePair.Select(e=>e.Scenario).Distinct().Count()!=allowablePair.Length)
                throw new InvalidOperationException("Invalid independent allowable comparison state identity or premature admission.");
            var posted=run.H5050FinalEnergy;
            var postedActual=posted is null?commonPair:run.CommonMonthlyPublishedActualPair??
                throw new InvalidOperationException("Missing independently assessed Actual source owners.");
            if(postedActual.Count!=2||!postedActual.Select(e=>e.Scenario).ToHashSet().SetEquals(commonPair.Select(e=>e.Scenario))||
                postedActual.Any(e=>!ReferenceEquals(e.Ledger,commonPair.Single(x=>x.Scenario==e.Scenario).Ledger)))
                throw new InvalidOperationException("Actual publication does not belong to exact physical source owners.");
            var expected=postedActual.Concat(independentRef).Concat(allowablePair).ToArray();
            if(posted is not null&&(posted.SourceSurfaceClosed||posted.H5050_2NumericallyAccepted||
                posted.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant)||expected.Length!=6||
                posted.Scenarios.Count!=6||posted.Scenarios.Any(e=>!expected.Any(x=>ReferenceEquals(x,e))||
                    e.IsComplete&&!postedActual.Any(x=>ReferenceEquals(x,e)))||
                !posted.Scenarios.Select(e=>e.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>())))
                throw new InvalidOperationException("Common monthly posting differs from independent owning energy ledgers or claims premature admission.");
            var commonStates=Enum.GetValues<H5050ScenarioKind>().Select(kind=>{
                var actual=commonPair.SingleOrDefault(e=>e.Scenario==kind);
                var reference=independentRef.SingleOrDefault(e=>e.Scenario==kind)??referencePair.SingleOrDefault(e=>e.Scenario==kind);
                var allowable=allowablePair.SingleOrDefault(e=>e.Scenario==kind);
                var thermal=run.CommonMonthlyReferenceThermal?.ContainsKey(kind)==true;
                var publishedEnergy=posted?.Scenarios.Single(e=>e.Scenario==kind);
                return new State(kind,publishedEnergy is not null?(publishedEnergy.IsComplete?"SOURCE_CLOSED":"COMPARATIVE_ENERGY"):actual is not null?"EQUIPMENT_ONLY":reference is not null||allowable is not null?"PHYSICAL_CANDIDATE":thermal?"REFERENCE_THERMAL_BASELINE":"HOLD",
                    actual is not null?run.Request.CommonMonthlyHeatingSource?.GeneratorId:reference is not null?(independentRef.Contains(reference)?"Independent gas RH and A/W TW / real LT and Ref LV":"Installed common equipment / reference-ventilation replay"):
                        allowable is not null?"Independent mixed gas RH and A/W TW benchmark / allowable air comparator":null,
                    publishedEnergy,null,publishedEnergy is null?actual:null,null,publishedEnergy is null?reference??allowable:null,Array.AsReadOnly(new[]{publishedEnergy?.CompletenessNote??(actual is not null?actual.CompletenessNote:
                        reference is not null?reference.CompletenessNote:allowable is not null?allowable.CompletenessNote:
                        thermal?"Independent reference building-demand baseline calculated; physical service settlement not admitted.":
                        "Independent reference building and equipment calculation incomplete.")}));
            }).ToArray();
            // Publish the exact per-state useful-demand coverage, including
            // outside-period demand. Never substitute a different climate's
            // coverage or infer cooling delivery from the carrier ledger.
            var coverage=run.CommonMonthlyActualCoolingCoverage?.ToDictionary(kv=>kv.Key,kv=>kv.Value)
                ??new Dictionary<H5050ScenarioKind,IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingCoverageReceipt>();
            foreach(var airState in new[]{mixed?.ReferenceAllowable,mixed?.SiteAllowable,mixed?.IndependentReference?.Reference,mixed?.IndependentReference?.Site})
                if(airState is not null)coverage.Add(airState.Energy.Scenario,airState.Cooling.Coverage);
            commonStates=commonStates.Select(state=>coverage.TryGetValue(state.Scenario,out var allocation)&&
                state.PublishedEnergy is not null?state with{PublishedCoolingCoverage=allocation}:state).ToArray();
            // Keep the actual independent nominal sizing receipt beside the
            // cooling coverage, including cases with both conditions. This
            // restores the historical engineering classification without
            // claiming source closure or changing a monthly carrier ledger.
            var hpSizing=new Dictionary<H5050ScenarioKind,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedReferenceEquipment.ReferenceHeatPumpSizingEvidence>();
            foreach(var pair in new[]{
                (Air:mixed?.ReferenceAllowable,Hp:mixed?.ReferenceHeatPump),
                (Air:mixed?.SiteAllowable,Hp:mixed?.SiteHeatPump),
                (Air:mixed?.IndependentReference?.Reference,Hp:mixed?.IndependentReference?.ReferenceHp),
                (Air:mixed?.IndependentReference?.Site,Hp:mixed?.IndependentReference?.SiteHp)})
                if(pair.Air is not null&&pair.Hp?.Energy.SizingEvidence is {} sizing)
                    hpSizing.Add(pair.Air.Energy.Scenario,sizing);
            commonStates=commonStates.Select(state=>state.PublishedEnergy is not null&&hpSizing.TryGetValue(state.Scenario,out var proof)?
                state with{PublishedReferenceHeatPumpSizing=proof}:state).ToArray();
            var findings=run.CommonMonthlyClosureFindings;
            if(findings is not null)
                commonStates=commonStates.Select(state=>state with{Holds=Array.AsReadOnly(state.Holds.Concat(findings
                    .Where(f=>f.BlocksSourceClosure&&(f.Scenario is null||f.Scenario==state.Scenario))
                    .Select(f=>f.Code+" ["+f.Authority+"]: "+f.Detail)).Distinct(StringComparer.Ordinal).ToArray())}).ToArray();
            var result=new H5050SixStateProductionReceipt("NativeCommonMonthly",Array.AsReadOnly(commonStates))
                {CommonClosureFindings=findings};
            if(posted is not null&&mixed?.AnnualReferenceRequirement is {} annual)
            {
                var measure=run.Request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
                result=result with{RkRequirement=new(measure,OibCompliancePath.Path1DesignReferenceDemand,
                    mixed.ConventionalHeating.Iteration.TargetAnnualHeatingDemand,null,null,false,annual.Source)
                    {EngineeringAllowableEeb=annual.AnnualAllowableEeb}};
            }
            return result;
        }
        if(run.IndependentMonthlyPlantSettlement is {} groups)return H5056IndependentMonthlyPlantGroups.Report(new[]{groups});
        if(run.OrdinaryDistrictStates is {Count:4} district && run.H5050FinalEnergy is {} final)
        {
            var energies=final.Scenarios.ToDictionary(s=>s.Scenario);
            var districtStates=Enum.GetValues<H5050ScenarioKind>().Select(kind=>{
                energies.TryGetValue(kind,out var e);
                var authority=district.SingleOrDefault(x=>x.Scenario==kind)?.Settlement.GeneratorId;
                if(authority is null&&e is not null&&run.OrdinaryDistrictAllowable is {FullReferenceEnergyAvailable:true})authority="ZUL/GEN; independent shared district reference design";
                return new State(kind,e is null?"HOLD":"COMPARATIVE_ENERGY",authority,e,null,null,null,null,
                    Array.AsReadOnly(new[]{e?.CompletenessNote??"Independent district-heating Zul plant and service settlement not qualified."}));
            }).ToArray();
            return new H5050SixStateProductionReceipt("OrdinarySharedDistrict",Array.AsReadOnly(districtStates));
        }
        var published=(run.H5050FinalEnergy?.Scenarios??Array.Empty<H5050ScenarioResult>()).ToDictionary(x=>x.Scenario);
        var catalog=run.InstalledCatalogExecution; var air=run.ApEquivalentH5050Settlement; var t59=run.InstalledT59ApCompatibility;
        var route=t59 is not null?"T59":air is not null?"AirServices":catalog is not null?"InstalledCatalog":run.InstalledPhysicalSixStateExecution is not null?"InstalledPhysical":"Native";
        var catalogStates=catalog?.EnumerateStates().ToDictionary(x=>x.Kind,x=>x.Result);
        var states=new List<State>();
        foreach(var kind in Enum.GetValues<H5050ScenarioKind>())
        {
            var rk=kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.AllowableReferenceClimate;
            var basis=rk?ClimateBasis.Reference:ClimateBasis.Site;
            var actual=kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;
            var allowable=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
            published.TryGetValue(kind,out var energy);
            string? authority=null; IReadOnlyList<double>? heb=null; H5050ScenarioResult? equipment=null,ap=null,candidate=null,accounting=null; MixedCapacityDiagnostic? mixedCapacity=null; ZulSiteCapacityAuthorityDiagnostic? siteCapacity=null; var holds=new List<string>(); IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingAllocationReceipt? shortfall=null;
            if(catalog is not null)
            {
                if(catalogStates!.TryGetValue(kind,out var c)) {authority=c.MethodSourceId+"; "+c.CalculationRoute;if(c.ComparativeH5050 is null)heb=c.MonthlyHebKilowattHours;}
                if(energy is not null && allowable && rk && catalog.ReferenceRun?.ReferenceComparison is {} mixedRk &&
                    H5050CatalogComparisonEnergy.ValidatedMixedRkScope(mixedRk))
                {
                    var mixed=mixedRk.MixedServiceComparison!;
                    var overload=mixed.ClimateIntervals.Cells.Where(x=>x.OverCapacity).ToArray();
                    mixedCapacity=new(mixed.DhwBenchmark.CombinedPowerKw,overload.Length,overload.Max(x=>x.FC),mixedRk.ComparisonClimateSourceId);
                    holds.Add(FormattableString.Invariant($"Published historical accounting; required runtime exceeds rated interval (max FC={mixedCapacity.MaximumLoadFactor:R}); no physical capacity or statutory claim."));
                }
                if(energy is null)
                {
                    if(allowable&&!rk&&catalog.AllowableSiteCapacityHold is {} cap)
                    {
                        holds.Add(cap);
                        if(catalog.AllowableSiteThermalHold is not {} thermal)
                            throw new InvalidOperationException("REF12H41 missing independent site capacity evidence");
                        siteCapacity=new(thermal.FrozenReferenceRatingKw,thermal.LocalDesignCandidateKw,null,null,
                            "First failed physical temperature interval; not a full overload census",
                            "Fixed independent Zul RK rating; separate Zul SK rating authority not established",cap);
                    }
                    var mixedReceipt=rk?catalog.ReferenceRun?.ReferenceComparison:catalog.BlockedMixedSiteReceipt;
                    if(allowable&&mixedReceipt?.MixedServiceComparison is {} mixed)
                    {
                        var overload=mixed.ClimateIntervals.Cells.Where(x=>x.OverCapacity).ToArray();
                        if(overload.Length>0)
                        {
                            mixedCapacity=new(mixed.DhwBenchmark.CombinedPowerKw,overload.Length,overload.Max(x=>x.FC),mixedReceipt.ComparisonClimateSourceId);
                            if(rk)holds.Add(FormattableString.Invariant($"Independent RK mixed reference plant exceeds declared capacity in {overload.Length} intervals (max FC={overload.Max(x=>x.FC):R}); carrier settlement held."));
                            else siteCapacity=new(mixedCapacity.DeclaredRatingKw,null,mixedCapacity.OverCapacityIntervals,mixedCapacity.MaximumLoadFactor,
                                "Full existing mixed-service climate interval census",
                                "Fixed independent Zul RK mixed HP rating; separate Zul SK rating authority not established",null);
                        }
                    }
                    if(allowable&&rk && catalog.MixedRkAccountingCandidate is {} nonphysical)
                    {
                        accounting=nonphysical;
                        holds.Add(nonphysical.CompletenessNote);
                    }
                    if(!actual&&!allowable)
                    {
                        var branch=new[]{catalog,catalog.OtherClimate,catalog.OtherActualOnly}.OfType<H5056InstalledCatalogMigration.Execution>().FirstOrDefault(x=>x.Actual.ClimateBasis==basis);
                        if(branch?.ReferenceVentilationHold is {} rh)holds.Add(rh);
                    }
                    if(actual&&catalog.OtherActualHold is {} ah)holds.Add(ah);
                    holds.AddRange(run.Diagnostics.Where(d=>d.Code=="REF12H10_MIXED_ZUL_SK_HOLD"&&allowable&&!rk).Select(d=>d.Message));
                }
            }
            if(air?.States.SingleOrDefault(x=>x.Scenario==kind) is {} a)
            {
                authority=a.IndependentPlantSource;equipment=a.SettledEquipmentIndicators;holds.AddRange(a.Blockers);if(a.IndicatorHold is {} ih)holds.Add(ih);
                holds.AddRange(a.Assumptions.Where(x=>x.StartsWith("REF16C_HF1_VVS_CAPACITY_LIMIT:",StringComparison.Ordinal)));
                if(allowable && energy is null && air.NwgUnifiedAllowable is {} unavailable)
                    holds.AddRange(unavailable.Holds);
                if(energy is not null && equipment is not null)
                {
                    if(!ReferenceEquals(energy,H5050ApEquivalentServiceSettlement.CoveredEquipmentEnergy(a)))throw new InvalidOperationException("Six-state RLT equipment publication does not match owning ledger.");
                    shortfall=a.CoolingAllocation; equipment=null;
                }
                else if(energy is not null&&(a.ComparativeLedgerIndicators is null||!a.ComparativeLedgerIndicators.FinalEnergyDemand.ToArray().SequenceEqual(energy.FinalEnergyDemand.ToArray())))throw new InvalidOperationException("Six-state air publication does not match owning ledger.");
            }
            if(t59 is not null)
            {
                bool declaredPhysical=run.H5050FinalEnergy?.ExecutionProfileId==H5050T59MonthlyCarrierSettlement.ProductionProfileId;
                if(!declaredPhysical)energy=null; // legacy national ledger is not independent physical T59
                if(actual){authority=t59.SourceId;ap=t59.ApReportedAccounting?.SingleOrDefault(x=>x.Scenario==kind);candidate=t59.ActualPhysicalGeneration?.SingleOrDefault(x=>x.Basis==basis)?.MonthlyCarrierSettlement?.CandidateIndicators;holds.Add(t59.CarrierHold);}
                else
                {
                    var p=t59.ReferenceComponents?.SingleOrDefault(x=>x.Plant.StateAuthority==(allowable?"Zul":"Ref"));var cl=p?.Climates.SingleOrDefault(x=>x.Basis==basis);authority=p?.Plant.SourceId;candidate=cl?.MonthlyCarrierSettlement?.CandidateIndicators;
                    if(cl?.Heating is not null)holds.Add("Independent heating and DHW component receipt present; complete carrier settlement not admitted.");
                    holds.Add(allowable?t59.AllowableHold:t59.ReferenceHold);
                }
                if(declaredPhysical)
                {
                    if(energy is null||candidate is null||!ReferenceEquals(energy,candidate)||energy.IsComplete)
                        throw new InvalidOperationException("T59 physical publication must match the owning declared ledger.");
                    authority=actual?t59.ActualPhysicalGeneration!.Single(x=>x.Basis==basis).MonthlyCarrierSettlement!.Source:
                        t59.ReferenceComponents!.Single(x=>x.Plant.StateAuthority==(allowable?"Zul":"Ref")).Climates.Single(x=>x.Basis==basis).MonthlyCarrierSettlement!.Source;
                    candidate=null;
                    holds.Clear();
                    holds.Add("Declared monthly physical ledger published; statutory thermal, reference-plant and carrier-factor authority remains open.");
                }
            }
            if(energy is not null&&(equipment is not null||energy.Scenario!=kind))throw new InvalidOperationException("Six-state competing ledger owners.");
            if(accounting is not null && (energy is not null || kind!=H5050ScenarioKind.AllowableReferenceClimate || accounting.Scenario!=kind || accounting.IsComplete || mixedCapacity is null || heb is null || !accounting.HeatingEnergyDemand.ToArray().SequenceEqual(heb)))
                throw new InvalidOperationException("REF12H40 accounting candidate publication leak or missing overload evidence.");
            if(siteCapacity is not null && (kind!=H5050ScenarioKind.AllowableSiteClimate || energy is not null ||
                !double.IsFinite(siteCapacity.FixedRkRatingKw) || siteCapacity.FixedRkRatingKw<=0 ||
                (siteCapacity.LocalSiteDesignCandidateKw is double local && (!double.IsFinite(local)||local<=0))))
                throw new InvalidOperationException("REF12H41 invalid capacity authority or publication leak");
            foreach(var value in new[]{equipment,ap,candidate}.OfType<H5050ScenarioResult>())if(value.Scenario!=kind||value.IsComplete)throw new InvalidOperationException("Six-state candidate identity/admission mismatch.");
            if(run.ServiceHolds.TryGetValue(kind,out var serviceHold))
            {
                if(energy is not null)throw new InvalidOperationException("Held service state cannot supply energy.");
                holds.Add(serviceHold);
            }
            if(energy is null&&holds.Count==0)holds.Add("No independently settled energy ledger for this state.");
            if(energy is {IsComplete:false})holds.Add(energy.CompletenessNote);
            var recoveredSite=allowable&&!rk&&energy is not null?catalog?.SiteReferenceReceipt?.SiteRating:null;
            if(recoveredSite is not null)holds.Add(recoveredSite.Authority);
            var status=t59 is not null && energy is not null?"DECLARED_PHYSICAL_ENERGY":recoveredSite is not null?"SITE_REFERENCE_CAPACITY_SIZED":energy is not null && mixedCapacity is not null?"AP_VALIDATED_METHOD_ACCOUNTING":shortfall is not null?"RLT_ENERGY_WITH_UNMET_COOLING":energy is not null?(energy.IsComplete?"SOURCE_CLOSED":"COMPARATIVE_ENERGY"):equipment is not null?"EQUIPMENT_ONLY":candidate is not null?"PHYSICAL_CANDIDATE":ap is not null?"AP_REPORTING_ONLY":heb is not null?"HEB_ONLY":authority is not null&&t59 is not null?"COMPONENTS_ONLY":"HOLD";
            states.Add(new State(kind,status,authority,energy,heb,equipment,ap,candidate,Array.AsReadOnly(holds.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToArray())) {PublishedSiteRating=recoveredSite,OverCapacityAccountingCandidate=accounting,MixedCapacity=mixedCapacity,ZulSiteCapacityAuthority=siteCapacity,PublishedCoolingShortfall=shortfall});
        }
        var heatingResult=air?.States.SingleOrDefault(a=>a.Scenario==H5050MonthlyStateSchedule.InstalledIdentity(run.Request.ClimateBasis,false))
            ?.ComparativeHeating??run.H5056HeatingDhw;
        var inlets=heatingResult?.Zones.Select(z=>z.RuntimeSourceEvidence?.ConnectedInlets)
            .OfType<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CoupledPlant.Inlets>().ToArray()
            ??Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CoupledPlant.Inlets>();
        if(run.ConvergedServices.SingleOrDefault(r=>r.Scenario==
            H5050MonthlyStateSchedule.InstalledIdentity(run.Request.ClimateBasis,false)) is {} solved)
            inlets=new[]{solved.Inlets};
        if(t59?.ActualPhysicalGeneration?.SingleOrDefault(c=>c.Basis==run.Request.ClimateBasis)?.ConnectedInlets is {} chpInlets)
        {
            if(inlets.Length!=0)throw new InvalidOperationException("Competing heating inlets for the selected climate.");
            inlets=new[]{chpInlets};
        }
        var receipt=new H5050SixStateProductionReceipt(route,states.AsReadOnly()){
            NationalAssessment=run.NationalAssessment,ConnectedInlets=Array.AsReadOnly(inlets),InstalledServiceGraph=run.InstalledServiceGraph,LocalCarrierResiduals=run.LocalCarrierResiduals};
        // Only a pre-existing, independent RK requirement owner may supply these values.
        var independent=run.H5050FinalEnergy?.Requirements.Where(r=>r.ReferenceRequirementBoundary?.IndependentPlant?.ConditionalHeatingLedger is not null).ToArray();
        if(independent is {Length:1} && published.ContainsKey(H5050ScenarioKind.AllowableReferenceClimate))
        {
            var r=independent[0];
            receipt=receipt with{RkRequirement=new(r.Measure,r.Path,r.AllowableReferenceHeatingDemandKilowattHoursPerSquareMetreYear,
                r.AllowableFinalEnergyKilowattHoursPerSquareMetreYear,r.AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear,r.NormativeLimitAvailable,r.Source)};
        }
        else if(t59?.AllowableRkBenchmark is {} fuelBenchmark && receipt.AllSixPublished &&
            run.H5050FinalEnergy?.ExecutionProfileId==H5050T59MonthlyCarrierSettlement.ProductionProfileId &&
            t59.ReferenceComponents?.SingleOrDefault(x=>x.Plant.StateAuthority=="Zul") is {} fuelZul &&
            fuelZul.Plant.AllowableBenchmark==fuelBenchmark.Benchmark &&
            fuelZul.Climates.SingleOrDefault(x=>x.Basis==ClimateBasis.Reference) is {} fuelRk &&
            fuelRk.Heating is {} fuelHeat && fuelHeat.TransmissionWK==fuelBenchmark.Iteration.TransmissionConductanceWattsPerKelvin &&
            fuelBenchmark.Iteration.Converged && fuelRk.MonthlyCarrierSettlement is {} fuelSettlement &&
            ReferenceEquals(fuelSettlement.CandidateIndicators,states.Single(s=>s.Scenario==H5050ScenarioKind.AllowableReferenceClimate).PublishedEnergy))
        {
            var measure=fuelBenchmark.Benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
            var e=fuelSettlement.CandidateIndicators;
            receipt=receipt with {RkRequirement=new(measure,OibCompliancePath.Path1DesignReferenceDemand,fuelBenchmark.TargetHwb,null,null,false,
                "Independent declared fuel-cell Zul RK engineering ledger; official H5050-2:2026 Table 132 has no EEBzul RK target for its fuel-cell validation variant; no statutory limit claimed.")
                {EngineeringAllowableEeb=e.FinalEnergyKilowattHoursPerSquareMetreYear,EngineeringAllowablePeb=e.PrimaryEnergyKilowattHoursPerSquareMetreYear}};
        }
        else if(run.ApEquivalentH5050Settlement?.AnnualRequirementAdmission is {} nwg)
            receipt=receipt with{RkRequirement=new(OibBuildingMeasure.MajorRenovation,OibCompliancePath.Path1DesignReferenceDemand,
                nwg.AllowableHwb,nwg.AnnualAllowableEeb,null,false,nwg.OperatorScope+"; "+nwg.EvidenceRevision)};
        else if(catalog?.ReferenceRun?.ReferenceComparison is { AllowableBenchmark: {} benchmark } reference &&
            !reference.StatutoryAdmission && reference.Scenario.Scenario==H5050ScenarioKind.AllowableReferenceClimate &&
            catalog.Allowable.State==EawReferenceCompatibleState.Allowable && catalog.Allowable.ClimateBasis==ClimateBasis.Reference &&
            !catalog.Allowable.StatutoryAdmission && reference.ComparisonHeatingEnergyDemand.SequenceEqual(catalog.Allowable.MonthlyHebKilowattHours))
        {
            // REF13D: expose the independently calculated target even when carrier
            // admission is unavailable. Do not copy Actual, candidate or SK energy.
            var measure=benchmark.Benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation
                ? OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
            var rk=states.Single(s=>s.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
            var energy=rk.PublishedEnergy;
            var owned=catalog.Allowable.ComparativeH5050;
            bool residential=run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding;
            // The mixed-service RK owner was already settled by CompleteMixedAllowable.
            // Its explicit service ledger does not carry the conventional IndependentPlant receipt.
            // Accept only the independently evaluated, non-overloaded interval owner, not its
            // over-capacity accounting candidate or a conventional plant's substitute ledger.
            bool mixedSettled=reference.MixedServiceComparison is {} mixed && !mixed.StatutoryAdmission &&
                !mixed.ClimateIntervals.StatutoryAdmission && mixed.ClimateIntervals.Cells.Length>0 &&
                mixed.ClimateIntervals.Cells.All(c=>double.IsFinite(c.FC)&&c.FC>=0&&c.FC<=1&&!c.OverCapacity) &&
                energy is not null && energy.HeatingEnergyDemand.ToArray().SequenceEqual(mixed.HeatingEnergyDemand);
            bool validatedAccounting=rk.Status=="AP_VALIDATED_METHOD_ACCOUNTING" && H5050CatalogComparisonEnergy.ValidatedMixedRkScope(reference);
            // REF16B: historical heating-only office ledger already includes H5059 and BSB.
            // H5050-2 Tables 87/90 validate this same independent RK boundary.
            bool heatingOnlyOffice=!residential && H5050CatalogComparisonEnergy.Supports(run.Request) &&
                energy is not null && energy.CoolingEnergyDemand.AnnualSum==0 &&
                energy.ReferenceRequirementBoundary?.IndependentPlant?.ConditionalHeatingLedger is not null;
            bool settled=(residential || heatingOnlyOffice) && energy is not null && owned is not null && (rk.MixedCapacity is null || validatedAccounting) &&
                owned.Scenario==energy.Scenario && owned.FinalEnergyDemand.ToArray().SequenceEqual(energy.FinalEnergyDemand.ToArray()) &&
                owned.PrimaryEnergyDemand.ToArray().SequenceEqual(energy.PrimaryEnergyDemand.ToArray()) &&
                (energy.ReferenceRequirementBoundary?.IndependentPlant?.ConditionalHeatingLedger is not null || mixedSettled || validatedAccounting) &&
                energy.PhotovoltaicAllocation is null && !energy.Ledger.Flows.Any(f=>f.IsExport || f.Use is H5050EnergyUse.OnSiteGeneration or H5050EnergyUse.Export or H5050EnergyUse.PhotovoltaicTechnicalGeneration);
            receipt=receipt with { RkRequirement=new(measure,OibCompliancePath.Path1DesignReferenceDemand,benchmark.TargetHwb,
                settled?energy!.FinalEnergyKilowattHoursPerSquareMetreYear:null,settled && !heatingOnlyOffice?energy!.PrimaryEnergyKilowattHoursPerSquareMetreYear:null,false,
                "REF13D independently evaluated RK allowable benchmark; "+catalog.Allowable.MethodSourceId+"; "+
                (settled?(heatingOnlyOffice?"independent heating-only office RK service ledger including lighting and BSB; validated comparative EEB only; not a statutory limit.":validatedAccounting?"historically validated AP-compatible RK accounting; explicit capacity discrepancy, comparative values only; not a statutory limit.":mixedSettled?"independent mixed-service RK carrier ledger within declared capacity; comparative values only; not a statutory limit.":"independent no-PV reference carrier ledger, comparative values only; not a statutory limit."):"thermal target only; complete RK energy requirement authority unresolved.")) };
        }
        return receipt;
    }
}
