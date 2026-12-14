using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.BuildingIntegration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Executes generator-only hourly calculations against the ACTUAL ISO 52016 hourly
/// ideal-heating series, without inventing DHW profiles, emission/distribution losses
/// or HVAC-to-zone feedback. Monthly H5056/H5050 remains the authoritative AT result.
/// This is a separate research/physical post-processing layer, not a final-energy
/// certificate or a thermally coupled ISO 52016 solve.
/// </summary>
public static class HourlyGenerationProductionRuntime
{
    public sealed record WeatherStep(double DurationHours, double OutdoorTemperatureCelsius);

    public sealed record PlantRun(
        string SystemId,
        IReadOnlyList<string> ZoneIds,
        IReadOnlyList<EawHourlyGenerationResult> Hours,
        double IdealHeatingNeedKilowattHours,
        double DeliveredHeatingKilowattHours,
        double UnmetHeatingKilowattHours,
        double GeneratorCarrierInputKilowattHours)
    {
        public bool IsThermallyCoupled => false;
        public IReadOnlyList<HourlyStorageProductionRuntime.Hour>? StorageHours { get; init; }
        public bool HasStorage => StorageHours is { Count: > 0 };
        public double StorageUsefulCircuitKilowattHours=>StorageHours?.Sum(x=>x.Tank.DeliveredUsefulKilowattHours)??0;
        public double StorageUnmetCircuitKilowattHours=>StorageHours?.Sum(x=>x.Tank.UnmetUsefulKilowattHours)??0;
        public IReadOnlyList<HourlyHeatingCircuitRuntime.StepResult>? HeatingCircuitHours { get; init; }
        public double NonRecoverableDistributionLossKilowattHours { get; init; }
        public double GeneratorHeatingRequestKilowattHours => HasStorage || C4EmissionHours is not null
            ? Hours.Sum(x=>x.HeatingDemandKilowattHours)
            : IdealHeatingNeedKilowattHours + NonRecoverableDistributionLossKilowattHours;
        public IReadOnlyList<En15316C4HourlyCouplingRuntime.Hour>? C4EmissionHours { get; init; }
        public double? VerifiedC4RoomHeatKilowattHours => C4EmissionHours is { } h && h.All(x=>x.Verified)
            ? h.Sum(x=>x.VerifiedDeliveredRoomHeatKwh!.Value) : null;
        public int UnresolvedC4Hours => C4EmissionHours?.Count(x=>!x.Verified)??0;
        public bool HasResolvedHourlyCircuit => HeatingCircuitHours is not null;
        /// <summary>Independent Stage 3C verification of the committed C.4 hours.</summary>
        public En15316C4ConservationAuditRuntime.PlantAudit? C4ConservationAudit { get; init; }
    }

    public sealed record CombinedPlantRun(string SystemId,
        IReadOnlyList<string> ZoneIds,TankInTankDispatchRuntime.Series Series,
        string DhwDrawSource,double RequiredDhwEnergyKilowattHours,
        double WithdrawnPotableLitres,
        IReadOnlyList<PotableDrawStep> PotableDrawHours);

    public sealed record Projection(
        string Status,
        IReadOnlyList<PlantRun> Plants,
        IReadOnlyList<string> Diagnostics,
        string Boundary)
    {
        public IReadOnlyList<CombinedPlantRun> CombinedPlants { get; init; } = Array.Empty<CombinedPlantRun>();
        public bool IsNormativeH5056Monthly => false;
        public bool IsCoupledToZoneTemperatures => false;
        public double GeneratorHeatingKilowattHours => Plants.Sum(p => p.DeliveredHeatingKilowattHours) + CombinedPlants.Sum(p=>p.Series.GeneratedHeatKwh);
        /// <summary>Unserved thermal demand at the generator boundary (including any explicitly modelled external circuit losses).</summary>
        public double UnmetGeneratorRequestKilowattHours => Plants.Sum(p => p.UnmetHeatingKilowattHours);
        /// <summary>Backward-compatible Repair6 name; with a resolved circuit this is generator shortfall, not a calculated room-comfort deficit.</summary>
        public double UnmetIdealHeatingKilowattHours => UnmetGeneratorRequestKilowattHours;
        public double ExplicitDistributionLossKilowattHours => Plants.Sum(p => p.NonRecoverableDistributionLossKilowattHours);
        public int PhysicalC4HourCount => Plants.Sum(p=>p.C4EmissionHours?.Count??0);
        /// <summary>Read-only cumulative QA; unverified room output remains nullable.</summary>
        public En15316C4ConservationAuditRuntime.ProjectionAudit? PhysicalC4ConservationAudit =>
            PhysicalC4HourCount==0?null:En15316C4ConservationAuditRuntime.Audit(this);
        public int UnresolvedPhysicalC4HourCount => Plants.Sum(p=>p.UnresolvedC4Hours);
        public double VerifiedC4RoomHeatKilowattHours => Plants.Sum(p=>p.C4EmissionHours?.Where(h=>h.Verified)
            .Sum(h=>h.VerifiedDeliveredRoomHeatKwh!.Value)??0);
        public double VerifiedC4UnmetRoomHeatKilowattHours => Plants.Sum(p=>p.C4EmissionHours?.Where(h=>h.Verified)
            .Sum(h=>h.VerifiedUnmetRoomHeatKwh!.Value)??0);
    }

    public const string Boundary = "POST_SOLVE_HOURLY_GENERATION_RESEARCH; optional frozen heating curve and " +
        "explicit non-recoverable distribution UA; missing UA means distribution losses unresolved; " +
        "optional EN 15316-1 Annex C.4 emitter and declared homogeneous storage/mixer/return-branch " +
        "energy-temperature ledger in Stage 3B.1; independent energy audit Stage 3C; no hydraulic transient flow, pump auxiliary or zone feedback; " +
        "not included in AT H5050 final energy";

    public static Projection Execute(
        EawBuildingSystems? systems,
        EpbThermalBalanceResult thermal,
        IReadOnlyList<WeatherStep> weather,
        EawIso52016HourlyMaterialization? materialization=null)
    {
        ArgumentNullException.ThrowIfNull(thermal);
        ArgumentNullException.ThrowIfNull(weather);
        thermal.Validate();
        if(thermal.Method != EpbThermalBalanceMethod.Hourly && thermal.Method != EpbThermalBalanceMethod.Legacy5R1C)
            throw new InvalidOperationException("REPAIR6-PROD-001: an hourly thermal result is required.");
        var notes = new List<string>();
        var runs = new List<PlantRun>();
        var combined = new List<CombinedPlantRun>();
        if(systems is null || systems.Heating.Count == 0)
            return new Projection("NoHeatingSystems", Array.Empty<PlantRun>(),
                new[]{"No authored Heating Systems: hourly generator execution not applicable."}, Boundary);
        var occupied = new HashSet<string>(StringComparer.Ordinal);
        var zones = thermal.Zones.ToDictionary(z => z.ZoneId, StringComparer.Ordinal);
        for(var i=0;i<systems.Heating.Count;i++)
        {
            var sys = systems.Heating[i];
            var systemId = $"HeatingSystem-{i+1}";
            if(sys.Data is not { } data)
            {
                notes.Add($"REPAIR6-PROD-010: {systemId} has no typed authoring data; no hourly generation claimed.");
                continue;
            }
            var zoneIds=data.ZoneIds.Select(z=>z.Value).Distinct(StringComparer.Ordinal).ToArray();
            if(zoneIds.Length==0 || zoneIds.Any(z=>!zones.ContainsKey(z)))
            {
                notes.Add($"REPAIR6-PROD-011: {systemId} has empty/unknown ZoneIds; hourly dispatch skipped.");
                continue;
            }
            if(zoneIds.Any(z=>occupied.Contains(z)))
            {
                notes.Add($"REPAIR6-PROD-012: {systemId} overlaps another heating system; no duplicated generator energy allowed.");
                continue;
            }
            if(data.ResolvedGenerationPlant is not { } plant)
            {
                notes.Add($"REPAIR6-PROD-013: {systemId} has no Zone Manager-resolved generation plant; no late materialization.");
                continue;
            }
            if(data.ResolvedHourlyHeatingCircuit is null &&
               (data.Emission?.DesignSupplyTemperatureCelsius is not { } sinkCheck || !double.IsFinite(sinkCheck)))
            {
                notes.Add($"REPAIR6-PROD-014: {systemId} lacks an authored heating design supply temperature; cannot assume 35 C.");
                continue;
            }
            try
            {
                if(data.ResolvedHourlyHeatingCircuit is { } circuit && data.Emission is { } emission &&
                   (emission.DesignSupplyTemperatureCelsius is { } configuredFlow &&
                      Math.Abs(configuredFlow-circuit.DesignSupplyTemperatureCelsius)>1e-8 ||
                    emission.DesignReturnTemperatureCelsius is { } configuredReturn &&
                      Math.Abs(configuredReturn-circuit.DesignReturnTemperatureCelsius)>1e-8))
                    throw new InvalidOperationException("REPAIR7-CURVE-010: emitter design temperatures conflict with frozen hourly circuit.");
                var sink=data.ResolvedHourlyHeatingCircuit?.DesignSupplyTemperatureCelsius
                    ?? data.Emission!.DesignSupplyTemperatureCelsius!.Value;
                var frozenC4=data.Emission?.FrozenEn15316C4Emission;
                if(frozenC4 is not null && data.ResolvedHourlyHeatingCircuit is null)
                    throw new InvalidOperationException("EN15316-1-3B-012: C4 requires a frozen source heating curve and declared nonrecoverable pipe UA.");
                if(data.ResolvedHourlyStorage?.TankInTank is not null)
                {
                    if(frozenC4 is not null)
                        throw new InvalidOperationException("EN15316-1-3B1-020: tank-in-tank with C.4 requires a combined DHW-space-heating service controller and cannot use the existing unrelated branch.");
                    if(materialization is null)
                        throw new InvalidOperationException("REPAIR95-PROD-001: materialized operating schedules are required for combined DHW.");
                    var resolved=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HourlyDomesticHotWaterDrawResolver.Resolve(data.ResolvedHourlyStorage,
                        zoneIds,thermal,materialization);
                    if(data.ResolvedHourlyHeatingCircuit is not { } combinedCircuit)
                        throw new InvalidOperationException("REPAIR95-PROD-002: combined storage requires frozen heating circuit.");
                    var series=ProjectCombinedSystem(plant,data.ResolvedHourlyStorage,zoneIds,thermal,
                        weather,combinedCircuit,resolved.Hours);
                    combined.Add(new CombinedPlantRun(systemId,Array.AsReadOnly(zoneIds),series,
                        resolved.Source,resolved.RequiredServiceEnergyKilowattHours,resolved.TotalWithdrawnLitres,resolved.Hours));
                    foreach(var zoneId in zoneIds)occupied.Add(zoneId);
                    notes.Add($"REPAIR95-PROD-100: {systemId}: DHW source={resolved.Source}; " +
                        $"physical withdrawn={resolved.TotalWithdrawnLitres:0.###} L, required service={resolved.RequiredServiceEnergyKilowattHours:0.###} kWh, " +
                        $"generator={series.GeneratedHeatKwh:0.###} kWh; energy residual={series.ResidualKwh:0.########} kWh; " +
                        "single carrier dispatch and separate potable/hydronic inventories.");
                    continue;
                }
                var run=ProjectSystem(systemId,plant,zoneIds,thermal,weather,sink,
                    data.ResolvedHourlyHeatingCircuit,data.ResolvedHourlyStorage,frozenC4);
                runs.Add(run);
                foreach(var zoneId in zoneIds) occupied.Add(zoneId);
                if(run.C4ConservationAudit is { } audit)
                    notes.Add($"EN15316-1-3C-100: {systemId}: independent per-step conservation PASS; " +
                        $"verified={audit.VerifiedHours}, unresolved={audit.UnresolvedHours}, " +
                        $"unattributed circuit discharge={audit.UnknownThermalOutputKwh:0.########} kWh; " +
                        "no second generator dispatch.");
                if(run.C4EmissionHours is not null)
                    notes.Add($"{(run.HasStorage?"EN15316-1-3B1-100":"EN15316-1-3B-100")}: {systemId} hourly C4: {run.C4EmissionHours.Count} steps, " +
                        $"verified room heat={run.C4EmissionHours.Where(h=>h.Verified).Sum(h=>h.VerifiedDeliveredRoomHeatKwh!.Value):0.###} kWh, " +
                        $"unresolved source hours={run.UnresolvedC4Hours}; no zone-temperature feedback or monthly H5056 replacement.");
                if(run.HasStorage)
                    notes.Add($"REPAIR92-STORAGE-100: {systemId}: generator output=storage accepted charge; " +
                        $"tank useful circuit heat={run.StorageUsefulCircuitKilowattHours:0.###} kWh; " +
                        $"unmet CIRCUIT request={run.StorageUnmetCircuitKilowattHours:0.###} kWh; not a coupled room temperature deficit.");
                if(run.HasResolvedHourlyCircuit)
                    notes.Add($"REPAIR7-CIRCUIT-100: {systemId} used frozen H5056 §5.3 hourly heating curve; " +
                        $"non-recoverable UA losses={run.NonRecoverableDistributionLossKilowattHours:0.###} kWh; " +
                        "still NOT coupled to room temperatures (storage only if explicitly configured).");
            }
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                notes.Add($"REPAIR6-PROD-015: {systemId} hourly generation unavailable: {ex.Message}");
            }
        }
        var totalZones = systems.Heating.Where(s=>s.Data is not null)
            .SelectMany(s=>s.Data!.ZoneIds).Select(z=>z.Value).Distinct(StringComparer.Ordinal).Count();
        if(runs.Count>0 || combined.Count>0)
            notes.Add("REPAIR6-PROD-100: Actual hourly ISO 52016 ideal-heating loads were processed. " +
                "Combined tank-in-tank DHW uses explicitly authored litres or B8110-5 + occupancy if declared; other heating routes do NOT infer DHW. Unmet loads do NOT alter ISO 52016 zone temperatures. " +
                "H5056/H5050 monthly results remain independent and authoritative for Austrian assessment.");
        var status=runs.Count==0&&combined.Count==0?"NotExecutable":notes.Any(n=>n.StartsWith("REPAIR6-PROD-01",StringComparison.Ordinal))||occupied.Count!=totalZones
            ? (combined.Count>0?"PartialCombinedDhwStorageResearch":runs.Any(r=>r.HasStorage)?"PartialStoragePostSolveResearch":"PartialGeneratorOnly")
            : combined.Count>0&&runs.Count==0?"CombinedDhwStorageResearch"
            : combined.Count>0?"MixedCombinedDhwStorageResearch"
            : runs.All(r=>r.HasStorage)?"StoragePostSolveResearch"
            : runs.Any(r=>r.HasStorage)?"MixedStoragePostSolveResearch"
            : runs.All(r=>r.HasResolvedHourlyCircuit)?"CircuitPostSolve"
            : runs.Any(r=>r.HasResolvedHourlyCircuit)?"MixedPostSolve"
            : "GeneratorOnly";
        if(runs.Any(r=>r.C4EmissionHours is {Count:>0}))
            status=runs.All(r=>r.C4EmissionHours is {Count:>0}) && occupied.Count==totalZones
                ? runs.All(r=>r.HasStorage)?"C4StorageHourlyPostSolve":"C4HourlyPhysicalPostSolve"
                : "MixedC4HourlyPhysicalPostSolve";
        var boundary=combined.Count>0
            ? Boundary+"; COMBINED_TANK_IN_TANK_RESEARCH: authored hourly/Daily24h litres priority; " +
              "fallback B8110-5 daily normative energy distributed by actual zone occupancy; " +
              "separate inner potable mass; generator energy counted once; NOT H5050 monthly" 
            : Boundary;
        return new Projection(status,Array.AsReadOnly(runs.ToArray()),Array.AsReadOnly(notes.ToArray()),boundary)
        {CombinedPlants=Array.AsReadOnly(combined.ToArray())};
    }

    /// <summary>
    /// Repair9.4 optional combined Heating/DHW seam: the ONLY permitted source for the
    /// potable draw is a caller-supplied, time-aligned series. H5056 monthly values
    /// MUST NOT be converted to artificial hourly withdrawals. The ordinary production
    /// Calculate path has no such series yet and explicitly refuses combined dispatch.
    /// This method computes the real ISO52016 heating loads on the same clock axis,
    /// and supplies them and the explicit DHW data to one combined generator ledger.
    /// </summary>
    public sealed record PotableDrawStep(double WithdrawnFromInnerLitres,
        double ColdWaterInletCelsius,double RequiredDhwOutletCelsius);

    public static TankInTankDispatchRuntime.Series ProjectCombinedSystem(
        EawUniversalGenerationPlant generation,EawResolvedHourlyStorage storage,
        IReadOnlyList<string> zoneIds,EpbThermalBalanceResult thermal,
        IReadOnlyList<WeatherStep> weather,EawResolvedHourlyHeatingCircuit circuit,
        IReadOnlyList<PotableDrawStep> potableDraw)
    {
        UniversalGenerationRuntime.Validate(generation);
        storage.Validate();circuit.Validate();
        if(storage.TankInTank is null)
            throw new InvalidOperationException("REPAIR94-PROD-001: combined dispatch requires tank-in-tank definition.");
        ArgumentNullException.ThrowIfNull(potableDraw);
        if(zoneIds.Count==0||zoneIds.Distinct(StringComparer.Ordinal).Count()!=zoneIds.Count)
            throw new InvalidOperationException("REPAIR94-PROD-002: missing or duplicated zone ownership.");
        var map=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        var matched=zoneIds.Select(id=>map.TryGetValue(id,out var z)?z:
            throw new InvalidOperationException($"REPAIR94-PROD-003: unknown thermal zone {id}.")).ToArray();
        if(matched.Any(z=>z.Hourly is null))
            throw new InvalidOperationException("REPAIR94-PROD-004: missing ISO52016 hourly thermal series.");
        var init=matched[0].Hourly!.InitializationHours;
        var annual=matched[0].Hourly!.AnnualHours;
        if(matched.Any(z=>z.Hourly!.InitializationHours!=init||z.Hourly.AnnualHours!=annual)||
           weather.Count!=init+annual||potableDraw.Count!=annual)
            throw new InvalidOperationException("REPAIR94-PROD-005: DHW, weather and ISO52016 clock axes disagree; no interpolation assumed.");
        var requests=new TankInTankDispatchRuntime.DemandStep[annual];
        for(var j=0;j<annual;j++)
        {
            var k=j+init;
            var w=weather[k];
            var d=potableDraw[j];
            var thermalPower=matched.Sum(z=>Math.Max(0,z.Hourly!.SignedLoadWatts[k]))/1000.0;
            var evaluation=HourlyHeatingCircuitRuntime.Evaluate(circuit,
                w.OutdoorTemperatureCelsius,thermalPower,w.DurationHours);
            requests[j]=new TankInTankDispatchRuntime.DemandStep(
                w.DurationHours,w.OutdoorTemperatureCelsius,
                evaluation.GeneratorHeatingRequestKilowattHours,
                evaluation.GeneratorRequiredSupplyTemperatureCelsius,
                d.WithdrawnFromInnerLitres,d.ColdWaterInletCelsius,d.RequiredDhwOutletCelsius);
        }
        return TankInTankDispatchRuntime.ExecuteSeries(generation,storage,requests);
    }

    /// <summary>Pure, regression-testable system projection on source-owned time grid.
    /// Initialization hours are skipped; the thermal load sign convention is positive for heating.</summary>
    private static PlantRun SealC4Conservation(PlantRun run) => run with
    {
        C4ConservationAudit=En15316C4ConservationAuditRuntime.Audit(run)
    };

    public static PlantRun ProjectSystem(
        string systemId,EawUniversalGenerationPlant plant,IReadOnlyList<string> zoneIds,
        EpbThermalBalanceResult thermal,IReadOnlyList<WeatherStep> weather,double heatingSinkTemperatureCelsius,
        EawResolvedHourlyHeatingCircuit? hourlyCircuit=null,
        EawResolvedHourlyStorage? storage=null,
        EawFrozenEn15316C4Emission? frozenC4=null)
    {
        UniversalGenerationRuntime.Validate(plant);
        // A demand-free year must not make an unresolved plant look executable.
        foreach(var generator in plant.Generators)
        {
            if(generator.RatedThermalPowerKilowatts is not { } power || power<=0)
                throw new InvalidOperationException($"REPAIR6-PROD-009: {generator.Id} lacks hourly thermal rated power.");
            if(generator.Kind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump)
            {
                if(generator.ThermodynamicQualityFactor is null || generator.HeatPumpFamily is null)
                    throw new InvalidOperationException($"REPAIR6-PROD-009: {generator.Id} lacks H5056 f0/family for hourly calculation.");
            }
            else if(generator.ConversionEfficiency is null)
                throw new InvalidOperationException($"REPAIR6-PROD-009: {generator.Id} lacks generator conversion model.");
        }
        if(string.IsNullOrWhiteSpace(systemId) || zoneIds.Count==0 || !double.IsFinite(heatingSinkTemperatureCelsius))
            throw new InvalidOperationException("REPAIR6-PROD-002: invalid system ID, zone list or sink temperature.");
        var map=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        var matched=zoneIds.Select(id=>map.TryGetValue(id,out var z)?z:
            throw new InvalidOperationException($"REPAIR6-PROD-003: unknown zone {id}.")).ToArray();
        if(zoneIds.Distinct(StringComparer.Ordinal).Count()!=zoneIds.Count)
            throw new InvalidOperationException("REPAIR6-PROD-004: duplicated zone ownership.");
        if(matched.Any(z=>z.Hourly is null))
            throw new InvalidOperationException("REPAIR6-PROD-005: missing hourly thermal zone vector.");
        var init=matched[0].Hourly!.InitializationHours;
        var annual=matched[0].Hourly!.AnnualHours;
        if(matched.Any(z=>z.Hourly!.InitializationHours!=init||z.Hourly.AnnualHours!=annual) || weather.Count!=init+annual)
            throw new InvalidOperationException("REPAIR6-PROD-006: weather/zone time axes disagree.");
        hourlyCircuit?.Validate();
        if(hourlyCircuit is not null && Math.Abs(heatingSinkTemperatureCelsius-hourlyCircuit.DesignSupplyTemperatureCelsius)>1e-8)
            throw new InvalidOperationException("REPAIR7-CURVE-007: inconsistent frozen design supply temperature.");
        if(frozenC4 is not null && storage is not null)
        {
            if(hourlyCircuit is null)
                throw new InvalidOperationException("EN15316-1-3B1-030: storage-C4 requires frozen heating circuit.");
            if(hourlyCircuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw new InvalidOperationException("EN15316-1-3B1-031: missing common external UA, explicit zero required for independent branches.");
            var c4Hours=new En15316C4HourlyCouplingRuntime.Hour[annual];
            var tankHours=new HourlyStorageProductionRuntime.Hour[annual];
            var generationHours=new EawHourlyGenerationResult[annual];
            var circuitSteps=new HourlyHeatingCircuitRuntime.StepResult[annual];
            var tankState=new PhysicalStorageRuntime.State(storage.InitialTemperatureCelsius);
            EawHourlyGenerationState? generatorState=null;
            for(var j=0;j<annual;j++)
            {
                var w=weather[init+j];
                if(!double.IsFinite(w.DurationHours)||w.DurationHours<=0||!double.IsFinite(w.OutdoorTemperatureCelsius))
                    throw new InvalidOperationException("EN15316-1-3B1-032: invalid weather step.");
                var loads=matched.Select(z=>new En15316C4HourlyCouplingRuntime.ZoneDemand(z.ZoneId,
                    Math.Max(0,z.Hourly!.SignedLoadWatts[init+j])/1000*w.DurationHours)).ToArray();
                var plan=En15316C4HourlyCouplingRuntime.Prepare(frozenC4,hourlyCircuit,loads,
                    w.OutdoorTemperatureCelsius,w.DurationHours);
                var coupled=En15316C4StorageCouplingRuntime.Step(plant,storage,tankState,generatorState,
                    frozenC4,plan,w.DurationHours,w.OutdoorTemperatureCelsius,
                    hourlyCircuit.DistributionLossEnvironmentTemperatureCelsius!.Value);
                c4Hours[j]=coupled.Emission;tankHours[j]=coupled.Storage;
                generationHours[j]=coupled.Storage.Generator;
                tankState=coupled.Storage.Tank.EndState;generatorState=coupled.Storage.Generator.NextState;
                var step=HourlyHeatingCircuitRuntime.Evaluate(hourlyCircuit,w.OutdoorTemperatureCelsius,
                    plan.RequestedRoomHeatKwh/w.DurationHours,w.DurationHours);
                circuitSteps[j]=step with {
                    EmitterSupplyTemperatureCelsius=plan.ZoneEmissions[0].Emission.EmitterFlowTemperatureC,
                    EmitterReturnTemperatureCelsius=plan.ZoneEmissions[0].Emission.EmitterReturnTemperatureC,
                    GeneratorRequiredSupplyTemperatureCelsius=plan.SourceFlowTemperatureC,
                    NonRecoverableDistributionLossKilowattHours=coupled.Emission.Verified?plan.NonRecoverableDistributionLossKwh:0,
                    GeneratorHeatingRequestKilowattHours=coupled.Storage.HeatingCircuitRequestKilowattHours,
                    Boundary=En15316C4StorageCouplingRuntime.Boundary
                };
            }
            var produced=generationHours.Sum(x=>x.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours));
            var withdrawn=tankHours.Sum(x=>x.Tank.DeliveredUsefulKilowattHours);
            var ambient=tankHours.Sum(x=>x.Tank.AmbientExchangeKilowattHours);
            var delta=tankHours.Sum(x=>x.Tank.DeltaStoredEnergyKilowattHours);
            if(Math.Abs(produced-withdrawn-ambient-delta)>1e-8*Math.Max(1,produced))
                throw new InvalidOperationException("EN15316-1-3B1-033: yearly source-storage conservation violated.");
            return SealC4Conservation(new PlantRun(systemId,Array.AsReadOnly(zoneIds.ToArray()),Array.AsReadOnly(generationHours),
                c4Hours.Sum(x=>x.RequestedRoomHeatKwh),produced,
                generationHours.Sum(x=>x.UnmetHeatingKilowattHours),
                generationHours.Sum(x=>x.ByGenerator.Sum(g=>g.CarrierInputKilowattHours)))
            {
                StorageHours=Array.AsReadOnly(tankHours),
                HeatingCircuitHours=Array.AsReadOnly(circuitSteps),
                C4EmissionHours=Array.AsReadOnly(c4Hours),
                NonRecoverableDistributionLossKilowattHours=c4Hours.Where(x=>x.Verified)
                    .Sum(x=>x.NonRecoverableDistributionLossKwh)
            });
        }
        if(frozenC4 is not null)
        {
            if(storage is not null || hourlyCircuit is null)
                throw new InvalidOperationException("EN15316-1-3B-013: physical emitter requires a direct, storage-free hourly source with frozen circuit.");
            if(hourlyCircuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw new InvalidOperationException("EN15316-1-3B-003: unknown external pipe losses cannot be counted as zero.");
            var c4Outputs=new En15316C4HourlyCouplingRuntime.Hour[annual];
            var dispatchOutputs=new EawHourlyGenerationResult[annual];
            var curveOutputs=new HourlyHeatingCircuitRuntime.StepResult[annual];
            EawHourlyGenerationState? previous=null;
            for(var j=0;j<annual;j++)
            {
                var w=weather[init+j];
                if(!double.IsFinite(w.DurationHours)||w.DurationHours<=0||!double.IsFinite(w.OutdoorTemperatureCelsius))
                    throw new InvalidOperationException("EN15316-1-3B-014: invalid weather duration/temperature.");
                var zonesForHour=matched.Select(z=>new En15316C4HourlyCouplingRuntime.ZoneDemand(
                    z.ZoneId,Math.Max(0,z.Hourly!.SignedLoadWatts[init+j])/1000*w.DurationHours)).ToArray();
                var plan=En15316C4HourlyCouplingRuntime.Prepare(frozenC4,hourlyCircuit,zonesForHour,
                    w.OutdoorTemperatureCelsius,w.DurationHours);
                // Probe for quasi-steady ON power; this output is NEVER recorded as generated energy,
                // and its transient state is NEVER committed. The actual dispatch below is executed once.
                var onRequest=new EawHourlyGenerationRequest(w.DurationHours,w.OutdoorTemperatureCelsius,
                    plan.MaximumSimultaneousSourceOnPowerKw,plan.SourceFlowTemperatureC);
                var probe=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(plant,onRequest,previous);
                var onAvailable=probe.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours);
                var confirmed=onAvailable+1e-8*Math.Max(1,plan.MaximumSimultaneousSourceOnPowerKw*w.DurationHours)>=
                    plan.MaximumSimultaneousSourceOnPowerKw*w.DurationHours;
                // No false physical delivery if the plant cannot sustain the required ON power.
                // Zero-load step keeps generator control history, but marks room delivery unknown.
                var request=new EawHourlyGenerationRequest(w.DurationHours,w.OutdoorTemperatureCelsius,
                    confirmed?plan.GeneratorThermalRequestKwh/w.DurationHours:0,plan.SourceFlowTemperatureC);
                var generated=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(plant,request,previous);
                previous=generated.NextState;
                var actual=generated.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours);
                var emissionHour=En15316C4HourlyCouplingRuntime.Finish(plan,actual,confirmed);
                c4Outputs[j]=emissionHour;
                dispatchOutputs[j]=generated;
                // The existing H5056 hourly curve is merely the supply SETPOINT here.
                // The C4 loss/flow/return and actual generator request supersede its conventional
                // full-hour emitter/distribution estimates in this physical research branch.
                var curve=HourlyHeatingCircuitRuntime.Evaluate(hourlyCircuit,w.OutdoorTemperatureCelsius,
                    plan.RequestedRoomHeatKwh/w.DurationHours,w.DurationHours);
                curveOutputs[j]=curve with {
                    EmitterSupplyTemperatureCelsius=plan.ZoneEmissions[0].Emission.EmitterFlowTemperatureC,
                    EmitterReturnTemperatureCelsius=plan.ZoneEmissions[0].Emission.EmitterReturnTemperatureC,
                    GeneratorRequiredSupplyTemperatureCelsius=plan.SourceFlowTemperatureC,
                    NonRecoverableDistributionLossKilowattHours=emissionHour.Verified?plan.NonRecoverableDistributionLossKwh:0,
                    GeneratorHeatingRequestKilowattHours=generated.HeatingDemandKilowattHours,
                    Boundary=En15316C4HourlyCouplingRuntime.Boundary};
            }
            var idealSum=c4Outputs.Sum(x=>x.RequestedRoomHeatKwh);
            var generatedSum=dispatchOutputs.Sum(x=>x.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours));
            return SealC4Conservation(new PlantRun(systemId,Array.AsReadOnly(zoneIds.ToArray()),Array.AsReadOnly(dispatchOutputs),
                idealSum,generatedSum,dispatchOutputs.Sum(x=>x.UnmetHeatingKilowattHours),
                dispatchOutputs.Sum(x=>x.ByGenerator.Sum(g=>g.CarrierInputKilowattHours)))
            {
                HeatingCircuitHours=Array.AsReadOnly(curveOutputs),
                NonRecoverableDistributionLossKilowattHours=c4Outputs.Where(x=>x.Verified).Sum(x=>x.NonRecoverableDistributionLossKwh),
                C4EmissionHours=Array.AsReadOnly(c4Outputs)
            });
        }
        var requests=new EawHourlyGenerationRequest[annual];
        var circuitHours=hourlyCircuit is null?null:new HourlyHeatingCircuitRuntime.StepResult[annual];
        for(var j=0;j<annual;j++)
        {
            var k=init+j;
            var weatherStep=weather[k];
            if(!double.IsFinite(weatherStep.DurationHours)||weatherStep.DurationHours<=0||
               !double.IsFinite(weatherStep.OutdoorTemperatureCelsius))
                throw new InvalidOperationException("REPAIR6-PROD-007: invalid weather step.");
            var heatingW=matched.Sum(z=>Math.Max(0,z.Hourly!.SignedLoadWatts[k]));
            var idealHeat=heatingW/1000.0;
            if(hourlyCircuit is not null)
            {
                var circuitStep=HourlyHeatingCircuitRuntime.Evaluate(hourlyCircuit,
                    weatherStep.OutdoorTemperatureCelsius,idealHeat,weatherStep.DurationHours);
                circuitHours![j]=circuitStep;
                requests[j]=new EawHourlyGenerationRequest(weatherStep.DurationHours,
                    weatherStep.OutdoorTemperatureCelsius,
                    circuitStep.GeneratorHeatingRequestKilowattHours/weatherStep.DurationHours,
                    circuitStep.GeneratorRequiredSupplyTemperatureCelsius);
            }
            else requests[j]=new EawHourlyGenerationRequest(weatherStep.DurationHours,
                weatherStep.OutdoorTemperatureCelsius,idealHeat,heatingSinkTemperatureCelsius);
        }
        if(storage is not null)
        {
            storage.Validate();
            if(storage.TankInTank is not null)
                throw new InvalidOperationException("REPAIR94-PROD-006: Calculate has no validated per-hour potable volume/inlet series; combined tank-in-tank intentionally not executed. Use ProjectCombinedSystem with explicit inputs.");
            if(hourlyCircuit is null || circuitHours is null)
                throw new InvalidOperationException("REPAIR92-PROD-001: tank circuit requires frozen hourly heating curve and load/UA provenance.");
            if(hourlyCircuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw new InvalidOperationException("REPAIR92-PROD-002: external distribution losses unresolved; no speculative storage heat balance.");
            var tankHours=new HourlyStorageProductionRuntime.Hour[annual];
            var generated=new EawHourlyGenerationResult[annual];
            var tankState=new PhysicalStorageRuntime.State(storage.InitialTemperatureCelsius);
            EawHourlyGenerationState? generatorState=null;
            for(var j=0;j<annual;j++)
            {
                var load=circuitHours[j];
                var request=requests[j];
                var hour=HourlyStorageProductionRuntime.Step(plant,storage,tankState,generatorState,
                    request.DurationHours,request.OutdoorTemperatureCelsius,load.GeneratorHeatingRequestKilowattHours,
                    load.GeneratorRequiredSupplyTemperatureCelsius);
                tankHours[j]=hour;generated[j]=hour.Generator;
                tankState=hour.Tank.EndState;generatorState=hour.Generator.NextState;
            }
            var cumulativeGenerator=generated.Sum(x=>x.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours));
            var accepted=tankHours.Sum(x=>x.Tank.AcceptedChargeKilowattHours);
            var deliveredStore=tankHours.Sum(x=>x.Tank.DeliveredUsefulKilowattHours);
            var lost=tankHours.Sum(x=>x.Tank.AmbientExchangeKilowattHours);
            var delta=tankHours.Sum(x=>x.Tank.DeltaStoredEnergyKilowattHours);
            if(Math.Abs(cumulativeGenerator-accepted)>1e-7*Math.Max(1,cumulativeGenerator) ||
               Math.Abs(cumulativeGenerator-deliveredStore-lost-delta)>1e-7*Math.Max(1,cumulativeGenerator))
                throw new InvalidOperationException("REPAIR92-PROD-003: generator/tank yearly energy conservation violated.");
            var ideal=circuitHours.Sum(x=>x.IdealZoneHeatingDemandKilowattHours);
            var distributionLoss=circuitHours.Sum(x=>x.NonRecoverableDistributionLossKilowattHours);
            return new PlantRun(systemId,Array.AsReadOnly(zoneIds.ToArray()),Array.AsReadOnly(generated),
                ideal,cumulativeGenerator,generated.Sum(x=>x.UnmetHeatingKilowattHours),
                generated.Sum(x=>x.ByGenerator.Sum(g=>g.CarrierInputKilowattHours)))
            {
                HeatingCircuitHours=Array.AsReadOnly(circuitHours),
                NonRecoverableDistributionLossKilowattHours=distributionLoss,
                StorageHours=Array.AsReadOnly(tankHours)
            };
        }
        var calculated=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.ExecuteSeries(plant,requests);
        var need=calculated.Sum(x=>x.HeatingDemandKilowattHours);
        var delivered=calculated.Sum(x=>x.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours));
        var unmet=calculated.Sum(x=>x.UnmetHeatingKilowattHours);
        if(Math.Abs(need-delivered-unmet)>1e-6*Math.Max(1,need))
            throw new InvalidOperationException("REPAIR6-PROD-008: annual hourly generation heat balance is inconsistent.");
        var thermalIdeal=circuitHours?.Sum(x=>x.IdealZoneHeatingDemandKilowattHours)??need;
        var circuitLoss=circuitHours?.Sum(x=>x.NonRecoverableDistributionLossKilowattHours)??0;
        if(Math.Abs(thermalIdeal+circuitLoss-need)>1e-6*Math.Max(1,need))
            throw new InvalidOperationException("REPAIR7-CURVE-008: generator request must equal ideal heat plus explicit distribution losses.");
        return new PlantRun(systemId,Array.AsReadOnly(zoneIds.ToArray()),calculated,thermalIdeal,delivered,unmet,
            calculated.Sum(x=>x.ByGenerator.Sum(g=>g.CarrierInputKilowattHours)))
        {
            HeatingCircuitHours=circuitHours is null?null:Array.AsReadOnly(circuitHours),
            NonRecoverableDistributionLossKilowattHours=circuitLoss
        };
    }
}
