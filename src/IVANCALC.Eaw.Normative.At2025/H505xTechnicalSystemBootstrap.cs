using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Normative.At2025;

public enum H505xBootstrapFindingSeverity { Information, Warning, Error }

public sealed record H505xBootstrapFinding(
    string Code,
    H505xBootstrapFindingSeverity Severity,
    string Message,
    string SourceId);

public sealed record H505xTechnicalSystemBootstrapResult(
    EawTechnicalSystemModel Model,
    EawTechnicalSystemValidationResult Validation,
    IReadOnlyList<H505xBootstrapFinding> Findings)
{
    public bool IsValid => Validation.IsValid && Findings.All(x => x.Severity != H505xBootstrapFindingSeverity.Error);
}

/// <summary>
/// Phase 7.23.1 bootstrap: extracts provider-neutral physical topology from the currently executable
/// H 5056/H 5057/H 5058 authoring contracts.  It deliberately does not alter the production H505x
/// solvers and never fabricates topology that the source contracts cannot identify.
/// </summary>
public static class H505xTechnicalSystemBootstrap
{
    public const string SchemaVersion = "7.23.1-h505x-bootstrap-1";

    // Explicit ordered sources for a single hydronic zone. The order is
    // service priority. The separate electric cylinder is not a heat source.
    public sealed record HeatSource(string Id,string Technology,H5056EnergyCarrier Carrier,double RatedKw,string Source);
    public sealed record LocalPlant(ZoneId Zone,string CircuitId,double Supply,double Return,
        IReadOnlyList<HeatSource> Heating,string DhwGeneratorId,double CylinderLitres,string Source,double? DhwHeatPumpKw=null)
    {
        public H5056DhwLossInput? ElectricCylinder {get;init;}

        public H5056HeatingDhwDefinition ReleaseWater(H5056HeatingDhwDefinition heating,EawTechnicalSystemModel graph)
        {
            if(ElectricCylinder is not {} loss)return heating;
            var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
            if(!topology.IsCalculationReady||DhwHeatPumpKw.HasValue||heating.ZoneId!=Zone||
               heating.DhwTopology is not null||heating.StorageTopology.Count!=0||
               H5056ResolvedHeatingEquipment.TryDhw(heating,out _)||
               loss.StorageType!=H5056DhwStorageType.DirectElectricPost1994||
               loss.SystemUnitCount!=1||loss.LocalStorageUnitCount.HasValue||
               loss.StorageVolumeLitres!=CylinderLitres||loss.HasCirculation||loss.StorageHasSolarRegister||
               !double.IsFinite(CylinderLitres)||CylinderLitres<=0)
                throw new InvalidOperationException("Competing, missing or incompatible local water equipment.");
            var path=topology.Paths.Single(p=>p.ZoneId==Zone&&p.Service==EawTechnicalService.DomesticHotWater);
            var machine=graph.GeneratorUnits.Single(g=>g.Id==DhwGeneratorId);
            var store=graph.StorageUnits.Single(t=>t.Id==path.StorageUnitIds.Single());
            if(EawCanonicalGeneratorDispatch.Bind(topology,path).RequireSingleGenerator()!=machine.Id||
               machine.TechnologyId!="DIRECT_ELECTRIC_DHW"||machine.Services!=EawTechnicalService.DomesticHotWater||
               machine.Ports.Single(p=>p.Role==EawEnergyPortRole.DrivingEnergy).CarrierId!="ELECTRICITY"||
               store.Services!=EawTechnicalService.DomesticHotWater||store.VolumeLitres!=CylinderLitres||
               (store.EquipmentMultiplicity??1)!=1||Heating.Any(h=>h.Id==machine.Id))
                throw new InvalidOperationException("Electric cylinder owner or rated volume changed after graph release.");
            var connection=new H5056DhwPhysicalTopology(loss,H5056DhwGeneratorConnection.IndependentDirectElectric,
                machine.Id,loss.Source).Validate();
            return heating with {DhwTopology=connection};
        }
    }

    public static H505xTechnicalSystemBootstrapResult Materialize(
        IEnumerable<H5056HeatingDhwDefinition>? heatingDhw = null,
        IEnumerable<H5057RltDefinition>? rlt = null,
        IEnumerable<H5058CoolingDefinition>? cooling = null,
        string sourceId = "AT2025-H505X-BOOTSTRAP", LocalPlant? plant=null)
        => Build(heatingDhw,rlt,cooling,sourceId,plant,null);

    // Each hypothetical reference installation owns its circuits and tanks,
    // even when its equipment technology matches another service benchmark.
    public static H505xTechnicalSystemBootstrapResult MaterializeReference(
        H5056HeatingDhwDefinition heating,string scope,IEnumerable<H5058CoolingDefinition>? cooling=null)
    {
        if(string.IsNullOrWhiteSpace(scope)||heating.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator})
            throw new InvalidOperationException("Independent reference scope and charging owner required.");
        return Build(new[]{heating},null,cooling,scope,null,null,scope);
    }

    public static H505xTechnicalSystemBootstrapResult MaterializeHeatPump(
        H5056HeatingDhwDefinition heating,H5056LocalHeatPumpEquipment equipment,
        IEnumerable<H5057RltDefinition>? rlt=null,IEnumerable<H5058CoolingDefinition>? cooling=null)
    {
        var kind=H5056ResolvedHeatingEquipment.GeneratorKind(heating);
        if(kind is not (H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump)||
           heating.Overrides?.NominalHeatingPowerKilowatts!=equipment.NominalHeatPumpKilowatts||
           heating.GeneratorClassification is not null)
            throw new InvalidOperationException("Local heat pump rating or source differs from the installed machine.");
        equipment.Validate(kind==H5056GeneratorKind.HeatPump);
        return Build(new[]{heating},rlt,cooling,"AT2025-H505X-BOOTSTRAP",null,equipment);
    }

    private static H505xTechnicalSystemBootstrapResult Build(
        IEnumerable<H5056HeatingDhwDefinition>? heatingDhw,IEnumerable<H5057RltDefinition>? rlt,
        IEnumerable<H5058CoolingDefinition>? cooling,string sourceId,LocalPlant? plant,H5056LocalHeatPumpEquipment? equipment,string? referenceScope=null)
    {
        var emissions = new List<EawEmissionSystem>();
        var assignments = new List<EawZoneEmissionAssignment>();
        var circuits = new List<EawDistributionCircuit>();
        var generators = new List<EawGeneratorUnit>();
        var storages = new List<EawStorageUnit>();
        var plants = new List<EawPlant>();
        var connections = new List<EawSystemConnection>();
        var dispatches = new List<EawDispatchPolicy>();
        var findings = new List<H505xBootstrapFinding>();

        var heating=(heatingDhw??Array.Empty<H5056HeatingDhwDefinition>()).ToArray();
        if(plant is not null)
        {
            var ids=plant.Heating.Select(g=>g.Id).Append(plant.CircuitId).Append(plant.DhwGeneratorId).ToArray();
            if(heating.Length!=1||heating[0].ZoneId!=plant.Zone||plant.Heating.Count==0||
               ids.Any(string.IsNullOrWhiteSpace)||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||
               string.IsNullOrWhiteSpace(plant.Source)||!double.IsFinite(plant.Supply)||!double.IsFinite(plant.Return)||
               (plant.DhwHeatPumpKw is double kw&&(!double.IsFinite(kw)||kw<=0))||
               plant.Supply<=plant.Return||!double.IsFinite(plant.CylinderLitres)||plant.CylinderLitres<=0||
               plant.Heating.Any(g=>!double.IsFinite(g.RatedKw)||g.RatedKw<=0||string.IsNullOrWhiteSpace(g.Source)||string.IsNullOrWhiteSpace(g.Technology))||
               heating[0].DhwTopology is not null||heating[0].StorageTopology.Any()||heating[0].NativeGeneratorIdentity is not null||
               heating[0].GeneratorClassification is not null||heating[0].DirectEquipmentRows is not null||
               heating[0].HeatingDistributionAuthoring is not null||heating[0].HeatingStorageAuthoring is not null||
               H5056ResolvedHeatingEquipment.TryDistribution(heating[0],out _)||
               H5056ResolvedHeatingEquipment.TryDhw(heating[0],out _)||
               H5056ResolvedHeatingEquipment.TryGeneration(heating[0],out _))
                throw new InvalidOperationException("Invalid or competing physical plant declarations.");
        }
        foreach (var definition in heating)
            AddH5056(definition, emissions, assignments, circuits, generators, storages, plants, connections, dispatches, findings,plant,equipment,referenceScope);
        foreach (var definition in rlt ?? Array.Empty<H5057RltDefinition>())
            AddH5057(definition, circuits, findings);
        foreach (var definition in cooling ?? Array.Empty<H5058CoolingDefinition>())
            AddH5058(definition, emissions, assignments, circuits, generators, plants, connections, dispatches, findings);

        var model = new EawTechnicalSystemModel(
            SchemaVersion,
            emissions,
            assignments,
            circuits,
            generators,
            storages,
            plants,
            connections,
            dispatches,
            sourceId);
        var validation = EawTechnicalSystemValidator.Validate(model);
        return new H505xTechnicalSystemBootstrapResult(model, validation, findings);
    }

    private static void AddH5056(
        H5056HeatingDhwDefinition definition,
        ICollection<EawEmissionSystem> emissions,
        ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits,
        ICollection<EawGeneratorUnit> generators,
        ICollection<EawStorageUnit> storages,
        ICollection<EawPlant> plants,
        ICollection<EawSystemConnection> connections,
        ICollection<EawDispatchPolicy> dispatches,
        ICollection<H505xBootstrapFinding> findings,LocalPlant? plant,H5056LocalHeatPumpEquipment? equipment,string? referenceScope)
    {
        var zoneKey = Safe(definition.ZoneId.Value);
        var prefix = $"AT.H5056.{zoneKey}"+(referenceScope is null?"":"."+Safe(referenceScope));
        var metadata = H5056HeatingDhwCatalog.Metadata(definition.Preset);
        var source = plant?.Source ?? $"{definition.SourceId}; {metadata.NormativeSource}";
        var emissionRow = H5056ResolvedHeatingEquipment.Emission(definition);
        // Phase 7.23.3: generic Stage-D production generators deliberately reuse a source-backed
        // H5056 service-topology preset.  Physical generator identity belongs to GeneratorClassification
        // when present; using preset metadata here would incorrectly turn DIRECT_ELECTRIC into the
        // district-heating fixture's hydronic topology.
        var effectiveGeneratorKind = definition.GeneratorClassification?.GeneratorKind ?? H5056ResolvedHeatingEquipment.GeneratorKind(definition);
        var effectiveEnergyCarrier = definition.GeneratorClassification?.Fuel ?? H5056ResolvedHeatingEquipment.Carrier(definition);
        var isDirectElectric = effectiveGeneratorKind == H5056GeneratorKind.DirectElectric;
        var generation = (definition.GeneratorClassification is null || H5056ActualReferenceMethod.IsCoupledNwgSecondary(definition)) &&
            H5056ResolvedHeatingEquipment.TryGeneration(definition,out var row) ? row : null;
        var room = effectiveGeneratorKind is H5056GeneratorKind.RoomHeater or H5056GeneratorKind.IndividualStove ||
            generation?.UsesDedicatedRoomHeaterEq94LossRoute == true;
        var emissionId = $"{prefix}.EM.H";
        var emissionInputPort = $"{emissionId}.IN";
        var emissionTechnology = isDirectElectric
            ? "AT.H5056.EMISSION.DIRECT_ELECTRIC_LOCAL"
            : $"AT.H5056.EMISSION.{emissionRow.EmitterType.ToString().ToUpperInvariant()}";
        var emissionMode = isDirectElectric || room
            ? EawEmissionSupplyMode.DirectLocal
            : EawEmissionSupplyMode.Circuit;

        emissions.Add(new EawEmissionSystem(
            emissionId,
            emissionTechnology,
            EawTechnicalService.SpaceHeating,
            emissionMode,
            new[] { ThermalPort(emissionInputPort, emissionId, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, emissionMode == EawEmissionSupplyMode.Circuit ? EawTransferMedium.Water : EawTransferMedium.DirectLocal, source) },
            source,
            emissionRow.Source));
        assignments.Add(new EawZoneEmissionAssignment(definition.ZoneId, emissionId, EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, source));

        string? circuitId = null;
        string? circuitInputPort = null;
        string? circuitOutputPort = null;
        void HydronicCircuit(string id,double supply,double ret,string circuitSource,string? modelId,string control)
        {
            circuitId=id;
            circuitInputPort=id+".IN";
            circuitOutputPort=id+".OUT";
            const EawTechnicalService h=EawTechnicalService.SpaceHeating;
            circuits.Add(new EawDistributionCircuit(id,"AT.H5056.DISTRIBUTION.HYDRONIC",h,EawTransferMedium.Water,new[]{
                ThermalPort(circuitInputPort,id,EawEnergyPortDirection.Input,EawEnergyPortRole.SourceEnergy,h,EawTransferMedium.Water,circuitSource),
                ThermalPort(circuitOutputPort,id,EawEnergyPortDirection.Output,EawEnergyPortRole.UsefulService,h,EawTransferMedium.Water,circuitSource)},
                supply,ret,ClassifyHeatingTemperature(supply),modelId,definition.ZoneId.Value,circuitSource,control));
            connections.Add(Connection($"{prefix}.CON.CIR-EM",circuitOutputPort,emissionInputPort,h,circuitSource));
        }
        if(plant is not null)
        {
            if(emissionMode!=EawEmissionSupplyMode.Circuit)
                throw new InvalidOperationException("Hydronic plant requires a circuit-fed emitter.");
            HydronicCircuit(plant.CircuitId,plant.Supply,plant.Return,plant.Source,null,"");
        }
        else if(emissionMode==EawEmissionSupplyMode.Circuit&&H5056ResolvedHeatingEquipment.TryDistribution(definition,out var distribution))
        {
            distribution=H5056ResolvedHeatingEquipment.Distribution(definition,distribution);
            HydronicCircuit($"{prefix}.CIR.H",distribution.DesignFlowTemperatureCelsius,distribution.DesignReturnTemperatureCelsius,
                distribution.Source,$"AT.H5056.DISTRIBUTION.{definition.Preset}",distribution.CircuitControlMode.ToString());
        }
        else if (emissionMode == EawEmissionSupplyMode.Circuit)
        {
            findings.Add(new("H505X-BOOT-101", H505xBootstrapFindingSeverity.Warning,
                $"H 5056 preset '{definition.Preset}' has a circuit-fed emission but no source-transcribed distribution row was available; no circuit was invented.", source));
        }

        var storageIds = new List<string>();
        var dispatchId = $"{prefix}.DSP";
        var units = new List<EawGeneratorUnit>();
        var dhw = definition.DhwTopology?.Validate();
        var bivalent = plant is null && effectiveGeneratorKind == H5056GeneratorKind.BivalentHeatPump;
        var separateWater = plant is not null || dhw?.GeneratorConnection == H5056DhwGeneratorConnection.IndependentDirectElectric || (dhw is null && room);
        var heatingServices = EawTechnicalService.SpaceHeating;
        if (!separateWater && (dhw is not null || H5056ResolvedHeatingEquipment.Services(definition).HasFlag(H5056SystemFeature.DomesticHotWater)))
            heatingServices |= EawTechnicalService.DomesticHotWater;

        var heatingId = definition.NativeGeneratorIdentity?.GeneratorId;
        if (!bivalent && dhw?.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator)
        {
            if (!string.IsNullOrWhiteSpace(heatingId) && heatingId != dhw.GeneratorPhysicalId)
                throw new InvalidOperationException("Shared heating and DHW generator identities disagree.");
            heatingId = dhw.GeneratorPhysicalId;
        }
        if (string.IsNullOrWhiteSpace(heatingId)) heatingId = room ? $"{prefix}.GEN.H" : $"{prefix}.GEN.1";

        var network=dhw?.LossInput ?? (H5056ResolvedHeatingEquipment.TryDhw(definition,out var waterRow)?waterRow:null);
        // Alternative sources share the heating inlet. The indirect HP cylinder
        // is supplied by the compressor even below the balance point.
        var hpWater=bivalent && !separateWater && heatingServices.HasFlag(EawTechnicalService.DomesticHotWater)
            && network is {StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasSolarRegister:false,StorageHasElectricImmersionHeater:false};
        double? balancePoint=definition.Overrides?.HeatPumpBivalenceTemperatureCelsius;
        if(plant is not null)
        {
            foreach(var machine in plant.Heating)
            {
                var fuel=Carrier(machine.Carrier);
                if(fuel.Domain==EawEnergyDomain.Other)throw new InvalidOperationException("Unresolved heating source carrier.");
                AddGenerator(machine.Id,machine.Technology,fuel.Domain,fuel.CarrierId,heatingServices,machine.Source,units,machine.RatedKw,EawTransferMedium.Water);
            }
        }
        else if (bivalent)
        {
            balancePoint??=H5056ResolvedHeatingEquipment.Defaults(definition,metadata).HeatPumpBivalenceTemperatureCelsius;
            if(!double.IsFinite(balancePoint.Value))throw new InvalidOperationException("Nonfinite bivalence temperature.");
            AddGenerator(hpWater&&dhw is not null?dhw.GeneratorPhysicalId:$"{prefix}.GEN.HP", "HEAT_PUMP", EawEnergyDomain.Electrical, "ELECTRICITY", heatingServices, source, units,definition.Overrides?.NominalHeatingPowerKilowatts);
            AddGenerator($"{prefix}.GEN.LOGWOOD", "LOG_WOOD_BOILER", EawEnergyDomain.Fuel, "LOG_WOOD", hpWater?EawTechnicalService.SpaceHeating:heatingServices, source, units,equipment?.BackupBoilerKilowatts);
        }
        else if (room)
        {
            var stove = effectiveGeneratorKind == H5056GeneratorKind.IndividualStove || generation?.Fuel == H5056BoilerFuel.Solid;
            // A released conversion can identify the local fuel even when
            // the cylinder identity is supplied by the graph itself.
            H5056EnergyCarrier? physicalCarrier=null;
            if(definition.DirectEquipmentRows is {} released && separateWater)
            {
                released.RequireProductionSourceRows(definition);
                physicalCarrier=dhw is null&&generation is not null&&definition.NativeGeneratorIdentity is null
                    ?H5056HeatingGenerationCatalog.ReleasedLocalHeatingCarrier(generation)
                    :H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(definition);
            }
            AddGenerator(heatingId, stove ? "INDIVIDUAL_STOVE" : "GAS_ROOM_HEATER", EawEnergyDomain.Fuel,
                physicalCarrier is {} resolvedCarrier?Carrier(resolvedCarrier).CarrierId:
                    stove ? "SOLID_FUEL_OR_DECLARED" : "NATURAL_GAS", heatingServices, source, units, declaredOutputMedium:EawTransferMedium.DirectLocal);
        }
        else
        {
            var carrier = Carrier(effectiveEnergyCarrier);
            AddGenerator(heatingId, effectiveGeneratorKind.ToString().ToUpperInvariant(),
                carrier.Domain, carrier.CarrierId, heatingServices, source, units,
                definition.GeneratorClassification?.NominalPowerKilowatts ?? definition.Overrides?.NominalHeatingPowerKilowatts,
                emissionMode == EawEmissionSupplyMode.DirectLocal ? EawTransferMedium.DirectLocal : EawTransferMedium.Water);
        }
        if (separateWater)
        {
            var waterId = plant?.DhwGeneratorId ?? dhw?.GeneratorPhysicalId ?? $"{prefix}.GEN.DHW";
            if (units.Any(g => g.Id == waterId))
                throw new InvalidOperationException("Independent electric DHW cannot reuse a heating generator ID.");
            AddGenerator(waterId, plant?.DhwHeatPumpKw is null?"DIRECT_ELECTRIC_DHW":"HEAT_PUMP", EawEnergyDomain.Electrical, "ELECTRICITY",
                EawTechnicalService.DomesticHotWater, plant?.Source ?? dhw?.SourceId ?? source, units,plant?.DhwHeatPumpKw,
                declaredOutputMedium:EawTransferMedium.Water);
        }
        // A matched Annex D group has one service identity per technology,
        // not one fictitious cylinder or a list of invented individual IDs.
        var sharedWater = network is not null && !separateWater && !bivalent &&
            (generation is {IsCombined:true} && generation.HasDhwStorage==(network.StorageType!=H5056DhwStorageType.None) ||
             definition.GeneratorClassification is null && effectiveGeneratorKind==H5056GeneratorKind.GasHeatPump && network.StorageType==H5056DhwStorageType.IndirectPost1994 ||
             dhw?.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator &&
                definition.NativeGeneratorIdentity?.ServesDhw!=false && (generation is null || generation.IsCombined));
        var groupedLocal=room && separateWater && network is {HasCirculation:false,
            StorageType:H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPost1994};
        if((groupedLocal||sharedWater) && generation is {SystemUnitCount:>1} &&
           network is {SystemUnitCount:>1,LocalStorageUnitCount:null} &&
           network.SystemUnitCount==generation.SystemUnitCount &&
           definition.StorageTopology.All(s=>s.ServiceRole==H5056StorageServiceRole.SpaceHeating) &&
           H5056AnnexD.InstalledMultiplicity(definition)==generation.SystemUnitCount)
        {
            for(int index=0;index<units.Count;index++)
                units[index]=units[index] with {EquipmentMultiplicity=generation.SystemUnitCount};
        }
        foreach (var unit in units) generators.Add(unit);
        var generatorIds = units.Select(g => g.Id).ToArray();
        var serviceFlags = units.Aggregate(EawTechnicalService.None, (services, unit) => services | unit.Services);
        var dispatchMode = bivalent ? EawDispatchMode.BivalentAlternative :
            units.Count == 1 ? EawDispatchMode.SingleGenerator : EawDispatchMode.AlternatePriority;
        dispatches.Add(new EawDispatchPolicy(dispatchId, dispatchMode,
            bivalent && heatingServices.HasFlag(EawTechnicalService.DomesticHotWater)
                ? new[] { new EawDispatchServicePriority(EawTechnicalService.DomesticHotWater, 1), new EawDispatchServicePriority(EawTechnicalService.SpaceHeating, 2) }
                : Array.Empty<EawDispatchServicePriority>(),
            units.Select((unit, index) => new EawGeneratorDispatchPriority(unit.Id, unit.Services, index + 1)).ToArray(),
            bivalent && balancePoint is { } theta
                ? new[] { new EawDispatchConstraint(EawDispatchConstraintKind.BalancePointTemperature, theta, "degC", source, "H 5056 resolved bivalence temperature")
                    {AppliesToServices=units[0].Services & units[1].Services} }
                : Array.Empty<EawDispatchConstraint>(),
            source, bivalent ? "H 5056 bivalent-alternative physical configuration" : ""));

        foreach (var descriptor in definition.StorageTopology)
        {
            var sid = string.IsNullOrWhiteSpace(descriptor.PhysicalStorageId) ? $"{prefix}.STO.{storageIds.Count + 1}" : descriptor.PhysicalStorageId;
            var services = descriptor.ServiceRole switch
            {
                H5056StorageServiceRole.SpaceHeating => EawTechnicalService.SpaceHeating,
                H5056StorageServiceRole.DomesticHotWater => EawTechnicalService.DomesticHotWater,
                _ => EawTechnicalService.SpaceHeating | EawTechnicalService.DomesticHotWater,
            };
            storages.Add(new EawStorageUnit(
                sid,
                $"AT.H5056.STORAGE.{descriptor.StorageTypeId}",
                services,
                new[]
                {
                    ThermalPort($"{sid}.CHARGE", sid, EawEnergyPortDirection.Input, EawEnergyPortRole.StorageCharge, services, EawTransferMedium.Water, descriptor.SourceId),
                    ThermalPort($"{sid}.DISCHARGE", sid, EawEnergyPortDirection.Output, EawEnergyPortRole.StorageDischarge, services, EawTransferMedium.Water, descriptor.SourceId),
                },
                descriptor.VolumeLitres,
                descriptor.SourceId,
                descriptor.LocationId));
            storageIds.Add(sid);
        }
        if (storageIds.Count > 0)
            findings.Add(new("H505X-BOOT-102", H505xBootstrapFindingSeverity.Information,
                $"H 5056 storage topology for zone '{definition.ZoneId}' is retained as independent storage node(s); charge/discharge connection routing is deferred until the source route identifies the exact hydraulic connection.", source));

        // Connect heating generator output only where the physical service path is unambiguous.
        var heatSources = units.Where(g => g.Services.HasFlag(EawTechnicalService.SpaceHeating)).ToArray();
        if (heatSources.Length == 1)
        {
            var generator = heatSources[0];
            var genOut = generator.Ports.First(x => x.Direction == EawEnergyPortDirection.Output && (x.Services & EawTechnicalService.SpaceHeating) != 0);
            if (circuitInputPort is not null)
                connections.Add(Connection($"{prefix}.CON.GEN-CIR", genOut.Id, circuitInputPort, EawTechnicalService.SpaceHeating, source));
            else if (emissionMode == EawEmissionSupplyMode.DirectLocal)
                connections.Add(Connection($"{prefix}.CON.GEN-EM", genOut.Id, emissionInputPort, EawTechnicalService.SpaceHeating, source));
        }
        else if ((plant is not null || (bivalent && heatSources.Length==2)) && circuitInputPort is not null &&
                 heatSources.All(g=>g.Ports.Any(p=>p.Direction==EawEnergyPortDirection.Output&&p.Medium==EawTransferMedium.Water)))
        {
            // Service edges express control priority, without inferring hydraulic mixing.
            foreach(var unit in heatSources)
            {
                var port=unit.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output&&p.Services.HasFlag(EawTechnicalService.SpaceHeating));
                connections.Add(Connection($"{unit.Id}.ALT-HEAT",port.Id,circuitInputPort,EawTechnicalService.SpaceHeating,source));
            }
        }
        else if (heatSources.Length > 1)
        {
            // In a multi-generator plant the dispatch is known but exact connection/merging node is not encoded by H5056HeatingDhwDefinition.
            findings.Add(new("H505X-BOOT-103", H505xBootstrapFindingSeverity.Warning,
                $"H 5056 multi-generator configuration '{definition.Preset}' was materialized with separate generator units and dispatch, but no synthetic hydraulic/electrical merge node was invented.", source));
        }

        // A combined generator has one physical identity and two service paths.
        // Grouped storage follows the matched inventory count, without changing
        // the equation-specific mean-unit basis or inferring hydraulic merges.
        var circuitIds=circuitId is null?new List<string>():new List<string>{circuitId};
        if(plant is not null)
        {
            ConnectWater(definition,plant.Source,units.Single(u=>u.Id==plant.DhwGeneratorId),prefix,
                emissions,assignments,circuits,storages,connections,storageIds,circuitIds,
                plant.DhwHeatPumpKw.HasValue?H5056DhwStorageType.IndirectHeatPumpPost1994:H5056DhwStorageType.DirectElectricPost1994,plant.CylinderLitres,null);
        }
        else if(network is not null && hpWater)
        {
            var compressor=units.Single(g=>g.Services.HasFlag(EawTechnicalService.DomesticHotWater));
            AddDhwService(definition,network,dhw?.SourceId??network.Source,compressor,false,prefix,emissions,assignments,circuits,
                storages,connections,storageIds,circuitIds,findings);
        }
        else if(network is not null && separateWater)
        {
            var water=units.Single(g=>g.Services==EawTechnicalService.DomesticHotWater);
            AddDhwService(definition,network,dhw?.SourceId??network.Source,water,true,prefix,emissions,assignments,circuits,
                storages,connections,storageIds,circuitIds,findings);
        }
        else if(network is not null && sharedWater &&
            units.Count==1 && units[0].Services.HasFlag(EawTechnicalService.DomesticHotWater) &&
            !network.StorageHasSolarRegister && !network.StorageHasElectricImmersionHeater &&
            units[0].Ports.Any(p=>p.Direction==EawEnergyPortDirection.Output && p.Medium==EawTransferMedium.Water))
        {
            AddDhwService(definition,network,dhw?.SourceId??network.Source,units[0],false,prefix,emissions,assignments,circuits,
                storages,connections,storageIds,circuitIds,findings);
        }

        plants.Add(new EawPlant(
            $"{prefix}.PLANT",
            "AT.H5056.PLANT",
            serviceFlags,
            generatorIds,
            storageIds,
            circuitIds.ToArray(),
            dispatchId,
            source,
            $"Bootstrapped from one zone-scoped H 5056 definition ({definition.Preset}). Shared-building plant identity is not inferable from this legacy contract."));

        findings.Add(new("H505X-BOOT-104", H505xBootstrapFindingSeverity.Information,
            $"Zone-scoped H 5056 definition '{definition.Preset}' was not automatically merged with other zones into a shared plant; future authoring must provide explicit plant identity.", source));
    }

    private static void AddDhwService(
        H5056HeatingDhwDefinition definition,H5056DhwLossInput loss,string source,EawGeneratorUnit generator,bool independent,string prefix,
        ICollection<EawEmissionSystem> emissions,ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits,ICollection<EawStorageUnit> storages,
        ICollection<EawSystemConnection> connections,List<string> storageIds,List<string> circuitIds,
        ICollection<H505xBootstrapFinding> findings)
    {
        const EawTechnicalService service=EawTechnicalService.DomesticHotWater;
        var declaredTanks=storages.Where(s=>storageIds.Contains(s.Id)&&s.Services.HasFlag(service)).ToArray();
        void Hold(string reason)=>findings.Add(new("H505X-BOOT-105",H505xBootstrapFindingSeverity.Warning,
            $"DHW source '{generator.Id}': {reason}; no artificial physical connection.",source));

        // One persisted generator ID does not identify a fleet of independent
        // cylinders. A joint H/TW store likewise requires explicit charging
        // ownership. Preserve those inputs and report the missing topology.
        var count=generator.EquipmentMultiplicity??1;
        // H5056DhwLossCalculator sizes local cylinders per storage unit. The
        // common generator still has exactly one nameplate and one inlet.
        var cylinders=loss.LocalStorageUnitCount??count;
        var heatPumpStore=loss.StorageType==H5056DhwStorageType.IndirectHeatPumpPost1994 &&
            H5056ResolvedHeatingEquipment.GeneratorKind(definition) is
                H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump or H5056GeneratorKind.GasHeatPump;
        var centralCharging=!independent&&heatPumpStore&&count==1&&cylinders>0&&
            loss is {DistributionAndRiserApplicable:false,SourceTranscribed:false,ProjectDeclaredAndValidated:false}&&
            definition.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator;
        if(loss.SystemUnitCount!=count || (cylinders!=count&&!centralCharging) ||
            (cylinders>1&&declaredTanks.Length!=0) ||
            loss.StorageType==H5056DhwStorageType.MultipleSmallElectric ||
            declaredTanks.Length>1 || declaredTanks.Any(s=>s.Services!=service))
        { Hold("multiple or shared storage units require distinct physical service ownership");return; }
        var storageRequired=loss.StorageType!=H5056DhwStorageType.None;
        if(!storageRequired && declaredTanks.Length!=0)
        { Hold("storage descriptor conflicts with the declared instantaneous water network");return; }
        if(storageRequired && !independent && loss.StorageType!=H5056DhwStorageType.IndirectPost1994 &&
            !heatPumpStore)
        { Hold("storage type requires an independent charging model");return; }
        if(storageRequired && independent && loss.StorageType is not (H5056DhwStorageType.DirectElectricPost1994 or
            H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPre1989))
        { Hold("storage type is not an independently electrically heated cylinder");return; }
        if(storageRequired && loss.StorageVolumeLitres is <=0)
        { Hold("declared cylinder volume is not positive");return; }
        if(declaredTanks.SingleOrDefault()?.VolumeLitres is double storedVolume &&
            loss.StorageVolumeLitres is double networkVolume && storedVolume!=networkVolume)
        { Hold("the storage descriptor and DHW network specify different cylinder volumes");return; }

        ConnectWater(definition,source,generator,prefix,emissions,assignments,circuits,storages,connections,storageIds,circuitIds,
            loss.StorageType,loss.StorageVolumeLitres,declaredTanks.SingleOrDefault(),cylinders);
    }

    private static void ConnectWater(H5056HeatingDhwDefinition definition,string source,EawGeneratorUnit generator,string prefix,
        ICollection<EawEmissionSystem> emissions,ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits,ICollection<EawStorageUnit> storages,
        ICollection<EawSystemConnection> connections,List<string> storageIds,List<string> circuitIds,
        H5056DhwStorageType storageType,double? volume,EawStorageUnit? tank,int count=1)
    {
        const EawTechnicalService service=EawTechnicalService.DomesticHotWater;
        const EawTransferMedium medium=EawTransferMedium.Water;
        var upstream=generator.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output&&p.Services.HasFlag(service)).Id;
        if(storageType!=H5056DhwStorageType.None)
        {
            // The loss row owns per-cylinder volume and equipment count.
            // If it has no separate instance ID, use a deterministic projection
            // key, not a new persisted equipment identity or guessed volume.
            if(tank is null)
            {
                var id=$"{prefix}.STO.DHW";
                tank=new EawStorageUnit(id,$"AT.H5056.STORAGE.{storageType}",service,new[]{
                    ThermalPort($"{id}.CHARGE",id,EawEnergyPortDirection.Input,EawEnergyPortRole.StorageCharge,service,medium,source),
                    ThermalPort($"{id}.DISCHARGE",id,EawEnergyPortDirection.Output,EawEnergyPortRole.StorageDischarge,service,medium,source)},
                    volume*count,source,count==1?"Single integrated DHW cylinder":"Homogeneous cylinder group, aggregate declared volume")
                    {EquipmentMultiplicity=count>1?count:null};
                storages.Add(tank);storageIds.Add(id);
            }
            var charge=tank.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input&&p.Services.HasFlag(service));
            var discharge=tank.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output&&p.Services.HasFlag(service));
            connections.Add(Connection($"{prefix}.CON.DHW-CHARGE",upstream,charge.Id,service,source));
            upstream=discharge.Id;
        }

        var circuit=$"{prefix}.CIR.DHW";
        circuits.Add(new EawDistributionCircuit(circuit,"AT.H5056.DISTRIBUTION.DHW",service,medium,new[]{
            ThermalPort($"{circuit}.IN",circuit,EawEnergyPortDirection.Input,EawEnergyPortRole.SourceEnergy,service,medium,source),
            ThermalPort($"{circuit}.OUT",circuit,EawEnergyPortDirection.Output,EawEnergyPortRole.UsefulService,service,medium,source)},
            null,null,EawThermalQualityClass.DomesticHotWater,null,definition.ZoneId.Value,source,
            "Declared DHW service network; pipe lengths, losses and circulation remain owned by the typed DHW loss inputs."));
        circuitIds.Add(circuit);
        var terminal=$"{prefix}.EM.DHW";
        emissions.Add(new EawEmissionSystem(terminal,"AT.H5056.EMISSION.DHW_DRAW_OFF",service,EawEmissionSupplyMode.Circuit,
            new[]{ThermalPort($"{terminal}.IN",terminal,EawEnergyPortDirection.Input,EawEnergyPortRole.UsefulService,service,medium,source)},source));
        assignments.Add(new EawZoneEmissionAssignment(definition.ZoneId,terminal,service,EawEmissionAllocationMode.FullService,1,null,source));
        connections.Add(Connection($"{prefix}.CON.DHW-SOURCE",upstream,$"{circuit}.IN",service,source));
        connections.Add(Connection($"{prefix}.CON.DHW-DRAW", $"{circuit}.OUT",$"{terminal}.IN",service,source));
    }

    private static void AddH5057(
        H5057RltDefinition definition,
        ICollection<EawDistributionCircuit> circuits,
        ICollection<H505xBootstrapFinding> findings)
    {
        if (definition.SystemKind == H5057SystemKind.None) return;
        var id = $"AT.H5057.{Safe(definition.VentilationId.Value)}.AIR";
        var services = EawTechnicalService.Ventilation;
        if (definition.Conditioning is H5057ConditioningKind.Heating or H5057ConditioningKind.HeatingHumidificationCooling) services |= EawTechnicalService.AirHeating;
        if (definition.Conditioning == H5057ConditioningKind.HeatingHumidificationCooling) services |= EawTechnicalService.AirCooling;
        if (definition.HumidifierKind != H5057HumidifierKind.None) services |= EawTechnicalService.Humidification;
        circuits.Add(new EawDistributionCircuit(
            id,
            $"AT.H5057.AIR.{definition.SystemKind}",
            services,
            EawTransferMedium.Air,
            new[]
            {
                ThermalPort($"{id}.IN", id, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, services, EawTransferMedium.Air, definition.SourceId),
                ThermalPort($"{id}.OUT", id, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, services, EawTransferMedium.Air, definition.SourceId),
            },
            definition.HeatingSupplyTemperatureLimitCelsius,
            definition.CoolingSupplyTemperatureLimitCelsius,
            EawThermalQualityClass.AirSide,
            $"AT.H5057.RLT.{definition.VentilationId.Value}",
            definition.VentilationId.Value,
            definition.SourceId,
            definition.SourceNote));
        findings.Add(new("H505X-BOOT-201", H505xBootstrapFindingSeverity.Information,
            $"H 5057 RLT '{definition.VentilationId}' was materialized as an air distribution circuit. Zone assignments are not present in H5057RltDefinition and were intentionally not guessed.", definition.SourceId));
    }

    private static void AddH5058(
        H5058CoolingDefinition definition,
        ICollection<EawEmissionSystem> emissions,
        ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits,
        ICollection<EawGeneratorUnit> generators,
        ICollection<EawPlant> plants,
        ICollection<EawSystemConnection> connections,
        ICollection<EawDispatchPolicy> dispatches,
        ICollection<H505xBootstrapFinding> findings)
    {
        if (definition.SystemKind == H5058CoolingSystemKind.None) return;
        var key = Safe(definition.SourceId) + "." + Safe(string.Join("_", definition.ZoneIds.Select(x => x.Value)));
        var prefix = $"AT.H5058.{key}";
        var hasRlt = definition.CoolingTopology is H5058CoolingTopology.RltOnly or H5058CoolingTopology.CombinedRltAndStatic || definition.RltCoolingMedium != H5058RltCoolingMediumKind.None;
        var hasStatic = definition.CoolingTopology is H5058CoolingTopology.StaticOrDecentralOnly or H5058CoolingTopology.CombinedRltAndStatic || definition.StaticCoolingSystem != H5058StaticCoolingSystemKind.None || definition.SystemKind == H5058CoolingSystemKind.AirCooledRoomCompression;
        if (!hasRlt && !hasStatic) hasStatic = true;

        string? staticCircuitId = null;
        string? staticCircuitInput = null;
        string? staticCircuitOutput = null;
        if (hasStatic)
        {
            var directDx = definition.StaticCoolingSystem == H5058StaticCoolingSystemKind.DirectExpansion || definition.SystemKind == H5058CoolingSystemKind.AirCooledRoomCompression;
            staticCircuitId = $"{prefix}.CIR.STATIC";
            staticCircuitInput = $"{staticCircuitId}.IN";
            staticCircuitOutput = $"{staticCircuitId}.OUT";
            var medium = directDx ? EawTransferMedium.Refrigerant : EawTransferMedium.Water;
            var temps = CoolingTemperatures(definition);
            circuits.Add(new EawDistributionCircuit(
                staticCircuitId,
                directDx ? "AT.H5058.DISTRIBUTION.REFRIGERANT" : "AT.H5058.DISTRIBUTION.HYDRONIC",
                EawTechnicalService.SpaceCooling,
                medium,
                new[]
                {
                    ThermalPort(staticCircuitInput, staticCircuitId, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, EawTechnicalService.SpaceCooling, medium, definition.SourceId),
                    ThermalPort(staticCircuitOutput, staticCircuitId, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceCooling, medium, definition.SourceId),
                },
                temps.Supply,
                temps.Return,
                temps.Quality,
                $"AT.H5058.STATIC.{definition.StaticCoolingSystem}",
                string.Join(",", definition.ZoneIds.Select(x => x.Value)),
                definition.SourceId,
                definition.SourceNote));
        }

        string? rltAirCircuitId = null;
        if (hasRlt)
        {
            rltAirCircuitId = $"{prefix}.CIR.RLT-AIR";
            circuits.Add(new EawDistributionCircuit(
                rltAirCircuitId,
                $"AT.H5058.RLT.AIR.{definition.AirDistributionKind}",
                EawTechnicalService.AirCooling,
                EawTransferMedium.Air,
                new[]
                {
                    ThermalPort($"{rltAirCircuitId}.IN", rltAirCircuitId, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, EawTechnicalService.AirCooling, EawTransferMedium.Air, definition.SourceId),
                    ThermalPort($"{rltAirCircuitId}.OUT", rltAirCircuitId, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.AirCooling, EawTransferMedium.Air, definition.SourceId),
                },
                null,
                null,
                EawThermalQualityClass.AirSide,
                $"AT.H5058.RLT.{definition.RltCoolingMedium}",
                // The H5058 definition identifies served zones, not a physical AHU.
                // The assignments below preserve those zones. Authoring must
                // provide the real AHU owner before a generator handoff.
                null,
                definition.SourceId,
                definition.SourceNote));

        }

        foreach (var zone in definition.ZoneIds)
        {
            var zoneKey = Safe(zone.Value);
            if (hasStatic)
            {
                var eid = $"{prefix}.EM.{zoneKey}.STATIC";
                var inPort = $"{eid}.IN";
                var directDx = definition.StaticCoolingSystem == H5058StaticCoolingSystemKind.DirectExpansion || definition.SystemKind == H5058CoolingSystemKind.AirCooledRoomCompression;
                emissions.Add(new EawEmissionSystem(
                    eid,
                    $"AT.H5058.EMISSION.{(definition.StaticCoolingSystem != H5058StaticCoolingSystemKind.None ? definition.StaticCoolingSystem : definition.RoomUnitKind)}",
                    EawTechnicalService.SpaceCooling,
                    directDx ? EawEmissionSupplyMode.RefrigerantCircuit : EawEmissionSupplyMode.Circuit,
                    new[] { ThermalPort(inPort, eid, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceCooling, directDx ? EawTransferMedium.Refrigerant : EawTransferMedium.Water, definition.SourceId) },
                    definition.SourceId,
                    definition.SourceNote));
                assignments.Add(new EawZoneEmissionAssignment(zone, eid, EawTechnicalService.SpaceCooling,
                    hasRlt ? EawEmissionAllocationMode.Parallel : EawEmissionAllocationMode.FullService,
                    hasRlt ? null : 1.0, null, definition.SourceId));
                if (staticCircuitOutput is not null)
                    connections.Add(Connection($"{prefix}.CON.{zoneKey}.STATIC", staticCircuitOutput, inPort, EawTechnicalService.SpaceCooling, definition.SourceId));
            }
            if (hasRlt)
            {
                var eid = $"{prefix}.EM.{zoneKey}.RLT";
                var inPort = $"{eid}.IN";
                emissions.Add(new EawEmissionSystem(
                    eid,
                    "AT.H5058.EMISSION.RLT_AIR",
                    EawTechnicalService.AirCooling,
                    EawEmissionSupplyMode.AirSystem,
                    new[] { ThermalPort(inPort, eid, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.AirCooling, EawTransferMedium.Air, definition.SourceId) },
                    definition.SourceId,
                    definition.SourceNote));
                assignments.Add(new EawZoneEmissionAssignment(zone, eid, EawTechnicalService.AirCooling,
                    hasStatic ? EawEmissionAllocationMode.Parallel : EawEmissionAllocationMode.FullService,
                    hasStatic ? null : 1.0, null, definition.SourceId));
                if (rltAirCircuitId is not null)
                    connections.Add(Connection($"{prefix}.CON.{zoneKey}.RLT", $"{rltAirCircuitId}.OUT", inPort, EawTechnicalService.AirCooling, definition.SourceId));
            }
        }

        var generatorIds = new List<string>();
        var coolingServices = (hasStatic ? EawTechnicalService.SpaceCooling : EawTechnicalService.None)
                            | (hasRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None);
        var machines = definition.GeneratorMachines?.Count > 0
            ? definition.GeneratorMachines
            : new[] { new H5058GeneratorMachineDefinition("1", definition.NominalCoolingCapacityKilowatts > 0 ? definition.NominalCoolingCapacityKilowatts : 0.0, definition.SystemKind, definition.Refrigerant, definition.CompressorKind, definition.CoolingWaterTemperatures, definition.ChilledWaterTemperatures, definition.RoomUnitKind, definition.PartLoadControlKind, definition.CoolingWaterOperation, definition.BuildingUse, definition.RltHeatRecoveryPresent, definition.AbsorptionHeatingMediumInletTemperature, definition.GenerationEnergyEfficiencyRatio, definition.AbsorptionThermalCoefficientOfPerformance, definition.UseNormativeGenerationDefaults) };

        foreach (var machine in machines)
        {
            var kind = machine.SystemKind ?? definition.SystemKind;
            var input = GeneratorInput(kind);
            var id = $"{prefix}.GEN.{Safe(machine.Id)}";
            var outputMedium = kind == H5058CoolingSystemKind.AirCooledRoomCompression ? EawTransferMedium.Refrigerant : EawTransferMedium.Water;
            var generator = AddGenerator(id, $"COOLING.{kind}", input.Domain, input.CarrierId, coolingServices, definition.SourceId, generators, machine.NominalCoolingCapacityKilowatts, outputMedium);
            generatorIds.Add(generator.Id);
        }

        var dispatchId = $"{prefix}.DSP";
        var dispatchMode = generatorIds.Count <= 1 ? EawDispatchMode.SingleGenerator : EawDispatchMode.ParallelProportionalCapacity;
        dispatches.Add(new EawDispatchPolicy(
            dispatchId,
            dispatchMode,
            Array.Empty<EawDispatchServicePriority>(),
            generatorIds.Select((id, i) => new EawGeneratorDispatchPriority(id, coolingServices, i + 1)).ToArray(),
            Array.Empty<EawDispatchConstraint>(),
            definition.SourceId,
            generatorIds.Count > 1 ? "H 5058 Eq.(20) machine topology retained; detailed monthly dispatch remains H5058 adapter policy." : "Single H 5058 generator machine."));

        if (generatorIds.Count == 1 && staticCircuitInput is not null)
        {
            var gen = generators.Single(x => x.Id == generatorIds[0]);
            var outPort = gen.Ports.First(x => x.Direction == EawEnergyPortDirection.Output);
            // Generator helper emits water by default for cooling. Convert medium to the actual static circuit medium.
            var circuit = circuits.Single(x => x.Id == staticCircuitId);
            if (outPort.Medium == circuit.Medium)
                connections.Add(Connection($"{prefix}.CON.GEN-STATIC", outPort.Id, staticCircuitInput, EawTechnicalService.SpaceCooling, definition.SourceId));
            else
                findings.Add(new("H505X-BOOT-302", H505xBootstrapFindingSeverity.Information,
                    $"Cooling generator '{gen.Id}' and static circuit use different transfer media ({outPort.Medium}/{circuit.Medium}); a transfer/condenser/evaporator node is required and was not synthesized.", definition.SourceId));
        }
        else if (generatorIds.Count > 1)
        {
            findings.Add(new("H505X-BOOT-303", H505xBootstrapFindingSeverity.Information,
                "Multiple H 5058 generator machines were retained as independent units with dispatch. A common hydraulic/refrigerant merge node is not present in the legacy definition and was not invented.", definition.SourceId));
        }

        // A declared coil is a physical cross-medium transfer device, not
        // a water-to-air connection. Both interfaces are explicitly typed;
        // the connection validator still requires identical media per edge.
        // One machine can serve both static and air-side circuits. A missing
        // medium or unresolved multi-machine merger remains a visible hold.
        string? coilId=null;
        if(rltAirCircuitId is not null)
        {
            var coilMedium=definition.RltCoolingMedium switch {
                H5058RltCoolingMediumKind.ChilledWater6_12 or H5058RltCoolingMediumKind.ChilledWater14_18 or
                    H5058RltCoolingMediumKind.ChilledWater18_20=>EawTransferMedium.Water,
                H5058RltCoolingMediumKind.DirectExpansion=>EawTransferMedium.Refrigerant,
                _=>EawTransferMedium.Unspecified};
            var machine=generatorIds.Count==1?generators.Single(g=>g.Id==generatorIds[0]):null;
            var output=machine?.Ports.SingleOrDefault(p=>p.Direction==EawEnergyPortDirection.Output&&p.Services.HasFlag(EawTechnicalService.AirCooling));
            if(coilMedium!=EawTransferMedium.Unspecified&&output is not null&&output.Medium==coilMedium)
            {
                const EawTechnicalService service=EawTechnicalService.AirCooling;
                coilId=$"{prefix}.TRANSFER.RLT-COIL";
                var temperatures=definition.RltCoolingMedium switch {
                    H5058RltCoolingMediumKind.ChilledWater6_12=>(6d,12d),
                    H5058RltCoolingMediumKind.ChilledWater14_18=>(14d,18d),
                    H5058RltCoolingMediumKind.ChilledWater18_20=>(18d,20d),
                    _=>((double?)null,(double?)null)};
                circuits.Add(new EawDistributionCircuit(coilId,$"AT.H5058.TRANSFER.COIL.{definition.RltCoolingMedium}",
                    service,EawTransferMedium.Other,new[]{
                        ThermalPort($"{coilId}.IN",coilId,EawEnergyPortDirection.Input,EawEnergyPortRole.SourceEnergy,service,coilMedium,definition.SourceId),
                        ThermalPort($"{coilId}.OUT",coilId,EawEnergyPortDirection.Output,EawEnergyPortRole.UsefulService,service,EawTransferMedium.Air,definition.SourceId)},
                    temperatures.Item1,temperatures.Item2,EawThermalQualityClass.AirSide,
                    $"AT.H5058.RLT.{definition.RltCoolingMedium}",null,definition.SourceId,
                    "Explicit cooling-coil medium from H5058. This transfer-node projection does not establish AHU identity, hydraulic sizing, heat-exchanger capacity or energy coverage."));
                connections.Add(Connection($"{prefix}.CON.GEN-COIL",output.Id,$"{coilId}.IN",service,definition.SourceId));
                connections.Add(Connection($"{prefix}.CON.COIL-RLT",$"{coilId}.OUT",$"{rltAirCircuitId}.IN",service,definition.SourceId));
            }
            else findings.Add(new("H505X-BOOT-301", H505xBootstrapFindingSeverity.Information,
                "H 5058 RLT cooling is represented as an air-side circuit. The cooling-coil transfer remains unresolved because its source medium or machine merge is not identified; no incompatible-medium edge was fabricated.", definition.SourceId));
        }

        plants.Add(new EawPlant(
            $"{prefix}.PLANT",
            "AT.H5058.PLANT",
            coolingServices,
            generatorIds,
            Array.Empty<string>(),
            new[] { staticCircuitId, rltAirCircuitId, coilId }.Where(x => x is not null).Select(x => x!).ToArray(),
            dispatchId,
            definition.SourceId,
            definition.SourceNote));
    }

    private static EawGeneratorUnit AddGenerator(
        string id,
        string technology,
        EawEnergyDomain inputDomain,
        string carrierId,
        EawTechnicalService services,
        string source,
        ICollection<EawGeneratorUnit> generators,
        double? nominalKw = null,
        EawTransferMedium? declaredOutputMedium = null)
    {
        var medium = declaredOutputMedium ?? EawTransferMedium.Water;
        if (declaredOutputMedium is null && (technology.Contains("ROOM_HEATER", StringComparison.OrdinalIgnoreCase) || technology.Contains("STOVE", StringComparison.OrdinalIgnoreCase) || technology.Contains("DIRECT_ELECTRIC", StringComparison.OrdinalIgnoreCase))) medium = EawTransferMedium.DirectLocal;
        var inputMedium = inputDomain switch
        {
            EawEnergyDomain.Electrical => EawTransferMedium.Electricity,
            EawEnergyDomain.Fuel => EawTransferMedium.Fuel,
            EawEnergyDomain.DistrictThermal => EawTransferMedium.DistrictFluid,
            EawEnergyDomain.EnvironmentalThermal => EawTransferMedium.Other,
            _ => EawTransferMedium.Other,
        };
        var outputPort = $"{id}.OUT";
        var ports = new List<EawEnergyPort>
        {
            new($"{id}.IN", id, EawEnergyPortDirection.Input, inputDomain, EawEnergyPortRole.DrivingEnergy, services, inputMedium, carrierId, EawThermalQualityClass.Unspecified, source),
            ThermalPort(outputPort, id, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, services, medium, source),
        };
        var generator = new EawGeneratorUnit(id, technology, services, ports,
            new[] { new EawGeneratorCapability(services, outputPort, nominalKw) }, source);
        generators.Add(generator);
        return generator;
    }

    private static EawEnergyPort ThermalPort(string id, string owner, EawEnergyPortDirection direction, EawEnergyPortRole role, EawTechnicalService services, EawTransferMedium medium, string source) =>
        new(id, owner, direction, EawEnergyDomain.Thermal, role, services, medium, "THERMAL", EawThermalQualityClass.Unspecified, source);

    private static EawSystemConnection Connection(string id, string from, string to, EawTechnicalService services, string source) =>
        new(id, from, to, services, source);

    private static (EawEnergyDomain Domain, string CarrierId) Carrier(H5056EnergyCarrier carrier) => carrier switch
    {
        H5056EnergyCarrier.Electricity => (EawEnergyDomain.Electrical, "ELECTRICITY"),
        H5056EnergyCarrier.NaturalGas => (EawEnergyDomain.Fuel, "NATURAL_GAS"),
        H5056EnergyCarrier.Biomass => (EawEnergyDomain.Fuel, "BIOMASS"),
        H5056EnergyCarrier.LogWood => (EawEnergyDomain.Fuel, "LOG_WOOD"),
        H5056EnergyCarrier.WoodChips => (EawEnergyDomain.Fuel, "WOOD_CHIPS"),
        H5056EnergyCarrier.Hydrogen => (EawEnergyDomain.Fuel, "HYDROGEN"),
        H5056EnergyCarrier.HeatingOil => (EawEnergyDomain.Fuel, "HEATING_OIL"),
        H5056EnergyCarrier.DistrictHeat => (EawEnergyDomain.DistrictThermal, "DISTRICT_HEAT"),
        _ => (EawEnergyDomain.Other, "MIXED_OR_UNRESOLVED"),
    };

    private static (EawEnergyDomain Domain, string CarrierId) GeneratorInput(H5058CoolingSystemKind kind) => kind switch
    {
        H5058CoolingSystemKind.AbsorptionActivatedSlab => (EawEnergyDomain.Thermal, "HEAT_INPUT"),
        H5058CoolingSystemKind.DistrictCooling => (EawEnergyDomain.DistrictThermal, "DISTRICT_COOLING"),
        _ => (EawEnergyDomain.Electrical, "ELECTRICITY"),
    };

    private static EawThermalQualityClass ClassifyHeatingTemperature(double supply) => supply <= 55.0 ? EawThermalQualityClass.LowTemperature : EawThermalQualityClass.HighTemperature;

    private static (double? Supply, double? Return, EawThermalQualityClass Quality) CoolingTemperatures(H5058CoolingDefinition definition) => definition.StaticCoolingSystem switch
    {
        H5058StaticCoolingSystemKind.ChilledWater6_12 => (6.0, 12.0, EawThermalQualityClass.ChilledLowTemperature),
        H5058StaticCoolingSystemKind.FanCoil8_14 => (8.0, 14.0, EawThermalQualityClass.ChilledLowTemperature),
        H5058StaticCoolingSystemKind.Induction14_18 => (14.0, 18.0, EawThermalQualityClass.ChilledHighTemperature),
        H5058StaticCoolingSystemKind.CoolingCeiling16_18 => (16.0, 18.0, EawThermalQualityClass.ChilledHighTemperature),
        H5058StaticCoolingSystemKind.ActivatedSlab18_20 => (18.0, 20.0, EawThermalQualityClass.ChilledHighTemperature),
        _ => definition.ChilledWaterTemperatures switch
        {
            H5058ChilledWaterTemperaturePair.C6_0 => (6.0, 12.0, EawThermalQualityClass.ChilledLowTemperature),
            H5058ChilledWaterTemperaturePair.C14_8 => (14.0, 18.0, EawThermalQualityClass.ChilledHighTemperature),
            _ => (null, null, EawThermalQualityClass.Unspecified),
        },
    };

    private static string Safe(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "UNSPECIFIED";
        var chars = value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        return new string(chars);
    }
}
