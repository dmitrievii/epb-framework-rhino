using IVANCALC.Eaw.Core.Model;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso13370;

namespace IVANCALC.Eaw.BuildingIntegration;

public sealed record EawUseContextDefinition(
    string ProfileId,
    double HeatingSetpointCelsius,
    double? CoolingSetpointCelsius,
    string Source,
    IReadOnlyList<string>? Diagnostics = null,
    EpbOccupancyOperatingProfile? OperatingProfile = null,
    string? OperatingProfileSource = null,
    bool HeatingSetpointIsOverride = false,
    bool CoolingSetpointIsOverride = false)
{
    /// <summary>Full area-independent B 8110-5 source profile retained for per-zone materialization.</summary>
    public ResolvedUsageProfile? Profile { get; init; }

    /// <summary>Optional project overrides layered on top of the source profile identity.</summary>
    public UsageProfileOverrides? ProfileOverrides { get; init; }
    public double? OccupancyAreaSquareMetresPerPerson { get; init; }
    public double? PollutantGenerationMicrogramsPerSecondPerSquareMetre { get; init; }
    public double? IndoorGuidelineMicrogramsPerCubicMetre { get; init; }
    public double? SupplyConcentrationMicrogramsPerCubicMetre { get; init; }
    public double? VentilationEffectiveness { get; init; }
    public string IndoorEnvironmentCategory { get; init; } = "II";
    public string ThermalMode { get; init; } = "MECHANICAL";
    public string VentilationMethod { get; init; } = "METHOD1";
    public string PollutionClass { get; init; } = "LPB2";

    /// <summary>
    /// Explicit project-only residential cooling internal-gain density [W/m²]. It is intentionally not
    /// a B 8110-5 profile default and is ignored by hourly profile-derived sensible gains.
    /// </summary>
    public double? ResidentialCoolingInternalGainsWattsPerSquareMetre { get; init; }
}


public sealed record EawGroundBoundaryConditionResolution(
    IReadOnlyList<double> MonthlyInternalTemperaturesCelsius,
    IReadOnlyList<double> MonthlyExternalTemperaturesCelsius,
    double AnnualInternalTemperatureCelsius,
    double AnnualExternalTemperatureCelsius,
    double InternalAmplitudeKelvin,
    double ExternalAmplitudeKelvin,
    double MinimumExternalTemperatureMonth,
    string InternalSource,
    string ExternalSource,
    bool Ready,
    IReadOnlyList<string> Diagnostics);

public sealed record EawGroundMonthlyAuditRow(
    int Month,
    double InternalTemperatureCelsius,
    double ExternalTemperatureCelsius,
    double AnnualAverageHeatFlowWatts,
    double InternalPeriodicHeatFlowWatts,
    double ExternalPeriodicHeatFlowWatts,
    double AverageHeatFlowWatts,
    double? VirtualGroundTemperatureCelsius,
    double? InstantaneousDeltaTDiagnosticGroundCoefficientWattsPerKelvin,
    double AnnualDeltaTBasedGroundCoefficientWattsPerKelvin,
    double MonthlyTemperatureDifferenceKelvin);

public sealed record EawGroundHourlyHandoff(
    string GroundContactRegionId,
    EpbGroundContactType ContactType,
    double? EffectiveFloorResistanceSquareMetreKelvinPerWatt,
    double? GroundHalfMetreResistanceSquareMetreKelvinPerWatt,
    double? GroundHalfMetreArealHeatCapacityJoulesPerSquareMetreKelvin,
    double? VirtualLayerResistanceSquareMetreKelvinPerWatt,
    IReadOnlyList<double>? MonthlyVirtualGroundTemperaturesCelsius,
    double WallFloorPsiWattsPerMetreKelvin,
    bool Ready,
    IReadOnlyList<string> Diagnostics);

public sealed record EawGroundAuditCase(
    GroundContactRegionRecord Region,
    EpbGroundContactType ContactType,
    EpbGroundThermalPerformance SteadyPerformance,
    Iso13370PeriodicResult? PeriodicPerformance,
    EawGroundBoundaryConditionResolution BoundaryConditions,
    IReadOnlyList<EawGroundMonthlyAuditRow> MonthlyRows,
    EawGroundHourlyHandoff HourlyHandoff,
    string TypeSpecificReport,
    IReadOnlyList<string> Diagnostics);

public sealed record EawGroundAuditResult(
    IReadOnlyList<EawGroundAuditCase> Cases,
    IReadOnlyList<string> Diagnostics)
{
    public bool IsReady => Cases.Count > 0 && Cases.All(x => x.BoundaryConditions.Ready) && !Diagnostics.Any(x => x.StartsWith("ERROR:", StringComparison.Ordinal));
    public string Summary => GroundAuditMaterializer.Summary(this);
    public string MonthlyTable => GroundAuditMaterializer.MonthlyTable(this);
    public string Report => GroundAuditMaterializer.Report(this);
}

public static class GroundAuditMaterializer
{
    private const double RsiFloor = 0.17;
    private const double Rse = 0.04;

    public static EawGroundAuditResult Calculate(
        EawConstructionAssignment construction,
        EpbClimateDataset? climate = null,
        EawUseContextDefinition? use = null,
        IReadOnlyList<double>? monthlyInternalOverride = null,
        IReadOnlyList<double>? monthlyExternalOverride = null,
        double? minimumExternalTemperatureMonthOverride = null)
    {
        ArgumentNullException.ThrowIfNull(construction);
        var diagnostics = new List<string>();
        var model = construction.BuildingModel;
        if (model is null) throw new InvalidOperationException("Construction Assignment has no Building Model. Ground Audit requires analytical GroundContactRegions.");
        if (model.GroundContactRegions.Count == 0)
            return new EawGroundAuditResult(Array.Empty<EawGroundAuditCase>(), new[]{"NO_GROUND_CONTACT_REGIONS"});

        var boundary = ResolveBoundaryConditions(climate,use,monthlyInternalOverride,monthlyExternalOverride,minimumExternalTemperatureMonthOverride);
        var cases = new List<EawGroundAuditCase>();
        foreach (var region in model.GroundContactRegions.OrderBy(x=>x.GroundContactRegionId,StringComparer.Ordinal))
            cases.Add(CalculateCase(construction,region,boundary));
        return new EawGroundAuditResult(cases,diagnostics);
    }

    /// <summary>
    /// Mixed-use automatic ground materialization. Each analytical ground region is resolved from the
    /// use criteria of the zones that own it. If one region spans zones with different heating/cooling
    /// criteria, the route fails closed; no averaged internal boundary condition is invented.
    /// </summary>
    public static EawGroundAuditResult Calculate(
        EawConstructionAssignment construction,
        EpbClimateDataset climate,
        IReadOnlyDictionary<string,EawUseContextDefinition> useByZoneId,
        double? minimumExternalTemperatureMonthOverride = null)
    {
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(useByZoneId);
        var model = construction.BuildingModel ?? throw new InvalidOperationException("Construction Assignment has no Building Model. Ground Audit requires analytical GroundContactRegions.");
        if (model.GroundContactRegions.Count == 0)
            return new EawGroundAuditResult(Array.Empty<EawGroundAuditCase>(), new[]{"NO_GROUND_CONTACT_REGIONS"});

        var diagnostics = new List<string>();
        var cases = new List<EawGroundAuditCase>();
        foreach (var region in model.GroundContactRegions.OrderBy(x => x.GroundContactRegionId, StringComparer.Ordinal))
        {
            var ownerIds = region.ZoneIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var uses = ownerIds.Where(useByZoneId.ContainsKey).Select(z => useByZoneId[z]).ToArray();
            foreach (var missing in ownerIds.Where(z => !useByZoneId.ContainsKey(z)))
                diagnostics.Add($"ERROR:GROUND_USE_OWNER_MISSING:{region.GroundContactRegionId}:{missing}");
            if (uses.Length == 0)
            {
                diagnostics.Add($"ERROR:GROUND_REGION_HAS_NO_USE_OWNER:{region.GroundContactRegionId}");
                continue;
            }

            var reference = uses[0];
            var conflicting = uses.Skip(1).FirstOrDefault(u =>
                Math.Abs(u.HeatingSetpointCelsius - reference.HeatingSetpointCelsius) > 1e-9 ||
                !NullableNearlyEqual(u.CoolingSetpointCelsius, reference.CoolingSetpointCelsius));
            if (conflicting is not null)
            {
                diagnostics.Add($"ERROR:GROUND_REGION_MULTI_USE_CRITERIA_AMBIGUOUS:{region.GroundContactRegionId}:zones={string.Join(",", ownerIds)}");
                continue;
            }

            var boundary = ResolveBoundaryConditions(climate, reference, null, null, minimumExternalTemperatureMonthOverride);
            cases.Add(CalculateCase(construction, region, boundary));
        }
        return new EawGroundAuditResult(cases, diagnostics);
    }

    /// <summary>
    /// ISO 13370 monthly ground contract from measured/normative 12-month SITE climate;
    /// no hourly EpbClimateDataset or fabricated weather chronology. Each ground region
    /// keeps one explicit owning use profile, just like the EPW monthly audit route.
    /// </summary>
    public static EawGroundAuditResult CalculateFromMonthlySiteClimate(
        EawConstructionAssignment construction,
        IReadOnlyList<double> monthlyExternalCelsius,
        IReadOnlyDictionary<string,EawUseContextDefinition> useByZoneId)
    {
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(monthlyExternalCelsius);
        ArgumentNullException.ThrowIfNull(useByZoneId);
        if(monthlyExternalCelsius.Count!=12 || monthlyExternalCelsius.Any(x=>!double.IsFinite(x)))
            throw new InvalidOperationException("R7G-R2-GROUND-HOLD: monthly site outdoor temperatures must have 12 finite values.");
        var model=construction.BuildingModel ?? throw new InvalidOperationException("R7G-R2-GROUND-HOLD: Building Model missing.");
        var cases=new List<EawGroundAuditCase>();
        var diagnostics=new List<string>();
        foreach(var region in model.GroundContactRegions.OrderBy(r=>r.GroundContactRegionId,StringComparer.Ordinal))
        {
            var owners=region.ZoneIds.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var uses=owners.Where(useByZoneId.ContainsKey).Select(x=>useByZoneId[x]).ToArray();
            if(uses.Length!=owners.Length || uses.Length==0)
            {
                diagnostics.Add("ERROR:R7G_R2_GROUND_USE_MISSING:"+region.GroundContactRegionId);
                continue;
            }
            var use=uses[0];
            if(uses.Skip(1).Any(u=>Math.Abs(u.HeatingSetpointCelsius-use.HeatingSetpointCelsius)>1e-9 ||
                                    !NullableNearlyEqual(u.CoolingSetpointCelsius,use.CoolingSetpointCelsius)))
            {
                diagnostics.Add("ERROR:R7G_R2_GROUND_MULTIPLE_USE_CRITERIA:"+region.GroundContactRegionId);
                continue;
            }
            var heating=use.HeatingSetpointCelsius;
            var cooling=use.CoolingSetpointCelsius;
            var annual=cooling.HasValue?(heating+cooling.Value)/2d:heating;
            var amplitude=cooling.HasValue?Math.Abs(cooling.Value-heating)/2d:0d;
            var monthlyInternal=Enumerable.Range(1,12).Select(m=>Iso13370Equations.C1MonthlyInternalTemperature(annual,amplitude,m,1)).ToArray();
            var boundary=ResolveBoundaryConditions(null,use,monthlyInternal,monthlyExternalCelsius,
                Array.IndexOf(monthlyExternalCelsius.ToArray(),monthlyExternalCelsius.Min())+1);
            cases.Add(CalculateCase(construction,region,boundary));
        }
        return new EawGroundAuditResult(cases,diagnostics);
    }

    private static bool NullableNearlyEqual(double? a, double? b)
    {
        if (a.HasValue != b.HasValue) return false;
        return !a.HasValue || Math.Abs(a.Value - b!.Value) <= 1e-9;
    }

    public static EawGroundBoundaryConditionResolution ResolveBoundaryConditions(
        EpbClimateDataset? climate,
        EawUseContextDefinition? use,
        IReadOnlyList<double>? monthlyInternalOverride,
        IReadOnlyList<double>? monthlyExternalOverride,
        double? minimumExternalTemperatureMonthOverride)
    {
        var d = new List<string>();
        if ((monthlyInternalOverride is null) != (monthlyExternalOverride is null))
            throw new ArgumentException("Monthly internal/external overrides must be supplied together; mixed automatic/manual ground boundary resolution is not allowed.");

        double[] ti;
        double[] te;
        string tiSrc,teSrc;
        if(monthlyInternalOverride is not null && monthlyExternalOverride is not null)
        {
            if(monthlyInternalOverride.Count!=12 || monthlyExternalOverride.Count!=12) throw new ArgumentException("Ground monthly overrides require exactly 12 values each.");
            ti=monthlyInternalOverride.ToArray(); te=monthlyExternalOverride.ToArray();
            tiSrc=teSrc="EXPLICIT_MONTHLY_OVERRIDE";
        }
        else
        {
            if(use is null)
                return new EawGroundBoundaryConditionResolution(Array.Empty<double>(),Array.Empty<double>(),0,0,0,0,1,"UNRESOLVED","UNRESOLVED",false,new[]{"USE_CONTEXT_REQUIRED_FOR_AUTOMATIC_INTERNAL_REFERENCE"});
            if(climate is null)
                return new EawGroundBoundaryConditionResolution(Array.Empty<double>(),Array.Empty<double>(),0,0,0,0,1,"UNRESOLVED","UNRESOLVED",false,new[]{"CLIMATE_REQUIRED_FOR_AUTOMATIC_EXTERNAL_REFERENCE"});
            te = MonthlyMeans(climate,out var missing);
            if(missing.Count>0)
                return new EawGroundBoundaryConditionResolution(Array.Empty<double>(),te,0,0,0,0,1,"UNRESOLVED","CLIMATE_MONTHLY_MEAN_DRY_BULB",false,new[]{"PENDING_FULL_YEAR_CLIMATE; missing months="+string.Join(",",missing)});
            var h=use.HeatingSetpointCelsius;
            var c=use.CoolingSetpointCelsius;
            var annual=c.HasValue ? 0.5*(h+c.Value) : h;
            var amp=c.HasValue ? 0.5*Math.Abs(c.Value-h) : 0d;
            // ISO 13370 Annex-C reference internal sinusoid; τ=1 is a deterministic reference phase.
            ti=Enumerable.Range(1,12).Select(m=>Iso13370Equations.C1MonthlyInternalTemperature(annual,amp,m,1)).ToArray();
            tiSrc="EN16798_CRITERIA_TO_ISO13370_C1"; teSrc="CLIMATE_MONTHLY_MEAN_DRY_BULB";
            d.Add("Internal monthly temperatures are ISO13370 preprocessing reference temperatures derived from heating/cooling criteria; they are not calculated indoor-result temperatures.");
        }
        var tiAn=ti.Average(); var teAn=te.Average();
        var tiAmp=0.5*(ti.Max()-ti.Min()); var teAmp=0.5*(te.Max()-te.Min());
        var tau=minimumExternalTemperatureMonthOverride ?? (Array.IndexOf(te,te.Min())+1);
        return new EawGroundBoundaryConditionResolution(ti,te,tiAn,teAn,tiAmp,teAmp,tau,tiSrc,teSrc,true,d);
    }

    private static EawGroundAuditCase CalculateCase(EawConstructionAssignment c, GroundContactRegionRecord region, EawGroundBoundaryConditionResolution boundary)
    {
        var diag=new List<string>();
        var ov=c.GroundOverride;
        var type=ov?.ContactType ?? (region.MeanBasementDepthM<=1e-9 ? EpbGroundContactType.SlabOnGround : throw new InvalidOperationException($"Ground region '{region.GroundContactRegionId}' has z={region.MeanBasementDepthM:0.###} m. Connect Ground Override to select HEATED/UNHEATED/PARTLY_HEATED basement semantics."));
        var ground=ov?.GroundProperties ?? Iso13370Calculator.GroundPropertiesFromTable(EpbGroundSoilCategory.SandOrGravel);
        if(ov?.GroundProperties is null) diag.Add("DEFAULT: ISO 13370 §6.4.1 / Table 7 unknown ground type → Category 2 (sand or gravel).");
        var geometry=new EpbGroundContactGeometry(region.FloorAreaM2,region.ExposedPerimeterM,region.FloorElevationM,region.GroundElevationM,region.MeanBasementDepthM,Math.Max(0,region.FloorElevationM-region.GroundElevationM));
        var wallThickness=ResolveWallThickness(c,ov,region,diag);
        var psi=ResolvePsi(c,region,diag);
        var bridge=new EpbGroundThermalBridge(psi,EpbGroundThermalBridgeSourceKind.Explicit,null);
        var edge=SelectBestEdgeCandidate(c,geometry,ground,wallThickness,bridge,diag);

        EpbGroundThermalPerformance steady;
        Iso13370PeriodicResult? periodic=null;
        string details;
        switch(type)
        {
            case EpbGroundContactType.SlabOnGround:
            {
                var floor=RequireOpaque(c,EawConstructionRole.GroundFloor);
                var rf=floor.ThermalPerformance.Downward.ComponentResistanceSquareMetreKelvinPerWatt;
                var input=new Iso13370SlabOnGroundInput(geometry,ground,wallThickness,rf,RsiFloor,Rse,bridge,edge);
                steady=Iso13370Calculator.CalculateSlabOnGround(input);
                if(boundary.Ready) periodic=Iso13370Calculator.CalculateSlabMonthly(input,Climate(boundary));
                var lambda=ground.ThermalConductivityWattsPerMetreKelvin;
                var df=Iso13370Equations.Eq3SlabEquivalentThickness(wallThickness,lambda,RsiFloor,rf,Rse);
                var b=geometry.CharacteristicDimensionMetres;
                if(df<b)
                {
                    var uModerate=Iso13370Equations.Eq4SlabUValueModerate(b,df,lambda);
                    details=$"df;sog={df:R}; B={b:R}; Eq4={uModerate:R}; Eq5=N/A (df < B); applicable=Eq4; Uf;sog={steady.ThermalTransmittanceWattsPerSquareMetreKelvin:R}";
                }
                else
                {
                    var uWell=Iso13370Equations.Eq5SlabUValueWellInsulated(b,df,lambda);
                    details=$"df;sog={df:R}; B={b:R}; Eq4=N/A (df >= B); Eq5={uWell:R}; applicable=Eq5; Uf;sog={steady.ThermalTransmittanceWattsPerSquareMetreKelvin:R}";
                }
                break;
            }
            case EpbGroundContactType.SuspendedFloor:
            {
                var floor=RequireOpaque(c,EawConstructionRole.GroundFloor);
                var uFloor=floor.ThermalPerformance.Downward.ThermalTransmittanceWattsPerSquareMetreKelvin;
                var rg=ov?.GroundBaseInsulationResistanceSquareMetreKelvinPerWatt ?? 0d;
                var uw=ov?.UnderfloorWallThermalTransmittanceWattsPerSquareMetreKelvin ?? RequireOpaque(c,EawConstructionRole.ExternalWall).ThermalPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin;
                var open=ov?.VentilationOpeningAreaSquareMetresPerPerimeterMetre ?? 0d;
                var wind=ov?.WindSpeedMetresPerSecond ?? 4d;
                var fw=ov?.WindShieldingFactor ?? Iso13370Tables.WindShieldingFactor(2);
                if(ov?.WindShieldingFactor is null) diag.Add("DEFAULT: ISO 13370 Annex-B wind shielding Category 2 → fw=0.05.");
                var input=new Iso13370SuspendedFloorInput(geometry,ground,wallThickness,uFloor,rg,uw,open,wind,fw,bridge);
                steady=Iso13370Calculator.CalculateSuspendedFloor(input);
                if(boundary.Ready) periodic=PeriodicSuspended(input,steady,boundary);
                details=$"Uf,sus={uFloor:R}; Rg={rg:R}; Uw,underfloor={uw:R}; Ufg,sus={steady.ThermalTransmittanceWattsPerSquareMetreKelvin:R}; fw={fw:R}";
                break;
            }
            case EpbGroundContactType.HeatedBasement:
            {
                var f=RequireOpaque(c,EawConstructionRole.GroundFloor); var w=RequireOpaque(c,EawConstructionRole.GroundWall);
                var input=new Iso13370HeatedBasementInput(geometry,ground,wallThickness,f.ThermalPerformance.Downward.ComponentResistanceSquareMetreKelvinPerWatt,w.ThermalPerformance.Horizontal.ComponentResistanceSquareMetreKelvinPerWatt,bridge);
                steady=Iso13370Calculator.CalculateHeatedBasement(input);
                if(boundary.Ready) periodic=PeriodicHeatedBasement(input,steady,boundary);
                details="Heated basement §7.3; "+string.Join("; ",steady.Diagnostics);
                break;
            }
            case EpbGroundContactType.UnheatedBasement:
            {
                var f=RequireOpaque(c,EawConstructionRole.GroundFloor); var w=RequireOpaque(c,EawConstructionRole.GroundWall);
                var env=new Iso13370HeatedBasementInput(geometry,ground,wallThickness,f.ThermalPerformance.Downward.ComponentResistanceSquareMetreKelvinPerWatt,w.ThermalPerformance.Horizontal.ComponentResistanceSquareMetreKelvinPerWatt,bridge);
                var ufInt=ov?.FloorBetweenInternalAndBasementThermalTransmittanceWattsPerSquareMetreKelvin ?? RequireOpaque(c,EawConstructionRole.FloorOverUnconditionedSpace).ThermalPerformance.Downward.ThermalTransmittanceWattsPerSquareMetreKelvin;
                var h=ov?.BasementWallHeightAboveGroundMetres ?? Math.Max(0,geometry.FloorHeightAboveGroundMetres);
                var uAbove=ov?.BasementWallAboveGroundThermalTransmittanceWattsPerSquareMetreKelvin ?? w.ThermalPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin;
                var n=ov?.BasementVentilationAirChangesPerHour ?? 0.30;
                if(ov?.BasementVentilationAirChangesPerHour is null) diag.Add("DEFAULT: ISO 13370 §7.4 unheated-basement ventilation n=0.30 1/h.");
                var vol=ov?.BasementAirVolumeCubicMetres ?? Math.Max(0,geometry.AreaSquareMetres*geometry.BasementDepthMetres);
                var input=new Iso13370UnheatedBasementInput(env,ufInt,h,uAbove,n,vol);
                steady=Iso13370Calculator.CalculateUnheatedBasement(input);
                if(boundary.Ready) periodic=PeriodicUnheatedBasement(input,steady,boundary);
                details=$"Unheated basement §7.4; Ufloor,int-basement={ufInt:R}; n={n:R}; V={vol:R}";
                break;
            }
            case EpbGroundContactType.PartlyHeatedBasement:
            {
                var frac=ov?.HeatedGroundFraction;
                if(!(frac is >=0 and <=1)) throw new InvalidOperationException("PARTLY_HEATED_BASEMENT requires explicit Heated Ground Fraction in [0,1].");
                var partlyOverride=ov ?? throw new InvalidOperationException("PARTLY_HEATED_BASEMENT requires Ground Override.");
                var heatedOverride=partlyOverride with { ContactType=EpbGroundContactType.HeatedBasement };
                var unheatedOverride=partlyOverride with { ContactType=EpbGroundContactType.UnheatedBasement };
                var ch=c with { GroundOverride=heatedOverride };
                var cu=c with { GroundOverride=unheatedOverride };
                var hCase=CalculateCase(ch,region,boundary); var uCase=CalculateCase(cu,region,boundary);
                var fH=frac.Value; var fU=1-fH;
                var u=fH*hCase.SteadyPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin+fU*uCase.SteadyPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin;
                var hg=(hCase.SteadyPerformance.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin??0)*fH+(uCase.SteadyPerformance.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin??0)*fU;
                steady=hCase.SteadyPerformance with { ContactType=EpbGroundContactType.PartlyHeatedBasement,ThermalTransmittanceWattsPerSquareMetreKelvin=u,SteadyStateGroundHeatTransferCoefficientWattsPerKelvin=hg,Diagnostics=hCase.SteadyPerformance.Diagnostics.Concat(uCase.SteadyPerformance.Diagnostics).Append($"Procedure7.5 heated fraction={fH:R}").ToArray() };
                if(boundary.Ready && hCase.PeriodicPerformance is not null && uCase.PeriodicPerformance is not null)
                {
                    var hp=hCase.PeriodicPerformance; var up=uCase.PeriodicPerformance;
                    periodic=new Iso13370PeriodicResult(hp.InternalPeriodicCoefficientWattsPerKelvin*fH+up.InternalPeriodicCoefficientWattsPerKelvin*fU,hp.ExternalPeriodicCoefficientWattsPerKelvin*fH+up.ExternalPeriodicCoefficientWattsPerKelvin*fU,hp.AlphaMonths,hp.BetaMonths,hp.PenetrationDepthMetres,
                        hp.MonthlyHeatFlowWatts.Zip(up.MonthlyHeatFlowWatts,(a,b)=>a*fH+b*fU).ToArray(),hp.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin.Zip(up.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin,(a,b)=>a*fH+b*fU).ToArray(),hp.HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin*fH+up.HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin*fU,hp.CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin*fH+up.CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin*fU);
                }
                details=$"Partly heated basement §7.5; heated fraction={fH:R}; combined U={u:R}";
                break;
            }
            default: throw new ArgumentOutOfRangeException();
        }

        var monthly=BuildMonthlyRows(geometry,steady,periodic,boundary,psi);
        var handoff=BuildHourlyHandoff(region,type,steady,ground,monthly,psi,diag,c);
        return new EawGroundAuditCase(region,type,steady,periodic,boundary,monthly,handoff,details,diag.Concat(steady.Diagnostics).ToArray());
    }

    private static Iso13370PeriodicResult PeriodicSuspended(Iso13370SuspendedFloorInput input,EpbGroundThermalPerformance steady,EawGroundBoundaryConditionResolution b)
    {
        var lambda=input.Ground.ThermalConductivityWattsPerMetreKelvin; var delta=Iso13370Equations.H1PeriodicPenetrationDepth(lambda,input.Ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin);
        var B=input.Geometry.CharacteristicDimensionMetres; var dg=Iso13370Equations.Eq9SuspendedGroundEquivalentThickness(input.WallThicknessMetres,lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.GroundBaseInsulationResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var ux=Iso13370Equations.Eq11UnderfloorExternalExchangeUValue(input.Geometry.FloorHeightAboveGroundMetres,input.UnderfloorWallThermalTransmittanceWattsPerSquareMetreKelvin,B,input.VentilationOpeningAreaSquareMetresPerPerimeterMetre,input.WindSpeedMetresPerSecond,input.WindShieldingFactor);
        var hpi=Iso13370Equations.H6SuspendedInternalPeriodicCoefficient(input.Geometry.AreaSquareMetres,input.SuspendedFloorThermalTransmittanceWattsPerSquareMetreKelvin,lambda,delta,ux);
        var hpe=Iso13370Equations.H7SuspendedExternalPeriodicCoefficient(input.Geometry.AreaSquareMetres,input.Geometry.ExposedPerimeterMetres,input.SuspendedFloorThermalTransmittanceWattsPerSquareMetreKelvin,lambda,delta,dg,ux);
        return PeriodicFromCoefficients(steady,hpi,hpe,delta,Iso13370Tables.PhaseDifferenceTableH2("suspended_floor"),b);
    }

    private static Iso13370PeriodicResult PeriodicHeatedBasement(Iso13370HeatedBasementInput input,EpbGroundThermalPerformance steady,EawGroundBoundaryConditionResolution b)
    {
        var lambda=input.Ground.ThermalConductivityWattsPerMetreKelvin; var delta=Iso13370Equations.H1PeriodicPenetrationDepth(lambda,input.Ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin); var z=input.Geometry.BasementDepthMetres;
        var df=Iso13370Equations.Eq12BasementFloorEquivalentThickness(input.WallThicknessMetres,lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.BasementFloorResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var dw=Iso13370Equations.Eq15BasementWallEquivalentThickness(lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.BasementWallResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var hpi=Iso13370Equations.H8HeatedBasementInternalPeriodicCoefficient(input.Geometry.AreaSquareMetres,input.Geometry.ExposedPerimeterMetres,z,lambda,df,dw,delta);
        var hpe=Iso13370Equations.H9HeatedBasementExternalPeriodicCoefficient(input.Geometry.ExposedPerimeterMetres,z,lambda,delta,df,dw);
        return PeriodicFromCoefficients(steady,hpi,hpe,delta,Iso13370Tables.PhaseDifferenceTableH2("basement_heated_or_unheated"),b);
    }

    private static Iso13370PeriodicResult PeriodicUnheatedBasement(Iso13370UnheatedBasementInput input,EpbGroundThermalPerformance steady,EawGroundBoundaryConditionResolution b)
    {
        var g=input.GroundEnvelope; var lambda=g.Ground.ThermalConductivityWattsPerMetreKelvin; var delta=Iso13370Equations.H1PeriodicPenetrationDepth(lambda,g.Ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin); var z=g.Geometry.BasementDepthMetres;
        var df=Iso13370Equations.Eq12BasementFloorEquivalentThickness(g.WallThicknessMetres,lambda,g.InternalSurfaceResistanceSquareMetreKelvinPerWatt,g.BasementFloorResistanceSquareMetreKelvinPerWatt,g.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var hpi=Iso13370Equations.H10UnheatedBasementInternalPeriodicCoefficient(g.Geometry.AreaSquareMetres,g.Geometry.ExposedPerimeterMetres,z,lambda,delta,input.BasementWallHeightAboveGroundMetres,input.BasementWallAboveGroundUValue,input.VentilationRateAirChangesPerHour,input.BasementAirVolumeCubicMetres,input.FloorBetweenInternalAndBasementUValue);
        var hpe=Iso13370Equations.H11UnheatedBasementExternalPeriodicCoefficient(g.Geometry.AreaSquareMetres,g.Geometry.ExposedPerimeterMetres,z,lambda,delta,df,input.BasementWallHeightAboveGroundMetres,input.BasementWallAboveGroundUValue,input.VentilationRateAirChangesPerHour,input.BasementAirVolumeCubicMetres,input.FloorBetweenInternalAndBasementUValue);
        return PeriodicFromCoefficients(steady,hpi,hpe,delta,Iso13370Tables.PhaseDifferenceTableH2("basement_heated_or_unheated"),b);
    }

    private static Iso13370PeriodicResult PeriodicFromCoefficients(EpbGroundThermalPerformance steady,double hpi,double hpe,double delta,Iso13370PhaseDifference phase,EawGroundBoundaryConditionResolution b)
    {
        if(!steady.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.HasValue) throw new InvalidOperationException("Periodic ground audit requires resolved steady Hg.");
        var hg=steady.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.Value;
        var flows=Enumerable.Range(1,12).Select(m=>Iso13370Equations.C3MonthlyHeatFlowSinusoidal(hg,b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius,hpi,b.InternalAmplitudeKelvin,hpe,b.ExternalAmplitudeKelvin,m,b.MinimumExternalTemperatureMonth,phase.AlphaMonths,phase.BetaMonths)).ToArray();
        var mh=flows.Select(phi=>Iso13370Equations.C10MonthlyGroundHeatTransferCoefficient(phi,b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius)).ToArray();
        var heat=new[]{9,10,11,0,1,2}; var cool=new[]{3,4,5,6,7,8};
        var hAdj=Iso13370Equations.C11HeatingSeasonAdjustedGroundCoefficient(heat.Select(i=>mh[i]).ToArray(),heat.Select(i=>b.MonthlyInternalTemperaturesCelsius[i]).ToArray(),heat.Select(i=>b.MonthlyExternalTemperaturesCelsius[i]).ToArray(),b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius);
        var cAdj=Iso13370Equations.C12CoolingSeasonAdjustedGroundCoefficient(cool.Select(i=>mh[i]).ToArray(),cool.Select(i=>b.MonthlyInternalTemperaturesCelsius[i]).ToArray(),cool.Select(i=>b.MonthlyExternalTemperaturesCelsius[i]).ToArray(),b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius);
        return new(hpi,hpe,phase.AlphaMonths,phase.BetaMonths,delta,flows,mh,hAdj,cAdj);
    }

    private static IReadOnlyList<EawGroundMonthlyAuditRow> BuildMonthlyRows(EpbGroundContactGeometry g,EpbGroundThermalPerformance steady,Iso13370PeriodicResult? p,EawGroundBoundaryConditionResolution b,double psi)
    {
        if(!b.Ready || p is null) return Array.Empty<EawGroundMonthlyAuditRow>();
        var phiSteady=(steady.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin??0)*(b.AnnualInternalTemperatureCelsius-b.AnnualExternalTemperatureCelsius);
        var rows=new List<EawGroundMonthlyAuditRow>(12);
        for(int i=0;i<12;i++)
        {
            var month=i+1; var ti=b.MonthlyInternalTemperaturesCelsius[i]; var te=b.MonthlyExternalTemperaturesCelsius[i]; var phi=p.MonthlyHeatFlowWatts[i];
            var phiInt=-p.InternalPeriodicCoefficientWattsPerKelvin*b.InternalAmplitudeKelvin*Math.Cos(2*Math.PI*(month-b.MinimumExternalTemperatureMonth+p.AlphaMonths)/12.0);
            var phiExt= p.ExternalPeriodicCoefficientWattsPerKelvin*b.ExternalAmplitudeKelvin*Math.Cos(2*Math.PI*(month-b.MinimumExternalTemperatureMonth+p.BetaMonths)/12.0);
            double? vi=null;
            try{vi=Iso13370Equations.F2MonthlyVirtualGroundTemperature(ti,phi,g.ExposedPerimeterMetres,psi,b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius,g.AreaSquareMetres,steady.ThermalTransmittanceWattsPerSquareMetreKelvin);}catch{}
            var dt=ti-te; double? hgDiag=Math.Abs(dt)<0.05?null:phi/dt;
            rows.Add(new(month,ti,te,phiSteady,phiInt,phiExt,phi,vi,hgDiag,p.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin[i],dt));
        }
        return rows;
    }

    private static EawGroundHourlyHandoff BuildHourlyHandoff(GroundContactRegionRecord region,EpbGroundContactType type,EpbGroundThermalPerformance steady,EpbGroundProperties ground,IReadOnlyList<EawGroundMonthlyAuditRow> monthly,double psi,List<string> diag,EawConstructionAssignment c)
    {
        var hd=new List<string>();
        if(type is EpbGroundContactType.HeatedBasement or EpbGroundContactType.UnheatedBasement or EpbGroundContactType.PartlyHeatedBasement)
        {
            hd.Add("PENDING: basement hourly handoff must materialize basement floor and wall as distinct ISO52016 elements; combined effective U is not substituted as one floor element.");
            return new(region.GroundContactRegionId,type,steady.EffectiveFloorResistanceSquareMetreKelvinPerWatt,null,null,null,null,psi,false,hd);
        }
        if(monthly.Count!=12 || !steady.EffectiveFloorResistanceSquareMetreKelvinPerWatt.HasValue)
        {
            hd.Add("PENDING: full 12-month periodic ground result and effective floor resistance are required.");
            return new(region.GroundContactRegionId,type,steady.EffectiveFloorResistanceSquareMetreKelvinPerWatt,null,null,null,null,psi,false,hd);
        }
        var role=type==EpbGroundContactType.SuspendedFloor?EawConstructionRole.GroundFloor:EawConstructionRole.GroundFloor;
        var floor=RequireOpaque(c,role);
        var rFloor=floor.ThermalPerformance.Downward.ComponentResistanceSquareMetreKelvinPerWatt;
        var rg=Iso13370Equations.AnnexFGroundHalfMetreResistance(ground.ThermalConductivityWattsPerMetreKelvin);
        var kg=Iso13370Equations.AnnexFGroundHalfMetreArealHeatCapacity(ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin);
        double? rvi=null; try{rvi=Iso13370Equations.F1VirtualLayerResistance(steady.ThermalTransmittanceWattsPerSquareMetreKelvin,RsiFloor,rFloor,rg);}catch(Exception ex){hd.Add("PENDING: "+ex.Message);}
        var vi=monthly.Select(x=>x.VirtualGroundTemperatureCelsius??double.NaN).ToArray();
        var ready=rvi.HasValue && vi.All(double.IsFinite);
        if(!ready) hd.Add("Annex-F handoff is fail-closed because Rvi or monthly virtual-ground temperatures are unresolved.");
        return new(region.GroundContactRegionId,type,steady.EffectiveFloorResistanceSquareMetreKelvinPerWatt,rg,kg,rvi,vi,psi,ready,hd);
    }

    private static double ResolveWallThickness(EawConstructionAssignment c,EawGroundOverrideDefinition? ov,GroundContactRegionRecord region,List<string> d)
    {
        if(ov?.WallThicknessMetres is >0) return ov.WallThicknessMetres.Value;
        if(c.TryGetOpaque(EawConstructionRole.GroundWall,out var gw))
        {
            if(gw.Construction is not null){d.Add("dw,e resolved from Ground Wall physical construction layers."); return gw.Construction.Layers.Sum(x=>x.ThicknessMetres);}
            if(gw.NominalThicknessMetres is >0){d.Add($"dw,e resolved from Ground Wall nominal thickness ({gw.NominalThicknessSource}); no material-layer stack was invented.");return gw.NominalThicknessMetres.Value;}
        }
        if(Math.Abs(region.MeanBasementDepthM)<1e-9 && c.TryGetOpaque(EawConstructionRole.ExternalWall,out var ew))
        {
            if(ew.Construction is not null){d.Add("dw,e resolved from External Wall physical construction layers because z=0."); return ew.Construction.Layers.Sum(x=>x.ThicknessMetres);}
            if(ew.NominalThicknessMetres is >0){d.Add($"dw,e resolved from External Wall nominal thickness because z=0 ({ew.NominalThicknessSource}); no material-layer stack was invented.");return ew.NominalThicknessMetres.Value;}
        }
        throw new InvalidOperationException("Wall thickness dw,e unresolved. Supply a physical Ground/External Wall construction, a U-only construction with Nominal Thickness, or Ground Override wall thickness.");
    }

    private static double ResolvePsi(EawConstructionAssignment c,GroundContactRegionRecord region,List<string> d)
    {
        var matches=c.LinearThermalBridges.Where(x=>x.Performance.Topology==EpbThermalBridgeTopology.GroundFloorExternalWall && (x.ResolvedZoneIds.Count==0 || x.ResolvedZoneIds.Any(z=>region.ZoneIds.Contains(z,StringComparer.Ordinal)))).ToArray();
        if(matches.Length==0){d.Add("Ψwf not assigned; explicit zero is used for this audit and reported as project simplification.");return 0;}
        var l=matches.Sum(x=>x.Performance.LengthMetres); if(l<=0) return 0;
        var conductance=matches.Sum(x=>x.Performance.ConductanceWattsPerKelvin);
        var psi=conductance/Math.Max(region.ExposedPerimeterM,1e-12);
        d.Add($"Ψwf equivalent = Σ(l·ψ)/P = {psi:R} W/(mK); source bridges={matches.Length}.");
        return psi;
    }

    private static EpbGroundEdgeInsulation? SelectBestEdgeCandidate(EawConstructionAssignment c,EpbGroundContactGeometry g,EpbGroundProperties ground,double wallThickness,EpbGroundThermalBridge bridge,List<string> d)
    {
        var candidates=c.GroundOverride?.EdgeInsulationAlternatives?.Where(x=>x.Kind!=EpbGroundEdgeInsulationKind.None).ToArray()??Array.Empty<EpbGroundEdgeInsulation>();
        if(candidates.Length==0) return null;
        var floor=RequireOpaque(c,EawConstructionRole.GroundFloor); var rf=floor.ThermalPerformance.Downward.ComponentResistanceSquareMetreKelvinPerWatt;
        var scored=new List<(EpbGroundEdgeInsulation Edge,double U)>();
        foreach(var e in candidates){var p=Iso13370Calculator.CalculateSlabOnGround(new(g,ground,wallThickness,rf,RsiFloor,Rse,bridge,e));scored.Add((e,p.ThermalTransmittanceWattsPerSquareMetreKelvin));}
        var best=scored.OrderBy(x=>x.U).First(); d.Add($"Annex-D alternatives={candidates.Length}; selected {best.Edge.Kind} D={best.Edge.WidthOrDepthMetres:R} m (minimum U, no summation)."); return best.Edge;
    }

    private static EawAssignedOpaqueConstruction RequireOpaque(EawConstructionAssignment c,EawConstructionRole role) => c.TryGetOpaque(role,out var x)?x:throw new InvalidOperationException($"Ground route requires construction role '{role}'.");
    private static Iso13370MonthlyClimateInput Climate(EawGroundBoundaryConditionResolution b)=>new(b.MonthlyInternalTemperaturesCelsius,b.MonthlyExternalTemperaturesCelsius,b.AnnualInternalTemperatureCelsius,b.AnnualExternalTemperatureCelsius,b.InternalAmplitudeKelvin,b.ExternalAmplitudeKelvin,b.MinimumExternalTemperatureMonth);

    private static double[] MonthlyMeans(EpbClimateDataset climate,out List<int> missing)
    {
        var groups=climate.Samples.GroupBy(x=>x.Timestamp.Month).ToDictionary(x=>x.Key,x=>x.Average(y=>y.DryBulbTemperatureC));
        missing=Enumerable.Range(1,12).Where(m=>!groups.ContainsKey(m)).ToList();
        return Enumerable.Range(1,12).Select(m=>groups.TryGetValue(m,out var v)?v:double.NaN).ToArray();
    }

    public static string Summary(EawGroundAuditResult result)
    {
        var lines=new List<string>{"Ground Audit — ISO 13370"};
        foreach(var c in result.Cases) lines.Add($"{c.Region.GroundContactRegionId}: {c.ContactType}; A={c.Region.FloorAreaM2:0.###} m²; P={c.Region.ExposedPerimeterM:0.###} m; B={c.SteadyPerformance.CharacteristicDimensionMetres:0.###} m; U={c.SteadyPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin:0.####} W/(m²K); Hg={(c.SteadyPerformance.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin?.ToString("0.###")??"N/A")} W/K; hourly handoff={(c.HourlyHandoff.Ready?"READY":"PENDING")}");
        return string.Join(Environment.NewLine,lines);
    }

    public static string MonthlyTable(EawGroundAuditResult result)
    {
        var lines=new List<string>{"Region | m | θint,m | θe,m | Φsteady | Φper,int | Φper,e | Φm | θvi,m | Hg,m diagnostic | Hg;an;m | Δθm"};
        foreach(var c in result.Cases) foreach(var r in c.MonthlyRows) lines.Add($"{c.Region.GroundContactRegionId} | {r.Month} | {r.InternalTemperatureCelsius:0.###} | {r.ExternalTemperatureCelsius:0.###} | {r.AnnualAverageHeatFlowWatts:0.###} | {r.InternalPeriodicHeatFlowWatts:0.###} | {r.ExternalPeriodicHeatFlowWatts:0.###} | {r.AverageHeatFlowWatts:0.###} | {(r.VirtualGroundTemperatureCelsius?.ToString("0.###")??"N/A")} | {(r.InstantaneousDeltaTDiagnosticGroundCoefficientWattsPerKelvin?.ToString("0.###")??"N/A")} | {r.AnnualDeltaTBasedGroundCoefficientWattsPerKelvin:0.###} | {r.MonthlyTemperatureDifferenceKelvin:0.###}");
        return string.Join(Environment.NewLine,lines);
    }

    public static string Report(EawGroundAuditResult result)
    {
        var lines=new List<string>{Summary(result)};
        foreach(var c in result.Cases)
        {
            var p=c.PeriodicPerformance; var h=c.HourlyHandoff;
            lines.Add($"\n[{c.Region.GroundContactRegionId}] {c.ContactType}");
            lines.Add($"Geometry: A={c.Region.FloorAreaM2:R}; P={c.Region.ExposedPerimeterM:R}; dw,e resolved in diagnostics; h={Math.Max(0,c.Region.FloorElevationM-c.Region.GroundElevationM):R}; z={c.Region.MeanBasementDepthM:R}");
            lines.Add(c.TypeSpecificReport);
            lines.Add($"Periodic: Hpi={(p?.InternalPeriodicCoefficientWattsPerKelvin.ToString("R")??"N/A")}; Hpe={(p?.ExternalPeriodicCoefficientWattsPerKelvin.ToString("R")??"N/A")}; alpha={(p?.AlphaMonths.ToString("R")??"N/A")}; beta={(p?.BetaMonths.ToString("R")??"N/A")}; delta={(p?.PenetrationDepthMetres.ToString("R")??"N/A")}");
            lines.Add($"Hourly handoff: {(h.Ready?"READY":"PENDING")}; Rf,eff={h.EffectiveFloorResistanceSquareMetreKelvinPerWatt}; Rg={h.GroundHalfMetreResistanceSquareMetreKelvinPerWatt}; κg={h.GroundHalfMetreArealHeatCapacityJoulesPerSquareMetreKelvin}; Rvi={h.VirtualLayerResistanceSquareMetreKelvinPerWatt}");
            lines.Add($"Boundary source: internal={c.BoundaryConditions.InternalSource}; external={c.BoundaryConditions.ExternalSource}; τ={c.BoundaryConditions.MinimumExternalTemperatureMonth:R}");
            lines.AddRange(c.Diagnostics.Select(x=>"Diagnostic: "+x)); lines.AddRange(h.Diagnostics.Select(x=>"Handoff: "+x));
        }
        lines.Add("\n"+MonthlyTable(result));
        return string.Join(Environment.NewLine,lines);
    }
}
