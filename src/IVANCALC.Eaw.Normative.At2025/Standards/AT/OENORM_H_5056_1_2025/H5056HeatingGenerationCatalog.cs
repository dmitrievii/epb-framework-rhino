namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056HeatingGenerationRoute
{
    SeparateBoiler,
    CombinedBoiler,
    RoomHeaterOrStove,
    SeparateDistrictSecondary,
    CombinedDistrictSecondary,
    SeparateDistrictTertiary,
    CombinedDistrictTertiary,
}


public enum H5056CombinedBoilerDhwTemperatureBasis
{
    NotApplicable,
    StorageMeanTemperatureTable16,
    InstantaneousDhwMeanPipeTemperatureEq48Analogy,
    InstantaneousDhwServiceTemperatureDiagnostic,
}

/// <summary>
/// Source status of the temperature term used by Eq. (114).  The no-storage branch is not
/// printed by H 5056-1: Eq. (114) references theta_TW,WS,m while the relevant H 5056-2 rows
/// explicitly specify no DHW storage.  It is therefore retained as an explicit reconciliation,
/// not promoted to a source-exact default.
/// </summary>
public enum H5056Eq114SourceStatus
{
    NotApplicable,
    SourceExactStorageTemperatureTable16,
    ReconciledNoStorageSourceGapEq48Analogy,
    ReconciledNoStorageServiceTemperatureDiagnostic,
}

public static class H5056HeatingGenerationInterpretationProfiles
{
    public const string NoStorageCyclingLimit = "AT2025-H5056-QHWB-NO-STORAGE-TSD-ZERO-LIMIT-v1";
    public const string NoStorageEq114Reconciliation = "AT2025-H5056-QHWB-EQ114-NO-STORAGE-EQ48-ANALOGY-v1";
    public const string RoomHeaterQhStarBinding = "AT2025-H5056-EQ94-QHSTAR-UNWEIGHT-BY-FH-v1";
    public const string RoomHeaterDedicatedLossRoute = "AT2025-H5056-EQ94-ROOM-HEATER-SUPERSEDES-EQ64-v1";
    public const string CombinedLossAllocation = "AT2025-H5056-QKOMWB-EQ9-12-EQ27-EQ58-ALLOCATION-v1";
    public const string CombinedDhwServicePower = "AT2025-H5056-COMBINED-DHW-PTW-EQ43-EQ44-v1";
    public const string CombinedAuxiliaryServiceRuntime = "AT2025-H5056-COMBINED-AUX-SERVICE-RUNTIME-v1";
    public const string CombinedBiomassAuxiliaryLiteralSplit = "AT2025-H5056-COMBINED-BIOMASS-AUX-EQ235-EQ252-LITERAL-SPLIT-v1";
}

public enum H5056BoilerPlacement { Conditioned, Unconditioned }
public enum H5056BoilerFuel { Gas, Oil, Solid }

/// <summary>Source-transcribed H 5056-2 generation topology and H 5056-1 Tables 35-37, 39-40, 65-67 defaults.</summary>
public sealed record H5056HeatingGenerationInput(
    H5056HeatingGenerationRoute Route,
    int SystemUnitCount,
    double NominalPowerPerSystemKilowatts,
    bool Modulating,
    H5056BoilerPlacement Placement,
    H5056BoilerFuel Fuel,
    double EfficiencyA,
    double EfficiencyB,
    double EfficiencyC,
    double EfficiencyD,
    double StandbyE,
    double StandbyF,
    double RoomHeaterEnergyExpenditureFactor,
    bool HasDhwStorage,
    bool HeatExchangerInsulated,
    H5056CombinedBoilerDhwTemperatureBasis CombinedBoilerDhwTemperatureBasis,
    string Source)
{
    public bool IsBoiler => Route is H5056HeatingGenerationRoute.SeparateBoiler or H5056HeatingGenerationRoute.CombinedBoiler;
    public bool IsCombined => Route is H5056HeatingGenerationRoute.CombinedBoiler or H5056HeatingGenerationRoute.CombinedDistrictSecondary or H5056HeatingGenerationRoute.CombinedDistrictTertiary;
    public bool HasHydronicHeatingDistribution => Route != H5056HeatingGenerationRoute.RoomHeaterOrStove;
    public bool UsesDedicatedRoomHeaterEq94LossRoute => Route == H5056HeatingGenerationRoute.RoomHeaterOrStove;
    public H5056Eq114SourceStatus Eq114SourceStatus => CombinedBoilerDhwTemperatureBasis switch
    {
        H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16 => H5056Eq114SourceStatus.SourceExactStorageTemperatureTable16,
        H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy => H5056Eq114SourceStatus.ReconciledNoStorageSourceGapEq48Analogy,
        H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwServiceTemperatureDiagnostic => H5056Eq114SourceStatus.ReconciledNoStorageServiceTemperatureDiagnostic,
        _ => H5056Eq114SourceStatus.NotApplicable,
    };
    public bool Eq114PrintedStorageTemperatureIsDefined => Eq114SourceStatus == H5056Eq114SourceStatus.SourceExactStorageTemperatureTable16
        && HasDhwStorage;

    /// <summary>Eq.(114), H5056-1:2025 p.57, requires an actual DHW storage temperature.
    /// A storage-free combined boiler may be evaluated with a named reconciliation only.</summary>
    public H5056HeatingGenerationInput ValidateCombinedBoilerTemperatureBoundary(bool allowDiagnosticServiceTemperature = false)
    {
        if (Route != H5056HeatingGenerationRoute.CombinedBoiler) return this;
        bool valid = HasDhwStorage
            ? CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16
            : CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy
              || (allowDiagnosticServiceTemperature && CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwServiceTemperatureDiagnostic);
        if (!valid)
            throw new InvalidOperationException("EAW-H5056-GEN-114-TOPOLOGY: combined boiler temperature basis conflicts with declared DHW storage or diagnostic authority.");
        return this;
    }
}

public static class H5056HeatingGenerationCatalog
{
    private static readonly IReadOnlyDictionary<H5056HeatingDhwPreset, H5056HeatingGenerationInput> Rows = Build();
    public static bool TryResolve(H5056HeatingDhwPreset preset, out H5056HeatingGenerationInput row) => Rows.TryGetValue(preset, out row!);
    public static H5056HeatingGenerationInput Resolve(H5056HeatingDhwPreset preset) =>
        TryResolve(preset, out var row) ? row : throw new KeyNotFoundException($"No source-transcribed QH,WB row is registered for {preset}.");

    /// <summary>Physical heating carrier of a released local conversion row.
    /// The published wood-stove rows identify biogenic fuel, not a particular
    /// wood product or appliance rating. H5050 groups wood fuels as SolidBiogenic.
    /// A generic solid-fuel row without that evidence is not a biomass declaration.
    /// This is a source-data mapping, never a calculation-route selection.</summary>
    public static H5056EnergyCarrier? ReleasedLocalHeatingCarrier(H5056HeatingGenerationInput row)
    {
        if(row.Route!=H5056HeatingGenerationRoute.RoomHeaterOrStove)return null;
        if(row.Fuel==H5056BoilerFuel.Gas)return H5056EnergyCarrier.NaturalGas;
        if(row.Fuel==H5056BoilerFuel.Solid &&
           (row==Rows[H5056HeatingDhwPreset.EfhWorstCase] ||
            row==Rows[H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler]))
            return H5056EnergyCarrier.Biomass;
        return null;
    }

    /// <summary>OIB RL6:2025 section 8 coefficient overlay for source-identified conventional fixtures.
    /// No fabricated construction year or actual-generator replacement. Unsupported families remain outside this route.</summary>
    public static bool SupportsOibReferenceCoefficients(H5056HeatingDhwPreset preset) => preset is
        H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhGasCombinationPost1994 or
        H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 or H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 or
        H5056HeatingDhwPreset.MfhPelletCondensing70_55;

    public static H5056HeatingGenerationInput ApplyOibReferenceCoefficients(H5056HeatingDhwPreset preset, H5056HeatingGenerationInput row)
    {
        if (!SupportsOibReferenceCoefficients(preset) || !row.IsBoiler)
            throw new InvalidOperationException("EAW-H5056-REFERENCE-BOILER: unsupported reference equipment topology.");
        var c = H5056ExactDefaultCatalog.ReferenceBoiler(H5056HeatingDhwCatalog.Metadata(preset).EnergyCarrier);
        return row with { EfficiencyA=c.A, EfficiencyB=c.B, EfficiencyC=c.C, EfficiencyD=c.D,
            StandbyE=c.E, StandbyF=c.F, Source=row.Source+"; REFERENCE COEFFICIENTS ONLY: "+c.Source };
    }

    private static IReadOnlyDictionary<H5056HeatingDhwPreset, H5056HeatingGenerationInput> Build()
    {
        H5056HeatingGenerationInput Row(H5056HeatingGenerationRoute route,int units,double power,bool mod,H5056BoilerPlacement place,H5056BoilerFuel fuel,
            double a,double b,double c,double d,double e,double f,double eaz,bool dhwStore,bool insulated,string source) =>
            new(route,units,power,mod,place,fuel,a,b,c,d,e,f,eaz,dhwStore,insulated,
                route == H5056HeatingGenerationRoute.CombinedBoiler
                    ? (dhwStore
                        ? H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16
                        : H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy)
                    : H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,
                source);

        return new Dictionary<H5056HeatingDhwPreset, H5056HeatingGenerationInput>
        {
            // Separate-boiler branch is materialized for source coverage; it is not one of the ten Phase-3.5 reference cases.
            [H5056HeatingDhwPreset.EfhPelletLowTemperature70_55] = Row(H5056HeatingGenerationRoute.CombinedBoiler,1,12,true,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Solid,
                77.4,4.6,74.6,5.4,3.2,0.8,0,true,false,"H5056-2 Table 1; H5056-1 Table 67 pellets 1995-2004."),
            [H5056HeatingDhwPreset.EfhGasCombination70_55] = Row(H5056HeatingGenerationRoute.CombinedBoiler,1,24,true,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                89,1,84,1,1.8,0,0,false,false,"H5056-2 Table 2; H5056-1 Table 65 combination boiler after 1994 without small storage."),
            [H5056HeatingDhwPreset.EfhDistrictHeating70_55] = Row(H5056HeatingGenerationRoute.CombinedDistrictSecondary,1,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0,false,true,"H5056-2 Table 3: district heat secondary."),
            [H5056HeatingDhwPreset.EfhWorstCase] = Row(H5056HeatingGenerationRoute.RoomHeaterOrStove,1,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Solid,
                0,0,0,0,0,0,0.65,false,false,"H5056-2 Table 4: stove/cooker before 1985; H5056-1 Table 37."),
            [H5056HeatingDhwPreset.MfhPelletCondensing70_55] = Row(H5056HeatingGenerationRoute.CombinedBoiler,1,220,true,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Solid,
                100,1,98,1,1.2,0.2,0,true,false,"H5056-2 Table 12; H5056-1 Table 67 pellet condensing 2015-2020."),
            [H5056HeatingDhwPreset.MfhDistrictHeating] = Row(H5056HeatingGenerationRoute.CombinedDistrictSecondary,1,0,false,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0,false,true,"H5056-2 Table 13: district heat secondary."),
            [H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler] = Row(H5056HeatingGenerationRoute.RoomHeaterOrStove,36,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0.42,true,false,"H5056-2 Table 14: gas room heater; H5056-1 Table 37."),
            [H5056HeatingDhwPreset.MfhGasCombinationPost1994] = Row(H5056HeatingGenerationRoute.CombinedBoiler,36,24,true,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                89,1,84,1,1.8,0,0,false,false,"H5056-2 Table 15; H5056-1 Table 65 combination boiler after 1994 without small storage."),
            [H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler] = Row(H5056HeatingGenerationRoute.RoomHeaterOrStove,36,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Solid,
                0,0,0,0,0,0,0.60,true,false,"H5056-2 Table 16: wood individual stove before 1985; H5056-1 Table 37."),
            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiary] = Row(H5056HeatingGenerationRoute.CombinedDistrictTertiary,36,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0,true,true,"H5056-2 Table 17: insulated district heat tertiary."),
            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe] = Row(H5056HeatingGenerationRoute.CombinedDistrictTertiary,36,0,false,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0,true,true,"H5056-2 Table 18: insulated district heat tertiary, two-pipe."),
            [H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999] = Row(H5056HeatingGenerationRoute.CombinedBoiler,1,220,true,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Gas,
                100,1,106.7,1,1.2,0.5,0,true,false,"H5056-2 Table 19; H5056-1 Table 65 gas condensing boiler from 2015."),
            [H5056HeatingDhwPreset.EfhSolarThermalWoodChip] = Row(H5056HeatingGenerationRoute.CombinedBoiler,1,25,true,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Solid,
                71.3,6.7,68.3,7.7,3.2,0.8,0,false,false,"H 5056-2 Table 49: 25 kW automatic wood-chip boiler, modulating, unconditioned placement, no DHW storage; H 5056-1 Table 67 automatic Hackgut 1995-2013. Eq.(114) no-storage temperature remains the named Phase-5.3 reconciliation."),
            [H5056HeatingDhwPreset.NwgDistrictHeating60_35] = Row(H5056HeatingGenerationRoute.CombinedDistrictSecondary,1,0,false,H5056BoilerPlacement.Unconditioned,H5056BoilerFuel.Gas,
                0,0,0,0,0,0,0,false,true,"H5056-2 Table 42: district heat secondary."),
        };
    }
}
