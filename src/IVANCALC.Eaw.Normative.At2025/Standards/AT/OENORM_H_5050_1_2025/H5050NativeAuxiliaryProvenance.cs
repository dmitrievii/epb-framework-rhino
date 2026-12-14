using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Normative-origin, non-posting decomposition of auxiliary H5050 carrier flows.
/// Components preserve the original H5056/H5058 calculation and are never relabelled
/// as exclusive devices solely because a selected default/preset contains one pump.</summary>
public static class H5050NativeAuxiliaryProvenance
{
    public static IReadOnlyList<H5050NativeAuxiliaryComponent> SingleAggregate(
        string module,string zone,string component,string owner,MonthlyValues<EnergyKWh> monthly,string source)
        => new[]{new H5050NativeAuxiliaryComponent(
            $"{module}/{zone}/{component}",owner,monthly,source)};

    public static IReadOnlyList<H5050NativeAuxiliaryComponent> FromH5056(
        H5056ZoneHeatingDhwSystemResult zone,MonthlyValues<EnergyKWh> posted)
    {
        var diag=zone.AuxiliaryEnergy;
        if(diag is null)
            return SingleAggregate("H5056",zone.ZoneId.Value,"UNATTRIBUTED_AUXILIARY","EXTERNAL",posted,
                "No native H5056 Section 13 component diagnostics; cannot assert individual device");
        var components = new List<H5050NativeAuxiliaryComponent>();
        void Add(string key,string owner,MonthlyValues<EnergyKWh> m)
        {
            if(m.AnnualSum>1e-12)components.Add(new(
                $"H5056/{zone.ZoneId.Value}/{key}",owner,m,diag.Source));
        }
        // These are computed components, not DeviceIds. Burner/gen and heat-pump
        // categories can themselves contain multiple electrical consumers.
        Add("DHW_DISTRIBUTION", "DISTRIBUTION",diag.DhwDistributionAuxiliary);
        Add("DHW_STORAGE", "DISTRIBUTION",diag.DhwStorageAuxiliary);
        Add("DHW_HEAT_EXCHANGER", "DISTRIBUTION",diag.DhwHeatExchangerAuxiliary);
        Add("DHW_GENERATION", "GENERATION",diag.DhwGenerationAuxiliary);
        Add("HEATING_EMISSION", "EMISSION",diag.HeatingEmissionAuxiliary);
        Add("HEATING_HYDRONIC_DISTRIBUTION", "DISTRIBUTION",diag.HeatingHydronicDistributionAuxiliary);
        Add("HEATING_STORAGE", "DISTRIBUTION",diag.HeatingStorageAuxiliary);
        Add("HEATING_GENERATION", "GENERATION",diag.HeatingGenerationAuxiliary);
        Add("HEAT_PUMP_AUXILIARY", "GENERATION",diag.HeatPumpAuxiliary);
        Add("SOLAR_AUXILIARY", "GENERATION",diag.SolarAuxiliary);
        var sum=new double[12];
        foreach(var c in components)
            for(var i=0;i<12;i++)sum[i]+=c.MonthlyKilowattHours[i];
        var remainder=new double[12];
        for(var i=0;i<12;i++)
        {
            remainder[i]=posted[i]-sum[i];
            if(!double.IsFinite(remainder[i])||remainder[i]<-1e-7*Math.Max(1,posted[i]))
                throw new InvalidOperationException($"EN3-5D-101: H5056 native component sum exceeds posted auxiliary at zone {zone.ZoneId.Value}, month {i+1}");
            remainder[i]=Math.Max(0,remainder[i]);
        }
        if(remainder.Any(x=>x>1e-12)) Add("UNATTRIBUTED_AUXILIARY_REMAINDER","EXTERNAL",new(remainder));
        Validate(posted,components);
        return components.AsReadOnly();
    }

    public static IReadOnlyList<H5050NativeAuxiliaryComponent> FromH5058(
        string zone,MonthlyValues<EnergyKWh> posted,params (string Name,string Owner,MonthlyValues<EnergyKWh> Energy)[] parts)
    {
        var components=parts.Where(p=>p.Energy.AnnualSum>1e-12)
            .Select(p=>new H5050NativeAuxiliaryComponent($"H5058/{zone}/{p.Name}",p.Owner,p.Energy,
                "H5058 Eq61-to-64 source-native auxiliary component")).ToArray();
        Validate(posted,components);
        return Array.AsReadOnly(components);
    }

    public static void Validate(MonthlyValues<EnergyKWh> parent,
        IReadOnlyList<H5050NativeAuxiliaryComponent> components)
    {
        if(components.Select(x=>x.SourceComponentPath).Distinct(StringComparer.Ordinal).Count()!=components.Count ||
            components.Any(x=>string.IsNullOrWhiteSpace(x.SourceComponentPath)||
                string.IsNullOrWhiteSpace(x.NormativeSource)||
                x.MonthlyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)))
            throw new InvalidOperationException("EN3-5D-102: duplicate, missing or physically invalid normative component");
        for(var m=0;m<12;m++)
        {
            var sum=components.Sum(x=>x.MonthlyKilowattHours[m]);
            if(!double.IsFinite(sum)||Math.Abs(sum-parent[m])>1e-7*Math.Max(1,Math.Abs(parent[m])))
                throw new InvalidOperationException($"EN3-5D-103: normative auxiliary decomposition does not conserve month {m+1}: {sum:R} vs {parent[m]:R}");
        }
    }
}
