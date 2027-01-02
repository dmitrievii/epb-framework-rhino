using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using E=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedReferenceEquipment;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF9O: reference network losses and conditional independent multi-zone gas/pellet settlement.
/// Reference pipe length fractions are explicit or derived from the selected zone-local default model, never borrowed from installed loss shares.
/// B9 comparison operation is retained, not a normative admission.</summary>
public static class H5050SharedReferenceSettlement
{
    public sealed record ZonePipes(ZoneId Id,double HeatingMain,double HeatingRiser,double HeatingBranch,double DhwRiser,double DhwBranch);
    public sealed record Allocation(IReadOnlyList<ZonePipes> Zones,string Source)
    {
        public Allocation Freeze()=>this with{Zones=Array.AsReadOnly(Zones.ToArray())};
    }
    /// <summary>Declared comparative model: conditioned reference risers/branches are local to the zone served.
    /// Existing linear default length functions applied to each zone BF. Common unconditioned
    /// heating main is allocated by BF for cost/inlet only; it creates no zone heat gains.
    /// No assertion about as-built geometry or a normative rule for zoning pipe runs.</summary>
    // Common geometry is independent of generation. Existing boiler receipts
    // project to it without changing their public or historical wire contract.
    internal sealed record ReferenceGeometry(double ReferenceAreaSquareMetres,double GrossAreaSquareMetres,
        H5050SharedAllowableDesign.ReferenceDimensions Dimensions,double DesignFlowCelsius,double DesignReturnCelsius,
        bool CategoryCirculation,bool UsesRealReferenceTransmission,H5056HeatingGenerationInput? Generator);
    // A view of already calculated full-building zone rows. This never
    // invokes B8110 for a thermal subproject or changes envelope/adjacency.
    internal static EawProject ScopeProject(EawProject project,IReadOnlySet<ZoneId>? scope)
    {
        if(scope is null)return project;
        Require(scope.Count>0&&scope.IsSubsetOf(project.UseZones.Select(z=>z.Id).ToHashSet()),
            "invalid independent reference service roster");
        return project with{UseZones=project.UseZones.Where(z=>scope.Contains(z.Id)).ToArray()};
    }
    private static ReferenceGeometry GeometryOf(H5050SharedAllowableDesign.Receipt d)=>new(d.ReferenceAreaSquareMetres,
        d.GrossAreaSquareMetres,d.Dimensions,d.DesignFlowCelsius,d.DesignReturnCelsius,d.CategoryCirculation,d.UsesRealReferenceTransmission,d.Generator);
    public static Allocation MaterializeZoneBasedAllocation(EawProject project,H5050SharedAllowableDesign.Receipt design,bool commonMixed=false,bool surfaceHeating=false)
        =>MaterializeZoneBasedAllocation(project,GeometryOf(design),commonMixed,surfaceHeating);
    private static Allocation MaterializeZoneBasedAllocation(EawProject project,ReferenceGeometry design,bool commonMixed,bool surfaceHeating)
    {
        Require((project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse||project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&(design.Generator?.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary||commonMixed&&design.Generator is {Route:H5056HeatingGenerationRoute.CombinedBoiler,Fuel:H5056BoilerFuel.Gas})&&design.CategoryCirculation)&&project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding,"automatic reference topology currently EFH or NWG district new-building only");
        var zs=project.UseZones;var dims=design.Dimensions;
        Require(zs.Count>0&&zs.Select(z=>z.Id).Distinct().Count()==zs.Count&&zs.All(z=>z.IsHeated&&double.IsFinite(z.ConditionedGrossFloorAreaSquareMetres)&&z.ConditionedGrossFloorAreaSquareMetres>0)&&Near(zs.Sum(z=>.8*z.ConditionedGrossFloorAreaSquareMetres),design.ReferenceAreaSquareMetres),"invalid reference zone area roster");
        double H(double b,H5056PipeSection section)=>H5056HeatingDistributionCatalog.DefaultLengthMetres(b,1,surfaceHeating?H5056EmitterType.SurfaceHeating:H5056EmitterType.RadiatorOrIndividualHeater,section,false);
        double W(double b,H5056DhwPipeSection section)=>H5056DhwLossCatalog.DefaultLengthMetres(b,section,commonMixed?H5056DhwUsageCategory.OfficeRestaurantEducationRetail:H5056DhwUsageCategory.ResidentialHospitalityHospitalCare);
        Require(new[]{dims.HeatingRiserMetres,dims.HeatingBranchMetres,dims.DhwRiserMetres,dims.DhwBranchMetres}.All(x=>double.IsFinite(x)&&x>0),"invalid reference length totals");
        var shares=zs.Select(z=>{var b=.8*z.ConditionedGrossFloorAreaSquareMetres;return new ZonePipes(z.Id,b/design.ReferenceAreaSquareMetres,H(b,H5056PipeSection.Riser)/dims.HeatingRiserMetres,H(b,H5056PipeSection.Branch)/dims.HeatingBranchMetres,W(b,H5056DhwPipeSection.Riser)/dims.DhwRiserMetres,W(b,H5056DhwPipeSection.Branch)/dims.DhwBranchMetres);}).ToArray();
        foreach(var f in new Func<ZonePipes,double>[] {x=>x.HeatingMain,x=>x.HeatingRiser,x=>x.HeatingBranch,x=>x.DhwRiser,x=>x.DhwBranch})Require(Near(shares.Sum(f),1),"reference zone default lengths do not reconstruct the building totals");
        return new Allocation(Array.AsReadOnly(shares),"REF9P selected zone-local default reference pipe model; BF length functions; unconditioned main BF cost allocation only; comparative, not as-built");
    }
    public sealed record Components(E.Rows Equipment,H5056DhwLossDiagnostics Dhw,MonthlyValues<EnergyKWh> UsefulDhw);
    public sealed record ZoneBalance(ZoneId Id,MonthlyValues<EnergyKWh> RecoverableDhw,MonthlyValues<EnergyKWh> RecoverableHeating,MonthlyValues<EnergyKWh> HeatingInlet)
    {
        public H5056AirHeatingCalculation? AirHeating {get;init;}
        public MonthlyValues<EnergyKWh>? HeatingInletWithoutAir {get;init;}
        public IReadOnlyList<ReferenceHeatingMonth>? HeatingBalance {get;init;}
    }
    public sealed record ReferenceHeatingMonth(int Month,double HeatingDays,double HeatingFraction,
        double Transfer,double BaseGains,double Emission,double DistributionAndStorage,
        double RecoverableHeating,double RecoverableDhw,double RecoverableAir,double AirLoss,
        double NumericalParameter,double Utilization,double UnclippedInlet,double Inlet)
    {
        public double UnrestrictedEq74Heat=>Math.Max(0,UnclippedInlet);
        public double HeatingCalendarExcludedHeat=>UnrestrictedEq74Heat-Inlet;
        public bool CalendarConflict=>HeatingDays==0&&HeatingCalendarExcludedHeat>1e-8;
        public string CalendarAuthority=>CalendarConflict?
            "H5050 no-heating month/Eq59; positive unrestricted Eq74 heat retained, nonposting comparison":
            "Calculated Eq59 calendar; Eq60–63 fraction retained";
    }
    public sealed record Result(Components Components,H5056HeatingPeriodResult Period,E.Energy Energy,H5050ScenarioResult Scenario,IReadOnlyList<ZoneBalance> Zones,string Source)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5058SharedCoolingReceipt? SharedCooling {get;init;}
        internal MonthlyDemandResult? ExecutedReferenceDemand {get;init;}
    }
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static void Require(bool ok,string s){if(!ok)throw new InvalidOperationException("REF9O-HOLD: "+s);}
    public static Components Materialize(H5050SharedAllowableDesign.Receipt design,EawOrchestrationResult run,IUsageProfileService profiles,bool commonMixed=false,IReadOnlySet<ZoneId>? scope=null)
    {
        var p=ScopeProject(run.Request.Project,scope).UseZones.First().ResolveUsageProfile(profiles);var d=design.Dimensions;
        var rows=E.Materialize(!design.CategoryCirculation,design.ReferenceAreaSquareMetres,design.DesignFlowCelsius,design.DesignReturnCelsius,d.HeatingDistributionMetres,d.HeatingRiserMetres,d.HeatingBranchMetres,d.DhwDistributionMetres,d.DhwRiserMetres,d.DhwBranchMetres,d.DhwCirculationDistributionMetres,d.DhwCirculationRiserMetres,d.StorageLitres,design.Generator.Fuel==H5056BoilerFuel.Solid);
        if(commonMixed)rows=rows with{Dhw=rows.Dhw with{UsageCategory=H5056DhwUsageCategory.OfficeRestaurantEducationRetail}};
        if(design.Generator.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary) rows=E.MaterializeDistrict(rows,run.Request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding);
        var dhw=E.Dhw(rows,design.GrossAreaSquareMetres,design.ReferenceAreaSquareMetres,p.MonthlyUsageDays.ToArray(),p.DailyHeatingHours,run.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),p.HeatingSetpointCelsius);
        var useful=V(m=>K.Eq8MonthlyUsefulDhw(p.DailyDhwHeatDemandWhPerSquareMetre,design.GrossAreaSquareMetres,p.MonthlyUsageDays[m]));
        return new(rows,dhw,useful);
    }
    // Single recovery operator for reference RH/TW and the H5050 fan
    // calendar. It depends only on the distribution/emission/storage
    // recovery inputs, never on a generator rating or compressor runtime.
    private static H5056DhwPreBalanceResult CalculateReferenceDhwRecovery(EawProject project,IUsageProfileService profiles,
        H5056DhwLossInput w,H5056DhwLossDiagnostics dd,
        MonthlyValues<EnergyKWh> useful,Allocation allocation,string source,bool commonMixed,bool heatPump)
    {
        var shares=allocation.Zones;
        var roster=project.UseZones.Select(z=>z.Id).ToHashSet();
        Require(shares.Count==roster.Count&&shares.Select(z=>z.Id).ToHashSet().SetEquals(roster)&&
            Near(shares.Sum(z=>z.DhwRiser),1)&&Near(shares.Sum(z=>z.DhwBranch),1)&&
            shares.All(z=>double.IsFinite(z.DhwRiser)&&z.DhwRiser>=0&&double.IsFinite(z.DhwBranch)&&z.DhwBranch>=0),
            "exact reference DHW zone recovery allocation");
        var profile=project.UseZones.First().ResolveUsageProfile(profiles);
        var days=profile.MonthlyUsageDays.ToArray();var hours=profile.DailyHeatingHours;
        var nwg=project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
        var pre=project.UseZones.Select(z=>{
            var sh=shares.Single(s=>s.Id==z.Id);var a=z.ConditionedGrossFloorAreaSquareMetres;var b=.8*a;
            var emission=V(m=>K.Eq28MonthlyDhwEmissionLoss(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(w.FittingType),H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(w.AccountingType),b,days[m],hours));
            var rec=V(m=>K.Eq21RecoverableDhwLosses(emission[m],dd.ConditionedDistributionLosses[m]*sh.DhwRiser+dd.BranchTemperatureChangeLosses[m]*sh.DhwBranch,0,0));
            var emissionPower=(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(w.FittingType)+H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(w.AccountingType))*b;
            var branchPower=dd.BranchLengthPerSystemMetres*dd.BranchTemperatureChangeLossWattsPerMetre*sh.DhwBranch;
            var conditionedPower=dd.ConditionedDistributionLosses.AnnualSum*1000/(days.Sum()*hours)*sh.DhwRiser;
            var breakdown=new H5056RecoverableDhwBreakdown(b,emissionPower,branchPower,conditionedPower,0,emissionPower+branchPower+conditionedPower,dd.StorageMeanTemperatureCelsius,hours,w.RiserInsulation.ToString(),w.BranchMaterial.ToString(),dd.BranchTemperatureChangeLossWattsPerMetre,dd.RiserPipeHeatEmissionWattsPerMetreKelvin,dd.RiserEquivalentLengthFactor);
            return new H5056ZonePreBalanceResult(z.Id,profile.Id,heatPump?H5056HeatingDhwPreset.EfhGroundwaterHeatPump:commonMixed?H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999:nwg?H5056HeatingDhwPreset.NwgDistrictHeating60_35:H5056HeatingDhwPreset.EfhGasCombination70_55,a,b,V(m=>K.Eq8MonthlyUsefulDhw(profile.DailyDhwHeatDemandWhPerSquareMetre,a,days[m])),rec,breakdown,source+"; "+allocation.Source);
        }).ToArray();
        Require(Enumerable.Range(0,12).All(m=>Near(pre.Sum(p=>p.RecoverableDhwLossesKilowattHours[m]),dd.RecoverableLosses[m])&&Near(pre.Sum(p=>p.UsefulDhwHeatDemandKilowattHours[m]),useful[m])),"reference DHW recovery does not close");
        return new H5056DhwPreBalanceResult(pre,Array.Empty<Diagnostic>());
    }

    private sealed record ReferenceUpstream(MonthlyDemandResult Demand,H5056HeatingPeriodResult Period,
        double[] Mean,double[] Flow,ZoneBalance[] Balances,H5056HeatingStorageDiagnostics? Buffer,EawProject? ReferenceProject,
        H5056DhwPreBalanceResult PreBalance,H5057RltResult? ReferenceAir)
    {
        public IReadOnlyList<double>? CommonHeatingDays { get; init; }
    }

    private static ReferenceUpstream PrepareReferenceUpstream(ReferenceGeometry design,EawOrchestrationResult run,
        MonthlyDemandResult building,TransmissionConductanceResult transmission,VentilationConductanceResult ventilation,
        IUsageProfileService profiles,Components c,Allocation allocation,bool commonMixed,bool heatPump=false,bool nativeHeatPump=false,IReadOnlySet<ZoneId>? scope=null)
    {
        var project=ScopeProject(run.Request.Project,scope);var climate=run.Climate!;
        Require(scope is null||!commonMixed&&project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse,
            "scoped reference service execution requires the residential thermal boundary");
        if(commonMixed)Require(run.Request.CommonMonthlyHeatingSource is not null&&run.CommonMonthlyActualEnergy is not null&&
            project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&
            design.Generator is {Route:H5056HeatingGenerationRoute.CombinedBoiler,Fuel:H5056BoilerFuel.Gas},
            "exclusive common mixed OFFICE gas benchmark only");
        var nwg=H5050OrdinaryDistrictProduction.IsDefaultNwgDx(run.Request)||commonMixed;
        Require((project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse||nwg)&&project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding,"full comparative reference settlement currently EFH or scoped NWG district new-building only");
        var roster=project.UseZones.Select(z=>z.Id).ToHashSet();var shares=allocation.Zones;
        Require(!string.IsNullOrWhiteSpace(allocation.Source)&&shares.Count==roster.Count&&shares.Select(x=>x.Id).ToHashSet().SetEquals(roster),"complete unique reference pipe zone roster required");
        foreach(var selector in new Func<ZonePipes,double>[] {x=>x.HeatingMain,x=>x.HeatingRiser,x=>x.HeatingBranch,x=>x.DhwRiser,x=>x.DhwBranch})
            Require(shares.All(x=>double.IsFinite(selector(x))&&selector(x)>=0&&selector(x)<=1)&&Near(shares.Sum(selector),1),"reference pipe fractions must close independently");
        var profile=project.UseZones.First().ResolveUsageProfile(profiles);var room=profile.HeatingSetpointCelsius;var days=profile.MonthlyUsageDays.ToArray();var hours=profile.DailyHeatingHours;var weather=climate.MonthlyOutdoorTemperatureCelsius.ToArray();
        var dd=c.Dhw;var bf=design.ReferenceAreaSquareMetres;var w=c.Equipment.Dhw;
        Require(dd.ConditionedStorageLosses.AnnualSum==0&&w.HasCirculation==nwg,"reference unconditioned tank and applicable category circulation required");
        var pre=CalculateReferenceDhwRecovery(project,profiles,w,dd,c.UsefulDhw,allocation,c.Equipment.Heating.Source,commonMixed,heatPump).Zones.ToArray();
        // REF12H12: benchmark lighting vector, reference DHW recovery and the same
        // scaled RK envelope are supplied to the existing B8110 evaluator per climate.
        MonthlyValues<EnergyKWh> Light(ZoneId id)=>design.UsesRealReferenceTransmission
            ?run.InternalGains!.Zones.Single(x=>x.ZoneId==id).LightingGainsCooling
            :V(m=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*project.UseZones.Single(z=>z.Id==id).ConditionedGrossFloorAreaSquareMetres*days[m]/profile.MonthlyUsageDays.AnnualSum);
        EawProject? referenceProject=null;
        if(nwg)
        {
            referenceProject=project with{ExternalBalanceTransfers=new ExternalBalanceTransfers(pre.Select(z=>new ZoneExternalBalanceTransfer(z.ZoneId,z.RecoverableDhwLossesKilowattHours,Light(z.ZoneId),"HF5 NWG independent reference DHW and lighting")).ToArray())};
            ventilation=ventilation with{BuildingCategory=BuildingCategory.NonResidentialBuilding};
            var prepared=run.Prepared! with{Project=referenceProject};
            building=H5050ScenarioMaterializer.EvaluateAllowableDemand(run.Request,prepared,transmission,ventilation,climate,Array.Empty<IVANCALC.Eaw.Core.Calculation.InternalGains.ZoneAnnualLightingEnergyInput>(),profiles);
        }
        // B9 reference equipment balance: remove installed DHW gains from the real base gain state,
        // replace with independently calculated reference gains. No installed system energy is used.
        var dz=building.Zones.Where(z=>roster.Contains(z.ZoneId)).Select(z=>{
            var old=run.MonthlyDemand!.Zones.Single(x=>x.ZoneId==z.ZoneId);var oldPre=run.H5056DhwPreBalance!.Zones.Single(x=>x.ZoneId==z.ZoneId);
            var gain=V(m=>old.HeatGainsHeating[m]-oldPre.RecoverableDhwLossesKilowattHours[m]+pre.Single(x=>x.ZoneId==z.ZoneId).RecoverableDhwLossesKilowattHours[m]);
            if(nwg&&!design.UsesRealReferenceTransmission)gain=V(m=>gain[m]-run.InternalGains!.Zones.Single(x=>x.ZoneId==z.ZoneId).LightingGainsHeating[m]+.25*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*project.UseZones.Single(x=>x.Id==z.ZoneId).ConditionedGrossFloorAreaSquareMetres*days[m]/profile.MonthlyUsageDays.AnnualSum);
            // The common production reference must use the retained signed
            // H5050 Eq58–77 real-gamma gate, not the generic building HWB helper.
            // Applying the >2 cutoff to the *reference* gamma as well creates
            // false inactive months and changes the H5056 and H5057 calendars.
            var reference=commonMixed?Enumerable.Range(0,12).Select(m=>
                H5050B12LGainBoundary.CalculateForReference(m+1,old.HeatTransferHeating[m],old.HeatGainsHeating[m],
                    old.HeatGainsHeating[m]-oldPre.RecoverableDhwLossesKilowattHours[m],
                    z.HeatTransferHeating[m],gain[m],z.NumericalParameterHeating[m])).ToArray():null;
            var gamma=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(m=>reference is not null?
                reference[m].AllowableGamma:z.HeatTransferHeating[m]==0?0:gain[m]/z.HeatTransferHeating[m]));
            var eta=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(m=>reference is not null?
                reference[m].Utilization:H5050EquationKernel.UtilizationFactor(gamma[m],z.NumericalParameterHeating[m])));
            var h=V(m=>reference is not null?reference[m].RequiredHeat:
                nwg&&old.GainLossRatioHeating[m]>2?0:H5050EquationKernel.AllowableMonthlyUsefulHeating(z.HeatTransferHeating[m],gain[m],z.NumericalParameterHeating[m]));
            return z with{HeatGainsHeating=gain,GainLossRatioHeating=gamma,UtilizationFactorHeating=eta,HeatingDemand=h,AnnualHeatingDemandKilowattHours=h.AnnualSum,
                HeatingBranchByMonth=Enumerable.Range(0,12).Select(m=>reference is not null?
                    reference[m].Branch+(design.UsesRealReferenceTransmission?" H5050 Ref (Eq65–67 analogous)":" H5050 Zul"):
                    h[m]>1e-12?"B9 reference heat balance":"B9 inactive").ToArray()};
        }).ToArray();
        var demand=building with{Zones=dz,HeatingDemand=V(m=>dz.Sum(z=>z.HeatingDemand[m])),AnnualHeatingDemandKilowattHours=dz.Sum(z=>z.AnnualHeatingDemandKilowattHours)};
        var preBalance=new H5056DhwPreBalanceResult(pre,Array.Empty<Diagnostic>());
        var period=new H5056HeatingPeriodCalculator().Calculate(project,preBalance,demand,climate);
        Require(period.ExecutableHeatingPeriodClosed,"reference heating period not closed");
        var aggregateCircuit=run.Request.OrdinaryDistrictEvidence?.Physical.AggregateCircuitOperation==true;
        var hd=aggregateCircuit ? Enumerable.Range(0,12).Select(m =>
        {
            double conductance=0,capacity=0;
            foreach(var zone in dz)
            {
                var h=transmission.Zones.Single(x=>x.ZoneId==zone.ZoneId).TotalTransmissionConductanceHeatingWattsPerKelvin+
                    ventilation.Zones.Single(x=>x.ZoneId==zone.ZoneId).TotalConductanceHeating[m];
                conductance+=h;
                capacity+=h*zone.TimeConstantHeatingHours[m];
            }
            Require(conductance>0,"positive equivalent Allowable circuit conductance required");
            var useful=H5050EquationKernel.AllowableMonthlyUsefulHeating(dz.Sum(z=>z.HeatTransferHeating[m]),
                dz.Sum(z=>z.HeatGainsHeating[m]),1+capacity/conductance/15);
            return useful>0?(double)Days[m]:0;
        }).ToArray() : period.Zones[0].MonthlyHeatingDays!;
        if(!aggregateCircuit)
        {
        Require(dz.All(z=>Enumerable.Range(0,12).All(m=>hd[m]>0||z.HeatingDemand[m]<=1e-12)),"positive reference heat with zero common heating days requires explicit timebase qualification");
        Require(period.Zones.All(z=>Enumerable.Range(0,12).All(m=>Near(z.MonthlyHeatingDays![m],hd[m]))),"different reference zone heating calendars need shared duty qualification");
        }
        // Retain already tested B9 full active month comparison timebase, not statutory Eq60-63 admission.
        var meanByZone=dz.Select(z=>{
            var pr=pre.Single(x=>x.ZoneId==z.ZoneId);var lt=transmission.Zones.Single(x=>x.ZoneId==z.ZoneId).TotalTransmissionConductanceHeatingWattsPerKelvin;var lv=ventilation.Zones.Single(x=>x.ZoneId==z.ZoneId).TotalConductanceHeating;
            return Enumerable.Range(0,12).Select(m=>{
                var circuit=H5056PhysicalThermalOperation.ResolveSlidingCircuit(room,z.TimeConstantHeatingHours[m],
                    Math.Max(0,z.HeatGainsHeating[m]-pr.RecoverableDhwLossesKilowattHours[m]),pr.RecoverableDhwLossesKilowattHours[m],
                    lt+lv[m],Days[m],weather[m],climate.NormalOutdoorTemperatureCelsius,
                    H5056HeatingDistributionCatalog.EmitterExponent(c.Equipment.Heating.EmitterType),
                    c.Equipment.Heating.DesignFlowTemperatureCelsius,c.Equipment.Heating.DesignReturnTemperatureCelsius,room);
                return (Mean:circuit.Mean,Flow:circuit.Flow);
            }).ToArray();
        }).ToArray();
        var mean=meanByZone[0].Select(x=>x.Mean).ToArray();
        var flow=meanByZone[0].Select(x=>x.Flow).ToArray();
        if(aggregateCircuit)
        {
            for(int m=0;m<12;m++)
            {
                var terms=dz.Select(z=>(Zone:z, H:transmission.Zones.Single(x=>x.ZoneId==z.ZoneId).TotalTransmissionConductanceHeatingWattsPerKelvin+
                    ventilation.Zones.Single(x=>x.ZoneId==z.ZoneId).TotalConductanceHeating[m])).ToArray();
                var conductance=terms.Sum(x=>x.H);
                var recovered=pre.Sum(z=>z.RecoverableDhwLossesKilowattHours[m]);
                var circuit=H5056PhysicalThermalOperation.ResolveSlidingCircuit(room,terms.Sum(x=>x.H*x.Zone.TimeConstantHeatingHours[m])/conductance,
                    Math.Max(0,dz.Sum(z=>z.HeatGainsHeating[m])-recovered),recovered,conductance,Days[m],weather[m],climate.NormalOutdoorTemperatureCelsius,
                    H5056HeatingDistributionCatalog.EmitterExponent(c.Equipment.Heating.EmitterType),
                    c.Equipment.Heating.DesignFlowTemperatureCelsius,c.Equipment.Heating.DesignReturnTemperatureCelsius,room);
                mean[m]=circuit.Mean;
                flow[m]=circuit.Flow;
            }
        }
        else Require(meanByZone.All(z=>Enumerable.Range(0,12).All(m=>hd[m]==0||Near(z[m].Mean,mean[m])&&Near(z[m].Flow,flow[m]))),"different reference zone circuit temperatures need shared dispatch qualification");
        var pipes=Enumerable.Range(0,12).Select(m=>E.HeatingLoss(c.Equipment,design.GrossAreaSquareMetres,mean[m],weather[m],room,hd[m],hours)).ToArray();
        var buffer=c.Equipment.HeatingBuffer is {} br?H5056HeatingStorageCalculator.Calculate(br,(design.Generator??throw new InvalidOperationException("Missing reference buffer generator.")).NominalPowerPerSystemKilowatts,mean,hd.ToArray(),weather,room):null;
        Require(buffer is null||buffer.ConditionedMonthlyLosses.AnnualSum==0,"only independent unconditioned reference heating buffer supported");
        var specific=H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(heatPump?H5056RoomControlType.ElectronicRoomControlWithOptimization:H5056RoomControlType.ZoneRoomThermostatWithTimeControl, c.Equipment.Heating.EmitterType, H5056HeatingCostAccountingType.Individual);
        // Mixed NWG reference: run H5057 on the exact envelope, gains
        // and period of THIS hypothetical plant before Eq74, not after
        // generation. Gas and HP have independently calculated DHW gains.
        H5057RltResult? referenceAir=null;
        if(commonMixed)
        {
            var airProject=referenceProject??throw new InvalidOperationException("Missing reference air project");
            var calculator=new H5057RltCalculator();
            var raw=calculator.CalculatePreBalance(airProject,run.Request.RltDefinitions,profiles);
            referenceAir=calculator.CalculateSynchronizedSteamAllowableComparison(airProject,run.Request.RltDefinitions,raw,demand,climate,profiles,period);
            Require(referenceAir.IsCalculated&&!referenceAir.SourceSurfaceClosed&&referenceAir.Zones.Count==roster.Count&&
                referenceAir.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(roster)&&
                referenceAir.Zones.All(z=>!z.SourceInputsClosed),"reference air comparison exact zone roster");
        }
        var balances=dz.Select(z=>{
            var pr=pre.Single(x=>x.ZoneId==z.ZoneId);var sh=shares.Single(x=>x.Id==z.ZoneId);
            var zoneDays=aggregateCircuit?period.Zones.Single(p=>p.ZoneId==z.ZoneId).MonthlyHeatingDays!:hd;
            var zoneIndex=Array.IndexOf(dz,z);
            var branchLoss=V(m=>sh.HeatingBranch*(aggregateCircuit?
                E.HeatingLoss(c.Equipment,design.GrossAreaSquareMetres,meanByZone[zoneIndex][m].Mean,weather[m],room,zoneDays[m],hours).Branch:pipes[m].Branch));
            var emit=V(m=>K.Eq64MonthlyHeatingEmissionLoss(specific,zoneDays[m],hours,pr.ReferenceFloorAreaSquareMetres));
            var rh=V(m=>K.Eq20RecoverableHeatingLosses(emit[m],pipes[m].Riser*sh.HeatingRiser+branchLoss[m],0));
            H5056AirHeatingCalculation? air=null;
            if(referenceAir is not null)
            {
                var branch=referenceAir.Zones.Single(x=>x.ZoneId==z.ZoneId);
                air=H5056AirHeatingCalculator.ResolveSharedNonPosting(branch,
                    run.Request.RltDefinitions.Single(d=>d.VentilationId==branch.VentilationId));
            }
            var zonePeriod=period.Zones.Single(p=>p.ZoneId==z.ZoneId);
            ReferenceHeatingMonth Month(int m,bool includeAir)
            {
                // In the native common monthly route Eq59 dHeiz defines pipe/
                // emission operation; Eq60–63 fH independently weights the
                // building transfer and base gains in Eq74/127. Preserve the
                // historical full-active-month comparator for other routes.
                var pm=zonePeriod.Months[m];
                var nativePeriod=commonMixed||nativeHeatPump;
                var f=nativePeriod?(pm.HeatingFraction??throw new InvalidOperationException("Missing calculated reference fH")):(zoneDays[m]>0?1d:0d);
                Require(double.IsFinite(f)&&f>=0&&f<=1,"invalid reference heating fraction");
                var transfer=nativePeriod?K.HeatingPeriodServiceContribution(pm.HeatTransferHeatingKilowattHours,f):z.HeatTransferHeating[m]*f;
                var baseGain=nativePeriod?K.HeatingPeriodServiceContribution(pm.BaseHeatGainsHeatingKilowattHours,f):(z.HeatGainsHeating[m]-pr.RecoverableDhwLossesKilowattHours[m])*f;
                Require(transfer>=0&&baseGain>=0,"unsupported signed active reference boundary");
                var airRecovery=includeAir?(air?.RecoverableLoss[m]??0):0;
                var airLoss=includeAir?(air?.TotalLoss[m]??0):0;
                var loss=pipes[m].Main*sh.HeatingMain+pipes[m].Riser*sh.HeatingRiser+branchLoss[m]+(buffer?.TotalMonthlyLosses[m]??0)*sh.HeatingMain;
                var service=H5056PhysicalThermalOperation.ResolveHeatingService(new(transfer,baseGain,z.NumericalParameterHeating[m],
                    emit[m],loss,0,rh[m],pr.RecoverableDhwLossesKilowattHours[m],AirRecovery:airRecovery,AirLoss:airLoss));
                var eta=service.Utilization;var q=service.RequiredHeat;
                var raw=transfer+emit[m]+loss+airLoss-eta*(baseGain+rh[m]+pr.RecoverableDhwLossesKilowattHours[m]+airRecovery);
                // The native Eq74 kernel uses a nonnegative required heat
                // boundary. Retain the raw balance (including any surplus)
                // rather than fabricating a generator input to erase it.
                Require(Near(q,nativePeriod||aggregateCircuit?Math.Max(0,raw):raw),"reference Eq74 including air loss and recovery");
                // The H5050 heated-month decision owns Eq59; fH does not
                // create additional heating days. In an inactive month the
                // theoretical Eq74 remainder has no operating calendar.
                // Keep it separately in the nonposting comparator rather
                // than invent temperature-class hours or enlarge the HP.
                var dispatched=q;
                if(nativePeriod&&hd[m]==0)
                {
                    Require(Near(emit[m],0)&&Near(loss,0)&&Near(rh[m],0)&&Near(airLoss,0)&&Near(airRecovery,0),
                        "inactive reference month has nonzero heating system operation");
                    dispatched=0;
                }
                return new ReferenceHeatingMonth(m+1,zoneDays[m],f,transfer,baseGain,emit[m],loss,rh[m],
                    pr.RecoverableDhwLossesKilowattHours[m],airRecovery,airLoss,z.NumericalParameterHeating[m],eta,raw,dispatched);
            }
            var trace=Enumerable.Range(0,12).Select(m=>Month(m,air is not null)).ToArray();
            var inlet=V(m=>trace[m].Inlet);
            // Eq188 is a non-additive reference, exactly as for Actual;
            // it must not be added as a second generator load.
            return new ZoneBalance(z.ZoneId,pr.RecoverableDhwLossesKilowattHours,rh,inlet)
                {AirHeating=air,HeatingInletWithoutAir=air is not null?V(m=>Month(m,false).Inlet):null,
                    HeatingBalance=commonMixed?Array.AsReadOnly(trace):null};
        }).ToArray();
 
        return new(demand,period,mean,flow,balances,buffer,referenceProject,preBalance,referenceAir)
            {CommonHeatingDays=aggregateCircuit?hd:null};
    }

    public sealed record IndependentHeatPumpState(H5050ScenarioResult Scenario,E.HeatPumpEnergy Energy,
        H5056HeatingPeriodResult Period,H5056DhwLossDiagnostics Dhw,Allocation Allocation,IReadOnlyList<ZoneBalance> Zones)
    {
        // Publish the exact independently recalculated useful demand with
        // the energy state, never the installed-reference ventilation demand.
        public MonthlyValues<EnergyKWh> UsefulHeating {get;init;}=MonthlyValues<EnergyKWh>.Zero;
    }
    public sealed record IndependentHeatPumpPair(double HeatingDesignKw,double DhwDesignKw,double DesignCandidateKw,
        double ExecutedRatingKw,H5050SharedAllowableDesign.ReferenceDimensions Dimensions,
        IndependentHeatPumpState Reference,IndependentHeatPumpState Site,string Source)
    {
        public bool StatutoryAdmission=>false;
    }

    // One physically independent reference design for both climates. The
    // existing shared upstream constructs the gains, pipe and period receipt;
    // the existing independently checked joint-interval kernel sizes the HP.
    // No installed ratings, installed pipe lengths, or boiler surrogate enter.
    internal static IndependentHeatPumpPair CalculateIndependentHeatPumpPair(EawOrchestrationResult rk,EawOrchestrationResult sk,
        MonthlyDemandResult rd,MonthlyDemandResult sd,TransmissionConductanceResult transmission,
        VentilationConductanceResult rv,VentilationConductanceResult sv,IUsageProfileService profiles,bool realReference,IReadOnlySet<ZoneId>? scope=null)
    {
        var fullProject=rk.Request.Project;var project=ScopeProject(fullProject,scope);
        Require(project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse&&
            project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding&&
            rk.Climate?.Basis==ClimateBasis.Reference&&sk.Climate?.Basis==ClimateBasis.Site&&
            ReferenceEquals(fullProject,sk.Request.Project),"independent residential EFH reference pair scope");
        var p=project.UseZones.First().ResolveUsageProfile(profiles);
        Require(project.UseZones.All(z=>{var q=z.ResolveUsageProfile(profiles);return q.Group==UsageProfileGroup.Residential&&
            q.MonthlyUsageDays.ToArray().SequenceEqual(p.MonthlyUsageDays.ToArray())&&
            Near(q.DailyDhwHeatDemandWhPerSquareMetre,p.DailyDhwHeatDemandWhPerSquareMetre)&&
            Near(q.DailyHeatingHours,p.DailyHeatingHours)&&Near(q.HeatingSetpointCelsius,p.HeatingSetpointCelsius);}),
            "independent reference common usage schedule");
        var bf=project.UseZones.Sum(z=>.8*z.ConditionedGrossFloorAreaSquareMetres);
        var bgf=scope is null?project.Building.ConditionedGrossFloorAreaSquareMetres:project.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres);
        Require(Near(bf,.8*bgf),"independent reference building area closure");
        var lt=scope is null?transmission.TotalTransmissionConductanceHeatingWattsPerKelvin:
            transmission.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalTransmissionConductanceHeatingWattsPerKelvin);
        double Vent(VentilationConductanceResult v,int m)=>scope is null?v.TotalConductanceHeating[m]:
            v.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalConductanceHeating[m]);
        var lv=Vent(rv,0);
        Require(Enumerable.Range(0,12).All(m=>Near(Vent(rv,m),lv)&&Near(Vent(sv,m),lv)),
            "one reference ventilation design for both climates");
        var heating=K.Eq76DefaultHeatingBoilerNominalPowerKilowatts(lt,lv,p.HeatingSetpointCelsius,rk.Climate!.NormalOutdoorTemperatureCelsius);
        var dhw=K.Eq43DhwNominalPowerWithStorage(bf,p.DailyDhwHeatDemandWhPerSquareMetre);
        var candidate=K.Eq103CombinedNominalPowerStorage(heating,dhw);
        double H(H5056PipeSection section)=>H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,1,H5056EmitterType.SurfaceHeating,section,false);
        double W(H5056DhwPipeSection section)=>H5056DhwLossCatalog.DefaultLengthMetres(bf,section,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare);
        var dims=new H5050SharedAllowableDesign.ReferenceDimensions(H(H5056PipeSection.Distribution),H(H5056PipeSection.Riser),
            H(H5056PipeSection.Branch),W(H5056DhwPipeSection.Distribution),W(H5056DhwPipeSection.Riser),W(H5056DhwPipeSection.Branch),
            0,0,H5056DhwLossCatalog.StorageVolumeLitres(H5056DhwStorageType.IndirectHeatPumpPost1994,bf));
        var geometry=new ReferenceGeometry(bf,bgf,dims,40,30,false,realReference,null);
        const string source="Independent OIB 8.2.6–10 A/W 40/30 EFH reference; joint calendar engineering sizing, statutory rating authority separate";
        var rows=E.Materialize(true,bf,40,30,dims.HeatingDistributionMetres,dims.HeatingRiserMetres,dims.HeatingBranchMetres,
            dims.DhwDistributionMetres,dims.DhwRiserMetres,dims.DhwBranchMetres,0,0,dims.StorageLitres);
        rows=rows with{Heating=rows.Heating with{EmitterType=H5056EmitterType.SurfaceHeating,Source=source},
            Dhw=rows.Dhw with{StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,Source=source}};
        var allocation=MaterializeZoneBasedAllocation(project,geometry,false,true);
        var days=p.MonthlyUsageDays.ToArray();var hours=p.DailyHeatingHours;var room=p.HeatingSetpointCelsius;
        var useful=V(m=>K.Eq8MonthlyUsefulDhw(p.DailyDhwHeatDemandWhPerSquareMetre,bgf,days[m]));
        (ReferenceUpstream Up,H5056DhwLossDiagnostics Loss) Prepare(EawOrchestrationResult run,MonthlyDemandResult building,VentilationConductanceResult vent)
        {
            var loss=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhGroundwaterHeatPump,rows.Dhw,
                bgf,bf,days,hours,run.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),room);
            return (PrepareReferenceUpstream(geometry,run,building,transmission,vent,profiles,new(rows,loss,useful),
                allocation,false,true,true,scope),loss);
        }
        var r=Prepare(rk,rd,rv);var s=Prepare(sk,sd,sv);
        E.HeatPumpEnergy Generate(EawOrchestrationResult run,(ReferenceUpstream Up,H5056DhwLossDiagnostics Loss) x,double? pairedFloor=null)
            =>E.SettleReferenceHeatPump(fullProject,run.Climate!,rows.Heating,x.Loss,bf,candidate,dhw,room,hours,days,
                x.Up.Period.Zones[0].MonthlyHeatingDays!.ToArray(),x.Up.Flow,V(m=>x.Up.Balances.Sum(z=>z.HeatingInlet[m])),
                useful,rows.Dhw,p.DailyDhwHeatDemandWhPerSquareMetre,pairedFloor);
        var re=Generate(rk,r);var se=Generate(sk,s);
        var rating=Math.Max(re.ExecutedRatingKw,se.ExecutedRatingKw);
        if(re.ExecutedRatingKw<rating)re=Generate(rk,r,rating);
        if(se.ExecutedRatingKw<rating)se=Generate(sk,s,rating);
        Require(Near(re.ExecutedRatingKw,rating)&&Near(se.ExecutedRatingKw,rating)&&
            re.StorageAndAuxiliaryVerified&&se.StorageAndAuxiliaryVerified&&re.SizingEvidence is not null&&se.SizingEvidence is not null,
            "paired reference HP design and independently verified component closure");
        var household=scope is null?new H5050HouseholdElectricityCalculator().Calculate(project,profiles):MonthlyValues<EnergyKWh>.Zero;
        IndependentHeatPumpState Publish(EawOrchestrationResult run,(ReferenceUpstream Up,H5056DhwLossDiagnostics Loss) x,E.HeatPumpEnergy energy)
        {
            var id=realReference?"REF/HP":"ZUL/HP";
            var aux=V(m=>energy.HeatingPump[m]+energy.DhwAuxiliary[m]);
            var heb=V(m=>energy.HeatingDrive[m]+energy.DhwDrive[m]+aux[m]);
            var ledger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,energy.HeatingDrive,id+"/RH"),
                new(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,energy.DhwDrive,id+"/TW"),
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,aux,id+"/auxiliary"),
                new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,id+"/HHSB")}).Freeze();
            var scenario=realReference?(run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate):
                (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate);
            var result=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,heb,
                MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,bgf,false,source))
                with{ExecutionProfileId="IndependentPhysicalReferenceHeatPump-v1"};
            Require(Enumerable.Range(0,12).All(m=>Near(result.FinalEnergyDemand[m],heb[m]+household[m])&&
                Near(result.FinalEnergyDemand[m],ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
                "independent reference HP monthly carrier closure");
            H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(result);
            return new(result,energy,x.Up.Period,x.Loss,allocation,Array.AsReadOnly(x.Up.Balances)){UsefulHeating=x.Up.Demand.HeatingDemand};
        }
        return new(heating,dhw,candidate,rating,dims,Publish(rk,r,re),Publish(sk,s,se),source);
    }

    public sealed record HeatPumpBenchmark(H5056HeatingDistributionInput Distribution,H5056DhwLossDiagnostics Dhw,
        Allocation PipeAllocation,H5056HeatingPeriodResult Period,IReadOnlyList<ZoneBalance> Zones,
        E.HeatPumpEnergy Energy,H5050ReferenceElectricityExpenditureReceipt DhwExpenditure)
    {
        public bool StatutoryAdmission=>false;
        // Exact upstream of the independently executed HP reference. Kept in
        // memory for the fresh air-service replay; never substituted by Actual.
        internal EawProject? ReferenceProject {get;init;}
        internal MonthlyDemandResult? ReferenceDemand {get;init;}
        internal H5056DhwPreBalanceResult? ReferencePreBalance {get;init;}
        internal H5057RltResult? ReferenceAir {get;init;}
    }

    /// <summary>Separate service selection follows the existing mixed-reference
    /// witness (conventional RH plus A/W TW), not addition of two full systems.
    /// The historical combined-boiler comparison assigns its shared hydronic
    /// pump and burner to RH, and circulation/storage pump to TW. Keep that
    /// accounting convention explicit; it is not a new physical partition.</summary>
    public sealed record MixedHeatingSettlement(H5050ScenarioKind Scenario,H5050EnergyCarrierLedger Ledger,
        MonthlyValues<EnergyKWh> HeatingEnergyDemand,double AnnualHeatingEnergyDemand,
        string Source)
    {
        public bool StatutoryAdmission=>false;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050ReferencePlantReceipt? ConventionalReferencePlant {get;init;}
    }

    internal static MixedHeatingSettlement SelectMixedHeatingServices(Result conventional,HeatPumpBenchmark hp)
    {
        var scenario=conventional.Scenario.Scenario;
        var gas=conventional.Energy;
        Require(scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate or
            H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate&&
            !conventional.Scenario.IsComplete&&!hp.StatutoryAdmission&&
            conventional.Zones.Count==hp.Zones.Count&&conventional.Zones.Select(z=>z.Id).ToHashSet().SetEquals(hp.Zones.Select(z=>z.Id)),
            "independent mixed reference service identity and roster");
        var rhAux=V(m=>gas.HeatingPump[m]+gas.Burner[m]+gas.HeatingBufferPump[m]+gas.BiomassBlower[m]);
        var twAux=hp.Energy.DhwAuxiliary;
        var ledger=H5050MonthlyServiceSettlement.SelectThermalServices(
            new H5050MonthlyEnergyFlow[]{new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,gas.HeatingFuel,"ZUL/reference conventional RH")},
            new(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,hp.Energy.DhwDrive,"ZUL/reference A/W TW"),
            new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,rhAux,"ZUL/reference conventional RH auxiliary"),
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,twAux,"ZUL/reference A/W TW auxiliary")
            }).Freeze();
        var heb=V(m=>gas.HeatingFuel[m]+rhAux[m]+hp.Energy.DhwDrive[m]+twAux[m]);
        Require(Enumerable.Range(0,12).All(m=>
            Near(gas.Auxiliary[m],rhAux[m]+gas.CirculationPump[m]+gas.StoragePump[m])&&
            Near(gas.Heb[m],gas.HeatingFuel[m]+gas.DhwFuel[m]+gas.Auxiliary[m])&&
            Near(heb[m],ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))&&
            ledger.Flows.All(f=>!f.IsExport&&double.IsFinite(f.EnergyKilowattHours[m])&&f.EnergyKilowattHours[m]>=0))&&
            Near(hp.DhwExpenditure.AllowableElectricityKwh,hp.Energy.DhwDrive.AnnualSum+twAux.AnnualSum),
            "mixed reference RH/TW selection or monthly carrier accounting does not close");
        var conventionalPlant=new H5050ReferencePlantReceipt("INDEPENDENT_CONVENTIONAL_RH_COMPARATIVE",
            "OIB section 8.2.3 combined conventional benchmark; only RH fuel and RH auxiliaries selected in mixed service ledger.")
        {
            ReferenceTechnology="GasCondensing",
            FuelHeating=gas.HeatingFuel.ToArray(),FuelDhw=gas.DhwFuel.ToArray(),
            AuxiliaryHeating=rhAux.ToArray(),AuxiliaryDhw=V(m=>gas.CirculationPump[m]+gas.StoragePump[m]).ToArray(),
            RequiredHeating=V(m=>conventional.Zones.Sum(z=>z.HeatingInlet[m])).ToArray(),
            UsefulHeating=(conventional.ExecutedReferenceDemand??throw new InvalidOperationException("Missing conventional reference useful heating.")).HeatingDemand.ToArray(),
            UsefulDhw=conventional.Components.UsefulDhw.ToArray(),RecoverableDhw=conventional.Components.Dhw.RecoverableLosses.ToArray(),
            StorageLitres=conventional.Components.Dhw.StorageVolumePerSystemLitres,
            Heb=gas.Heb.ToArray(),ConditionalHeatingLedger=conventional.Scenario.Ledger,
            ReferenceServiceScope="Conventional RH only; hypothetical conventional TW excluded from selected service purchase"
        };
        return new(scenario,ledger,heb,heb.AnnualSum,
            "Existing combined-reference RH auxiliary convention; separate OIB section 8.3 A/W TW expenditure. Heating/DHW includes Eq74 air losses/recovery; inactive Eq59 months retain unrestricted Eq74 residual as nonposting evidence; fan, cooling and source admission independent.")
            {ConventionalReferencePlant=conventionalPlant};
    }

    internal static HeatPumpBenchmark CalculateHeatPumpBenchmark(H5050SharedAllowableDesign.Receipt gas,EawOrchestrationResult run,
        MonthlyDemandResult building,TransmissionConductanceResult transmission,VentilationConductanceResult ventilation,
        IUsageProfileService profiles,H5056DhwLossInput hpDhw,H5056DhwLossDiagnostics loss,double rating)
    {
        var project=run.Request.Project;
        Require(run.Request.CommonMonthlyHeatingSource is not null&&gas.ResolvedPipeAllocation is not null&&
            hpDhw.StorageType==H5056DhwStorageType.IndirectHeatPumpPost1994&&hpDhw.HasCirculation&&rating>0,
            "independent mixed reference HP benchmark requires resolved reference geometry and independent DHW losses");
        var bf=gas.ReferenceAreaSquareMetres;
        double H(H5056PipeSection section)=>H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,1,H5056EmitterType.SurfaceHeating,section,false);
        var dimensions=gas.Dimensions with{HeatingDistributionMetres=H(H5056PipeSection.Distribution),
            HeatingRiserMetres=H(H5056PipeSection.Riser),HeatingBranchMetres=H(H5056PipeSection.Branch),
            StorageLitres=loss.StorageVolumePerSystemLitres};
        // This projection supplies only geometry/pipe dimensions to the shared
        // upstream routine. No conventional gas generator is executed here.
        var pipeDesign=gas with{Dimensions=dimensions,DesignFlowCelsius=40,DesignReturnCelsius=30};
        var rows=E.Materialize(false,bf,40,30,dimensions.HeatingDistributionMetres,dimensions.HeatingRiserMetres,
            dimensions.HeatingBranchMetres,dimensions.DhwDistributionMetres,dimensions.DhwRiserMetres,
            dimensions.DhwBranchMetres,dimensions.DhwCirculationDistributionMetres,dimensions.DhwCirculationRiserMetres,dimensions.StorageLitres);
        rows=rows with{Heating=rows.Heating with{EmitterType=H5056EmitterType.SurfaceHeating,Source="OIB section 8.3 A/W 40/30 reference"},Dhw=hpDhw};
        var p=project.UseZones.First().ResolveUsageProfile(profiles);
        var useful=V(m=>K.Eq8MonthlyUsefulDhw(p.DailyDhwHeatDemandWhPerSquareMetre,gas.GrossAreaSquareMetres,p.MonthlyUsageDays[m]));
        var allocation=MaterializeZoneBasedAllocation(project,pipeDesign,true,true);
        var upstream=PrepareReferenceUpstream(GeometryOf(pipeDesign),run,building,transmission,ventilation,profiles,new(rows,loss,useful),allocation,true,true);
        var required=V(m=>upstream.Balances.Sum(z=>z.HeatingInlet[m]));
        Require(Enumerable.Range(0,12).All(m=>upstream.Period.Zones[0].MonthlyHeatingDays![m]>0||required[m]==0),
            "reference HP cannot receive a positive heating inlet without a heating calendar");
        var energy=E.SettleReferenceHeatPump(project,run.Climate!,rows.Heating,loss,bf,rating,gas.DhwPowerKilowatts,
            p.HeatingSetpointCelsius,p.DailyHeatingHours,p.MonthlyUsageDays.ToArray(),upstream.Period.Zones[0].MonthlyHeatingDays!.ToArray(),
            upstream.Flow,required,useful,hpDhw,p.DailyDhwHeatDemandWhPerSquareMetre);
        var expenditure=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,
            useful.AnnualSum,energy.DhwDrive.AnnualSum,energy.DhwAuxiliary.AnnualSum);
        return new HeatPumpBenchmark(rows.Heating,loss,allocation,upstream.Period,Array.AsReadOnly(upstream.Balances),energy,expenditure)
        {ReferenceProject=upstream.ReferenceProject,ReferenceDemand=upstream.Demand,ReferencePreBalance=upstream.PreBalance,
            ReferenceAir=upstream.ReferenceAir};
    }

    /// <summary>Independent monthly comparative Zul air-services calculation
    /// on the allowable envelope and reference DHW/lighting gain state.
    /// The installed air equipment characteristics are retained as a physical
    /// comparator, not asserted to be an independent statutory cooling design.
    /// Eq82 is deliberately absent from the monthly carrier ledger.</summary>
    public sealed record MixedAllowableSettlement(H5050ScenarioResult Energy,H5057RltResult Ventilation,
        H5058CoolingCalculator.CommonRltSourceReceipt Cooling,IReadOnlyList<H5056SharedElectricSteam.Owner> Steam,
        string PhysicalPumpId,MonthlyValues<EnergyKWh> HeatingFan,MonthlyValues<EnergyKWh> CoolingFan,
        string Source)
    {
        public bool StatutoryAdmission=>false;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050ReferenceRequirementBoundary? ReferenceServiceBinding {get;init;}
    }

    /// <summary>H5050 §7.4.2/§7.5.2 reference fan allocation. Keep real
    /// building gains and real LT, use the reference LV and independent TW
    /// recovery. The installed CAV owner and total annual/monthly electrical
    /// purchase are unchanged. This corrects the HEB/KEB classification,
    /// not the physical heat-coil or cooling-generator demand.</summary>
    public sealed record ReferenceFanZone(ZoneId Id,MonthlyValues<EnergyKWh> RealBaseGains,
        MonthlyValues<EnergyKWh> ReferenceDhwRecovery,MonthlyValues<EnergyKWh> HeatingFan,
        MonthlyValues<EnergyKWh> CoolingFan);
    public sealed record ReferenceFanSettlement(H5050ScenarioKind Scenario,MonthlyDemandResult Demand,
        H5056HeatingPeriodResult Period,IReadOnlyList<ReferenceFanZone> Zones,
        MonthlyValues<EnergyKWh> HeatingFan,MonthlyValues<EnergyKWh> CoolingFan,
        H5050ScenarioResult ActualWithReferenceFanClassification,string Source)
    {
        public bool StatutoryAdmission=>false;
        // Quantity-specific evidence: reference recovery and CAV calendar,
        // not compressor capacity, DHW storage purchase or whole H5050.
        public bool RecoveryAndCalendarVerified {get;internal init;}
        public H5056DhwPreBalanceResult? ReferenceRecovery {get;internal init;}
    }

    internal static ReferenceFanSettlement CalculateReferenceFanSettlement(EawOrchestrationResult actual,
        EawOrchestrationResult referenceVentilation,H5050SharedAllowableDesign.Receipt design,
        H5056DhwLossInput hpDhw,H5056DhwLossDiagnostics loss,IUsageProfileService profiles)
    {
        var project=actual.EffectiveProject;
        var climate=actual.Climate??throw new InvalidOperationException("Missing actual climate for Eq58–67.");
        var actualDemand=actual.MonthlyDemand??throw new InvalidOperationException("Missing real thermal demand.");
        var refDemand=referenceVentilation.MonthlyDemand??throw new InvalidOperationException("Missing reference LV thermal demand.");
        var realPre=actual.H5056DhwPreBalance??throw new InvalidOperationException("Missing real TW prebalance.");
        // Table12 standby losses affect TW purchase, but an unconditioned
        // tank contributes no recoverable storage heat to Eq60. The reference
        // fan period can be established before the HP compressor is sized.
        Require(design.UsesRealReferenceTransmission&&hpDhw.StorageType==H5056DhwStorageType.IndirectHeatPumpPost1994&&
            hpDhw.StorageLocation==H5056PipeLocation.Unconditioned&&hpDhw.HasCirculation&&
            hpDhw.DistributionLocation==H5056PipeLocation.Unconditioned&&hpDhw.RiserLocation==H5056PipeLocation.Conditioned&&
            loss.SystemUnitCount==1&&Near(loss.StorageMeanTemperatureCelsius,60)&&loss.ConditionedStorageLosses.AnnualSum==0&&
            Enumerable.Range(0,12).All(m=>Near(loss.RecoverableLosses[m],K.Eq21RecoverableDhwLosses(
                loss.EmissionLosses[m],loss.ConditionedDistributionLosses[m],0,loss.BranchTemperatureChangeLosses[m]))),
            "independent NWG reference TW recoverable inputs; Table16 temperature and Eq21 unconditioned storage boundary");
        var profile=project.UseZones.First().ResolveUsageProfile(profiles);
        var useful=V(m=>K.Eq8MonthlyUsefulDhw(profile.DailyDhwHeatDemandWhPerSquareMetre,
            design.GrossAreaSquareMetres,profile.MonthlyUsageDays[m]));
        var allocation=MaterializeZoneBasedAllocation(project,design,true);
        var refPre=CalculateReferenceDhwRecovery(project,profiles,hpDhw,loss,useful,allocation,
            "OIB section 8.3 independent TW recovery; H5056 Eq21/Table16",true,true);
        var rlt=actual.H5057Rlt??throw new InvalidOperationException("Missing actual air owner receipts.");
        var physical=actual.CommonMonthlyActualEnergy??throw new InvalidOperationException("Missing actual energy ledger.");
        var kind=climate.Basis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate;
        var ids=project.UseZones.Select(z=>z.Id).ToHashSet();
        Require(ReferenceEquals(actual.Request.Project,referenceVentilation.Request.Project)&&
            actual.Request.CommonMonthlyHeatingSource is not null&&referenceVentilation.Request.ComparisonReferenceVentilation&&
            referenceVentilation.Climate?.Basis==climate.Basis&&referenceVentilation.CommonMonthlyReferenceEnergy?.Scenario==kind&&
            actualDemand.ClimateBasis==climate.Basis&&refDemand.ClimateBasis==climate.Basis&&
            actual.Transmission is not null&&referenceVentilation.Transmission is not null&&
            Near(actual.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,referenceVentilation.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin)&&
            refPre.IsCalculated&&refPre.Zones.Count==ids.Count&&refPre.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids)&&
            realPre.Zones.Count==ids.Count&&actualDemand.Zones.Count==ids.Count&&refDemand.Zones.Count==ids.Count&&
            rlt.IsCalculated&&rlt.SourceSurfaceClosed&&rlt.Zones.Count==ids.Count&&rlt.Zones.All(z=>z.SourceInputsClosed&&z.SystemKind==H5057SystemKind.ConstantVolumeProcess),
            "Eq58–67 independent climate/real LT/reference TW/physical CAV source mismatch");
        var zones=refDemand.Zones.Select(z=>{
            var real=actualDemand.Zones.Single(x=>x.ZoneId==z.ZoneId);
            var prior=realPre.Zones.Single(x=>x.ZoneId==z.ZoneId);
            var independent=refPre.Zones.Single(x=>x.ZoneId==z.ZoneId);
            var gains=V(m=>real.HeatGainsHeating[m]-prior.RecoverableDhwLossesKilowattHours[m]+independent.RecoverableDhwLossesKilowattHours[m]);
            // Same signed real-gamma operator as the independent reference
            // generator. Reference TW recovery supplies the numerator of Eq60;
            // it does not replace the real-gamma month selector.
            var balance=Enumerable.Range(0,12).Select(m=>H5050B12LGainBoundary.CalculateForReference(m+1,
                real.HeatTransferHeating[m],real.HeatGainsHeating[m],
                real.HeatGainsHeating[m]-prior.RecoverableDhwLossesKilowattHours[m],
                z.HeatTransferHeating[m],gains[m],z.NumericalParameterHeating[m])).ToArray();
            var gamma=new MonthlyValues<DimensionlessFraction>(balance.Select(m=>m.AllowableGamma));
            var eta=new MonthlyValues<DimensionlessFraction>(balance.Select(m=>m.Utilization));
            var heat=V(m=>balance[m].RequiredHeat);
            return z with{HeatGainsHeating=gains,GainLossRatioHeating=gamma,UtilizationFactorHeating=eta,
                HeatingDemand=heat,AnnualHeatingDemandKilowattHours=heat.AnnualSum,
                HeatingBranchByMonth=balance.Select(m=>m.Branch+" H5050 Eq65–67 analogous reference fan").ToArray()};
        }).ToArray();
        var demand=refDemand with{Zones=zones,HeatingDemand=V(m=>zones.Sum(z=>z.HeatingDemand[m])),AnnualHeatingDemandKilowattHours=zones.Sum(z=>z.AnnualHeatingDemandKilowattHours)};
        var period=new H5056HeatingPeriodCalculator().Calculate(project,refPre,demand,climate);
        Require(period.ExecutableHeatingPeriodClosed&&period.Zones.Count==ids.Count,"Eq58–67 reference fan period not calculated");
        var shares=project.UseZones.Select(z=>{
            var p=z.ResolveUsageProfile(profiles);var a=rlt.Zones.Single(x=>x.ZoneId==z.Id);
            var q=period.Zones.Single(x=>x.ZoneId==z.Id);
            var original=rlt.OperatingPeriods.Single(x=>x.ZoneId==z.Id);
            var real=actualDemand.Zones.Single(x=>x.ZoneId==z.Id);
            var prior=realPre.Zones.Single(x=>x.ZoneId==z.Id);
            var independent=refPre.Zones.Single(x=>x.ZoneId==z.Id);
            Require(q.MonthlyHeatingDays is not null&&original.SourceInputsClosed&&original.Months.Count==12&&
                Enumerable.Range(0,12).All(m=>Near(original.Months[m].UsageDays,p.MonthlyUsageDays[m])&&
                    Near(original.Months[m].CalendarDays,Days[m])&&
                    Near(a.MonthlyUsageDays[m],p.MonthlyUsageDays[m])&&
                    original.Months[m].UsageDaysHeating.HasValue&&original.Months[m].UsageDaysCooling.HasValue&&
                    Near(original.Months[m].UsageDaysHeating!.Value+original.Months[m].UsageDaysCooling!.Value,p.MonthlyUsageDays[m])&&
                    Near(a.FanFinalEnergyHeating[m],(a.FanFinalEnergyHeating[m]+a.FanFinalEnergyCooling[m])*
                        (p.MonthlyUsageDays[m]>0?original.Months[m].UsageDaysHeating!.Value/p.MonthlyUsageDays[m]:0))&&
                    Near(a.FanFinalEnergyCooling[m],(a.FanFinalEnergyHeating[m]+a.FanFinalEnergyCooling[m])*
                        (p.MonthlyUsageDays[m]>0?original.Months[m].UsageDaysCooling!.Value/p.MonthlyUsageDays[m]:0))),
                "physical CAV fixed-power purchase must match the source heating/cooling calendar");
            // In a synchronized CAV owner the total fan purchase for a branch
            // is invariant to the heating/cooling partition. Repartition using
            // Eq3/4 on the freshly computed reference heating month.
            var h=V(m=>(a.FanFinalEnergyHeating[m]+a.FanFinalEnergyCooling[m])*
                (p.MonthlyUsageDays[m]>0?H5057EquationKernel.Eq3UsageDaysHeating(p.MonthlyUsageDays[m],q.MonthlyHeatingDays![m],Days[m])/p.MonthlyUsageDays[m]:0));
            var c=V(m=>(a.FanFinalEnergyHeating[m]+a.FanFinalEnergyCooling[m])*
                (p.MonthlyUsageDays[m]>0?H5057EquationKernel.Eq4UsageDaysCooling(p.MonthlyUsageDays[m],q.MonthlyHeatingDays![m],Days[m])/p.MonthlyUsageDays[m]:0));
            Require(Enumerable.Range(0,12).All(m=>Near(h[m]+c[m],a.FanFinalEnergyHeating[m]+a.FanFinalEnergyCooling[m])),
                "reference fan partition does not conserve physical purchase");
            return new ReferenceFanZone(z.Id,V(m=>real.HeatGainsHeating[m]-prior.RecoverableDhwLossesKilowattHours[m]),independent.RecoverableDhwLossesKilowattHours,h,c);
        }).ToArray();
        foreach(var owner in actual.Request.RltDefinitions.GroupBy(x=>x.SharedFanOwner!.OwnerKey))
        {
            var ownerIds=owner.Select(x=>rlt.Zones.Single(z=>z.VentilationId==x.VentilationId).ZoneId).ToArray();
            Require(ownerIds.Length>1&&ownerIds.All(id=>period.Zones.Single(z=>z.ZoneId==id).MonthlyHeatingDays!
                .SequenceEqual(period.Zones.Single(z=>z.ZoneId==ownerIds[0]).MonthlyHeatingDays!)),
                "noncoincident reference CAV owner requires separate allocation authority");
        }
        var heating=V(m=>shares.Sum(x=>x.HeatingFan[m]));var cooling=V(m=>shares.Sum(x=>x.CoolingFan[m]));
        var heb=V(m=>physical.HeatingEnergyDemand[m]-rlt.FanFinalEnergyHeating[m]+heating[m]);
        var keb=V(m=>physical.CoolingEnergyDemand[m]-rlt.FanFinalEnergyCooling[m]+cooling[m]);
        const string note="H5050 §7.4.2/§7.5.2 reference fan classification; real physical ledger and compressor/boiler purchases unchanged. Comparative pending complete production admission.";
        var upstreamTech=physical.TechnicalEnergyState??throw new InvalidOperationException("Missing native actual technical indicators");
        var revisedTech=upstreamTech with{HeatingEnergyDemand=heb,
            HeatingTechnologyEnergyDemand=V(m=>upstreamTech.HeatingTechnologyEnergyDemand[m]+heb[m]-physical.HeatingEnergyDemand[m]),
            CoolingEnergyDemand=keb,CoolingTechnologyEnergyDemand=keb};
        var corrected=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(physical.Scenario,physical.Ledger,heb,keb,
            physical.LightingEnergyDemand,physical.HouseholdOrOperationalElectricity,physical.GrossFloorAreaSquareMetres,false,note,
            physical.BuildingDemandState,revisedTech){SystemFlowMetrics=physical.SystemFlowMetrics});
        Require(Enumerable.Range(0,12).All(m=>heb[m]>=0&&keb[m]>=0&&
            Near(heating[m]+cooling[m],rlt.FanFinalEnergyHeating[m]+rlt.FanFinalEnergyCooling[m])&&
            Near(corrected.FinalEnergyDemand[m],physical.FinalEnergyDemand[m])&&
            Near(corrected.PrimaryEnergyDemand[m],physical.PrimaryEnergyDemand[m])&&
            Near(corrected.FinalEnergyDemand[m],heb[m]+keb[m]+physical.LightingEnergyDemand[m]+physical.HouseholdOrOperationalElectricity[m])),
            "H5050 reference fan accounting must conserve actual EEB/PEB");
        return new(kind,demand,period,Array.AsReadOnly(shares),heating,cooling,corrected,note)
            {RecoveryAndCalendarVerified=true,ReferenceRecovery=refPre};
    }

    // Bind the independently executed building reference HP and the authored
    // service selection to the requirement boundary. The comparative receipt
    // does not acquire normative rating authority merely by being attached.
    private static H5050ReferenceRequirementBoundary BindMixedRequirement(
        EawCalculationRequest request,HeatPumpBenchmark hp,MixedHeatingSettlement heating)
    {
        var project=request.Project;
        var category=project.RegulatoryContext.BuildingCategory;
        var roster=project.UseZones.Select(z=>z.Id.Value).ToHashSet(StringComparer.Ordinal);
        var plans=request.HeatingDhwDefinitions.Select(d=>H5050ReferenceEquipmentPlanner.ResolveServicePlans(d,category)).ToArray();
        Require(plans.Length==roster.Count&&plans.Select(p=>p.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(roster)&&
            plans.All(p=>p.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true}&&
                p.DirectDhwExpenditure&&!p.DirectHeatingExpenditure)&&
            hp.Zones.Count==roster.Count&&hp.Zones.Select(z=>z.Id.Value).ToHashSet(StringComparer.Ordinal).SetEquals(roster),
            "exact independent mixed reference service plans and zone ownership");
        var pre=hp.ReferencePreBalance??throw new InvalidOperationException("Missing independently calculated reference DHW inputs.");
        var thermal=hp.ReferenceDemand??throw new InvalidOperationException("Missing independently calculated reference useful heat.");
        Require(pre.IsCalculated&&pre.Zones.Count==roster.Count&&
            pre.Zones.Select(z=>z.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(roster)&&
            thermal.Zones.Count==roster.Count&&thermal.Zones.Select(z=>z.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(roster),
            "reference plant receipt does not match the physical zone roster");
        var e=hp.Energy;
        var usefulDhw=V(m=>pre.Zones.Sum(z=>z.UsefulDhwHeatDemandKilowattHours[m]));
        var dhw=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,
            usefulDhw.AnnualSum,e.DhwDrive.AnnualSum,e.DhwAuxiliary.AnnualSum);
        Require(Near(dhw.AllowableElectricityKwh,hp.DhwExpenditure.AllowableElectricityKwh)&&
            Near(dhw.UsefulDemandKwh,hp.DhwExpenditure.UsefulDemandKwh)&&
            Enumerable.Range(0,12).All(m=>
                Near(e.RequiredHeating[m],hp.Zones.Sum(z=>z.HeatingInlet[m]))&&
                Near(e.RequiredHeating[m],e.HeatingDrive[m]+e.HeatingEnvironmentalHeat[m])&&
                Near(e.RequiredDhw[m],e.DhwDrive[m]+e.DhwEnvironmentalHeat[m])&&
                Near(e.DhwDrive[m],heating.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.DomesticHotWater&&!f.IsExport).Sum(f=>f.EnergyKilowattHours[m]))),
            "independent reference HP / mixed selected service energy does not reconcile");
        var plant=new H5050ReferencePlantReceipt("INDEPENDENT_MIXED_HP_COMPARATIVE",
            "OIB section 8.3 combined A/W benchmark, one building owner; direct TW selected; sizing and statutory requirement authority remain separate.")
        {
            CombinedRatingKw=e.ExecutedRatingKw,StorageLitres=hp.Dhw.StorageVolumePerSystemLitres,
            ReferenceAreaM2=hp.Dhw.TotalReferenceFloorAreaSquareMetres,UsefulHeating=thermal.HeatingDemand.ToArray(),
            UsefulDhw=usefulDhw.ToArray(),RecoverableDhw=hp.Dhw.RecoverableLosses.ToArray(),
            RequiredHeating=e.RequiredHeating.ToArray(),RequiredDhw=e.RequiredDhw.ToArray(),
            ElectricityHeating=e.HeatingDrive.ToArray(),ElectricityDhw=e.DhwDrive.ToArray(),
            EnvironmentalHeating=e.HeatingEnvironmentalHeat.ToArray(),EnvironmentalDhw=e.DhwEnvironmentalHeat.ToArray(),
            AuxiliaryHeating=e.HeatingPump.ToArray(),AuxiliaryDhw=e.DhwAuxiliary.ToArray(),
            Heb=V(m=>e.HeatingDrive[m]+e.DhwDrive[m]+e.HeatingPump[m]+e.DhwAuxiliary[m]).ToArray(),
            CrossClassCells=e.Intervals,ReferenceTechnology="AirWaterHeatPump",
            RatingAuthority="H5056 section 8.5.7.2 Eq103 boiler candidate; section 9 joint interval capacity calculation; independent HP nominal rating authority not established",
            DhwCirculation=plans.All(p=>p.DirectElectricBenchmark!.Circulation),
            ReferenceDirectHeatingApplies=false,ReferenceDirectDhwApplies=true,
            ReferenceDhwService=dhw,ApplicableServiceAllowanceKwh=dhw.AllowableElectricityKwh,
            ReferenceServiceScope="DHW-only selected allowance; combined HP benchmark not posted as a second physical heating plant",
            ConditionalHeatingLedger=heating.Ledger
        };
        return H5050ReferenceRequirementBoundary.BindExecutedMixedServices(plans,
            heating.ConventionalReferencePlant??throw new InvalidOperationException("Missing independently executed conventional RH reference plant."),
            plant,heating.Ledger);
    }

    internal static MixedAllowableSettlement CalculateMixedAllowable(EawOrchestrationResult actual,
        MixedHeatingSettlement heating,HeatPumpBenchmark hp,IUsageProfileService profiles,H5050BuildingDemandStateResult certificate)
    {
        var request=actual.Request;
        var project=hp.ReferenceProject??throw new InvalidOperationException("Missing independently evaluated reference project.");
        var demand=hp.ReferenceDemand??throw new InvalidOperationException("Missing independently evaluated reference demand.");
        var pre=hp.ReferencePreBalance??throw new InvalidOperationException("Missing independent reference DHW prebalance.");
        var climate=actual.Climate??throw new InvalidOperationException("Missing reference replay climate.");
        var realReference=heating.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate;
        var expected=realReference?
            (climate.Basis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate):
            (climate.Basis==ClimateBasis.Reference?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate);
        var roster=request.Project.UseZones.Select(z=>z.Id).ToHashSet();
        Require(request.CommonMonthlyHeatingSource is not null&&actual.CommonMonthlyActualEnergy is not null&&
            heating.Scenario==expected&&demand.ClimateBasis==climate.Basis&&
            request.CoolingDefinitions.Count==1&&pre.IsCalculated&&pre.Zones.Count==roster.Count&&
            pre.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(roster)&&
            demand.Zones.Count==roster.Count&&demand.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(roster)&&
            hp.Period.ExecutableHeatingPeriodClosed&&Enumerable.Range(0,12).All(m=>
                Near(pre.Zones.Sum(z=>z.RecoverableDhwLossesKilowattHours[m]),hp.Dhw.RecoverableLosses[m])),
            "independent Zul thermal/DHW/climate state mismatch");
        var rlt=hp.ReferenceAir??throw new InvalidOperationException("Missing exact HP upstream air calculation.");
        Require(hp.Zones.All(z=>z.AirHeating is not null&&Enumerable.Range(0,12).All(m=>
            Near(z.AirHeating.UsefulAirHeating[m],rlt.Zones.Single(a=>a.ZoneId==z.Id).UsefulHeatingConditioning[m])&&
            Near(z.AirHeating.AirHeatingCorrection[m],rlt.Zones.Single(a=>a.ZoneId==z.Id).AirHeatingDemandCorrection[m]))),
            "air treatment differs from the H5056 reference generator input");
        Require(rlt.IsCalculated&&!rlt.SourceSurfaceClosed&&rlt.Zones.All(z=>!z.SourceInputsClosed),
            "allowable air comparison must retain its nonposting authority");
        var steam=H5056SharedElectricSteam.CalculateOperator(rlt.Zones.Select(z=>new H5056SharedElectricSteam.Branch(
            z,request.RltDefinitions.Single(d=>d.VentilationId==z.VentilationId))).ToArray());
        var cold=request.CoolingDefinitions.Single();
        var installed=actual.CommonMonthlyCoolingGeneration??throw new InvalidOperationException("Missing verified installed RLT equipment.");
        // OIB §8 inherits unspecified equipment, not installed energy.
        // Recompute Eq1–64 through the same owner-aware component operator
        // used for Actual. Ref/Zul consume their own thermal and air vectors.
        var cooling=new H5058CoolingCalculator().CalculateCommonRltReferenceEquipment(project,cold,demand,rlt,pre,hp.Dhw,installed);
        var final=cooling.Final;
        var split=cooling.ServiceEnergy;
        Require(cooling.GeneratorId==installed.GeneratorId&&cooling.PumpId==installed.PumpId&&
            cooling.Branches.Count==roster.Count&&cooling.Branches.Select(b=>b.ZoneId).ToHashSet().SetEquals(roster)&&
            cooling.SourceInputsClosed==rlt.Zones.All(z=>z.SynchronizedTreatmentEquationsVerified)&&
            !cooling.StatutoryAdmission&&cooling.Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error),
            "independent inherited reference cooling equipment or equation authority incomplete");
        var hfan=rlt.FanFinalEnergyHeating;var cfan=rlt.FanFinalEnergyCooling;
        var steamEnergy=V(m=>steam.Sum(x=>x.Electricity[m]));
        var lighting=realReference?actual.CommonMonthlyActualEnergy!.LightingEnergyDemand:V(m=>project.UseZones.Sum(z=>{
            var p=z.ResolveUsageProfile(profiles);
            return OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*H5059LightingCatalog.BenchmarkBelEb(p.Id)*
                z.ConditionedGrossFloorAreaSquareMetres*p.MonthlyUsageDays[m]/p.MonthlyUsageDays.AnnualSum;
        }));
        var bsb=new H5050OperationalElectricityCalculator().Calculate(project,profiles);
        var flows=heating.Ledger.Flows.Concat(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,hfan,"ZUL/H5057 heating-period fans"),
            new(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,cfan,"ZUL/H5057 cooling-period fans"),
            new(H5050EnergyUse.Humidification,H5050EnergyCarrier.Electricity,steamEnergy,"ZUL/H5056 Table62 electric steam"),
            new(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,split.CoolingElectricity,"H5058 OIB section 8 inherited reference common compressor/rejection/pump"),
            new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,lighting,"ZUL/H5059 benchmark"),
            new(H5050EnergyUse.OperationalElectricity,H5050EnergyCarrier.Electricity,bsb,"ZUL/H5050 BSB")
        }).ToArray();
        var ledger=new H5050MonthlyServiceSettlement(flows).Freeze();
        var heb=V(m=>heating.HeatingEnergyDemand[m]+hfan[m]);
        var note=(realReference?"Real-envelope Ref LT/LV and independent mixed RH/TW equipment; actual lighting.":"Independently evaluated Zul envelope and mixed RH/TW reference costs; benchmark lighting.")+
            " OIB section 8 inherited cooling equipment, independently recalculated with reference thermal and air inputs; unsupported raw Eq82–84 characteristic rows and unmet useful cooling retained. Eq82 annual limit separate; whole-state admission open.";
        var serviceBinding=BindMixedRequirement(request,hp,heating);
        Require(certificate.Scenario==expected&&certificate.IsNwgResidentialAnalogue&&certificate.RawCoolingDemand.ToArray().All(v=>v==0),
            "certificate demand must be the same independently evaluated heating-only reference state");
        var conventionalPlant=serviceBinding.IndependentConventionalPlant!;
        var hpPlant=serviceBinding.IndependentPlant!;
        MonthlyValues<EnergyKWh> Series(double[]? x,string quantity)
        {
            Require(x is {Length:12}&&x.All(v=>double.IsFinite(v)&&v>=0),"missing executed reference "+quantity);
            return new MonthlyValues<EnergyKWh>(x!);
        }
        // Existing selected service streams only: never publish hypothetical
        // HP heating or hypothetical conventional DHW as physical purchases.
        // The equipment useful load is not the certificate analogue HWB.
        var system=new Dictionary<string,MonthlyValues<EnergyKWh>>(StringComparer.Ordinal)
        {
            ["SYS.HEATING.USEFUL"]=Series(conventionalPlant.UsefulHeating,"useful RH"),
            ["SYS.HEATING.GENERATOR_USEFUL"]=Series(conventionalPlant.RequiredHeating,"RH inlet"),
            ["SYS.HEATING.GENERATOR_FINAL"]=Series(conventionalPlant.FuelHeating,"RH fuel"),
            ["SYS.HEATING.AUXILIARY"]=Series(conventionalPlant.AuxiliaryHeating,"RH auxiliary"),
            ["SYS.DHW.USEFUL"]=Series(hpPlant.UsefulDhw,"useful TW"),
            ["SYS.DHW.GENERATOR_USEFUL"]=Series(hpPlant.RequiredDhw,"TW inlet"),
            ["SYS.DHW.GENERATOR_FINAL"]=Series(hpPlant.ElectricityDhw,"TW drive"),
            ["SYS.DHW.AUXILIARY"]=Series(hpPlant.AuxiliaryDhw,"TW auxiliary"),
            ["SYS.DHW.ENVIRONMENTAL_YIELD"]=Series(hpPlant.EnvironmentalDhw,"TW environment"),
            ["SYS.COOLING.USEFUL"]=demand.CoolingDemand,
            ["SYS.COOLING.CORRECTED"]=V(m=>cooling.Coverage.Months[m].CorrectedDemand),
            ["SYS.COOLING.RLT_ROOM_USEFUL"]=V(m=>cooling.Coverage.Months[m].RltRoom),
            ["SYS.COOLING.STATIC_USEFUL"]=V(m=>cooling.Coverage.Months[m].StaticUseful),
            ["SYS.COOLING.UNALLOCATED"]=V(m=>cooling.Coverage.Months[m].Unallocated),
            ["SYS.COOLING.UNALLOCATED_IN_PERIOD"]=V(m=>cooling.Coverage.Months[m].InPeriodShortfall),
            ["SYS.COOLING.UNALLOCATED_OUTSIDE_PERIOD"]=V(m=>cooling.Coverage.Months[m].OutsidePeriodDemand),
            ["SYS.COOLING.EXCESS_RLT"]=V(m=>cooling.Coverage.Months[m].ExcessRlt),
            ["SYS.COOLING.AIR_TRANSPORT"]=cfan,
            ["SYS.COOLING.FINAL"]=final.MonthlyCoolingEnergyDemand
        };
        // Ref has a service calculation, not an annual Zul requirement.
        // HTEB is not fabricated from the raw analogue HWB: its exact
        // mixed-reference Eq321 denominator convention remains unqualified.
        var energy=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(expected,ledger,heb,
            final.MonthlyCoolingEnergyDemand,lighting,bsb,project.Building.ConditionedGrossFloorAreaSquareMetres,false,note,certificate)
            {ReferenceRequirementBoundary=realReference?null:serviceBinding,
                SystemFlowMetrics=new System.Collections.ObjectModel.ReadOnlyDictionary<string,MonthlyValues<EnergyKWh>>(system)});
        Require(Enumerable.Range(0,12).All(m=>Near(split.VentilationElectricity[m],cfan[m])&&
            Near(hfan[m],steam.Sum(x=>x.HeatingFan[m]))&&
            Near(energy.FinalEnergyDemand[m],heb[m]+final.MonthlyCoolingEnergyDemand[m]+lighting[m]+bsb[m])&&
            Near(energy.FinalEnergyDemand[m],ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m]))&&
            Near(energy.PrimaryEnergyDemand[m],ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal))&&
            ledger.Flows.All(f=>!f.IsExport&&double.IsFinite(f.EnergyKilowattHours[m])&&f.EnergyKilowattHours[m]>=0)),
            "Zul monthly H5050 service/carrier balance");
        return new(energy,rlt,cooling,steam,cooling.PumpId,hfan,cfan,note)
            {ReferenceServiceBinding=serviceBinding};
    }

    public static Result Calculate(H5050SharedAllowableDesign.Receipt design,EawOrchestrationResult run,MonthlyDemandResult building,TransmissionConductanceResult transmission,VentilationConductanceResult ventilation,IUsageProfileService profiles,Components c,Allocation allocation,bool commonMixed=false,IReadOnlySet<ZoneId>? scope=null)
    {
        var upstream=PrepareReferenceUpstream(GeometryOf(design),run,building,transmission,ventilation,profiles,c,allocation,commonMixed,scope:scope);
        var project=ScopeProject(run.Request.Project,scope);var climate=run.Climate!;
        var nwg=H5050OrdinaryDistrictProduction.IsDefaultNwgDx(run.Request)||commonMixed;
        var profile=project.UseZones.First().ResolveUsageProfile(profiles);
        var room=profile.HeatingSetpointCelsius;var days=profile.MonthlyUsageDays.ToArray();var hours=profile.DailyHeatingHours;
        var weather=climate.MonthlyOutdoorTemperatureCelsius.ToArray();var dd=c.Dhw;var bf=design.ReferenceAreaSquareMetres;
        var period=upstream.Period;var hd=upstream.CommonHeatingDays??period.Zones[0].MonthlyHeatingDays!;var mean=upstream.Mean;
        var balances=upstream.Balances;var buffer=upstream.Buffer;var demand=upstream.Demand;var referenceProject=upstream.ReferenceProject;
        MonthlyValues<EnergyKWh> Light(ZoneId id)=>V(m=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*project.UseZones.Single(z=>z.Id==id).ConditionedGrossFloorAreaSquareMetres*days[m]/profile.MonthlyUsageDays.AnnualSum);
        var district=design.Generator.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary;
        var heatInlet=V(m=>balances.Sum(z=>z.HeatingInlet[m]));
        var energy=(district?E.SettleDistrict(c.Equipment,design.Generator,dd,bf,profile.DailyDhwHeatDemandWhPerSquareMetre,room,hours,days,hd,weather,mean,heatInlet,c.UsefulDhw):
            E.Settle(c.Equipment,design.Generator,dd,bf,profile.DailyDhwHeatDemandWhPerSquareMetre,room,hours,days,hd,weather,mean,heatInlet,c.UsefulDhw)) with{HeatingBuffer=buffer};
        var carrier=district?H5050EnergyCarrier.DistrictHeatNonRenewable:design.Generator.Fuel==H5056BoilerFuel.Solid?H5050EnergyCarrier.SolidBiogenic:H5050EnergyCarrier.GaseousFossil;
        if(commonMixed)
        {
            // The complete hypothetical gas benchmark is retained for RH
            // service selection. Its DHW fuel is NOT the electric DHW benchmark.
            var benchmarkLedger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.SpaceHeating,carrier,energy.HeatingFuel,"REFERENCE/CONVENTIONAL/RH"),
                new(H5050EnergyUse.DomesticHotWater,carrier,energy.DhwFuel,"REFERENCE/CONVENTIONAL/hypothetical DHW"),
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,energy.Auxiliary,"REFERENCE/CONVENTIONAL/auxiliary")}).Freeze();
            var benchmarkScenario=design.UsesRealReferenceTransmission?
                (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate):
                (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate);
            const string note="Hypothetical conventional RH benchmark only. No mixed-service Zul energy posting.";
            var candidate=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(benchmarkScenario,benchmarkLedger,energy.Heb,
                MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,design.GrossAreaSquareMetres,false,note));
            Require(Enumerable.Range(0,12).All(m=>Near(candidate.FinalEnergyDemand[m],energy.Heb[m])&&
                Near(candidate.FinalEnergyDemand[m],benchmarkLedger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),"conventional reference gas carrier balance");
            return new(c,period,energy,candidate,Array.AsReadOnly(balances),note){ExecutedReferenceDemand=demand};
        }
        if(nwg)
        {
            var installed=run.OrdinaryDistrictStates!.Single().SharedCooling!.Generation.Machines.Single();
            var cdef=run.Request.CoolingDefinitions.Single();
            var fixedDx=cdef with{CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared,NominalCoolingCapacityKilowatts=installed.NominalCoolingCapacityKilowatts,
                GeneratorMachines=new[]{new H5058GeneratorMachineDefinition(installed.Id,installed.NominalCoolingCapacityKilowatts,cdef.SystemKind)}};
            var dx=new H5058CoolingCalculator().CalculateSharedDxComparison(referenceProject!,fixedDx,demand,upstream.PreBalance);
            Require(dx.Auxiliary is not null&&dx.PeriodChecks.All(x=>Math.Abs(x.UnallocatedKwh)<1e-7)&&dx.CapacityChecks.All(x=>x.MinimumShortfallKwh<1e-7)&&dx.Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error),"HF5 Zul installed-capacity comparative DX service incomplete");
            var cooling=dx.Auxiliary!.Final.MonthlyCoolingEnergyDemand;
            var lighting=V(m=>project.UseZones.Sum(z=>Light(z.Id)[m]));
            var bsb=new H5050OperationalElectricityCalculator().Calculate(project,profiles);
            var zledger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.SpaceHeating,carrier,energy.HeatingFuel,"ZUL/GEN/space heating"),new(H5050EnergyUse.DomesticHotWater,carrier,energy.DhwFuel,"ZUL/GEN/DHW"),
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,energy.Auxiliary,"ZUL/shared auxiliary"),
                new(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,cooling,installed.Id+"/ZUL installed-capacity DX comparator"),
                new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,lighting,"ZUL/H5059 benchmark"),new(H5050EnergyUse.OperationalElectricity,H5050EnergyCarrier.Electricity,bsb,"ZUL/H5050 BSB")}).Freeze();
            var zscenario=run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate;
            const string note="HF5 independently sized NWG district heating/DHW with storage and circulation, independent reference lighting; REF12H12 installed-capacity comparative DX, not independently sized statutory cooling plant.";
            var zresult=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(zscenario,zledger,energy.Heb,cooling,lighting,bsb,design.GrossAreaSquareMetres,false,note)) with{ExecutionProfileId="REF18D-HF5-NwgZulComparative-v1",CompletenessNote=note};
            Require(Enumerable.Range(0,12).All(m=>Near(zresult.FinalEnergyDemand[m],zledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))&&Near(zresult.FinalEnergyDemand[m],energy.Heb[m]+cooling[m]+lighting[m]+bsb[m])&&Near(zresult.PrimaryEnergyDemand[m],zledger.Flows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal))),"HF5 independent NWG Zul service/carrier closure");
            return new(c,period,energy,zresult,Array.AsReadOnly(balances),note){SharedCooling=dx};
        }
        var household=scope is null?new H5050HouseholdElectricityCalculator().Calculate(project,profiles):MonthlyValues<EnergyKWh>.Zero;var ledger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.SpaceHeating,carrier,energy.HeatingFuel,"ZUL/GEN/space heating"),new(H5050EnergyUse.DomesticHotWater,carrier,energy.DhwFuel,"ZUL/GEN/DHW"),new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,energy.Auxiliary,"ZUL/shared auxiliary"),new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,"ZUL/HHSB")}).Freeze();
        var scenario=design.UsesRealReferenceTransmission?
            (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate):
            (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate);
        var result=H5050PhysicalBoilerComparisonEnergy.Check(H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,energy.Heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,design.GrossAreaSquareMetres,false,"Shared reference comparative settlement only")),carrier) with{ExecutionProfileId=district?"REF18B-HF4-SharedDistrictReferenceComparison-v1":carrier==H5050EnergyCarrier.SolidBiogenic?"REF9P-SharedPelletReferenceComparison-v1":"REF9O-SharedReferenceComparison-v1"};
        return new(c,period,energy,result,Array.AsReadOnly(balances),c.Equipment.Heating.Source+"; B9 full active month; "+allocation.Source){ExecutedReferenceDemand=demand};
    }
}
