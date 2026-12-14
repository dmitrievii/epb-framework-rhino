using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

/// <summary>
/// R7H2 migration/authoring envelope for building-owned generator groups.
/// The underlying physical definitions are the original R7CPlant records; no
/// per-zone or per-System-Set equipment copies are admitted after migration.
/// This is a draft-authoring layer, never an alternative physical solver.
/// </summary>
public sealed record BuildingPlantGroup(string Id, PhysicalGenerationPlant Plant, string[] LegacySystemSetIds);
public sealed record BuildingGenerationRegistry(BuildingPlantGroup[] Groups)
{
    public const string PersistenceKey = "StageGR7H2BuildingGenerationRegistryJson";

    public static BuildingGenerationRegistry Empty { get; } = new([]);

    public static BuildingGenerationRegistry Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Empty;
        var data = JsonSerializer.Deserialize<BuildingGenerationRegistry>(json,
            new JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy) } })
            ?? throw new InvalidOperationException("EAW-R7H2-REGISTRY: null building generator registry.");
        return Validate(data);
    }

    public static string Save(BuildingGenerationRegistry data)
    {
        Validate(data);
        return JsonSerializer.Serialize(data, new JsonSerializerOptions {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy) } });
    }

    public static BuildingGenerationRegistry Migrate(
        IEnumerable<(string SetId, string Json)> legacy)
    {
        var groups = new List<BuildingPlantGroup>();
        foreach (var (setId, json) in legacy)
        {
            if (string.IsNullOrWhiteSpace(json)) continue;
            var plant = GenerationPlantValidator.ReadAndValidate(json);
            var fingerprint = GenerationPlantValidator.ToJson(plant);
            // Equivalent physical plants in two old sets are ONE building object.
            var equivalent = groups.FindIndex(g => GenerationPlantValidator.ToJson(g.Plant) == fingerprint);
            if (equivalent >= 0)
            {
                var old = groups[equivalent];
                groups[equivalent] = old with { LegacySystemSetIds = old.LegacySystemSetIds
                    .Append(setId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray() };
                continue;
            }
            // Equal physical generator ID with differing authored parameters is a
            // real conflict, NOT two devices and NOT a candidate for last-writer-wins.
            var repeated = plant.Generators.Select(g => g.Id)
                .Intersect(groups.SelectMany(g => g.Plant.Generators.Select(u => u.Id)), StringComparer.Ordinal).ToArray();
            if (repeated.Length != 0)
                throw new InvalidOperationException("EAW-R7H2-MIGRATION-CONFLICT: generator " +
                    string.Join(",", repeated) + " has contradictory legacy System Set definitions. " +
                    "Resolve the source definitions before building ownership migration.");
            var identity = "BLDG-PLANT-" + Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(string.Join("|", plant.Generators.Select(g => g.Id).OrderBy(x => x, StringComparer.Ordinal)))))[..12];
            groups.Add(new(identity, plant, [setId]));
        }
        return Validate(new(groups.OrderBy(g => g.Id, StringComparer.Ordinal).ToArray()));
    }

    public static BuildingGenerationRegistry Put(BuildingGenerationRegistry registry,
        string? groupId, PhysicalGenerationPlant? plant)
    {
        var groups = registry.Groups.ToList();
        var i = groupId is null ? -1 : groups.FindIndex(g => g.Id == groupId);
        if (groupId is not null && i < 0)
            throw new InvalidOperationException("EAW-R7H2-GROUP: selected building plant was removed: " + groupId);
        if (plant is null)
        {
            if (i >= 0) groups.RemoveAt(i);
        }
        else
        {
            GenerationPlantValidator.Validate(plant);
            if (i >= 0) groups[i] = groups[i] with { Plant = plant };
            else groups.Add(new("BLDG-PLANT-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),plant,[]));
        }
        return Validate(new(groups.OrderBy(g => g.Id, StringComparer.Ordinal).ToArray()));
    }

    public static BuildingGenerationRegistry Validate(BuildingGenerationRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (registry.Groups is null) throw new InvalidOperationException("EAW-R7H2-REGISTRY: missing plant groups.");
        var groupIds = new HashSet<string>(StringComparer.Ordinal);
        var generatorIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in registry.Groups)
        {
            if (string.IsNullOrWhiteSpace(group.Id) || !groupIds.Add(group.Id))
                throw new InvalidOperationException("EAW-R7H2-REGISTRY: duplicate/empty building plant ID: " + group.Id);
            GenerationPlantValidator.Validate(group.Plant);
            foreach (var generator in group.Plant.Generators)
                if (!generatorIds.Add(generator.Id))
                    throw new InvalidOperationException("EAW-R7H2-REGISTRY: physical generator has multiple plant owners: " + generator.Id);
        }
        return registry;
    }
}
