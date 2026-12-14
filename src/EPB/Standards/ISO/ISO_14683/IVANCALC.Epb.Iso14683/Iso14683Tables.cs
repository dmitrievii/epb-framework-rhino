using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso14683;

public sealed record Iso14683AnnexCRow(string DetailId, string DetailGroup, EpbThermalBridgeTopology Topology, double PsiExternal, double PsiOverallInternal, double PsiInternal, string SourcePages)
{
    public double Psi(EpbDimensionSystem system) => system switch { EpbDimensionSystem.External => PsiExternal, EpbDimensionSystem.OverallInternal => PsiOverallInternal, EpbDimensionSystem.Internal => PsiInternal, _ => throw new ArgumentOutOfRangeException(nameof(system)) };
}

public sealed record Iso14683TableC1Parameter(string Id, string Category, string Description, string Value, string Unit, bool Numeric);

public static class Iso14683Tables
{
    private static readonly Iso14683AnnexCRow[] AnnexCRows = new[]
    {
        new Iso14683AnnexCRow("R1", "roofs", EpbThermalBridgeTopology.RoofWall, 0.55, 0.75, 0.75, "14-15"),
        new Iso14683AnnexCRow("R2", "roofs", EpbThermalBridgeTopology.RoofWall, 0.50, 0.75, 0.75, "14-15"),
        new Iso14683AnnexCRow("R3", "roofs", EpbThermalBridgeTopology.RoofWall, 0.40, 0.75, 0.75, "14-15"),
        new Iso14683AnnexCRow("R4", "roofs", EpbThermalBridgeTopology.RoofWall, 0.40, 0.65, 0.65, "14-15"),
        new Iso14683AnnexCRow("R5", "roofs", EpbThermalBridgeTopology.RoofWall, 0.60, 0.80, 0.80, "14-15"),
        new Iso14683AnnexCRow("R6", "roofs", EpbThermalBridgeTopology.RoofWall, 0.50, 0.70, 0.70, "14-15"),
        new Iso14683AnnexCRow("R7", "roofs", EpbThermalBridgeTopology.RoofWall, 0.65, 0.85, 0.85, "14-15"),
        new Iso14683AnnexCRow("R8", "roofs", EpbThermalBridgeTopology.RoofWall, 0.45, 0.70, 0.70, "14-15"),
        new Iso14683AnnexCRow("R9", "roofs", EpbThermalBridgeTopology.RoofWall, -0.05, 0.15, 0.15, "14-15"),
        new Iso14683AnnexCRow("R10", "roofs", EpbThermalBridgeTopology.RoofWall, 0.00, 0.20, 0.20, "14-15"),
        new Iso14683AnnexCRow("R11", "roofs", EpbThermalBridgeTopology.RoofWall, 0.05, 0.25, 0.25, "14-15"),
        new Iso14683AnnexCRow("R12", "roofs", EpbThermalBridgeTopology.RoofWall, 0.15, 0.40, 0.40, "14-15"),
        new Iso14683AnnexCRow("B1", "balconies", EpbThermalBridgeTopology.Balcony, 0.95, 0.95, 1.05, "15"),
        new Iso14683AnnexCRow("B2", "balconies", EpbThermalBridgeTopology.Balcony, 0.95, 0.95, 1.05, "15"),
        new Iso14683AnnexCRow("B3", "balconies", EpbThermalBridgeTopology.Balcony, 0.90, 0.90, 1.00, "15"),
        new Iso14683AnnexCRow("B4", "balconies", EpbThermalBridgeTopology.Balcony, 0.70, 0.70, 0.80, "15"),
        new Iso14683AnnexCRow("C1", "corners", EpbThermalBridgeTopology.ExternalCorner, -0.05, 0.15, 0.15, "16"),
        new Iso14683AnnexCRow("C2", "corners", EpbThermalBridgeTopology.ExternalCorner, -0.10, 0.10, 0.10, "16"),
        new Iso14683AnnexCRow("C3", "corners", EpbThermalBridgeTopology.ExternalCorner, -0.20, 0.05, 0.05, "16"),
        new Iso14683AnnexCRow("C4", "corners", EpbThermalBridgeTopology.ExternalCorner, -0.15, 0.10, 0.10, "16"),
        new Iso14683AnnexCRow("C5", "corners", EpbThermalBridgeTopology.ExternalCorner, 0.05, -0.15, -0.15, "16"),
        new Iso14683AnnexCRow("C6", "corners", EpbThermalBridgeTopology.ExternalCorner, 0.15, -0.10, -0.10, "16"),
        new Iso14683AnnexCRow("C7", "corners", EpbThermalBridgeTopology.ExternalCorner, 0.15, -0.05, -0.05, "16"),
        new Iso14683AnnexCRow("C8", "corners", EpbThermalBridgeTopology.ExternalCorner, 0.10, -0.10, -0.10, "16"),
        new Iso14683AnnexCRow("IF1", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.00, 0.00, 0.10, "17"),
        new Iso14683AnnexCRow("IF2", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.95, 0.95, 1.05, "17"),
        new Iso14683AnnexCRow("IF3", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.90, 0.90, 1.00, "17"),
        new Iso14683AnnexCRow("IF4", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.70, 0.70, 0.80, "17"),
        new Iso14683AnnexCRow("IF5", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.60, 0.60, 0.65, "17"),
        new Iso14683AnnexCRow("IF6", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.90, 0.90, 1.00, "17"),
        new Iso14683AnnexCRow("IF7", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.70, 0.70, 0.80, "17"),
        new Iso14683AnnexCRow("IF8", "intermediate_floors", EpbThermalBridgeTopology.IntermediateFloorExternalWall, 0.45, 0.45, 0.60, "17"),
        new Iso14683AnnexCRow("IW1", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.00, 0.00, 0.10, "18"),
        new Iso14683AnnexCRow("IW2", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.95, 0.95, 1.05, "18"),
        new Iso14683AnnexCRow("IW3", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.90, 0.90, 1.00, "18"),
        new Iso14683AnnexCRow("IW4", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.00, 0.00, 0.10, "18"),
        new Iso14683AnnexCRow("IW5", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.00, 0.00, 0.10, "18"),
        new Iso14683AnnexCRow("IW6", "internal_walls", EpbThermalBridgeTopology.InternalWallExternalEnvelope, 0.00, 0.00, 0.10, "18"),
        new Iso14683AnnexCRow("GF1", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.65, 0.80, 0.80, "19"),
        new Iso14683AnnexCRow("GF2", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.60, 0.75, 0.75, "19"),
        new Iso14683AnnexCRow("GF3", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.55, 0.70, 0.70, "19"),
        new Iso14683AnnexCRow("GF4", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.50, 0.65, 0.65, "19"),
        new Iso14683AnnexCRow("GF5", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.60, 0.75, 0.75, "19"),
        new Iso14683AnnexCRow("GF6", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.45, 0.60, 0.60, "19"),
        new Iso14683AnnexCRow("GF7", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, -0.05, 0.10, 0.10, "19"),
        new Iso14683AnnexCRow("GF8", "slab_on_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.05, 0.20, 0.20, "19"),
        new Iso14683AnnexCRow("GF9", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.75, 0.95, 0.95, "20"),
        new Iso14683AnnexCRow("GF10", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.65, 0.85, 0.85, "20"),
        new Iso14683AnnexCRow("GF11", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.55, 0.75, 0.75, "20"),
        new Iso14683AnnexCRow("GF12", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.50, 0.70, 0.70, "20"),
        new Iso14683AnnexCRow("GF13", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.60, 0.80, 0.80, "20"),
        new Iso14683AnnexCRow("GF14", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.45, 0.65, 0.65, "20"),
        new Iso14683AnnexCRow("GF15", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, -0.10, 0.10, 0.10, "20"),
        new Iso14683AnnexCRow("GF16", "suspended_ground_floors", EpbThermalBridgeTopology.GroundFloorExternalWall, 0.00, 0.20, 0.20, "20"),
        new Iso14683AnnexCRow("P1", "pillars", EpbThermalBridgeTopology.PillarInExternalWall, 1.30, 1.30, 1.30, "21"),
        new Iso14683AnnexCRow("P2", "pillars", EpbThermalBridgeTopology.PillarInExternalWall, 1.20, 1.20, 1.20, "21"),
        new Iso14683AnnexCRow("P3", "pillars", EpbThermalBridgeTopology.PillarInExternalWall, 1.15, 1.15, 1.15, "21"),
        new Iso14683AnnexCRow("P4", "pillars", EpbThermalBridgeTopology.PillarInExternalWall, 0.90, 0.90, 0.90, "21"),
        new Iso14683AnnexCRow("W1", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.00, 0.00, 0.00, "22-24"),
        new Iso14683AnnexCRow("W2", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 1.00, 1.00, 1.00, "22-24"),
        new Iso14683AnnexCRow("W3", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.80, 0.80, 0.80, "22-24"),
        new Iso14683AnnexCRow("W4", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.15, 0.15, 0.15, "22-24"),
        new Iso14683AnnexCRow("W5", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.40, 0.40, 0.40, "22-24"),
        new Iso14683AnnexCRow("W6", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.10, 0.10, 0.10, "22-24"),
        new Iso14683AnnexCRow("W7", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.45, 0.45, 0.45, "22-24"),
        new Iso14683AnnexCRow("W8", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 1.00, 1.00, 1.00, "22-24"),
        new Iso14683AnnexCRow("W9", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.60, 0.60, 0.60, "22-24"),
        new Iso14683AnnexCRow("W10", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.10, 0.10, 0.10, "22-24"),
        new Iso14683AnnexCRow("W11", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.00, 0.00, 0.00, "22-24"),
        new Iso14683AnnexCRow("W12", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.10, 0.10, 0.10, "22-24"),
        new Iso14683AnnexCRow("W13", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.80, 0.80, 0.80, "22-24"),
        new Iso14683AnnexCRow("W14", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 1.00, 1.00, 1.00, "22-24"),
        new Iso14683AnnexCRow("W15", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.00, 0.00, 0.00, "22-24"),
        new Iso14683AnnexCRow("W16", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.15, 0.15, 0.15, "22-24"),
        new Iso14683AnnexCRow("W17", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.40, 0.40, 0.40, "22-24"),
        new Iso14683AnnexCRow("W18", "windows_and_door_openings", EpbThermalBridgeTopology.OpeningExternalWall, 0.20, 0.20, 0.20, "22-24"),
    };

    public static IReadOnlyList<Iso14683TableC1Parameter> TableC1 { get; } = new Iso14683TableC1Parameter[]
    {
        new("internal_surface_resistance_m2k_w", "all_details", "internal surface resistance", "0.13", "m2K/W", true),
        new("external_surface_resistance_m2k_w", "all_details", "external surface resistance", "0.04", "m2K/W", true),
        new("external_wall_thickness_mm", "external_walls", "external wall thickness", "300", "mm", true),
        new("internal_wall_thickness_mm", "internal_walls", "internal wall thickness", "200", "mm", true),
        new("wall_with_insulation_u_value_w_m2k", "walls_with_insulation_layer", "thermal transmittance", "0.343", "W/(m2K)", true),
        new("wall_insulation_resistance_m2k_w", "walls_with_insulation_layer", "thermal resistance of insulation layer", "2.5", "m2K/W", true),
        new("lightweight_wall_u_value_w_m2k", "lightweight_walls", "thermal transmittance", "0.375", "W/(m2K)", true),
        new("ground_floor_slab_thickness_mm", "ground_floors", "floor slab thickness", "200", "mm", true),
        new("ground_thermal_conductivity_w_mk", "ground_floors", "thermal conductivity of ground", "2.0", "W/(mK)", true),
        new("ground_floor_insulation_resistance_m2k_w", "ground_floors", "thermal resistance of insulation layer", "2.5", "m2K/W", true),
        new("intermediate_floor_thickness_mm", "intermediate_floors", "intermediate floor thickness", "200", "mm", true),
        new("intermediate_floor_thermal_conductivity_w_mk", "intermediate_floors", "thermal conductivity", "2.0", "W/(mK)", true),
        new("roof_u_value_w_m2k", "roofs", "thermal transmittance", "0.365", "W/(m2K)", true),
        new("roof_insulation_resistance_m2k_w", "roofs", "thermal resistance of insulation layer", "2.5", "m2K/W", true),
        new("opening_frame_thickness_mm", "frames_in_openings", "frame thickness", "60", "mm", true),
        new("column_thickness_mm", "columns", "column thickness", "300", "mm", true),
        new("column_thermal_conductivity_w_mk", "columns", "thermal conductivity", "2.0", "W/(mK)", true),
        new("balcony_projection_length_note", "detail_notes", "balcony projection modelling note", "B1-B4 projection length does not affect calculated value", "dimensionless", false),
        new("if6_if8_added_insulation_resistance_m2k_w", "detail_notes", "added insulation resistance above and below slab for IF6 and IF8", "1.25", "m2K/W", true),
        new("gf9_to_gf16_boundary_temperature_note", "detail_notes", "boundary-temperature modelling note", "GF9-GF16 use two boundary temperatures with below-floor temperature equal to external temperature", "dimensionless", false),
        new("w1_to_w12_adiabatic_frame_note", "detail_notes", "window-frame geometrical model note", "W1-W12 omit window frame from geometrical model and use an adiabatic boundary at the shown frame location", "dimensionless", false),
        new("default_values_cautious_overestimate_note", "basis_note", "basis of parameter choice", "parameters selected to give cautious overestimates of thermal-bridge effects", "dimensionless", false),
    };

    public static IReadOnlyList<Iso14683AnnexCRow> AnnexC => AnnexCRows;
    public static Iso14683AnnexCRow Detail(string detailId) => AnnexCRows.FirstOrDefault(x => string.Equals(x.DetailId, detailId, StringComparison.OrdinalIgnoreCase)) ?? throw new KeyNotFoundException($"Unknown ISO 14683 Annex C detail id '{detailId}'.");
    public static IReadOnlyList<Iso14683AnnexCRow> ForTopology(EpbThermalBridgeTopology topology) => AnnexCRows.Where(x => x.Topology == topology).ToArray();
    public static double Psi(string detailId, EpbDimensionSystem system) => Detail(detailId).Psi(system);
}
