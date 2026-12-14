using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso13790;
using IVANCALC.Epb.Iso13789;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Explicit adapter from the resolved EAW hourly ownership model to the superseded ISO 13790 Annex-C
/// simple-hourly 5R1C engine. It reuses only the common EAW hourly climate/use/envelope materialization;
/// the thermal solve itself is performed by ISO 13790. Ground transmission is reduced through the resolved
/// ISO 13370 Ground Audit to the monthly ISO 13789 b_tr,x-adjusted transmission coefficient required by
/// ISO 13790:2008 §8.3.2.3. Coupled inter-zone Annex-D boundaries remain fail-closed.
/// </summary>
public sealed record Iso13790LegacyExecutionResult(EpbThermalBalanceResult ThermalBalance,EawHourlyTraceHandle? TraceHandle);

public static class Iso13790LegacyRuntime
{
    public const string ProfileId = "ISO13790_LEGACY_5R1C_EAW_HOURLY";

    public static EpbThermalBalanceResult Execute(EawIso52016HourlyMaterialization materialization)
        => ExecuteWithTrace(materialization,null).ThermalBalance;

    public static Iso13790LegacyExecutionResult ExecuteWithTrace(EawIso52016HourlyMaterialization materialization,EawHourlyTraceSettings? traceSettings)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        if (!materialization.IsReady) throw new InvalidOperationException("Hourly EAW materialization is not ready.");
        var firstInput=materialization.InputsByZoneId.OrderBy(x=>x.Key,StringComparer.Ordinal).First().Value;
        using var trace=EawHourlyTraceSession.Start(traceSettings,firstInput.Boundary.Count);

        var zones = new List<EpbThermalBalanceZoneResult>();
        var diagnostics = new List<string>
        {
            "LEGACY_REFERENCE_ONLY: ISO 13790:2008 Annex C is superseded and is not an AT2025 certification route.",
            "EAW_HOURLY_PREPROCESSING_SHARED: climate chronology, operating profile, scheduled/runtime ventilation and envelope ownership are taken from the same resolved EAW model used by ISO 52016; the zone thermal solve is ISO 13790 5R1C.",
            "COOLING_VENTILATION_ACTIVE: each hourly 5R1C network uses the current-hour ventilation heat-transfer coefficient, so scheduled and night/free-cooling airflow is not collapsed to an annual average.",
        };

        var resolved=materialization.ResolvedModel;
        var zoneGeometry=resolved.BuildingModel.Zones.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        foreach (var (zoneId, input) in materialization.InputsByZoneId.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if(!resolved.SystemOwnership.ByZoneId.TryGetValue(zoneId,out var system))
                throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' has no resolved system ownership.");
            var ventilationStates=materialization.VentilationOperatingStatesByZoneId.TryGetValue(zoneId,out var owned)
                ? owned
                : materialization.OperatingStatesByZoneId[zoneId];
            if(!zoneGeometry.TryGetValue(zoneId,out var geometry)) throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' has no geometry row.");
            zones.Add(CalculateZone(zoneId,input,system,ventilationStates,geometry.FloorAreaM2,resolved.Climate.ElevationM,resolved.ConstructionContext,resolved.GroundContext,resolved.BuildingModel,diagnostics,trace,materialization.PreparedWeatherSamples));
        }

        var metadata=resolved.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).ToDictionary(
            z=>z.ZoneId,
            z=>new EpbThermalBalanceZoneMetadata(
                z.ZoneId,
                string.IsNullOrWhiteSpace(z.ExternalKey)?z.ZoneId:z.ExternalKey,
                resolved.UseByZoneId.TryGetValue(z.ZoneId,out var use)?use.ProfileId:"UNRESOLVED",
                resolved.UseByZoneId.TryGetValue(z.ZoneId,out var useGroup)?useGroup.Profile?.Group.ToString()??string.Empty:string.Empty,
                "ISO13790_LEGACY",
                z.FloorAreaM2),
            StringComparer.Ordinal);
        var result = new EpbThermalBalanceResult(
            ProfileId,
            EpbThermalBalanceMethod.Legacy5R1C,
            "SimpleHourly5R1C",
            "ISO 13790:2008 Annex C (superseded legacy reference)",
            zones,
            zones.Sum(x => x.AnnualHeatingNeedKilowattHours),
            zones.Sum(x => x.AnnualCoolingNeedKilowattHours),
            diagnostics,
            new[] { Iso13790Standard.Source("Annex C", note: "EAW resolved-model adapter; superseded reference only") })
        {
            ZoneMetadataByZoneId=metadata,
        };
        result.Validate();
        var handle=trace?.FinalizeTrace(firstInput.InitializationHours,firstInput.AnnualHours);
        return new Iso13790LegacyExecutionResult(result,handle);
    }

    private static EpbThermalBalanceZoneResult CalculateZone(
        string zoneId,
        Iso52016HourlySolverInput input,
        EawHourlyZoneSystemOwnership system,
        IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbHourlyOperatingState> ventilationStates,
        double floorAreaSquareMetres,
        double elevationMetres,
        EawConstructionAssignment constructionContext,
        EawGroundAuditResult? groundContext,
        BuildingModelSnapshot buildingModel,
        List<string> diagnostics,
        EawHourlyTraceSession? trace,
        IReadOnlyList<IVANCALC.Epb.Core.Climate.EpbWeatherSample> preparedWeatherSamples)
    {
        input.Validate();
        if(ventilationStates.Count!=input.Boundary.Count) throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' ventilation-state count {ventilationStates.Count} does not match hourly boundary count {input.Boundary.Count}.");
        if(!double.IsFinite(floorAreaSquareMetres)||floorAreaSquareMetres<=0d) throw new ArgumentOutOfRangeException(nameof(floorAreaSquareMetres));
        if(!double.IsFinite(elevationMetres)) throw new ArgumentOutOfRangeException(nameof(elevationMetres));
        if (input.Elements.Any(x => x.Kind == Iso52016ElementKind.OpaqueInterzone))
            throw new NotSupportedException($"ISO 13790 legacy selector for zone '{zoneId}' does not reduce coupled inter-zone Annex-D boundaries. Use ISO52016 for this model.");
        if (input.Boundary.DurationSeconds.Any(x => Math.Abs(x - 3600d) > 1e-6))
            throw new NotSupportedException("ISO 13790 Annex-C compatibility route requires one-hour time steps.");

        var opaque = input.Elements.Where(x => x.Kind == Iso52016ElementKind.OpaqueExterior).ToArray();
        var groundElements = input.Elements.Where(x => x.Kind == Iso52016ElementKind.StrictGround).ToArray();
        var windows = input.Elements.Where(x => x.Kind == Iso52016ElementKind.TransparentExterior).ToArray();
        var solarProtectionStates = PrepareSolarProtectionStates(zoneId, windows, constructionContext, diagnostics);
        // Avoid a linear search through the window list for each controlled window
        // in every hour. IDs are frozen by the resolved geometry materializer.
        var solarProtectionWindows = solarProtectionStates.Values.Select(state =>
            (State:state, Window:windows.Single(w=>string.Equals(w.ElementId,state.ElementId,StringComparison.Ordinal)))).ToArray();
        var hWindow = windows.Sum(x => x.AreaSquareMetres * (x.ThermalTransmittanceWattsPerSquareMetreKelvin ?? 0d));
        var hOpaqueExterior = opaque.Sum(x => x.AreaSquareMetres * OpaqueU(x));
        var groundReduction = ResolveGroundReduction(zoneId, groundElements, groundContext, buildingModel);
        if (!(hOpaqueExterior > 0d) && !(groundReduction.AnnualCoefficientWattsPerKelvin > 0d))
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' requires positive exterior or ground opaque heat transfer.");

        // Ground floors remain part of the zone effective thermal-mass inventory. Their transmission
        // coefficient, however, is NOT reconstructed from the ISO 52016 virtual layer: §8.3.2.3
        // requires the ISO 13789 / ISO 13370 monthly adjusted coefficient instead.
        var massRows = opaque.Concat(groundElements).Where(x => x.ArealHeatCapacityJoulesPerSquareMetreKelvin > 0d).ToArray();
        var cm = massRows.Sum(x => x.ArealHeatCapacityJoulesPerSquareMetreKelvin * x.AreaSquareMetres);
        if (!(cm > 0d))
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' requires positive effective opaque heat capacity.");
        var denominator = massRows.Sum(x => x.AreaSquareMetres * x.ArealHeatCapacityJoulesPerSquareMetreKelvin * x.ArealHeatCapacityJoulesPerSquareMetreKelvin);
        var am = cm * cm / denominator;
        var at = 4.5d * input.Zone.UsefulFloorAreaSquareMetres; // ISO 13790 default total-internal-area relation.
        am = Math.Min(am, at);
        var hMs = Iso13790FiveR1C.Eq64MassSurfaceCoefficient(9.1d, am);
        var maximumHOpaque = hOpaqueExterior + groundReduction.MonthlyCoefficientsWattsPerKelvin.DefaultIfEmpty(0d).Max();
        if (!(hMs > maximumHOpaque))
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' cannot form Eq.(63): H_ms={hMs:R} W/K must exceed maximum monthly H_tr,op={maximumHOpaque:R} W/K.");
        var hIs = 3.45d * at;

        var boundary = input.Boundary;
        var n = boundary.Count;
        var months = boundary.MonthIndexOneBased ?? BuildMonthIndex(n);
        var signed = new double[n];
        var operative = new double[n];
        var air = new double[n];
        var surface = new double[n];
        var solar = new double[n];
        var freeOperative = new double[n];
        var monthlyH = new double[12];
        var monthlyC = new double[12];
        var mass = input.InitialStateTemperatureCelsius;
        var previousReturnAir=input.InitialStateTemperatureCelsius;
        var ventilationActiveHours=0;var nightFreeCoolingHours=0;var heatRecoveryHours=0;var heatRecoveryBypassHours=0;var flowSum=0d;var flowMax=0d;

        for (var i = 0; i < n; i++)
        {
            var ventilationState=ventilationStates[i];
            var airflow=EawHourlyVentilationRuntimeController.ResolveDynamic(
                system,ventilationState,floorAreaSquareMetres,
                boundary.OutdoorAirTemperatureCelsius[i],previousReturnAir,
                boundary.HeatingSetpointCelsius[i],boundary.CoolingSetpointCelsius[i]);
            var actualQv=airflow.OutdoorAirflowCubicMetresPerSecond;
            if(actualQv>1e-12)ventilationActiveHours++;
            if(airflow.NightVentilationActive)nightFreeCoolingHours++;
            flowSum+=actualQv;flowMax=Math.Max(flowMax,actualQv);
            var supplyControl=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(
                system,boundary.OutdoorAirTemperatureCelsius[i],previousReturnAir,
                boundary.HeatingSetpointCelsius[i],boundary.CoolingSetpointCelsius[i],actualQv);
            if(supplyControl.HeatRecoveryActive)heatRecoveryHours++;
            if(supplyControl.HeatRecoveryBypassed)heatRecoveryBypassHours++;
            var hVe = Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(actualQv,elevationMetres);
            var monthIndex = months[i] - 1;
            var hGround = groundReduction.MonthlyCoefficientsWattsPerKelvin[monthIndex];
            var hOpaque = hOpaqueExterior + hGround;
            var hEm = Iso13790FiveR1C.Eq63MassExternalCoefficient(hOpaque, hMs);
            var network = new Iso13790FiveR1CNetwork(
                input.Zone.UsefulFloorAreaSquareMetres, at, am, cm, hWindow, hOpaque, hVe, hIs, hMs, hEm);
            double Irradiance(Iso52016ElementInput w)
            {
                if (!boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(w.SolarOrientationId, out var values)) return 0d;
                return values[i];
            }
            double SolarGain(bool useProposedStates) => windows.Sum(w =>
            {
                var g=w.TotalSolarEnergyTransmittance;
                if(useProposedStates && solarProtectionStates.TryGetValue(w.ElementId,out var state) && state.ProposedClosed)g=state.ActiveSolarEnergyTransmittance;
                return w.AreaSquareMetres * g * Irradiance(w);
            });

            var massBefore=mass;
            var provisionalSolar=SolarGain(false);
            var provisionalHour = new Iso13790FiveR1CHourInput(
                months[i], boundary.OutdoorAirTemperatureCelsius[i], supplyControl.SupplyAirTemperatureCelsius,
                boundary.InternalHeatGainsWatts[i], provisionalSolar, boundary.HeatingSetpointCelsius[i], boundary.CoolingSetpointCelsius[i],
                input.Zone.MaximumHeatingPowerWatts, -input.Zone.MaximumCoolingPowerWatts);
            var provisional=Iso13790FiveR1C.CalculateForPower(network,provisionalHour,massBefore,0d);
            foreach(var (protectionState,window) in solarProtectionWindows)
                protectionState.Resolve(Irradiance(window),provisional.OperativeC);

            var sol = SolarGain(true);
            solar[i] = sol;
            var hour = provisionalHour with { SolarGainsWatts = sol };
            var free = Iso13790FiveR1C.CalculateForPower(network, hour, massBefore, 0d);
            freeOperative[i] = free.OperativeC;
            var actual = Iso13790FiveR1C.CalculateActualLoadOneHour(network, hour, mass, false);
            mass = actual.MassEndC;
            signed[i] = actual.AppliedLoadW;
            operative[i] = actual.OperativeC;
            air[i] = actual.AirC;
            surface[i] = actual.SurfaceC;
            previousReturnAir=actual.AirC;
            foreach(var state in solarProtectionStates.Values)state.Commit();

            if(trace is not null)
            {
                var initialization=i<input.InitializationHours;
                var timestamp=preparedWeatherSamples.Count==n
                    ? preparedWeatherSamples[i].Timestamp
                    : new DateTimeOffset(2001,1,1,0,0,0,TimeSpan.Zero).AddHours(i);
                var phiIa=Iso13790FiveR1C.EqC1PhiIa(hour.InternalGainsWatts);
                var phiM=Iso13790FiveR1C.EqC2PhiM(hour.InternalGainsWatts,hour.SolarGainsWatts,network.EffectiveMassAreaM2,network.TotalInternalAreaM2);
                var phiSt=Iso13790FiveR1C.EqC3PhiSt(hour.InternalGainsWatts,hour.SolarGainsWatts,network.EffectiveMassAreaM2,network.TotalInternalAreaM2,network.WindowTransmissionCoefficientWPerK);
                var h1=Iso13790FiveR1C.EqC6HTr1(network.VentilationCoefficientWPerK,network.InternalSurfaceAirCoefficientWPerK);
                var h2=Iso13790FiveR1C.EqC7HTr2(h1,network.WindowTransmissionCoefficientWPerK);
                var h3=Iso13790FiveR1C.EqC8HTr3(h2,network.MassSurfaceCoefficientWPerK);
                var phiMtot=Iso13790FiveR1C.EqC5PhiMtot(phiM,phiSt,phiIa,actual.AppliedLoadW,hour.OutdoorTemperatureCelsius,hour.SupplyTemperatureCelsius,network.MassExternalCoefficientWPerK,network.WindowTransmissionCoefficientWPerK,network.VentilationCoefficientWPerK,h1,h2,h3);
                var cPerHour=network.InternalHeatCapacityJPerK/3600d;
                var hs=h3+network.MassExternalCoefficientWPerK;
                var massResidual=actual.MassEndC*(cPerHour+0.5d*hs)-(massBefore*(cPerHour-0.5d*hs)+phiMtot);
                var vc=network.VentilationCoefficientWPerK==0d
                    ? phiIa+actual.AppliedLoadW
                    : h1*(hour.SupplyTemperatureCelsius+(phiIa+actual.AppliedLoadW)/network.VentilationCoefficientWPerK);
                var surfaceResidual=network.MassSurfaceCoefficientWPerK*actual.MassAverageC+phiSt+network.WindowTransmissionCoefficientWPerK*hour.OutdoorTemperatureCelsius+vc
                    -(network.MassSurfaceCoefficientWPerK+network.WindowTransmissionCoefficientWPerK+h1)*actual.SurfaceC;
                var airResidual=network.InternalSurfaceAirCoefficientWPerK*actual.SurfaceC+network.VentilationCoefficientWPerK*hour.SupplyTemperatureCelsius+phiIa+actual.AppliedLoadW
                    -(network.InternalSurfaceAirCoefficientWPerK+network.VentilationCoefficientWPerK)*actual.AirC;

                void N(string category,string quantity,double value,string unit,EawHourlyTraceScope scope=EawHourlyTraceScope.Zone,string objectId="")
                    => trace.Record(i,timestamp,category,quantity,scope,zoneId,objectId,value,unit,initialization);
                void T(string category,string quantity,string value,EawHourlyTraceScope scope=EawHourlyTraceScope.Zone,string objectId="")
                    => trace.RecordText(i,timestamp,category,quantity,scope,zoneId,objectId,value,initialization:initialization);

                N("time","month",months[i],"1",EawHourlyTraceScope.Global);
                T("time","phase",initialization?"INITIALIZATION":"REPORTING",EawHourlyTraceScope.Global);
                N("climate","outdoor_air_c",hour.OutdoorTemperatureCelsius,"degC");
                N("setpoint","heating_c",hour.HeatingSetpointCelsius,"degC");
                N("setpoint","cooling_c",hour.CoolingSetpointCelsius,"degC");
                N("gains","internal_w",hour.InternalGainsWatts,"W");
                N("gains","solar_w",hour.SolarGainsWatts,"W");
                foreach(var state in solarProtectionStates.Values)
                {
                    N("solar-protection","active",state.PreviousClosed?1d:0d,"1",EawHourlyTraceScope.Opening,state.ElementId);
                    N("solar-protection","active_gtot",state.ActiveSolarEnergyTransmittance,"1",EawHourlyTraceScope.Opening,state.ElementId);
                    N("solar-protection","incident_wm2",state.LastIrradianceWattsPerSquareMetre,"W/m2",EawHourlyTraceScope.Opening,state.ElementId);
                    T("solar-protection","mode",state.Mode,EawHourlyTraceScope.Opening,state.ElementId);
                }
                N("ventilation","actual_m3s",actualQv,"m3/s");
                N("ventilation","supply_air_c",hour.SupplyTemperatureCelsius,"degC");
                N("ventilation","hve_wk",hVe,"W/K");
                N("ventilation","heat_flow_w",hVe*(hour.SupplyTemperatureCelsius-actual.AirC),"W");
                N("ventilation","heat_recovery_active",supplyControl.HeatRecoveryActive?1d:0d,"1");
                N("ventilation","heat_recovery_bypass",supplyControl.HeatRecoveryBypassed?1d:0d,"1");
                N("ventilation","night_ventilation_active",airflow.NightVentilationActive?1d:0d,"1");

                N("legacy13790","floor_area_m2",network.FloorAreaM2,"m2");
                N("legacy13790","total_internal_area_m2",network.TotalInternalAreaM2,"m2");
                N("legacy13790","effective_mass_area_m2",network.EffectiveMassAreaM2,"m2");
                N("legacy13790","internal_heat_capacity_jk",network.InternalHeatCapacityJPerK,"J/K");
                N("legacy13790","h_window_wk",network.WindowTransmissionCoefficientWPerK,"W/K");
                N("legacy13790","h_opaque_wk",network.OpaqueTransmissionCoefficientWPerK,"W/K");
                N("legacy13790","h_ground_wk",hGround,"W/K");
                N("legacy13790","ground_btr",groundReduction.AnnualCoefficientWattsPerKelvin > 0d ? hGround / groundReduction.AnnualCoefficientWattsPerKelvin : 0d,"1");
                N("legacy13790","h_ve_wk",network.VentilationCoefficientWPerK,"W/K");
                N("legacy13790","h_is_wk",network.InternalSurfaceAirCoefficientWPerK,"W/K");
                N("legacy13790","h_ms_wk",network.MassSurfaceCoefficientWPerK,"W/K");
                N("legacy13790","h_em_wk",network.MassExternalCoefficientWPerK,"W/K");
                N("legacy13790","phi_ia_w",phiIa,"W");
                N("legacy13790","phi_m_w",phiM,"W");
                N("legacy13790","phi_st_w",phiSt,"W");
                N("legacy13790","h_tr1_wk",h1,"W/K");
                N("legacy13790","h_tr2_wk",h2,"W/K");
                N("legacy13790","h_tr3_wk",h3,"W/K");
                N("legacy13790","phi_mtot_w",phiMtot,"W");
                N("legacy13790","free_float_air_c",free.AirC,"degC");
                N("legacy13790","free_float_op_c",free.OperativeC,"degC");
                N("legacy13790","free_float_surface_c",free.SurfaceC,"degC");
                N("legacy13790","free_float_mass_end_c",free.MassEndC,"degC");
                N("legacy13790","air_c",actual.AirC,"degC");
                N("legacy13790","operative_c",actual.OperativeC,"degC");
                N("legacy13790","surface_c",actual.SurfaceC,"degC");
                N("legacy13790","mass_average_c",actual.MassAverageC,"degC");
                N("legacy13790","mass_end_c",actual.MassEndC,"degC");
                N("legacy13790","unrestricted_load_w",actual.UnrestrictedLoadW,"W");
                N("legacy13790","applied_load_w",actual.AppliedLoadW,"W");
                N("legacy13790","capacity_clipped",actual.LimitedByAvailablePower?1d:0d,"1");
                T("legacy13790","mode",actual.Mode);
                N("balance","iso13790_air_residual_w",airResidual,"W",EawHourlyTraceScope.Diagnostic);
                N("balance","iso13790_surface_residual_w",surfaceResidual,"W",EawHourlyTraceScope.Diagnostic);
                N("balance","iso13790_mass_residual_w",massResidual,"W",EawHourlyTraceScope.Diagnostic);
            }

            if (i < input.InitializationHours) continue;
            var m = months[i] - 1;
            if (actual.AppliedLoadW > 0d) monthlyH[m] += actual.AppliedLoadW / 1000d;
            else if (actual.AppliedLoadW < 0d) monthlyC[m] += -actual.AppliedLoadW / 1000d;
        }

        foreach(var state in solarProtectionStates.Values.OrderBy(x=>x.ElementId,StringComparer.Ordinal))
            diagnostics.Add($"ISO13790_SIMPLE_SOLAR_PROTECTION:{zoneId}:{state.ElementId}:mode={state.Mode};controlled-hours={state.ControlledHours};active-hours={state.ActiveHours};active-gTot={state.ActiveSolarEnergyTransmittance:R};controller=SHARED_REFERENCE_LOGIC_WITH_ISO52016.");
        diagnostics.AddRange(groundReduction.Diagnostics);
        diagnostics.Add($"ISO13790_VENTILATION_RUNTIME:{zoneId}:active-hours={ventilationActiveHours};night-free-cooling-hours={nightFreeCoolingHours};mean-qv={(flowSum/Math.Max(1,n)):0.#####} m3/s;max-qv={flowMax:0.#####} m3/s; heat-recovery-hours={heatRecoveryHours};bypass-hours={heatRecoveryBypassHours}; controller=SHARED_WITH_ISO52016.");

        var monthRows = Enumerable.Range(1, 12).Select(m => new EpbThermalBalanceMonthResult(
            m, monthlyH[m - 1], monthlyC[m - 1], null, null, null, null, null, null, null, null, null, null,
            "ISO13790-AnnexC-legacy-5R1C", "ISO13790-AnnexC-legacy-5R1C")).ToArray();
        var hourly = new EpbThermalBalanceHourlyResult(signed, operative, air, surface, solar, input.InitializationHours, input.AnnualHours)
        {
            FreeFloatingOperativeTemperatureCelsius = freeOperative,
            MonthIndexOneBased = months,
        };
        var reportLoads = signed.Skip(input.InitializationHours).ToArray();
        return new EpbThermalBalanceZoneResult(
            zoneId,
            monthRows,
            monthlyH.Sum(),
            monthlyC.Sum(),
            reportLoads.Where(x => x > 0d).DefaultIfEmpty(0d).Max(),
            reportLoads.Where(x => x < 0d).Select(Math.Abs).DefaultIfEmpty(0d).Max(),
            hourly);
    }

    private static IReadOnlyDictionary<string,LegacySolarProtectionState> PrepareSolarProtectionStates(
        string zoneId,
        IReadOnlyList<Iso52016ElementInput> windows,
        EawConstructionAssignment constructionContext,
        List<string> diagnostics)
    {
        var result=new Dictionary<string,LegacySolarProtectionState>(StringComparer.Ordinal);
        foreach(var element in windows)
        {
            if(!element.ElementId.StartsWith("WIN:",StringComparison.Ordinal))continue;
            var openingId=element.ElementId[4..];
            var ov=constructionContext.WindowOverride(openingId);
            if(ov is null || string.Equals(ov.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase))continue;
            var mode=EawSimpleSolarProtectionReferenceControl.Normalize(ov.SolarProtectionHourlyControl);
            if(mode==EawSimpleSolarProtectionReferenceControl.Off)continue;
            if(ov.ActivatedSolarEnergyTransmittance is not { } activeG)
                throw new InvalidOperationException($"ISO 13790 direct Solar Protection on opening '{openingId}' requires a resolved active-state gTot.");
            result[element.ElementId]=new LegacySolarProtectionState(element.ElementId,mode,activeG);
            diagnostics.Add($"ISO13790_SIMPLE_SOLAR_PROTECTION_OWNERSHIP:{zoneId}:{element.ElementId}:mode={mode};base=OPEN;active-gTot={activeG:R}.");
        }
        return result;
    }

    private sealed class LegacySolarProtectionState
    {
        public LegacySolarProtectionState(string elementId,string mode,double activeSolarEnergyTransmittance)
        {
            ElementId=elementId;Mode=mode;ActiveSolarEnergyTransmittance=activeSolarEnergyTransmittance;
            if(!double.IsFinite(activeSolarEnergyTransmittance)||activeSolarEnergyTransmittance<0d||activeSolarEnergyTransmittance>1d)
                throw new ArgumentOutOfRangeException(nameof(activeSolarEnergyTransmittance));
        }
        public string ElementId { get; }
        public string Mode { get; }
        public double ActiveSolarEnergyTransmittance { get; }
        public bool PreviousClosed { get; private set; }
        public bool ProposedClosed { get; private set; }
        public int ControlledHours { get; private set; }
        public int ActiveHours { get; private set; }
        public double LastIrradianceWattsPerSquareMetre { get; private set; }
        public void Resolve(double irradiance,double operativeTemperature)
        {
            LastIrradianceWattsPerSquareMetre=double.IsFinite(irradiance)&&irradiance>0d?irradiance:0d;
            ProposedClosed=EawSimpleSolarProtectionReferenceControl.ResolveClosed(Mode,PreviousClosed,LastIrradianceWattsPerSquareMetre,operativeTemperature);
        }
        public void Commit(){PreviousClosed=ProposedClosed;ControlledHours++;if(PreviousClosed)ActiveHours++;}
    }

    private sealed record Iso13790GroundReduction(
        double AnnualCoefficientWattsPerKelvin,
        IReadOnlyList<double> MonthlyCoefficientsWattsPerKelvin,
        IReadOnlyList<string> Diagnostics);

    /// <summary>
    /// Reduces resolved ISO 13370 ground cases to the ISO 13790 simple-hourly transmission form.
    /// ISO 13790:2008 §8.3.2.3 requires the ground temperature-difference effect to be represented
    /// by the ISO 13789 adjustment factor b_tr,x; that factor varies by month and also applies to
    /// the simple-hourly method. EAW therefore uses the Ground Audit monthly H_g values directly
    /// (equivalent to H_g,annual * b_tr,x) and never substitutes the ISO 52016 virtual-ground
    /// temperature/layer into the 5R1C network.
    /// </summary>
    private static Iso13790GroundReduction ResolveGroundReduction(
        string zoneId,
        IReadOnlyList<Iso52016ElementInput> groundElements,
        EawGroundAuditResult? groundContext,
        BuildingModelSnapshot buildingModel)
    {
        if (groundElements.Count == 0)
            return new Iso13790GroundReduction(0d, Enumerable.Repeat(0d,12).ToArray(), Array.Empty<string>());

        if (groundContext is null || !groundContext.IsReady)
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' has Ground elements but no ready internally materialized Ground Audit.");

        var zoneBoundaryIds = groundElements
            .Select(x => x.ElementId.StartsWith("GR:",StringComparison.Ordinal) ? x.ElementId[3..] : x.ElementId)
            .ToHashSet(StringComparer.Ordinal);
        var boundaryById = buildingModel.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var matchedBoundaryIds = new HashSet<string>(StringComparer.Ordinal);
        var annual = 0d;
        var monthly = new double[12];
        var diagnostics = new List<string>();

        foreach (var groundCase in groundContext.Cases.OrderBy(x=>x.Region.GroundContactRegionId,StringComparer.Ordinal))
        {
            var ownedIds = groundCase.Region.GroundBoundaryIds.Where(zoneBoundaryIds.Contains).ToArray();
            if (ownedIds.Length == 0) continue;
            foreach (var id in ownedIds) matchedBoundaryIds.Add(id);

            var hg = groundCase.SteadyPerformance.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin
                ?? throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' has no ISO 13370 annual H_g for ISO 13790 reduction.");
            if (!double.IsFinite(hg) || hg < 0d)
                throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' has invalid annual H_g={hg:R} W/K.");
            if (groundCase.MonthlyRows.Count != 12)
                throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' must expose 12 monthly ISO 13370 H_g rows for ISO 13790 simple-hourly reduction.");

            // One ISO 13370 region can span several thermal zones. ISO 13790 needs a zone H_tr,g.
            // Preserve the region coefficient exactly and allocate it only by the analytical ground-boundary
            // area owned by this zone. This is an explicit EAW cross-model allocation; the region total is
            // conserved exactly and the provenance remains visible.
            var allRegionBoundaries = groundCase.Region.GroundBoundaryIds
                .Where(boundaryById.ContainsKey)
                .Select(id=>boundaryById[id])
                .ToArray();
            if (allRegionBoundaries.Length == 0)
                throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' has no resolvable analytical ground boundaries.");
            static double GroundArea(BoundaryRecord b) => b.FloorLikeAreaM2 > 1e-9 ? b.FloorLikeAreaM2 : b.NetOpaqueAreaM2;
            var allArea = allRegionBoundaries.Sum(GroundArea);
            var ownedArea = ownedIds.Sum(id => boundaryById.TryGetValue(id,out var b) ? GroundArea(b) : 0d);
            if (!(allArea > 0d) || !(ownedArea > 0d))
                throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' cannot determine analytical boundary-area ownership for zone '{zoneId}'.");
            var fraction = ownedArea / allArea;

            annual += hg * fraction;
            for (var m=0;m<12;m++)
            {
                var hm=groundCase.MonthlyRows[m].AnnualDeltaTBasedGroundCoefficientWattsPerKelvin;
                if (!double.IsFinite(hm) || hm < 0d)
                    throw new InvalidOperationException($"Ground case '{groundCase.Region.GroundContactRegionId}' month {m+1} has invalid ISO 13370 monthly H_g={hm:R} W/K.");
                // Explicitly exercise ISO 13789 Eq.(4) as the normative reduction identity.
                var btr = hg > 0d ? Iso13789Equations.Eq4MonthlyGroundAdjustmentFactor(hm,hg) : 0d;
                monthly[m] += hg * btr * fraction;
            }

            diagnostics.Add($"ISO13790_GROUND_REDUCTION:{zoneId}:{groundCase.Region.GroundContactRegionId}:ISO13790_8.3.2.3_TO_ISO13789_EQ4_TO_ISO13370;annual-Hg={hg* fraction:R} W/K;zone-area-fraction={fraction:R}.");
            if (groundCase.Region.ZoneIds.Count > 1)
                diagnostics.Add($"ISO13790_GROUND_MULTI_ZONE_ALLOCATION:{zoneId}:{groundCase.Region.GroundContactRegionId}:EAW_ANALYTICAL_GROUND_BOUNDARY_AREA_SHARE;fraction={fraction:R};REGION_HG_CONSERVED.");
        }

        var missing = zoneBoundaryIds.Where(x=>!matchedBoundaryIds.Contains(x)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' has Ground boundaries without owning Ground Audit case: {string.Join(",",missing)}.");
        if (!(annual > 0d))
            throw new InvalidOperationException($"ISO 13790 legacy zone '{zoneId}' resolved zero annual ground heat-transfer coefficient.");

        return new Iso13790GroundReduction(annual,monthly,diagnostics);
    }

    private static double OpaqueU(Iso52016ElementInput e)
    {
        var r = e.ComponentThermalResistanceSquareMetreKelvinPerWatt
            ?? throw new InvalidOperationException($"Opaque element '{e.ElementId}' has no component thermal resistance.");
        var hi = e.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin + e.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin;
        var he = e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin + e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin;
        return 1d / (r + 1d / hi + 1d / he);
    }

    private static IReadOnlyList<int> BuildMonthIndex(int count)
    {
        if (count != 8760) throw new NotSupportedException("ISO 13790 legacy route requires MonthIndexOneBased for non-8760 series.");
        var days = new[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
        var result = new List<int>(8760);
        for (var m = 0; m < 12; m++) for (var h = 0; h < days[m] * 24; h++) result.Add(m + 1);
        return result;
    }
}
