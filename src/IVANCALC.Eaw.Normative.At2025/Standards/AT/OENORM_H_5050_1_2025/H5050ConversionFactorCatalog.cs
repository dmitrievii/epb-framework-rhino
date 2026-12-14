namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>OIB-Richtlinie 6:2025 section 7, ex-ante conversion factors for 2026–2035.</summary>
public static class H5050ConversionFactorCatalog
{
    public static H5050ConversionFactors Resolve(H5050EnergyCarrier carrier) => carrier switch
    {
        H5050EnergyCarrier.SolidFossil => new(1.46, 1.46, 0.00, 360.0, Source),
        H5050EnergyCarrier.LiquidFossil => new(1.20, 1.20, 0.00, 271.0, Source),
        H5050EnergyCarrier.GaseousFossil => new(1.10, 1.10, 0.00, 201.0, Source),
        H5050EnergyCarrier.Hydrogen => new(1.00, 0.00, 1.00, 0.0, HydrogenSource),
        H5050EnergyCarrier.SolidBiogenic => new(1.13, 0.10, 1.03, 9.0, Source),
        H5050EnergyCarrier.Electricity => new(1.43, 0.43, 1.00, 74.0, Source),
        H5050EnergyCarrier.DistrictHeatRenewable => new(1.27, 0.07, 1.20, 25.0, Source),
        H5050EnergyCarrier.DistrictHeatNonRenewable => new(1.19, 0.80, 0.39, 118.0, Source),
        H5050EnergyCarrier.DistrictHeatChp => new(0.71, 0.05, 0.66, 22.0, Source),
        H5050EnergyCarrier.WasteHeat => new(0.30, 0.00, 0.30, 22.0, Source),
        H5050EnergyCarrier.DistrictCoolingUnrated => throw new InvalidOperationException(
            "EN45-6E5-COOLING_CARRIER_HOLD: OIB-Richtlinie 6:2025 section 7 has no district-cooling conversion factors. " +
            "Imported chilled energy may not be relabelled electricity, waste heat, or district heating."),
        _ => throw new ArgumentOutOfRangeException(nameof(carrier), carrier, "Unsupported H 5050 energy carrier."),
    };

    public const string Source = "OIB-Richtlinie 6:2025, section 7, conversion factors 2026–2035";
    public const string HydrogenSource = "ÖNORM H 5050-2:2025-10, fuel-cell validation carrier row: hydrogen fPE=1, fPE,n.ern.=0, fPE,ern.=1, fCO2eq=0";
}
