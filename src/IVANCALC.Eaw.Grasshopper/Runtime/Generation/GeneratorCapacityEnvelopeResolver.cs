using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

using IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Static nameplate and explicitly-declared maximum capacity envelope.
/// Heating load time series and source-temperature power derating are Calculate-owned.
/// This is NOT a normative H5056 bivalent monthly load allocator.</summary>
public static class GeneratorCapacityEnvelopeResolver
{
    public static EawGenerationCapacityEnvelope Resolve(EawHeatGeneratorData generator)
    {
        ArgumentNullException.ThrowIfNull(generator);
        double? Capacity(EawHeatGeneratorData x, string name)
        {
            if(CanonicalEquipment.GeneratorRating(x) is { } rated && (!double.IsFinite(rated)||rated<=0))
                throw new InvalidOperationException($"{name} rated thermal power must be finite and >0 kW.");
            if(x.MaximumAvailableThermalPowerKilowatts is { } maximum &&
                (!double.IsFinite(maximum)||maximum<=0))
                throw new InvalidOperationException($"{name} maximum available thermal power must be finite and >0 kW.");
            // H 5056-1:2025 Table 43 explicitly permits available thermal capacity
            // ABOVE the rated reference-point capacity.  Do not conflate P_nom with
            // an absolute hardware limit or manufacturer envelope.
            if (x.AbsoluteThermalPowerLimitKilowatts is { } absolute &&
                (!double.IsFinite(absolute) || absolute <= 0))
                throw new InvalidOperationException($"{name} absolute hardware limit must be finite and >0 kW.");
            if (x.AbsoluteThermalPowerLimitKilowatts is { } limit &&
                x.MaximumAvailableThermalPowerKilowatts is { } available && available > limit + 1e-9)
                throw new InvalidOperationException($"{name} declared available power exceeds the explicit absolute hardware limit.");
            return x.MaximumAvailableThermalPowerKilowatts;
        }
        var primary=generator.Primary??generator;
        var pmax=Capacity(primary,"Primary");
        if(generator.Secondary is not { } secondary)
            return new("Single",CanonicalEquipment.GeneratorRating(primary),null,pmax,null,pmax,null,
                generator.SourceInputsClosed,"Single generator: declared maximum is not a temperature-dependent availability guarantee.");
        var smax=Capacity(secondary,"Secondary");
        if(generator.BivalencePointCelsius is not { } point || !double.IsFinite(point))
            throw new InvalidOperationException("A bivalent plant requires a finite static bivalence temperature in °C.");
        var mode=generator.OperatingMode;
        if(mode is not ("Alternative" or "Parallel" or "PartParallel"))
            throw new InvalidOperationException("Bivalent operating mode must be Alternative, Parallel or PartParallel.");
        // Alternative means NEVER simultaneous; parallel modes may operate both.
        // This upper bound is available only when each device has an explicitly declared maximum.
        double? combined = pmax.HasValue && smax.HasValue
            ? mode=="Alternative"?Math.Max(pmax.Value,smax.Value):pmax.Value+smax.Value
            : null;
        var certified=generator.SourceInputsClosed && generator.PresetHint is
            IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler
            && mode=="Alternative";
        return new(mode,CanonicalEquipment.GeneratorRating(primary),CanonicalEquipment.GeneratorRating(secondary),
            pmax,smax,combined,point,certified,
            certified?"Existing H5056 HP/logwood alternate route; additional source-closure checks still apply."
                     :"Typed bivalent authoring only; no certified HP + district heating monthly dispatch implementation. H5056 §9.4.1/§9.4.2 define alternative/parallel heat allocations, but generator-specific energy supply must be validated.");
    }
}
