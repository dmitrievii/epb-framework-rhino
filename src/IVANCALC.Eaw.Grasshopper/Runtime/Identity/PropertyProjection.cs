using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Transient inspection of the existing authoring and resolved input contracts.
/// No second property store, default catalogue or calculation authority.</summary>
public sealed record PropertyValue(string Key,string Unit,string Auto,string Override,string Effective,string Status,string Source)
{
    public static string Number(double? value,string unit="") => value is double d && double.IsFinite(d)
        ? d.ToString("0.###",CultureInfo.CurrentCulture)+(unit.Length==0?"":" "+unit) : "Unavailable";
    public static PropertyValue Numeric(string key,string unit,double? automatic,double? authored,double? effective,string source,bool editable=true)
    {
        var state=effective is not double e || !double.IsFinite(e)?"UNRESOLVED":!editable?"READ ONLY":authored.HasValue?"OVERRIDE":"AUTO";
        return new(key,unit,Number(automatic,unit),authored.HasValue?Number(authored,unit):"—",Number(effective,unit),state,source);
    }
}

public static class PropertyProjection
{
    public static bool IsHeatingPipeKey(string key)=>key is "HeatingFlowDesign" or "HeatingReturnDesign" or "HeatingDistributionLength" or "HeatingRiserLength" or "HeatingBranchLength";
    // Remove only the local property being inspected. Keep every other field, including
    // emitter, system-unit count, pipe topology and the underlying source override.
    public static H5056HeatingDhwDefinition WithoutPipeDeclaration(H5056HeatingDhwDefinition d,string key)
    {
        if(!IsHeatingPipeKey(key))throw new ArgumentOutOfRangeException(nameof(key));
        if(d.HeatingDistributionAuthoring is not {} p)return d;
        return d with {HeatingDistributionAuthoring=key switch {
            "HeatingFlowDesign"=>p with {DesignFlowTemperatureCelsius=null},
            "HeatingReturnDesign"=>p with {DesignReturnTemperatureCelsius=null},
            "HeatingDistributionLength"=>p with {DistributionLengthMetres=null},
            "HeatingRiserLength"=>p with {RiserLengthMetres=null},
            _=>p with {BranchLengthMetres=null}}};
    }
    public static double PipeValue(H5056HeatingDhwDefinition d,string key,double bf,double bgf)
    {
        var row=H5056ResolvedHeatingEquipment.Distribution(d);
        return key switch {
            "HeatingFlowDesign"=>row.DesignFlowTemperatureCelsius,
            "HeatingReturnDesign"=>row.DesignReturnTemperatureCelsius,
            "HeatingDistributionLength"=>H5056ResolvedHeatingEquipment.ResolvePipe(d,row,bf,bgf,row.SystemUnitCount,H5056PipeSection.Distribution).LengthMetres,
            "HeatingRiserLength"=>H5056ResolvedHeatingEquipment.ResolvePipe(d,row,bf,bgf,row.SystemUnitCount,H5056PipeSection.Riser).LengthMetres,
            "HeatingBranchLength"=>H5056ResolvedHeatingEquipment.ResolvePipe(d,row,bf,bgf,row.SystemUnitCount,H5056PipeSection.Branch).LengthMetres,
            _=>throw new ArgumentOutOfRangeException(nameof(key))};
    }
    public static string Uniform(IEnumerable<double> values,string unit)
    {
        var all=values.Distinct().ToArray();
        return all.Length==0?"Unavailable":all.Any(x=>!double.IsFinite(x))?"Unavailable":all.Length==1?PropertyValue.Number(all[0],unit):"Varies by zone ("+PropertyValue.Number(all.Min(),unit)+" – "+PropertyValue.Number(all.Max(),unit)+")";
    }
    // Same exact operator as hourly production. Sampling is a UI operation; it does
    // not compute energy or imply circulation at zero demand.
    public static HourlyHeatingCircuitRuntime.StepResult HeatingPoint(EawResolvedHourlyHeatingCircuit circuit,double outdoor) =>
        HourlyHeatingCircuitRuntime.Evaluate(circuit,outdoor,0,1);
    public static HourlyHeatingCircuitRuntime.StepResult[] HeatingCurve(EawResolvedHourlyHeatingCircuit circuit,int samples=101)
    {
        circuit.Validate();if(samples<2||samples>1001)throw new ArgumentOutOfRangeException(nameof(samples));
        var lo=circuit.DesignOutdoorTemperatureCelsius;var hi=circuit.HeatingLimitOutdoorTemperatureCelsius;
        return Enumerable.Range(0,samples).Select(i=>HeatingPoint(circuit,i==0?lo:i==samples-1?hi:lo+(hi-lo)*i/(samples-1))).ToArray();
    }
}
