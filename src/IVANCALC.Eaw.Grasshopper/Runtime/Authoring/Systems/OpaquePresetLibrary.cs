using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Convenience authoring presets for task workflows. These are deliberately project/example values,
/// not Austrian regulatory limits and not substitutes for a layer-based construction definition.
/// The same Construction Set input may receive either one of these string tokens or a typed Opaque Construction.
/// </summary>
public static class OpaquePresetLibrary
{
    public sealed record Preset(string Token,string Label,double U,string CClass,string Mass,string Colour="INTERMEDIATE",double? NominalThicknessMetres=null);

    public static IReadOnlyList<Preset> ForRole(EawConstructionRole role) => role switch
    {
        EawConstructionRole.ExternalWall => new[]
        {
            new Preset("EW_U018_C175_I","EW · U0.18 · C175 Heavy",0.18,"HEAVY","I",NominalThicknessMetres:0.30),
            new Preset("EW_U025_C110_I","EW · U0.25 · C110 Medium",0.25,"MEDIUM","I",NominalThicknessMetres:0.30),
            new Preset("EW_U040_C075_D","EW · U0.40 · C75 Light",0.40,"LIGHT","D",NominalThicknessMetres:0.30),
        },
        EawConstructionRole.Roof => new[]
        {
            new Preset("RF_U014_C050_D","RF · U0.14 · C50 Very light",0.14,"VERY_LIGHT","D"),
            new Preset("RF_U020_C075_D","RF · U0.20 · C75 Light",0.20,"LIGHT","D"),
            new Preset("RF_U030_C110_I","RF · U0.30 · C110 Medium",0.30,"MEDIUM","I"),
        },
        EawConstructionRole.GroundFloor => new[]
        {
            new Preset("GF_U018_C175_I","GF · U0.18 · C175 Heavy",0.18,"HEAVY","I"),
            new Preset("GF_U025_C110_I","GF · U0.25 · C110 Medium",0.25,"MEDIUM","I"),
            new Preset("GF_U035_C075_I","GF · U0.35 · C75 Light",0.35,"LIGHT","I"),
        },
        EawConstructionRole.GroundWall => new[]
        {
            new Preset("GW_U025_C175_I","GW · U0.25 · C175 Heavy",0.25,"HEAVY","I",NominalThicknessMetres:0.30),
            new Preset("GW_U035_C110_I","GW · U0.35 · C110 Medium",0.35,"MEDIUM","I",NominalThicknessMetres:0.30),
            new Preset("GW_U050_C075_I","GW · U0.50 · C75 Light",0.50,"LIGHT","I",NominalThicknessMetres:0.30),
        },
        EawConstructionRole.InternalWall => new[]
        {
            new Preset("IW_U120_C175_I","IW · U1.20 · C175 Heavy",1.20,"HEAVY","I"),
            new Preset("IW_U180_C110_D","IW · U1.80 · C110 Medium",1.80,"MEDIUM","D"),
            new Preset("IW_U250_C075_D","IW · U2.50 · C75 Light",2.50,"LIGHT","D"),
        },
        EawConstructionRole.InterzoneFloor => new[]
        {
            new Preset("IF_U100_C175_I","IF · U1.00 · C175 Heavy",1.00,"HEAVY","I"),
            new Preset("IF_U150_C110_I","IF · U1.50 · C110 Medium",1.50,"MEDIUM","I"),
            new Preset("IF_U220_C075_D","IF · U2.20 · C75 Light",2.20,"LIGHT","D"),
        },
        EawConstructionRole.FloorOverOutdoorAir => new[]
        {
            new Preset("FO_U018_C175_I","FO · U0.18 · C175 Heavy",0.18,"HEAVY","I"),
            new Preset("FO_U025_C110_I","FO · U0.25 · C110 Medium",0.25,"MEDIUM","I"),
            new Preset("FO_U035_C075_I","FO · U0.35 · C75 Light",0.35,"LIGHT","I"),
        },
        EawConstructionRole.FloorOverUnconditionedSpace => new[]
        {
            new Preset("FU_U025_C175_I","FU · U0.25 · C175 Heavy",0.25,"HEAVY","I"),
            new Preset("FU_U035_C110_I","FU · U0.35 · C110 Medium",0.35,"MEDIUM","I"),
            new Preset("FU_U050_C075_I","FU · U0.50 · C75 Light",0.50,"LIGHT","I"),
        },
        _ => Array.Empty<Preset>()
    };

    public static bool TryResolve(EawConstructionRole role,string? token,out EawOpaqueConstruction construction)
    {
        construction=null!;
        if(string.IsNullOrWhiteSpace(token)) return false;
        var row=ForRole(role).FirstOrDefault(x=>x.Token.Equals(token.Trim(),StringComparison.OrdinalIgnoreCase));
        if(row is null) return false;
        construction=OpaqueConstructionFactory.Create(row.Label,Array.Empty<EawMaterialLayerData>(),row.U,row.CClass,row.Mass,row.Colour,out _);
        construction=OpaqueConstructionFactory.WithNominalThickness(construction,row.NominalThicknessMetres,"PROJECT_PRESET_GEOMETRY_DEFAULT; not a normative material-layer thickness");
        return true;
    }

    public static IReadOnlyList<EawValueListItemSpec> ValueList(EawConstructionRole role,int defaultIndex=1)
    {
        var rows=ForRole(role);
        return rows.Select((x,i)=>new EawValueListItemSpec(x.Label,$"\"{x.Token}\"",i==Math.Clamp(defaultIndex,0,Math.Max(0,rows.Count-1)))).ToArray();
    }
}
