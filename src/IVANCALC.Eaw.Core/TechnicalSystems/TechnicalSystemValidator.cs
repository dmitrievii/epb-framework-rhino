namespace IVANCALC.Eaw.Core.TechnicalSystems;

public sealed record EawTechnicalSystemValidationFinding(string Code, string Message, bool IsError);

public sealed record EawTechnicalSystemValidationResult(IReadOnlyList<EawTechnicalSystemValidationFinding> Findings)
{
    public bool IsValid => Findings.All(x => !x.IsError);
}

/// <summary>Structural/physical-typing validator only. Standard-specific eligibility stays in adapters.</summary>
public static class EawTechnicalSystemValidator
{
    internal static void ValidateIdentity(string id, string technologyId, string sourceId, string role)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException($"{role} ID is required.");
        if (string.IsNullOrWhiteSpace(technologyId)) throw new ArgumentException($"{role} technology ID is required.");
        if (string.IsNullOrWhiteSpace(sourceId)) throw new ArgumentException($"{role} source ID is required.");
    }

    internal static void ValidateOwnedPorts(string ownerId, IReadOnlyList<EawEnergyPort> ports)
    {
        if (ports is null) throw new ArgumentNullException(nameof(ports));
        foreach (var port in ports)
        {
            port.Validate();
            if (!string.Equals(port.OwnerId, ownerId, StringComparison.Ordinal))
                throw new InvalidOperationException($"Port '{port.Id}' declares owner '{port.OwnerId}', expected '{ownerId}'.");
        }
    }

    public static EawTechnicalSystemValidationResult Validate(EawTechnicalSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var findings = new List<EawTechnicalSystemValidationFinding>();
        if (string.IsNullOrWhiteSpace(model.SchemaVersion)) Error("EAW-TS-001", "Technical-system schema version is required.");
        if (string.IsNullOrWhiteSpace(model.SourceId)) Error("EAW-TS-002", "Technical-system model source ID is required.");

        ValidateUnique(model.Emissions.Select(x => x.Id), "emission", "EAW-TS-010");
        ValidateUnique(model.Circuits.Select(x => x.Id), "circuit", "EAW-TS-011");
        ValidateUnique(model.GeneratorUnits.Select(x => x.Id), "generator", "EAW-TS-012");
        ValidateUnique(model.StorageUnits.Select(x => x.Id), "storage", "EAW-TS-013");
        ValidateUnique(model.Plants.Select(x => x.Id), "plant", "EAW-TS-014");
        ValidateUnique(model.DispatchPolicies.Select(x => x.Id), "dispatch", "EAW-TS-015");
        ValidateUnique(model.Connections.Select(x => x.Id), "connection", "EAW-TS-016");

        foreach (var item in model.Emissions) TryValidate(item.Validate, item.Id, "emission");
        foreach (var item in model.ZoneEmissionAssignments) TryValidate(item.Validate, item.EmissionId, "zone emission assignment");
        foreach (var item in model.Circuits) TryValidate(item.Validate, item.Id, "circuit");
        foreach (var item in model.GeneratorUnits) TryValidate(item.Validate, item.Id, "generator");
        foreach (var item in model.StorageUnits) TryValidate(item.Validate, item.Id, "storage");
        foreach (var item in model.Plants) TryValidate(item.Validate, item.Id, "plant");
        foreach (var item in model.Connections) TryValidate(item.Validate, item.Id, "connection");
        foreach (var item in model.DispatchPolicies) TryValidate(item.Validate, item.Id, "dispatch");

        // Validation reports duplicate IDs; downstream lookup must not throw before that
        // diagnostic reaches the caller. Ambiguous IDs are deliberately not resolved.
        var emissions = model.Emissions.GroupBy(x => x.Id, StringComparer.Ordinal)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single(), StringComparer.Ordinal);
        foreach (var assignment in model.ZoneEmissionAssignments)
        {
            if (!emissions.TryGetValue(assignment.EmissionId, out var emission))
                Error("EAW-TS-020", $"Zone '{assignment.ZoneId}' references missing emission '{assignment.EmissionId}'.");
            else if ((emission.Services & assignment.Service) == 0)
                Error("EAW-TS-021", $"Emission '{assignment.EmissionId}' does not provide assigned service '{assignment.Service}'.");
        }

        var ports = model.Emissions.SelectMany(x => x.Ports)
            .Concat(model.Circuits.SelectMany(x => x.Ports))
            .Concat(model.GeneratorUnits.SelectMany(x => x.Ports))
            .Concat(model.StorageUnits.SelectMany(x => x.Ports))
            .ToArray();
        ValidateUnique(ports.Select(x => x.Id), "energy port", "EAW-TS-022");
        var portMap = ports.GroupBy(x => x.Id, StringComparer.Ordinal).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), StringComparer.Ordinal);

        foreach (var connection in model.Connections)
        {
            if (!portMap.TryGetValue(connection.FromPortId, out var from)) { Error("EAW-TS-023", $"Connection '{connection.Id}' source port '{connection.FromPortId}' does not exist."); continue; }
            if (!portMap.TryGetValue(connection.ToPortId, out var to)) { Error("EAW-TS-024", $"Connection '{connection.Id}' target port '{connection.ToPortId}' does not exist."); continue; }
            if (from.Direction != EawEnergyPortDirection.Output || to.Direction != EawEnergyPortDirection.Input)
                Error("EAW-TS-025", $"Connection '{connection.Id}' must connect output -> input.");
            if (from.Domain != to.Domain && !IsThermalDomainBridge(from.Domain, to.Domain))
                Error("EAW-TS-026", $"Connection '{connection.Id}' crosses incompatible domains {from.Domain} -> {to.Domain}.");
            if (from.Medium != EawTransferMedium.Unspecified && to.Medium != EawTransferMedium.Unspecified && from.Medium != to.Medium)
                Error("EAW-TS-027", $"Connection '{connection.Id}' crosses incompatible media {from.Medium} -> {to.Medium}.");
            if ((from.Services & to.Services & connection.Services) == EawTechnicalService.None && connection.Services != EawTechnicalService.None)
                Error("EAW-TS-028", $"Connection '{connection.Id}' declares a service not shared by its ports.");
        }

        var generators = model.GeneratorUnits.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var storages = model.StorageUnits.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var circuits = model.Circuits.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var dispatches = model.DispatchPolicies.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var plant in model.Plants)
        {
            foreach (var id in plant.GeneratorUnitIds) if (!generators.Contains(id)) Error("EAW-TS-030", $"Plant '{plant.Id}' references missing generator '{id}'.");
            foreach (var id in plant.StorageUnitIds) if (!storages.Contains(id)) Error("EAW-TS-031", $"Plant '{plant.Id}' references missing storage '{id}'.");
            foreach (var id in plant.CircuitIds) if (!circuits.Contains(id)) Error("EAW-TS-032", $"Plant '{plant.Id}' references missing circuit '{id}'.");
            if (plant.DispatchPolicyId is { Length: > 0 } dispatchId && !dispatches.Contains(dispatchId)) Error("EAW-TS-033", $"Plant '{plant.Id}' references missing dispatch '{dispatchId}'.");
        }
        foreach (var dispatch in model.DispatchPolicies)
            foreach (var item in dispatch.GeneratorPriorities)
                if (!generators.Contains(item.GeneratorUnitId)) Error("EAW-TS-034", $"Dispatch '{dispatch.Id}' references missing generator '{item.GeneratorUnitId}'.");

        // Multiple fractional emissions for the same zone/service are validated only when every share is declared.
        foreach (var group in model.ZoneEmissionAssignments.GroupBy(x => (x.ZoneId, x.Service)))
        {
            var entries = group.ToArray();
            if (entries.Length <= 1) continue;
            if (entries.All(x => x.LoadFraction.HasValue))
            {
                var sum = entries.Sum(x => x.LoadFraction!.Value);
                if (Math.Abs(sum - 1.0) > 1e-9) Error("EAW-TS-040", $"Zone '{group.Key.ZoneId}' service '{group.Key.Service}' emission fractions sum to {sum:G17}, expected 1.0.");
            }
            else
            {
                Warn("EAW-TS-041", $"Zone '{group.Key.ZoneId}' service '{group.Key.Service}' has multiple emissions with unresolved allocation; topology is retained without inventing shares.");
            }
        }

        return new EawTechnicalSystemValidationResult(findings);

        void Error(string code, string message) => findings.Add(new(code, message, true));
        void Warn(string code, string message) => findings.Add(new(code, message, false));

        void ValidateUnique(IEnumerable<string> ids, string role, string code)
        {
            foreach (var duplicate in ids.Where(x => !string.IsNullOrWhiteSpace(x)).GroupBy(x => x, StringComparer.Ordinal).Where(g => g.Count() > 1))
                Error(code, $"Duplicate {role} ID '{duplicate.Key}'.");
        }

        void TryValidate<T>(Func<T> validate, string id, string role)
        {
            try { _ = validate(); }
            catch (Exception ex) { Error("EAW-TS-090", $"Invalid {role} '{id}': {ex.Message}"); }
        }
    }

    private static bool IsThermalDomainBridge(EawEnergyDomain from, EawEnergyDomain to) =>
        from is EawEnergyDomain.Thermal or EawEnergyDomain.DistrictThermal or EawEnergyDomain.EnvironmentalThermal &&
        to is EawEnergyDomain.Thermal or EawEnergyDomain.DistrictThermal or EawEnergyDomain.EnvironmentalThermal;
}
