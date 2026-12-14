using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Resolves the permanent-shading factors consumed by the Austrian monthly balance. Construction
/// Assignment normally stores both the source geometry and the already-resolved Fs,h/Fs,c values.
/// This runtime deliberately re-materializes the factors from retained parametric geometry when an
/// older/rematerialized contract has preserved geometry but lost the cached factors, rather than
/// silently treating physical shading as Fs=1.
/// </summary>
public static class FixedShadingMonthlyRuntime
{
    public sealed record Result(double HeatingFactor, double CoolingFactor, string Source, bool ReMaterialized);

    public static Result Resolve(BuildingModelSnapshot model, OpeningRecord opening, EawWindowEnvelopeOverride? windowOverride)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(opening);

        if (windowOverride is null)
            return new Result(1d, 1d, "NO_FIXED_SHADING", false);

        var h = windowOverride.FixedShadingFactorHeating;
        var c = windowOverride.FixedShadingFactorCooling;
        var stored = windowOverride.FixedShadingGeometry ?? Array.Empty<EawWindowFixedShadingGeometry>();

        // Hotfix10: current parametric geometry is authoritative. Old GH documents can retain a previously
        // materialized 1.0/1.0 pair after the Overhang/Side Fin geometry was edited. Trusting that cache first
        // makes the monthly balance appear completely insensitive to the physical shading component. Recompute
        // all reconstructable parametric geometry on every monthly materialization; cached factors remain the
        // fallback only for factor-only or arbitrary native-geometry contracts.
        var hasParametricGeometry = stored.Any(x => !string.Equals(x.Kind, nameof(EawFixedShadingElementKind.Geometry), StringComparison.OrdinalIgnoreCase));
        if (!hasParametricGeometry)
        {
            if (h.HasValue || c.HasValue)
            {
                if (!(h.HasValue && c.HasValue))
                    throw new InvalidOperationException($"Opening '{opening.OpeningId}' has an incomplete fixed-shading factor pair. Both Fs,h and Fs,c are required; no missing factor is replaced by 1.0.");
                return new Result(RequireFactor(h.Value, "Fs,h", opening.OpeningId), RequireFactor(c.Value, "Fs,c", opening.OpeningId), windowOverride.Source, false);
            }
            if (stored.Count == 0)
                return new Result(1d, 1d, "NO_FIXED_SHADING", false);
            throw new InvalidOperationException($"Opening '{opening.OpeningId}' retains arbitrary fixed-shading geometry but no resolved monthly Fs,h/Fs,c pair. Arbitrary preview geometry cannot be reconstructed from the serialized envelope alone; re-materialize the Window Override instead of silently using Fs=1.");
        }

        if (stored.Any(x => string.Equals(x.Kind, nameof(EawFixedShadingElementKind.Geometry), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Opening '{opening.OpeningId}' mixes reconstructable parametric and arbitrary fixed-shading geometry. The serialized arbitrary geometry cannot be safely re-materialized together with current Overhang/Side Fin descriptors; re-materialize the Window Override.");

        var elements = stored.Select(ToElement).ToArray();
        var data = new EawFixedShadingData("REMATERIALIZED_FROM_RETAINED_PARAMETRIC_GEOMETRY", 0d, 0d, 0d, 1d, 1d)
        {
            PhysicalElements = elements,
            NormativeFactorResolutionReady = false,
            FactorResolutionStatus = "RESOLVE_PER_OPENING_B8110_TABLE12_14"
        };
        var window = EawWindowReference.From(model, opening);
        var resolved = FixedShadingFactorResolver.Resolve(data, window);
        return new Result(resolved.FixedShadingFactorHeating, resolved.FixedShadingFactorCooling, resolved.Source, true);
    }

    private static EawFixedShadingElementData ToElement(EawWindowFixedShadingGeometry value)
    {
        if (!Enum.TryParse<EawFixedShadingElementKind>(value.Kind, true, out var kind))
            throw new InvalidOperationException($"Fixed-shading element '{value.ElementId}' has unsupported serialized kind '{value.Kind}'.");
        return new EawFixedShadingElementData(
            value.ElementId,
            kind,
            value.Side,
            value.ProjectionMetres,
            value.OffsetMetres,
            value.Extension1Metres,
            value.Extension2Metres,
            value.WidthMetres,
            value.HeightMetres,
            string.Empty,
            value.Source,
            null);
    }

    private static double RequireFactor(double value, string name, string openingId)
    {
        if (!double.IsFinite(value) || value < 0d || value > 1d)
            throw new InvalidOperationException($"Opening '{openingId}' has invalid {name}={value:R}; expected 0..1.");
        return value;
    }
}
