using IVANCALC.Analysis.Contracts;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Iso52010;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// P3 non-certifying, genuine MONTHLY SIA-demand path. There is no ISO 52016 hourly thermal
/// solver call anywhere in this type. Physics inputs (U, area, capacity, actual owned airflow,
/// monthly weather and solar) are resolved before the country-neutral monthly utilization kernel.
/// Heat/cold needs remain useful energy: this class never calculates purchased carrier energy.
/// </summary>
public static class Sia2024CanonicalMonthlyThermalSolver
{
    public const string ProfileId="M2-ISO52016-MONTHLY-SIA2024-CANONICAL-P3";

    /// <summary>HF4 explicit zero-normal-flux cases. Unknown conditions,
    /// ordinary interzone connections and ground/outdoor boundaries cannot
    /// borrow this shortcut to bypass an unowned monthly temperature.</summary>
    public static bool IsAdiabaticMonthlyBoundary(BoundaryConditionKind condition,ThermalBoundaryTreatment treatment)
        => treatment==ThermalBoundaryTreatment.Adiabatic &&
           (condition is BoundaryConditionKind.InteriorUnmodelledSpace or BoundaryConditionKind.AdjacentBuilding);

    // The B 8110 Table 18 reference is already the source of the AT monthly control.
    // Reuse the *same* read-only source for SIA non-certifying monthly research rather
    // than approximating an hourly irradiance/temperature hysteresis simulation.
    private static readonly B8110SolarFactorCatalog MonthlyActivationCatalog = new();

    /// <summary>
    /// Fixed shading is materialized by the same existing geometry-first monthly source
    /// used by the AT bridge. A missing or invalid factor MUST NOT silently mean Fs=1.
    /// Movable protection is resolved separately from the source-declared monthly
    /// activation model. Permanent obstructions and movable-device control are independent.
    /// </summary>
    public static (double HeatingFactor, double CoolingFactor) ResolveMonthlyFixedShading(
        string openingId,
        EawWindowEnvelopeOverride? windowOverride,
        IReadOnlyDictionary<string, (double HeatingFactor, double CoolingFactor)>? resolvedFactors)
    {
        if(resolvedFactors is not null && resolvedFactors.TryGetValue(openingId,out var factors))
        {
            CheckFactor(factors.HeatingFactor,openingId,"heating");
            CheckFactor(factors.CoolingFactor,openingId,"cooling");
            return factors;
        }
        if(windowOverride is null) return (1d,1d);
        if(windowOverride.FixedShadingGeometry.Count>0)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: retained fixed geometry has no materialized monthly Fs,h/Fs,c pair: "+openingId);
        if(windowOverride.FixedShadingFactorHeating is null && windowOverride.FixedShadingFactorCooling is null)
            return (1d,1d);
        if(windowOverride.FixedShadingFactorHeating is not { } fh || windowOverride.FixedShadingFactorCooling is not { } fc)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: fixed shading requires a complete Fs,h/Fs,c pair: "+openingId);
        CheckFactor(fh,openingId,"heating");
        CheckFactor(fc,openingId,"cooling");
        return (fh,fc);
    }

    /// <summary>
    /// Country-neutral SIA monthly demand: use the explicit MONTHLY Solar Protection
    /// choice from the Window Override, with Table 18 activation factors from the
    /// already-integrated B 8110 source (AUTOMATIC / MANUAL / NONE). This is a
    /// monthly-method approximation, NOT an execution or aggregation of the hourly
    /// ISO 52016-3 hysteresis controller and NOT an SIA/national equivalence claim.
    /// The existing B 8110 monthly source applies movable protection to the
    /// cooling solar collector; heating keeps the declared unshaded glazing g-value.
    /// </summary>
    public static double ResolveMonthlyCoolingSolarTransmittance(
        string openingId, EawWindowEnvelopeOverride? windowOverride, double unshadedG)
    {
        if(!double.IsFinite(unshadedG) || unshadedG is <0d or >1d)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: invalid unshaded glazing g-value: "+openingId);

        var declaredControl=windowOverride?.SolarProtectionControl?.Trim().ToUpperInvariant() ?? string.Empty;
        if(windowOverride?.ActivatedSolarEnergyTransmittance is not { } gTot)
        {
            if(declaredControl is not ("" or "NONE" or "OFF"))
                throw new InvalidOperationException("P3-MONTHLY-HOLD: monthly solar-protection control has no activated gTot: "+openingId);
            return unshadedG;
        }
        if(!double.IsFinite(gTot) || gTot is <0d or >1d || gTot>unshadedG)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: activated gTot must be finite and not exceed unshaded g: "+openingId);

        // The authored monthly control is authoritative for MONTHLY. Hourly Control
        // is intentionally NOT translated into a monthly duty cycle: that would
        // require unavailable zone-temperature feedback and invent a control rule.
        var mode=declaredControl switch
        {
            "AUTOMATIC" => ShadingControlMode.NormativeAutomatic,
            "MANUAL" => ShadingControlMode.NormativeReactiveManual,
            "NONE" or "OFF" => ShadingControlMode.None,
            _ => throw new InvalidOperationException("P3-MONTHLY-HOLD: activated solar protection requires declared monthly AUTOMATIC/MANUAL/NONE control: "+openingId),
        };
        var activation=MonthlyActivationCatalog.ResolveActivationFraction(mode);
        if(!double.IsFinite(activation) || activation is <0d or >1d)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: monthly activation factor is invalid: "+openingId);
        return (1d-activation)*unshadedG+activation*gTot;
    }

    private static void CheckFactor(double factor,string openingId,string season)
    {
        if(!double.IsFinite(factor) || factor is <0d or >1d)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: invalid "+season+" fixed shading factor for opening "+openingId);
    }

    private sealed record MonthlyPhysicalContext(
        BuildingModelSnapshot BuildingModel,EawConstructionAssignment ConstructionContext,
        EawGroundAuditResult? GroundContext,
        IReadOnlyDictionary<string,EawZoneThermalCapacityResolution> ZoneThermalCapacityByZoneId,
        bool MonthlyAtBridgeReady);

    public static EpbThermalBalanceResult Calculate(
        EawResolvedEpbModel resolved,
        IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> operating,
        IReadOnlyList<double> outdoorMonthlyC,
        IReadOnlyList<int> monthBySample,
        IReadOnlyList<double> durationsHours,
        IReadOnlyDictionary<string,(double HeatingFactor,double CoolingFactor)>? monthlyFixedShadingByOpeningId=null)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        return CalculateCore(new(resolved.BuildingModel,resolved.ConstructionContext,resolved.GroundContext,
            resolved.ZoneThermalCapacityByZoneId,resolved.MonthlyAtBridgeReady),operating,outdoorMonthlyC,
            orientations=>Iso52010Calculator.CalculateMonthlySharedSky(resolved.Climate,orientations,monthBySample,durationsHours),
            "EPW source monthly climate + SIA source schedule",monthlyFixedShadingByOpeningId);
    }

    /// <summary>R7G R2 direct MONTHLY site-climate calculation. The solar plane integrals come
    /// from ÖNORM B 8110-5 monthly transposition factors, not fabricated hourly irradiance.</summary>
    public static EpbThermalBalanceResult Calculate(
        Sia2024AtNormativeMonthlyContext resolved,
        IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> operating,
        IReadOnlyDictionary<string,(double HeatingFactor,double CoolingFactor)>? monthlyFixedShadingByOpeningId=null)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        var site=resolved.ClimateContext.SiteMonthlyAt2025 ??
            throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: site monthly climate missing.");
        return CalculateCore(new(resolved.BuildingModel,resolved.ConstructionContext,resolved.GroundContext,
            resolved.ZoneThermalCapacityByZoneId,resolved.MonthlyAtBridgeReady),operating,
            site.MonthlyOutdoorTemperatureCelsius.ToArray(),
            orientations=>orientations.Select(o=>Sia2024AtNormativeMonthlyMaterializer.SitePlaneIrradiation(
                resolved,o.TiltFromHorizontalDeg,180d-o.AzimuthFromSouthEastPositiveDeg).ToArray()).ToArray(),
            "AT_NORMATIVE B8110-5 SITE monthly climate + SIA2024 source operating schedule",
            monthlyFixedShadingByOpeningId);
    }

    private static EpbThermalBalanceResult CalculateCore(
        MonthlyPhysicalContext resolved,
        IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> operating,
        IReadOnlyList<double> outdoorMonthlyC,
        Func<IReadOnlyList<EpbSolarSurfaceOrientation>,double[][]> monthlySolar,
        string climateProvenance,
        IReadOnlyDictionary<string,(double HeatingFactor,double CoolingFactor)>? monthlyFixedShadingByOpeningId)
    {
        ArgumentNullException.ThrowIfNull(operating);
        ArgumentNullException.ThrowIfNull(outdoorMonthlyC);
        if(outdoorMonthlyC.Count!=12 || outdoorMonthlyC.Any(x=>!double.IsFinite(x)))
            throw new InvalidOperationException("P3-MONTHLY-HOLD: twelve finite source-owned monthly outdoor temperatures are required.");
        var construction=resolved.ConstructionContext;
        if(!resolved.MonthlyAtBridgeReady)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: building geometry, construction, ground or system ownership is unresolved.");
        var zones=resolved.BuildingModel.Zones;
        if(operating.Count!=zones.Count || operating.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()!=zones.Count)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: canonical monthly SIA operating inputs must cover every zone exactly once.");
        var schedules=operating.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        var boundaryById=resolved.BuildingModel.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var solarSurfaces=new List<EpbSolarSurfaceOrientation>();
        var opaqueSolar=new List<(string ZoneId,int Index,double GainAreaCoefficient)>();
        var windowSolar=new List<(string ZoneId,int Index,double GainHeating,double GainCooling)>();
        var outH=zones.ToDictionary(z=>z.ZoneId,_=>0d,StringComparer.Ordinal);
        var groundH=zones.ToDictionary(z=>z.ZoneId,_=>0d,StringComparer.Ordinal);
        var interH=zones.ToDictionary(z=>z.ZoneId,_=>0d,StringComparer.Ordinal);
        var groundTerms=zones.ToDictionary(z=>z.ZoneId,_=>new List<(double H,double[] GroundC)>(),StringComparer.Ordinal);
        var interTerms=zones.ToDictionary(z=>z.ZoneId,_=>new List<(double H,string AdjacentZoneId)>(),StringComparer.Ordinal);
        var gainH=zones.ToDictionary(z=>z.ZoneId,_=>new double[12],StringComparer.Ordinal);
        var gainC=zones.ToDictionary(z=>z.ZoneId,_=>new double[12],StringComparer.Ordinal);

        foreach(var b in resolved.BuildingModel.Boundaries)
        {
            if(!(b.NetOpaqueAreaM2>1e-9)) continue;
            if(!outH.ContainsKey(b.ZoneId)) throw new InvalidOperationException("P3-MONTHLY-HOLD: orphaned boundary zone: "+b.BoundaryId);
            // HF4: a verified adiabatic boundary has no external monthly temperature owner:
            // its normal heat flux is zero. Preserve its construction and the already-owned
            // zone heat-capacity source; do not invent an outdoor/ground/interzone partner.
            // Both manually adiabatic surfaces and HF2 internal construction junctions
            // resolve to InteriorUnmodelledSpace + Adiabatic. AdjacentBuilding is admitted
            // only when it explicitly carries the same adiabatic thermal treatment.
            if(IsAdiabaticMonthlyBoundary(b.Condition,b.ThermalTreatment))
            {
                if(b.OpeningAreaM2>1e-9 || b.OpeningIds.Count>0 ||
                   resolved.BuildingModel.Openings.Any(o=>o.HostBoundaryId==b.BoundaryId))
                    throw new InvalidOperationException("P3-MONTHLY-HOLD: an adiabatic boundary contains an opening requiring a separately qualified heat-transfer path: "+b.BoundaryId);
                continue;
            }
            if(b.Condition is BoundaryConditionKind.Unresolved or BoundaryConditionKind.InteriorUnmodelledSpace or BoundaryConditionKind.AdjacentBuilding)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: monthly boundary temperature is unowned: {b.BoundaryId} (condition={b.Condition}, thermal treatment={b.ThermalTreatment}).");
            var role=EawResolvedEpbModelMaterializer.ResolveRole(b);
            var assigned=construction.ResolveOpaque(role,b.BoundaryId);
            var property=assigned.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role));
            var h=b.NetOpaqueAreaM2*property.ThermalTransmittanceWattsPerSquareMetreKelvin;
            if(!double.IsFinite(h)||h<0d)throw new InvalidOperationException("P3-MONTHLY-HOLD: invalid opaque transmission: "+b.BoundaryId);
            if(b.Condition==BoundaryConditionKind.Outdoors)
            {
                outH[b.ZoneId]+=h;
                if(assigned.SolarAbsorptance>0d && b.ThermalTreatment==ThermalBoundaryTreatment.External)
                {
                    solarSurfaces.Add(EpbSolarSurfaceOrientation.FromNorthClockwise(Math.Clamp(b.TiltDegrees,0d,180d),b.AzimuthDegrees));
                    opaqueSolar.Add((b.ZoneId,solarSurfaces.Count-1,
                        b.NetOpaqueAreaM2*assigned.SolarAbsorptance*property.ThermalTransmittanceWattsPerSquareMetreKelvin*property.ExternalSurfaceResistanceSquareMetreKelvinPerWatt));
                }
            }
            else if(b.Condition==BoundaryConditionKind.Ground)
            {
                var cases=resolved.GroundContext?.Cases.Where(c=>c.Region.GroundBoundaryIds.Contains(b.BoundaryId,StringComparer.Ordinal)).ToArray()
                    ?? Array.Empty<EawGroundAuditCase>();
                if(cases.Length!=1 || cases[0].MonthlyRows.Count!=12 ||
                   cases[0].MonthlyRows.Any(r=>r.VirtualGroundTemperatureCelsius is null))
                    throw new InvalidOperationException("P3-MONTHLY-HOLD: ground boundary requires exactly one mapped ISO 13370 monthly virtual-ground-temperature source: "+b.BoundaryId);
                groundH[b.ZoneId]+=h;
                groundTerms[b.ZoneId].Add((h,cases[0].MonthlyRows.OrderBy(r=>r.Month).Select(r=>r.VirtualGroundTemperatureCelsius!.Value).ToArray()));
            }
            else if(b.Condition==BoundaryConditionKind.AdjacentZone)
            {
                if(string.IsNullOrWhiteSpace(b.AdjacentZoneId)||!schedules.ContainsKey(b.AdjacentZoneId))
                    throw new InvalidOperationException("P3-MONTHLY-HOLD: interzone partner is unowned: "+b.BoundaryId);
                interH[b.ZoneId]+=h;
                interTerms[b.ZoneId].Add((h,b.AdjacentZoneId));
            }
        }
        foreach(var o in resolved.BuildingModel.Openings.Where(o=>o.AreaM2>1e-9))
        {
            if(!boundaryById.TryGetValue(o.HostBoundaryId,out var host))
                throw new InvalidOperationException("P3-MONTHLY-HOLD: window host missing: "+o.OpeningId);
            if(host.Condition!=BoundaryConditionKind.Outdoors)
                throw new InvalidOperationException("P3-MONTHLY-HOLD: transparent opening across a non-exterior boundary needs explicit monthly interzone/ground ownership: "+o.OpeningId);
            var assigned=construction.ResolveWindow(o.OpeningId);
            outH[o.ZoneId]+=o.AreaM2*assigned.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin;
            var ov=construction.WindowOverride(o.OpeningId);
            var (fH,fC)=ResolveMonthlyFixedShading(o.OpeningId,ov,monthlyFixedShadingByOpeningId);
            solarSurfaces.Add(EpbSolarSurfaceOrientation.FromNorthClockwise(Math.Clamp(o.TiltDegrees,0d,180d),o.AzimuthDegrees));
            var gHeating=o.AreaM2*assigned.SolarEnergyTransmittance*assigned.EffectiveGlazingFraction;
            var coolingG=ResolveMonthlyCoolingSolarTransmittance(o.OpeningId,ov,assigned.SolarEnergyTransmittance);
            var gCooling=o.AreaM2*coolingG*assigned.EffectiveGlazingFraction;
            windowSolar.Add((o.ZoneId,solarSurfaces.Count-1,gHeating*fH,gCooling*fC));
        }
        // Additional conductive linear/point bridges are included only with unambiguous physical zone ownership.
        foreach(var bridge in construction.LinearThermalBridges)
        {
            if(bridge.ResolvedZoneAllocations.Count>0)
            {
                foreach(var allocation in bridge.ResolvedZoneAllocations)
                {
                    if(!outH.ContainsKey(allocation.ZoneId))throw new InvalidOperationException("P3-MONTHLY-HOLD: thermal bridge allocation references an unknown zone.");
                    outH[allocation.ZoneId]+=allocation.ConductanceWattsPerKelvin;
                }
            }
            else if(bridge.ResolvedZoneIds.Count==1)outH[bridge.ResolvedZoneIds[0]]+=bridge.Performance.ConductanceWattsPerKelvin;
            else throw new InvalidOperationException("P3-MONTHLY-HOLD: linear thermal bridge has no unique zonal allocation.");
        }
        foreach(var bridge in construction.PointThermalBridges)
        {
            if(bridge.ResolvedZoneAllocations.Count>0)
            {
                foreach(var allocation in bridge.ResolvedZoneAllocations)
                {
                    if(!outH.ContainsKey(allocation.ZoneId))throw new InvalidOperationException("P3-MONTHLY-HOLD: point bridge allocation references unknown zone.");
                    outH[allocation.ZoneId]+=allocation.ConductanceWattsPerKelvin;
                }
            }
            else if(bridge.ResolvedZoneIds.Count==1)outH[bridge.ResolvedZoneIds[0]]+=bridge.Performance.PointThermalTransmittanceWattsPerKelvin;
            else throw new InvalidOperationException("P3-MONTHLY-HOLD: point thermal bridge has no unique zonal allocation.");
        }
        if(solarSurfaces.Count>0)
        {
            var irradiation=monthlySolar(solarSurfaces);
            foreach(var opaque in opaqueSolar)
                for(var m=0;m<12;m++)
                {
                    var q=opaque.GainAreaCoefficient*irradiation[opaque.Index][m];
                    gainH[opaque.ZoneId][m]+=q;gainC[opaque.ZoneId][m]+=q;
                }
            foreach(var window in windowSolar)
                for(var m=0;m<12;m++)
                {
                    gainH[window.ZoneId][m]+=window.GainHeating*irradiation[window.Index][m];
                    gainC[window.ZoneId][m]+=window.GainCooling*irradiation[window.Index][m];
                }
        }
        var results=new List<EpbThermalBalanceZoneResult>();
        var metadata=new Dictionary<string,EpbThermalBalanceZoneMetadata>(StringComparer.Ordinal);
        foreach(var zone in zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal))
        {
            var id=zone.ZoneId;var months=schedules[id].Months;
            if(months.Count!=12 || !resolved.ZoneThermalCapacityByZoneId.TryGetValue(id,out var capacity) ||
               !(capacity.OpaqueEffectiveHeatCapacityJoulesPerKelvin>0d))
                throw new InvalidOperationException("P3-MONTHLY-HOLD: missing twelve operating months or canonical effective heat capacity: "+id);
            var rows=new List<EpbThermalBalanceMonthResult>(12);
            foreach(var mm in months)
            {
                var i=mm.Month-1;
                var hExt=outH[id]+groundH[id]+interH[id];
                var hVe=mm.MeanVentilationHeatTransferCoefficientWPerK;
                var hTotal=hExt+hVe;
                if(!(hTotal>0d)||!double.IsFinite(hTotal))throw new InvalidOperationException("P3-MONTHLY-HOLD: total monthly heat-transfer coefficient invalid: "+id);
                var tau=capacity.OpaqueEffectiveHeatCapacityJoulesPerKelvin/(3600d*hTotal);
                // Same country-neutral ISO 52016 monthly gain/loss kernel as B 8110;
                // a0=1 and tau0=15 h are frozen reference parameters in the existing source.
                // This research route does not assert SIA national-annex approval.
                var a=Iso52016MonthlyBalanceKernel.NumericalParameter(1d,tau,15d);
                var qHht=(outH[id]+hVe)*(mm.MeanHeatingCriterionC-outdoorMonthlyC[i])*mm.DurationHours/1000d;
                var qCht=(outH[id]+hVe)*(mm.MeanCoolingCriterionC-outdoorMonthlyC[i])*mm.DurationHours/1000d;
                foreach(var (h,t) in groundTerms[id])
                {
                    qHht+=h*(mm.MeanHeatingCriterionC-t[i])*mm.DurationHours/1000d;
                    qCht+=h*(mm.MeanCoolingCriterionC-t[i])*mm.DurationHours/1000d;
                }
                foreach(var (h,adj) in interTerms[id])
                {
                    var other=schedules[adj].Months[i];
                    qHht+=h*(mm.MeanHeatingCriterionC-other.MeanHeatingCriterionC)*mm.DurationHours/1000d;
                    qCht+=h*(mm.MeanCoolingCriterionC-other.MeanCoolingCriterionC)*mm.DurationHours/1000d;
                }
                var qHgn=mm.SensibleGainsKWh+gainH[id][i];
                var qCgn=mm.SensibleGainsKWh+gainC[id][i];
                if(!double.IsFinite(qHgn)||!double.IsFinite(qCgn)||qHgn<0d||qCgn<0d)
                    throw new InvalidOperationException("P3-MONTHLY-HOLD: invalid monthly sensible gains: "+id);
                double heat, cool, etaH, etaC; string heatBranch, coolBranch;
                if(qHht<=0d){heat=0d;etaH=0d;heatBranch="NonPositiveNetHeatLoss";}
                else if(qHgn<=0d){heat=qHht;etaH=1d;heatBranch="NoSolarOrInternalGain";}
                else
                {
                    var b=Iso52016MonthlyBalanceKernel.CalculateHeating(qHht,qHgn,qHgn/qHht,a);
                    heat=Math.Max(0d,b.NeedKilowattHours);etaH=b.UtilizationFactor;heatBranch="ISO52016MonthlyHeating";
                }
                if(mm.MeanCoolingCriterionC>=99d)
                {cool=0d;etaC=0d;coolBranch="CoolingCriterionDisabled";}
                else if(qCht<=0d)
                {
                    // No heat-transfer sink exists when the month's effective outdoor temperature
                    // is warmer than the cooling criterion. Signed first-law heat balance applies;
                    // do not fabricate a positive Q_C,ht to satisfy the utilization-factor domain.
                    cool=Math.Max(0d,qCgn-qCht);etaC=0d;coolBranch="OutdoorHeatGainFirstLawLimit";
                }
                else if(qCgn<=0d){cool=0d;etaC=0d;coolBranch="NoCoolingGains";}
                else
                {
                    var b=Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(qCht,qCgn,qCgn/qCht,a);
                    cool=Math.Max(0d,b.UnadjustedNeedKilowattHours);etaC=b.UtilizationFactor;coolBranch="ISO52016MonthlyCooling";
                }
                rows.Add(new EpbThermalBalanceMonthResult(mm.Month,heat,cool,qHht,qCht,qHgn,qCgn,etaH,etaC,tau,tau,1d,null,heatBranch,coolBranch)
                {
                    HeatingBalanceRatio=qHht!=0d?qHgn/qHht:null,
                    CoolingBalanceRatio=qCht!=0d?qCgn/qCht:null,
                    HeatingNumericalParameter=a,CoolingNumericalParameter=a,
                });
            }
            var annualH=rows.Sum(r=>r.HeatingNeedKilowattHours);
            var annualC=rows.Sum(r=>r.CoolingNeedKilowattHours);
            results.Add(new EpbThermalBalanceZoneResult(id,rows,annualH,annualC));
            metadata.Add(id,new EpbThermalBalanceZoneMetadata(id,zone.ExternalKey, schedules[id].ProfileId,
                "SIA2024_SOURCE_USER_CODE","NONAT_RESEARCH",zone.FloorAreaM2));
        }
        var diagnostics=new[]{
            "P3_MONTHLY_NATIVE: SIA/EN16798 source schedules were integrated BEFORE monthly demand calculation; ISO 52016 hourly thermal solver was NOT executed. Climate source: "+climateProvenance,
            "P3_METHOD_OWNER: ISO52016-1 monthly utilization kernel with source-owned external/ground/interzone transfer, solar and internal gains; 1/15 h reference parameters require country-specific approval.",
            "P3_SOLAR_CONTROL_SOURCE: declared MONTHLY AUTOMATIC/MANUAL/NONE controls use ÖNORM B 8110-6-1:2025 Table 18 activation fractions with declared active gTot; hourly solar-protection hysteresis is NOT simulated or averaged.",
            "P3_BOUNDARY: monthly-average temperature/setpoint and static ventilation assumptions; hourly-responsive shading, AHU source dispatch, final H505x energy and national SIA certification are NOT claimed.",
            "P3_NO_DOUBLE_COUNTING: process electricity and technical-system final energy excluded from zone sensible gains and from M2 useful-needs calculation."};
        var result=new EpbThermalBalanceResult(ProfileId,EpbThermalBalanceMethod.Monthly,
            "Twelve actual monthly balances from " + climateProvenance + " (no hourly thermal state)",
            "EN ISO 52016-1 monthly gain/loss utilization, SIA2024 source operating data; non-certifying research",
            results,results.Sum(r=>r.AnnualHeatingNeedKilowattHours),results.Sum(r=>r.AnnualCoolingNeedKilowattHours),
            diagnostics,new[]{Iso52016Standard.Source("6.6",note:"Research monthly operating-profile integration; national equivalence not claimed")})
        {ZoneMetadataByZoneId=metadata};
        result.Validate();
        return result;
    }
}
