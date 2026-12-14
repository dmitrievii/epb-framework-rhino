using System;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Frozen physical pipe segment, modeled by EN 15316-3 Eq. (7).
/// Its water temperature is the current candidate (supply + return)/2, never
/// a rated or silently assumed value. Ambient location and gain split are explicit.</summary>
public sealed record EawBThermalPipeSection(
    string Id, string ZoneId, double PsiWattsPerMetreKelvin,
    double LengthMetres, double EquivalentLengthMetres,
    bool AmbientIsConditionedZone, double? FixedAmbientCelsius,
    double? ZoneConvectiveFraction, string Source)
{
    public void Validate()
    {
        bool sourced=!string.IsNullOrWhiteSpace(Source) &&
            (Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
             Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
             Source.StartsWith("MODEL:",StringComparison.Ordinal));
        if(string.IsNullOrWhiteSpace(Id)||string.IsNullOrWhiteSpace(ZoneId)||!sourced||
           !double.IsFinite(PsiWattsPerMetreKelvin)||PsiWattsPerMetreKelvin<0||
           !double.IsFinite(LengthMetres)||LengthMetres<0||
           !double.IsFinite(EquivalentLengthMetres)||EquivalentLengthMetres<0||
           (AmbientIsConditionedZone?(FixedAmbientCelsius.HasValue ||
                !ZoneConvectiveFraction.HasValue || !double.IsFinite(ZoneConvectiveFraction.Value) ||
                ZoneConvectiveFraction<0||ZoneConvectiveFraction>1):
                (!FixedAmbientCelsius.HasValue||!double.IsFinite(FixedAmbientCelsius.Value)||ZoneConvectiveFraction.HasValue)))
            throw new InvalidOperationException("EN3-5B-001: sourced pipe geometry, ambient ownership and conditioned heat split required");
    }
}
