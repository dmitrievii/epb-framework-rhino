using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso6946;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>EN ISO 52016-1 Table B.14 simplified areal heat-capacity classes for opaque elements.</summary>
public enum Iso52016OpaqueHeatCapacityClass { Auto, VeryLight, Light, Medium, Heavy, VeryHeavy }

public static class Iso52016OpaqueAuthoringFallback
{
    public static double? ResolveArealHeatCapacity(Iso52016OpaqueHeatCapacityClass value) => value switch
    {
        Iso52016OpaqueHeatCapacityClass.Auto => null,
        Iso52016OpaqueHeatCapacityClass.VeryLight => 50_000d,
        Iso52016OpaqueHeatCapacityClass.Light => 75_000d,
        Iso52016OpaqueHeatCapacityClass.Medium => 110_000d,
        Iso52016OpaqueHeatCapacityClass.Heavy => 175_000d,
        Iso52016OpaqueHeatCapacityClass.VeryHeavy => 250_000d,
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    public static Iso52016OpaqueHeatCapacityClass Parse(string? raw) => (raw??"AUTO").Trim().ToUpperInvariant().Replace("_","").Replace(" ","") switch
    {
        "AUTO" => Iso52016OpaqueHeatCapacityClass.Auto,
        "VERYLIGHT" => Iso52016OpaqueHeatCapacityClass.VeryLight,
        "LIGHT" => Iso52016OpaqueHeatCapacityClass.Light,
        "MEDIUM" => Iso52016OpaqueHeatCapacityClass.Medium,
        "HEAVY" => Iso52016OpaqueHeatCapacityClass.Heavy,
        "VERYHEAVY" => Iso52016OpaqueHeatCapacityClass.VeryHeavy,
        var x => throw new ArgumentOutOfRangeException(nameof(raw), raw, $"Unknown ISO 52016 C Class '{x}'."),
    };

    public static Iso52016MassDistributionClass ParseMassDistribution(string? raw)
    {
        var key=(raw??"AUTO").Trim().ToUpperInvariant();
        if(key=="AUTO") throw new InvalidOperationException("U-only construction requires an explicit Mass Distribution (I, E, IE, D or M); AUTO requires physical layers.");
        return key switch
        {
            "I"=>Iso52016MassDistributionClass.I,
            "E"=>Iso52016MassDistributionClass.E,
            "IE"=>Iso52016MassDistributionClass.IE,
            "D"=>Iso52016MassDistributionClass.D,
            "M"=>Iso52016MassDistributionClass.M,
            _=>throw new ArgumentOutOfRangeException(nameof(raw),raw,"Use AUTO, I, E, IE, D or M."),
        };
    }

    /// <summary>
    /// Builds a directional performance wrapper for an authoritative declared U-value. ISO 6946 Table 7
    /// surface resistances are used only to recover the component resistance required by the ISO 52016 node equations;
    /// the declared U-value itself remains authoritative and is not recalculated from invented layers.
    /// </summary>
    public static EpbConstructionThermalPerformance DeclaredUPerformance(double uValue,string name)
    {
        if(!(uValue>0d)||!double.IsFinite(uValue)) throw new ArgumentOutOfRangeException(nameof(uValue));
        var src=new EpbSourceReference("PROJECT_DECLARED_U",null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData,
            Note:"Authoritative declared opaque-component U. ISO 6946 Table 7 surface resistances are used only to derive the component resistance needed by the ISO 52016 simplified node-property route; no material layers are fabricated.");
        EpbDirectionalThermalPerformance One(EpbHeatFlowDirection d)
        {
            var rs=Iso6946Tables.SurfaceResistancesTable7(d);
            var rt=1d/uValue;
            var rc=rt-rs.Internal-rs.External;
            if(!(rc>0d)||!double.IsFinite(rc)) throw new InvalidOperationException($"Declared U={uValue:0.###} W/(m²K) leaves no positive component resistance for {d} after ISO 6946 Table 7 Rsi/Rse.");
            return new EpbDirectionalThermalPerformance(d,rs.Internal,rs.External,rc,rt,uValue,0d,uValue);
        }
        return new EpbConstructionThermalPerformance("PROJECT_DECLARED_U + EN ISO 6946 Table 7",One(EpbHeatFlowDirection.Upward),One(EpbHeatFlowDirection.Horizontal),One(EpbHeatFlowDirection.Downward),EpbThermalTransmittanceSourceKind.ProjectOverride,src,
            new[]{"Declared U retained as authoritative.","Component resistance derived directionally from 1/U - Rsi - Rse using EN ISO 6946 Table 7 for ISO 52016 node materialization."});
    }
}
