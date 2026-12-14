using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using IVANCALC.Eaw.Core.Serialization;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Identity;

/// <summary>Compatibility boundary for the original canonical fingerprint payload.
/// CLR projection labels are semantic; only the serialized hash schema retains the frozen labels.
/// This resolver is local to EawFingerprint and changes neither model JSON nor physical inputs.</summary>
internal static class FingerprintWireSchema
{
    private static readonly IReadOnlyDictionary<string,string> Aliases = new Dictionary<string,string>(StringComparer.Ordinal)
    {
        ["FingerprintNationalAhuPosting"] = "NationalStageJ3",
        ["FingerprintAirNetworkHourSourcesByAhuId"] = "NativeEn16798Part51StageJ2HourSourcesByAhuId",
        ["FingerprintAirNetworkInitialHumidityByZoneId"] = "NativeEn16798Part51StageJ2InitialHumidityKgKgByZoneId",
        ["FingerprintAirNetworkDemandsByAhuId"] = "NativeEn16798Part51StageJDemandsByAhuId",
        ["FingerprintPhysicalProfileSources"] = "R7H6ProfileSources",
        ["FingerprintStaticEnvironmentalEquipment"] = "R7H6StaticEnvironment",
        ["FingerprintStaticHydronicEquipment"] = "R7H6StaticHydronic",
        ["FingerprintRequiresHourlyTerminals"] = "Ref14c5RequiresHourlyTerminals",
        ["FingerprintPassiveAhuCoupling"] = "Ref15b4Hf2PassiveAhuCoupling",
        ["FingerprintDeviceH5050Bindings"] = "Stage5CDeviceH5050Bindings",
        ["FingerprintNativeDeviceBindings"] = "Stage5DNativeDeviceBindings",
        ["FingerprintResolvedPhysicalDeviceNodes"] = "Stage5EDeviceNodes",
        ["FingerprintPhysicalHeatBasisPolicy"] = "Stage5EHeatBasisPolicy",
        ["FingerprintAuthoredPhysicalDeviceNodes"] = "Stage5ERealDevices",
        ["FingerprintNativeBoilerCandidates"] = "Stage6A4Candidates",
        ["FingerprintNativeHeatPumpCandidates"] = "Stage6B4Candidates",
        ["FingerprintFrozenPumps"] = "Stage72R6FrozenPumps",
        ["FingerprintCircuitControls"] = "Stage72R8CircuitControls",
        ["FingerprintPumpControls"] = "Stage72R8PumpControls",
        ["FingerprintPumpRoutings"] = "Stage72R9PumpRoutings",
        ["FingerprintRenewableDisabledStatus"] = "StageD",
        ["FingerprintNativeAhus"] = "StageHNativeAhus",
        ["FingerprintNativeCo2Zones"] = "StageINativeCo2Zones",
        ["FingerprintNativeAirNetworks"] = "StageJNativeNetworks",
        ["FingerprintFrozenLuminaires"] = "WP21R2DFrozenLuminaires",
    };

    internal static DefaultJsonTypeInfoResolver CreateResolver()
    {
        var resolver = LegacyWireNames.CamelCaseResolver();
        resolver.Modifiers.Add(typeInfo =>
        {
            if (!typeInfo.Type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) ||
                !typeInfo.Type.Name.Contains("AnonymousType", StringComparison.Ordinal)) return;
            foreach (var property in typeInfo.Properties)
                if (property.AttributeProvider is PropertyInfo member && Aliases.TryGetValue(member.Name, out var original))
                    property.Name = JsonNamingPolicy.CamelCase.ConvertName(original);
        });
        return resolver;
    }
}
