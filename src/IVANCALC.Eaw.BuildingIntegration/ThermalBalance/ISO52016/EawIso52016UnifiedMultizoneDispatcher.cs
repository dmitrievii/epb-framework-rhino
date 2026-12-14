using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// WP-05 R3: typed bridge from frozen Eaw hourly materialization to a single
/// monolithic ISO 52016 envelope + physically unique interzone wall matrix.
/// This is a capability-gated research/validation route. The advanced
/// Stage-J/ISO7730/solar-shading/EN15193 transaction is NOT yet supported.
/// Incomplete capabilities cause a HOLD, never a silent legacy fallback.
/// </summary>
public static class EawIso52016UnifiedMultizoneDispatcher
{
    public static EawIso52016HourlyExecutionResult Execute(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyDictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership> layerOwners,
        string profileId="ISO52016_WP05R4_RESEARCH",
        VentilationHourlyCouplingAdapter? nativeAirNetwork=null,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>>? physicalAirflowByZoneId=null,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule>? terminalCapacities=null,
        IEawIso52016StatelessSensiblePreview? independentSensibleFeedback=null,
        EawIso7730CouplingSettings? coupledHuman=null,
        Func<IIso52016MultizoneHourSource,IIso52016MultizoneHourSource>? authoritativePlantDecorator=null, bool allowOrdinaryFrozenAirflow=false)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(layerOwners);
        if(nativeAirNetwork is not null && physicalAirflowByZoneId is not null)
            throw new InvalidOperationException("WP05-R4-HOLD: duplicate Stage J and EN16798-7 airflow owners");
        if(!materialization.IsReady)
            throw new InvalidOperationException("WP05-R3-HOLD: frozen EPB Model has unresolved inputs");
        var model=materialization.ResolvedModel;
        var ordinaryFrozen=allowOrdinaryFrozenAirflow && authoritativePlantDecorator is not null && nativeAirNetwork is null && physicalAirflowByZoneId is null;
        if(ordinaryFrozen && (model.SystemOwnership.ByZoneId.Values.Any(o=>o.MechanicalVentilationInstalled || o.NightVentilationControl!=EawNightVentilationControlMode.Off) || terminalCapacities is not null || independentSensibleFeedback is not null || coupledHuman is not null))
            throw new NotSupportedException("REF15B2-AIR-HOLD: only existing natural airflow without dynamic controls; no competing preview sources");
        var independentPlant=model.AnnexDInterfaces.Count==0 && authoritativePlantDecorator is not null && (ordinaryFrozen || nativeAirNetwork is not null || physicalAirflowByZoneId is not null);
        if(model.AnnexDInterfaces.Count==0 && !independentPlant)
            throw new NotSupportedException("WP05-R3-HOLD: a coupled interzone model is required");
        // The existing executor owns dynamic use-profile ventilation, physical
        // Stage J supply, scheduled shading and lighting. It is unsafe to use a
        // materialized static airflow instead of its actual same-hour output.
        var nativeOpticalOrLuxRequested=model.SystemOwnership.ByZoneId.Any(x=>
                 x.Value.LightingDaylightDeskModel is not null ||
                 model.OperatingContextByZoneId[x.Key].OperatingProfile.LightingRuntimeControl?.Kind is
                     EpbLightingRuntimeControlKind.DaylightResponsive or EpbLightingRuntimeControlKind.IlluminanceClosedLoop);
        if(model.SystemOwnership.ByZoneId.Any(x=>
               nativeAirNetwork is null && physicalAirflowByZoneId is null && x.Value.MechanicalVentilationInstalled))
            throw new NotSupportedException("WP05-R6-HOLD: dynamic ventilation needs one executed EN7 or Stage J source");
        var nativeSimpleShadeRequested=model.BuildingModel.Openings.Any(opening=>
                model.ConstructionContext.WindowOverride(opening.OpeningId) is { } ov &&
                !string.Equals(ov.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase) &&
                EawSimpleSolarProtectionReferenceControl.Normalize(ov.SolarProtectionHourlyControl)
                !=EawSimpleSolarProtectionReferenceControl.Off);
        if((nativeOpticalOrLuxRequested||nativeSimpleShadeRequested) && coupledHuman is null)
            throw new NotSupportedException("WP05-R6-HOLD: same-hour native lux/shading requires the full J2+person coupled source");
        if(coupledHuman is not null)
        {
            if(nativeAirNetwork?.ClosedLoop is null || physicalAirflowByZoneId is not null ||
               independentSensibleFeedback is not null || terminalCapacities is not null)
                throw new NotSupportedException("WP05-R6-HOLD: ISO7730 replacement needs exclusively one Stage J2 owner, without competing previews or terminal overlay");
            coupledHuman.Validate(materialization.InputsByZoneId.Keys.ToArray(),
                materialization.InputsByZoneId.Values.First().Boundary.Count);
        }
        var walls=EawIso52016SharedInterzoneMapper.BuildLayered(materialization,layerOwners);
        var faces=model.AnnexDInterfaces.Select(x=>
            new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership(
                x.PairId,"IZ:"+x.BoundaryIdsA.Single(),"IZ:"+x.BoundaryIdsB.Single())).ToArray();
        var airflow=new List<Iso52016UnifiedMultizoneMatrix.AirExchange>();
        foreach(var p in model.AnnexDInterfaces)
        {
            if(Math.Abs(p.VentilationHeatTransferCoefficientAToBWattsPerKelvin-
                p.VentilationHeatTransferCoefficientBToAWattsPerKelvin)>1e-12)
                throw new NotSupportedException("WP05-R3-HOLD: one-way interzone air needs source-exact mass/enthalpy accounting: "+p.PairId);
            if(p.VentilationHeatTransferCoefficientAToBWattsPerKelvin>0)
                airflow.Add(new(p.ZoneA,p.ZoneB,p.VentilationHeatTransferCoefficientAToBWattsPerKelvin));
        }
        // Explicitly disable the time-varying ventilation controller: current
        // materialized boundary is not guaranteed to be the executed actual flow.
        if(!ordinaryFrozen && nativeAirNetwork is null && physicalAirflowByZoneId is null && materialization.ScheduledVentilationAirflowCubicMetresPerSecondByZoneId.Values.Any(
            values=>values.Any(v=>v>1e-12)))
            throw new NotSupportedException("WP05-R3-HOLD: scheduled ventilation is not actual zone airflow; require preview/commit source");
        var inputs=materialization.InputsByZoneId.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value).ToArray();
        // Stage J is exclusively injected as source-exact physical airflow;
        // materialized scheduled ventilation MUST NOT also be counted.
        if(nativeAirNetwork is not null || physicalAirflowByZoneId is not null)
        {
            inputs=inputs.Select(i=>i with {Boundary=i.Boundary with {
                VentilationHeatTransferCoefficientWattsPerKelvin=new double[i.Boundary.Count] }}).ToArray();
        }
        if(coupledHuman is not null)
        {
            // Replace original SIA dry gains, zone by zone and hour by hour,
            // BEFORE the global matrix. Never add physiology on top of legacy people.
            var clean=new List<Iso52016HourlySolverInput>();
            foreach(var input in inputs)
            {
                var id=input.Zone.ZoneId;
                var zone=model.BuildingModel.Zones.Single(z=>z.ZoneId==id);
                var profile=model.OperatingContextByZoneId[id].OperatingProfile;
                if(profile.HumanPhysiology is null || profile.OccupantsDryGainWm2 is null ||
                   profile.OccupancyAreaM2PerPerson is not >0)
                    throw new InvalidOperationException("WP05-R6-HOLD: original SIA people heat source cannot be identified: "+id);
                var state=materialization.OperatingStatesByZoneId[id];
                var existing=input.Boundary.InternalHeatGainsWatts;
                if(state.Count!=existing.Count)
                    throw new InvalidOperationException("WP05-R6-HOLD: people gains calendar mismatch");
                var corrected=new double[existing.Count];
                for(var h=0;h<corrected.Length;h++)
                {
                    if(state[h].OccupantsDryGainWm2 is not double gain || gain<0 || !double.IsFinite(gain))
                        throw new InvalidOperationException("WP05-R6-HOLD: missing actual original people gain");
                    corrected[h]=existing[h]-zone.FloorAreaM2*gain;
                    if(!double.IsFinite(corrected[h]) || corrected[h]<-1e-5)
                        throw new InvalidOperationException("WP05-R6-HOLD: SIA human replacement exceeds sourced total gain");
                    corrected[h]=Math.Max(0,corrected[h]);
                }
                clean.Add(input with {Boundary=input.Boundary with{InternalHeatGainsWatts=corrected}});
            }
            inputs=clean.ToArray();
        }
        IIso52016MultizoneHourSource? source=nativeAirNetwork is not null
            ?new EawIso52016MultizoneTransaction(nativeAirNetwork,materialization)
            :physicalAirflowByZoneId is not null
                ?new EawIso52016PhysicalAirflowMultizoneTransaction(materialization,physicalAirflowByZoneId)
                :null;
        var physicalSource=source;
        EawIso52016GlobalNativeControls? globalNativeControls=null;
        if(coupledHuman is not null)
        {
            if(source is not EawIso52016MultizoneTransaction j)
                throw new InvalidOperationException("WP05-R6-HOLD: expected unique native Stage J2 airflow owner");
            source=new EawIso52016HumanJ2CoupledSource(j,nativeAirNetwork!,materialization,coupledHuman,
                new Iso52016CoupledHourSettings(
                    MaximumIterations:coupledHuman.MaximumIterations,
                    TemperatureToleranceKelvin:coupledHuman.TemperatureToleranceK,
                    SensibleSourceToleranceWatts:coupledHuman.GainToleranceW,
                    Relaxation:coupledHuman.Relaxation));
            if(nativeOpticalOrLuxRequested||nativeSimpleShadeRequested)
                source=globalNativeControls=new EawIso52016GlobalNativeControls((IIso52016IterativeMultizoneHourSource)source,materialization);
        }
        if(terminalCapacities is not null)
        {
            if(source is null)
                throw new NotSupportedException("WP05-R5-HOLD: source-exact actual air flow required for integrated deliverable terminal capacity");
            source=new EawIso52016TerminalCapacitySource(source,terminalCapacities,materialization.InputsByZoneId);
        }
        if(independentSensibleFeedback is not null)
        {
            if(source is null)
                throw new NotSupportedException("WP05-R5-HOLD: coupled control preview requires one actual physical airflow owner");
            source=new EawIso52016GlobalCoupledPreview(source,independentSensibleFeedback);
        }
        // R2B: optional physically executed plant wraps the SINGLE native source.
        // It may only narrow equipment availability and commit after the ISO first law.
        if(authoritativePlantDecorator is not null)
        {
            if(source is null && ordinaryFrozen)source=new FrozenNaturalAirflow(materialization);
            if(source is null)throw new InvalidOperationException("WP21-R2B-HOLD: no native hourly physical source to decorate");
            if(source is EawIso52016PhysicalAirflowMultizoneTransaction causal)
                source=new CausalAirflowIteration(causal);
            source=authoritativePlantDecorator(source) ??
                throw new InvalidOperationException("WP21-R2B-HOLD: null physical generator owner");
        }
        var result=independentPlant && walls.Count==0
            ? Iso52016UnifiedMultizoneMatrix.CalculateIndependentPlant(inputs,source!)
            : Iso52016UnifiedMultizoneMatrix.CalculateAdaptive(inputs,walls,airflow,
                faceOwnership:faces,physicalHourlySource:source);
        if(result.MaxAbsoluteHourlyResidualJoules>1e-3)
            throw new InvalidOperationException("WP05-R3-FIRST-LAW-FAIL: monolithic envelope and shared-wall balance residual exceeds 1e-3 J");
        var first=inputs[0];
        var rows=new List<EpbThermalBalanceZoneResult>();
        foreach(var inp in inputs)
        {
            var id=inp.Zone.ZoneId;var n=inp.Boundary.Count;
            var loads=new double[n];var air=new double[n];var mrt=new double[n];var op=new double[n];var free=new double[n];var sol=new double[n];
            var unmetHeat=new double[n];var unmetCool=new double[n];
            var mh=new double[12];var mc=new double[12];
            for(var h=0;h<n;h++)
            {
                var r=result.Hours[h];
                loads[h]=r.DeliveredHvacWatts[id];air[h]=r.AirTemperatureCelsius[id];mrt[h]=r.MeanRadiantTemperatureCelsius[id];
                op[h]=r.OperativeTemperatureCelsius[id];free[h]=r.FreeFloatingOperativeTemperatureCelsius[id];sol[h]=r.SolarGainsWatts[id];
                unmetHeat[h]=r.UnmetHeatingSetpointKelvin[id];unmetCool[h]=r.UnmetCoolingSetpointKelvin[id];
                if(h>=inp.InitializationHours)
                {
                    var m=(inp.Boundary.MonthIndexOneBased??throw new InvalidOperationException("WP05-R3-HOLD: calendar month ownership required"))[h]-1;
                    var kwh=loads[h]*inp.Boundary.DurationSeconds[h]/3_600_000;
                    if(kwh>=0)mh[m]+=kwh;else mc[m]-=kwh;
                }
            }
            var monthly=Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,mh[m-1],mc[m-1],null,null,null,null,null,null,null,null,null,null,"ISO52016-unified-matrix","ISO52016-unified-matrix")).ToArray();
            rows.Add(new EpbThermalBalanceZoneResult(id,monthly,mh.Sum(),mc.Sum(),
                loads.Skip(inp.InitializationHours).Where(v=>v>0).DefaultIfEmpty(0).Max(),
                loads.Skip(inp.InitializationHours).Where(v=>v<0).Select(v=>-v).DefaultIfEmpty(0).Max(),
                new EpbThermalBalanceHourlyResult(loads,op,air,mrt,sol,inp.InitializationHours,inp.AnnualHours) {
                    FreeFloatingOperativeTemperatureCelsius=free,MonthIndexOneBased=inp.Boundary.MonthIndexOneBased,
                    UnmetHeatingSetpointKelvin=unmetHeat,UnmetCoolingSetpointKelvin=unmetCool}));
        }
        // Match frozen Zone Manager identity, use and area exposed by the
        // established hourly executor to Calculate and downstream export.
        var metadata=model.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).ToDictionary(
            z=>z.ZoneId,
            z=>new EpbThermalBalanceZoneMetadata(
                z.ZoneId,string.IsNullOrWhiteSpace(z.ExternalKey)?z.ZoneId:z.ExternalKey,
                model.UseByZoneId[z.ZoneId].ProfileId,string.Empty,string.Empty,z.FloorAreaM2),
            StringComparer.Ordinal);
        if(!metadata.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(rows.Select(x=>x.ZoneId)))
            throw new InvalidOperationException("WP05-R4-HOLD: inconsistent frozen zone result/metadata ownership");
        var diagnostics=new[]{
            "WP05-R4: physically unique shared-wall node state; all envelope, window, strict-ground and solar nodes in one monolithic matrix.",
            "WP05-R5: source-exact terminal availability bounds DELIVERED W; unmet operative setpoint Kelvin is retained separately. Monthly thermal-need field still aggregates DELIVERED W in this research route; normative ideal-needs arbitration/H5050 remains HOLD.",
            "WP05-R6: native ISO7730 + J2 moisture/CO2 + simple shades/desk lux are opt-in same-hour preview/commit; advanced Stage E, full light/plant electrical ledger and Stage-C admission remain conditional.",
            $"WP05-R3: maximum absolute per-hour first-law residual={result.MaxAbsoluteHourlyResidualJoules:R} J; shared-wall-C={result.PhysicalWallHeatCapacityJoulesPerKelvin:R} J/K"
        };
        var thermal=new EpbThermalBalanceResult(profileId,EpbThermalBalanceMethod.Hourly,"Hourly",
            "EN ISO 52016-1:2017 6.5 + Annex D; R3 monolithic alternative (section 7 qualification OPEN)",
            rows,rows.Sum(z=>z.AnnualHeatingNeedKilowattHours),rows.Sum(z=>z.AnnualCoolingNeedKilowattHours),
            materialization.Diagnostics.Concat(model.Diagnostics).Concat(diagnostics).ToArray(),
            new[]{Iso52016Standard.Source("6.5; Annex D",note:"WP05-R4 transactional source-qualified limited execution")})
        {
            ZoneMetadataByZoneId=metadata,
        };
        thermal.Validate();
        return new(thermal,null)
        {
            GlobalLightingAcceptedByHour=globalNativeControls?.AcceptedLightingByHour,
            GlobalLightingAnnualElectricalKwhByZoneId=globalNativeControls is null ? null :
                EawGlobalLightingElectricity.Annual(materialization,
                    globalNativeControls.AcceptedLightingByHour),
            GlobalSolarAcceptedByHour=globalNativeControls?.AcceptedSolarByHour,
            PhysicalAirflowByZoneId=physicalSource switch
            {
                EawIso52016MultizoneTransaction j=>j.AcceptedAirflow,
                EawIso52016PhysicalAirflowMultizoneTransaction v=>v.AcceptedAirflow,
                _=>null
            }
        };
    }
    // Repeat the immutable causal EN7 preview during plant trials. No new airflow or gain.
    private sealed class CausalAirflowIteration(IIso52016MultizoneHourSource inner) : IIso52016IterativeMultizoneHourSource
    {
        private Iso52016MultizoneHourPreview? pending;
        private IReadOnlyDictionary<string,double>? previous;
        private int next;
        public Iso52016CoupledHourSettings CoupledSettings {get;}=new();
        public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
        {
            if(hour!=next||pending is not null)throw new InvalidOperationException("REF14C6: duplicate causal airflow preview");
            previous=previousAirCelsius.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            return pending=inner.Preview(hour,previousAirCelsius);
        }
        public Iso52016MultizoneHourPreview PreviewCandidate(int hour,IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
            IReadOnlyDictionary<string,double> provisionalAirCelsius,IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
        {
            if(hour!=next||iteration<1||pending is null||previous is null||previous.Count!=previousAcceptedAirCelsius.Count||
                previous.Any(x=>!previousAcceptedAirCelsius.TryGetValue(x.Key,out var v)||v!=x.Value))
                throw new InvalidOperationException("REF14C6: causal airflow predecessor changed during trial");
            return pending;
        }
        public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
        {
            if(hour!=next||pending is null)throw new InvalidOperationException("REF14C6: missing causal airflow preview");
            inner.CommitAcceptedHour(hour,previousAirCelsius,accepted);
            next++;pending=null;previous=null;
        }
    }

}
