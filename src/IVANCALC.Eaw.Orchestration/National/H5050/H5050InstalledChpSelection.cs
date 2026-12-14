using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Existing physical CHP kernel, independently supplied controller schedules.
/// Generator-only result. Does not infer Table68 half-load data, T59 heat allocation,
/// backup gas or electricity credits. No normative ledger posting.</summary>
public sealed record H5050InstalledChpSelection(ZoneId ZoneId,string SourceId,
    H5056ChpPhysicalDispatch.Equipment Equipment,
    H5050InstalledChpSelection.ClimateSchedule Reference,H5050InstalledChpSelection.ClimateSchedule Site)
{
    public sealed record ClimateSchedule(ClimateBasis Basis,int Year,string SourceId,
        IReadOnlyList<H5056ChpPhysicalDispatch.Schedule> Months);
    public sealed record MonthReceipt(int Month,H5056ChpPhysicalDispatch.Receipt Physical);
    public sealed record ClimateReceipt(ClimateBasis Basis,int Year,string SourceId,IReadOnlyList<MonthReceipt> Months);
    public sealed record DispatchReceipt(string ZoneId,string SourceId,H5050EnergyCarrier Carrier,
        IReadOnlyList<ClimateReceipt> Climates)
    {
        public bool StatutoryAdmission=>false;
        public bool WholeBuildingSettlement=>false;
    }

    internal DispatchReceipt Calculate(EawCalculationRequest request,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(SourceId)||Equipment is null||Reference is null||Site is null||
            request.StopAfterBuildingDemandStage!=12||request.Project.UseZones.Count!=1||request.Project.UseZones.Single().Id!=ZoneId||
            request.HeatingDhwDefinitions.Count!=1||request.HeatingDhwDefinitions.Single().ZoneId!=ZoneId||
            request.HeatingDhwDefinitions.Single().Preset!=H5056HeatingDhwPreset.EfhHydrogenFuelCell||
            request.InstalledPhysicalSelection is not null||request.InstalledCatalogInputs is not null||request.InstalledAirServiceSelection is not null||
            request.ActualReferenceMethod is not null||request.ReferenceComparisonMethod is not null||request.ComparisonReferenceVentilation||request.CatalogActualServicesOnly||
            request.ComparativeReferencePlant is not null||request.ComparativeAllowablePlant is not null||request.EnableApEquivalentRltCoolingComparison||request.EnableApEquivalentH5050Settlement||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled||request.SharedMonthlyPlan is not null||
            request.ClimateOverride is not null||request.MonthlyEnergyNeedOverride is not null||request.NativeChpCandidates.Count!=0||
            request.NativeBoilerCandidates.Count!=0||request.NativeHeatPumpCandidates.Count!=0||request.NativeEn48HeatingCandidates.Count!=0||
            request.ActivateNativeEn48InNationalCalculate||request.NativeDistrictEnergyCandidates.Count!=0||request.NativeSolarThermalPostingsByClimate.Count!=0||
            request.NativeSharedThermalServicePlansByClimate.Count!=0||request.NativeUnifiedStorageEvidenceByClimate.Count!=0||request.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0||request.NativeUnifiedSharedPlantBindingsByClimate.Count!=0||
            request.ExternalSystemEnergy!=new H5050ExternalSystemEnergy()||request.RltDefinitions.Count!=0||request.CoolingDefinitions.Count!=0||request.PhotovoltaicDefinitions.Count!=0||
            request.LightingDefinitions.Count!=0||request.Project.UseZones.Single().IsCooled)
            throw new InvalidOperationException("REF12G: exclusive declared hydrogen CHP equipment and physical controller schedules required.");
        if(Reference.Basis!=ClimateBasis.Reference||Site.Basis!=ClimateBasis.Site||
            ReferenceEquals(Reference.Months,Site.Months)||StringComparer.Ordinal.Equals(Reference.SourceId,Site.SourceId))
            throw new InvalidOperationException("REF12G: independent RK/SK schedules and provenance required.");
        ClimateReceipt Execute(ClimateSchedule s)
        {
            if(string.IsNullOrWhiteSpace(s.SourceId)||s.Year is <1900 or >2200||s.Months is null||s.Months.Count!=12)
                throw new InvalidOperationException("REF12G: twelve independently declared calendar months required.");
            var months=s.Months.ToArray();var result=new List<MonthReceipt>(12);
            for(int i=0;i<12;i++)
            {
                token.ThrowIfCancellationRequested();
                var m=months[i]??throw new InvalidOperationException("REF12G: missing month.");
                if(m.CalendarHours!=24*DateTime.DaysInMonth(s.Year,i+1))throw new InvalidOperationException("REF12G: calendar duration mismatch.");
                var x=H5056ChpPhysicalDispatch.Calculate(Equipment,m);
                result.Add(new(i+1,x));
            }
            return new(s.Basis,s.Year,s.SourceId,result.AsReadOnly());
        }
        return new(ZoneId.Value,SourceId,H5050EnergyCarrier.Hydrogen,Array.AsReadOnly(new[]{Execute(Reference),Execute(Site)}));
    }
}
