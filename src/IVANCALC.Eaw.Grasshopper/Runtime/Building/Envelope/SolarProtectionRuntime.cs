using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52022;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Single ownership point for window-specific thermal gTot resolution.</summary>
public static class SolarProtectionRuntime
{
    public sealed record Resolution(double TotalSolarEnergyTransmittance,string Source,string? Note=null);

    public static bool TryResolve(EawSolarProtectionData protection,EawWindowConstructionData window,out Resolution value,out string? reason)
    {
        ArgumentNullException.ThrowIfNull(protection);ArgumentNullException.ThrowIfNull(window);
        value=default!;reason=null;
        if(protection.TotalSolarEnergyTransmittanceActivated is { } declared)
        {
            if(!double.IsFinite(declared)||declared<0d||declared>1d){reason="Declared gTot must be within [0,1].";return false;}
            value=new(declared,"DECLARED_PRODUCT_GTOT");return true;
        }

        var glazingU=window.EpbSolarOpticalProperties?.GlazingThermalTransmittanceWattsPerSquareMetreKelvin
            ?? window.ThermalTransmittanceWattsPerSquareMetreKelvin;
        if(B8110PublicSolarProtectionCatalog.TryResolve(
            protection.Type,window.SolarEnergyTransmittance,glazingU,protection.ReflectionClass,protection.ClosureState,
            out var table,out var tableReason))
        {
            value=new(table.TotalSolarEnergyTransmittance,table.SourceReference,table.Note);return true;
        }

        // B 8110-6-1 explicitly permits an individual gTot calculated according to EN ISO 52022.
        // For between-glazing devices, Part 1 Formula (5) yields the thermal gTot even though the complete
        // visible/solar transmittance triplet for that position belongs to the detailed route.
        if(protection.EpbOpticalState is { } protectionOptics && window.EpbSolarOpticalProperties is { } glazingOptics)
        {
            try
            {
                var gtot=Iso52022Part1Calculator.CalculateTotalSolarEnergyTransmittance(glazingOptics,protectionOptics);
                value=new(gtot,"EN ISO 52022-1 simplified gTot calculation",protectionOptics.Position==EpbSolarProtectionPosition.BetweenGlazing
                    ? "Thermal gTot is resolved; complete between-glazing visible/solar transmittance output remains a detailed-route property."
                    : null);
                return true;
            }
            catch(Exception ex)
            {
                reason=$"B 8110 table resolution unavailable ({tableReason}); EN ISO 52022-1 gTot calculation also failed: {ex.Message}";
                return false;
            }
        }

        reason=tableReason;
        if(protection.ResolvedPosition==EpbSolarProtectionPosition.BetweenGlazing)
            reason=(reason??"Between-glazing gTot unresolved.")+" Connect Solar Protection Override with declared gTot or complete solar optical properties so EN ISO 52022 can calculate gTot.";
        else if(protection.ResolvedPosition==EpbSolarProtectionPosition.External)
            reason=(reason??"External gTot unresolved.")+" For B 8110 Tables 19/20 provide the product Reflection Class; the preset owns its active configuration. Alternatively connect declared/calculable product optical data.";
        return false;
    }
}
