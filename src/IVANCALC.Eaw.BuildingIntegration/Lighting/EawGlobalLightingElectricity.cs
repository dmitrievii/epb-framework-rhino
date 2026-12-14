namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Exact read-only electrical demand from accepted native global
/// illuminance control; excludes the ISO initialization period. Does not
/// fabricate an H5059/H5050 posting and does not certify rated input provenance.</summary>
public static class EawGlobalLightingElectricity
{
    public static IReadOnlyDictionary<string,double> Annual(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<IReadOnlyDictionary<string,EawIso52016GlobalNativeControls.LightingHour>> accepted)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(accepted);
        var input=materialization.InputsByZoneId.Values.First();
        if(accepted.Count!=input.Boundary.Count)
            throw new InvalidOperationException("WP05-R7-LIGHTING-HOLD: accepted control chronology incomplete");
        var installed=accepted.SelectMany(x=>x.Keys).ToHashSet(StringComparer.Ordinal);
        var totals=installed.ToDictionary(z=>z,z=>0d,StringComparer.Ordinal);
        for(var h=0;h<accepted.Count;h++)
        {
            if(accepted[h].Keys.ToHashSet(StringComparer.Ordinal).SetEquals(installed)==false)
                throw new InvalidOperationException("WP05-R7-LIGHTING-HOLD: incomplete or changing luminaire roster");
            foreach(var (z,x) in accepted[h])
            {
                if(!materialization.InputsByZoneId.ContainsKey(z) ||
                   !double.IsFinite(x.EffectiveRatedInputWatts) || x.EffectiveRatedInputWatts<=0 ||
                   !double.IsFinite(x.ElectricPowerFraction) || x.ElectricPowerFraction is <0 or >1 ||
                   !double.IsFinite(x.HeatWatts) || x.HeatWatts<0 ||
                   x.On!=(x.ElectricPowerFraction>1e-12))
                    throw new InvalidOperationException("WP05-R7-LIGHTING-HOLD: nonphysical accepted electric/heat state");
                if(h>=input.InitializationHours)
                    totals[z]+=x.EffectiveRatedInputWatts*x.ElectricPowerFraction*
                        input.Boundary.DurationSeconds[h]/3_600_000d;
            }
        }
        return totals;
    }
}
