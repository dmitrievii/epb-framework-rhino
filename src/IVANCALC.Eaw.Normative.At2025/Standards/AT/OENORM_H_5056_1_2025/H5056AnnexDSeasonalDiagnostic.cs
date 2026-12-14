namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting B5 source boundary receipts. No expected/reference energy enters these operators.</summary>
public static class H5056AnnexDSeasonalDiagnostic
{
    public sealed record MeanUnitReceipt(double DwellingCount, int EquipmentCount, double WholeBgf, double WholeBf,
        double UnitBgf, double UnitBf, double HeatingDistributionLength, double HeatingRiserLength,
        double HeatingBranchLength, double DhwDistributionLength, double DhwRiserLength, double DhwBranchLength,
        bool Admitted);
    /// <summary>Annex D, Tables 7/26. Lengths are for one mean residential unit with small-area emitters.</summary>
    public static MeanUnitReceipt MeanUnit(double bgf,double bf,double dwellings,int equipment)
    {
        if(new[]{bgf,bf,dwellings}.Any(x=>!double.IsFinite(x)||x<=0)||bf>bgf||equipment<=0) throw new ArgumentException("Invalid Annex D extent/count");
        double a=bf/dwellings;
        return new(dwellings,equipment,bgf,bf,bgf/dwellings,a,
            H5056HeatingDistributionCatalog.DefaultLengthMetres(a,1,H5056EmitterType.RadiatorOrIndividualHeater,H5056PipeSection.Distribution,false),
            H5056HeatingDistributionCatalog.DefaultLengthMetres(a,1,H5056EmitterType.RadiatorOrIndividualHeater,H5056PipeSection.Riser,false),
            H5056HeatingDistributionCatalog.DefaultLengthMetres(a,1,H5056EmitterType.RadiatorOrIndividualHeater,H5056PipeSection.Branch,false),
            H5056DhwLossCatalog.DefaultLengthMetres(a,H5056DhwPipeSection.Distribution,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare),
            H5056DhwLossCatalog.DefaultLengthMetres(a,H5056DhwPipeSection.Riser,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare),
            H5056DhwLossCatalog.DefaultLengthMetres(a,H5056DhwPipeSection.Branch,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare),false);
    }
    public sealed record DesignReceipt(double TransmissionWK,double EffectiveJanuaryVentilationWK,double EffectiveVolumeM3,
        double HygienicRatePerHour,double IndoorC,double DesignOutdoorC,double GrossHygienicVentilationWK,
        double EffectiveProxyPowerKW,double GrossHygienicPowerKW,bool Admitted);
    /// <summary>Eq76 with gross hygienic ventilation, compared to effective monthly conductance.
    /// Does not adjudicate possible heat-recovery/infiltration adjustments or Eq230 applicability.</summary>
    public static DesignReceipt Design(double lt,double lv,double volume,double nhyg,double indoor,double outdoor)
    {
        if(new[]{lt,lv,volume,nhyg,indoor,outdoor}.Any(x=>!double.IsFinite(x))||lt<0||lv<0||volume<=0||nhyg<0||indoor<=outdoor)throw new ArgumentException("Invalid design state");
        double hygienic=.34*volume*nhyg;
        return new(lt,lv,volume,nhyg,indoor,outdoor,hygienic,
            H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(lt,lv,indoor,outdoor),
            H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(lt,hygienic,indoor,outdoor),false);
    }
    public sealed record SeasonalReceipt(double RequiredHeatingKWh,double ElectricityHeatingKWh,double EnvironmentHeatingKWh,
        double RequiredDhwKWh,double ElectricityDhwKWh,double DhwGenerationLossKWh,double AuxiliaryHeatingKWh,double AuxiliaryDhwKWh,
        double HeatingDays,double HebKWh,double HeatingClosureKWh,double DhwClosureKWh,double HebClosureKWh,bool Admitted);
    /// <summary>Table45 separate generators only. No inferred COP for zero heating or solar/backup systems.</summary>
    public static SeasonalReceipt Seasonal(double h,double eh,double env,double tw,double etw,double loss,double ah,double atw,double days,double heb)
    {
        if(new[]{h,eh,env,tw,etw,loss,ah,atw,days,heb}.Any(x=>!double.IsFinite(x)||x<0)||days>31)throw new ArgumentException("Invalid seasonal receipt");
        return new(h,eh,env,tw,etw,loss,ah,atw,days,heb,h-eh-env,tw+loss-etw,heb-eh-etw-ah-atw,false);
    }
}
