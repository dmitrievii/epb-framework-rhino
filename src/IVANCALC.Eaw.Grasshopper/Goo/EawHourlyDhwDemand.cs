using System;
using System.Collections.Generic;
using System.Linq;
namespace IVANCALC.Eaw.Grasshopper.Goo;
/// <summary>Frozen DHW source priority. Authored 24h litres are repeating local-clock values,
/// or a full annual hourly series may be assigned by a typed authoring adapter.
/// If absent, occupancy distributes B8110-5 source-profile daily heat need.
/// Temperature boundary is always explicitly authored, never a standard default.</summary>
public sealed record EawHourlyDhwDemand(double ColdInletCelsius,double RequiredOutletCelsius,
    IReadOnlyList<double>? AuthoredLitresPerStep,string Provenance)
{
    public void Validate()
    {
        if(!double.IsFinite(ColdInletCelsius)||!double.IsFinite(RequiredOutletCelsius)||
           RequiredOutletCelsius<=ColdInletCelsius || string.IsNullOrWhiteSpace(Provenance))
            throw new ArgumentException("REPAIR95-DHW-001: explicit potable cold/service temperatures required (service > cold).");
        if(AuthoredLitresPerStep is { } a)
        {
            if(a.Count==0 || a.Any(x=>!double.IsFinite(x)||x<0))
                throw new ArgumentException("REPAIR95-DHW-002: invalid authored draw series.");
        }
    }
}
