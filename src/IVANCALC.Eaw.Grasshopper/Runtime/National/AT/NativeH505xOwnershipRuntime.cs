using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Read-only native-component provenance and frozen physical device identity match.
/// H5056/H5057/H5058 components are calculated upstream of H5050 aggregation and
/// are not additional final-energy entries. Native components never become unique
/// devices without a source-authored exclusive identity assertion and monthly equality.
/// No posting or modification of H5050, H5056, H5057, H5058 occurs here.</summary>
public static class NativeH505xOwnershipRuntime
{
    public const string Boundary = "STAGE5D_NATIVE_COMPONENT_PROVENANCE_NONADDITIVE; " +
        "EXCLUSIVE_DEVICE_IDENTITY_REQUIRES_FROZEN_AUTHORING; H505X_THERMAL_BASIS_INDEPENDENT";
    public sealed record ComponentEvidence(string ScenarioId,string CarrierPath,string SourceComponentPath,
        string Owner,string? PhysicalDeviceId,double NormativeAnnualKwh,
        double? PhysicalAnnualKwh,string Status);
    public sealed record ScenarioAudit(string ScenarioId,string Status,
        IReadOnlyList<ComponentEvidence> Components,
        IReadOnlyList<string> UnmatchedPhysicalDevices,
        IReadOnlyList<string> UnattributedElectricityRows,
        double NativeComponentElectricityKwh, double MatchedPhysicalElectricityKwh);
    public sealed record Result(string Status,IReadOnlyList<ScenarioAudit> Scenarios,
        bool NationalCarrierRowsUnchanged,bool NationalThermalBasisIdenticalToPhysical,string Boundary);

    private static void Require(bool condition,string code,string message)
    {
        if(!condition)throw new InvalidOperationException($"EN3-5D-{code}: {message}");
    }
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Audit(EawIso52016HourlyMaterialization materialization,
        En15316Part2PhysicalCalculateRuntime.Projection? physical,
        IReadOnlyList<EawScenarioResultData> scenarios,
        IReadOnlyList<EawDNativeDeviceBinding> frozen,
        bool nationalUsesPhysicalHeatNeed=false)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(frozen);
        Require(!nationalUsesPhysicalHeatNeed||physical is not null,"225",
            "physical heat-basis status cannot be set without a physical ISO result");
        Require(frozen.All(x=>x is not null),"202","null source identity");
        foreach(var binding in frozen)binding.Validate();
        Require(frozen.Select(x=>(x.ScenarioId,x.NormativeComponentPath)).Distinct().Count()==frozen.Count,
            "203","duplicate normative native component mapping");
        Require(frozen.Select(x=>(x.ScenarioId,x.DeviceId)).Distinct().Count()==frozen.Count,
            "204","one physical device mapped to several normative components in a scenario");
        Require(scenarios.Select(x=>x.ScenarioId).Distinct(StringComparer.Ordinal).Count()==scenarios.Count,
            "205","duplicate H5050 scenarios");
        Require(frozen.All(x=>scenarios.Any(s=>s.ScenarioId==x.ScenarioId)),
            "206","frozen device identity refers to missing scenario");
        var devices=physical?.Building.Devices.ToArray() ??
            Array.Empty<En15316Part2BuildingLedger.DeviceTotal>();
        Require(devices.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==devices.Length,
            "207","physical DEVICE identity is not unique");
        if(physical is null)Require(frozen.Count==0,"208","identity cannot be established without physical energy");
        var axis=materialization.InputsByZoneId.Values.FirstOrDefault();
        Require(axis is not null,"209","missing source-resolved ISO time axis");
        var calendar=axis!.Boundary.MonthIndexOneBased;
        int start=axis.InitializationHours,count=axis.AnnualHours;
        Require(calendar is not null&&calendar.Count==start+count&&
            calendar.All(x=>x>=1&&x<=12),"210","missing canonical month calendar");
        var months=calendar!.Skip(start).Take(count).Select(x=>x-1).ToArray();
        var audits=new List<ScenarioAudit>();
        foreach(var scenario in scenarios)
        {
            var evidence=new List<ComponentEvidence>();
            var paths=new HashSet<string>(StringComparer.Ordinal);
            var mappedDevices=new HashSet<string>(StringComparer.Ordinal);
            var unmatchedRows=new List<string>();
            double sum=0, matched=0;
            foreach(var row in scenario.CarrierLedger)
            {
                if(row.NativeAuxiliaryComponents.Count==0)
                {
                    if(row.Carrier==H5050EnergyCarrier.Electricity&&!row.IsExport&&
                        row.Use is H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation)
                        unmatchedRows.Add(row.Path);
                    continue;
                }
                Require(row.Carrier==H5050EnergyCarrier.Electricity&&!row.IsExport,"211",
                    "native electrical auxiliary assigned to non-electric or export row");
                Require(row.Values.Count==12&&row.Values.All(v=>double.IsFinite(v)&&v>=0),"212",
                    "invalid monthly native parent row");
                H5050NativeAuxiliaryProvenance.Validate(new(row.Values),row.NativeAuxiliaryComponents);
                foreach(var part in row.NativeAuxiliaryComponents)
                {
                    Require(paths.Add(part.SourceComponentPath),"213","same native component charged in two rows");
                    Require(part.Owner is "EMISSION" or "DISTRIBUTION" or "VENTILATION" or
                        "GENERATION" or "EXTERNAL","214","invalid native owner");
                    Require(!string.IsNullOrWhiteSpace(part.NormativeSource)&&
                        part.MonthlyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0),
                        "215","invalid native source or energy");
                    sum+=part.MonthlyKilowattHours.AnnualSum;
                    var binding=frozen.SingleOrDefault(x=>x.ScenarioId==scenario.ScenarioId&&
                        x.NormativeComponentPath==part.SourceComponentPath);
                    if(binding is null)
                    {
                        evidence.Add(new(scenario.ScenarioId,row.Path,part.SourceComponentPath,
                            part.Owner,null,part.MonthlyKilowattHours.AnnualSum,null,
                            "NATIVE_COMPONENT_NOT_EXCLUSIVE_DEVICE"));
                        continue;
                    }
                    Require(binding.Owner==part.Owner,"216","frozen/normative owner mismatch");
                    Require(!part.SourceComponentPath.Contains("UNATTRIBUTED",StringComparison.Ordinal)&&
                        !part.SourceComponentPath.Contains("AGGREGATE",StringComparison.Ordinal),
                        "217","unattributed aggregate cannot be asserted to represent one device");
                    var device=devices.SingleOrDefault(x=>x.DeviceId==binding.DeviceId);
                    Require(device is not null&&device.Owner==part.Owner,"218",
                        "physical device absent or owned by a different subsystem");
                    Require(device!.HourlyKwh.Count==count,"219","device reporting axis does not match ISO calendar");
                    var dMonths=new double[12];
                    for(int i=0;i<count;i++)
                    {
                        Require(double.IsFinite(device.HourlyKwh[i])&&device.HourlyKwh[i]>=0,"220",
                            "invalid physical hourly device energy");
                        dMonths[months[i]]+=device.HourlyKwh[i];
                    }
                    for(int i=0;i<12;i++)Require(Close(dMonths[i],part.MonthlyKilowattHours[i]),
                        "221",$"native H505x and physical device energy differ: {binding.DeviceId}, month {i+1}");
                    Require(Close(dMonths.Sum(),device.TotalKwh),"222","physical annual electricity differs from hourly source");
                    Require(mappedDevices.Add(binding.DeviceId),"223","duplicate physical device claim");
                    matched+=device.TotalKwh;
                    evidence.Add(new(scenario.ScenarioId,row.Path,part.SourceComponentPath,part.Owner,
                        binding.DeviceId,part.MonthlyKilowattHours.AnnualSum,device.TotalKwh,
                        "FROZEN_EXCLUSIVE_IDENTITY_AND_MONTHLY_ENERGY_MATCH"));
                }
            }
            foreach(var binding in frozen.Where(x=>x.ScenarioId==scenario.ScenarioId))
                Require(paths.Contains(binding.NormativeComponentPath),"224",
                    "frozen native identity does not exist in H505x calculated source components");
            var unresolved=devices.Where(x=>!mappedDevices.Contains(x.DeviceId))
                .Select(x=>x.DeviceId).ToArray();
            var complete=physical is not null&&unresolved.Length==0&&unmatchedRows.Count==0&&
                evidence.All(x=>x.PhysicalDeviceId is not null);
            audits.Add(new(scenario.ScenarioId,
                complete?(nationalUsesPhysicalHeatNeed?
                    "DEVICE_ELECTRICITY_MATCHED_PHYSICAL_HEAT_NEED_BASIS":
                    "DEVICE_ELECTRICITY_MATCHED_THERMAL_BASIS_INDEPENDENT"):
                "PARTIAL_NATIVE_PROVENANCE_NO_GLOBAL_DEVICE_CLOSURE",
                evidence.AsReadOnly(),unresolved,unmatchedRows,sum,matched));
        }
        return new(
            audits.Count==0?"NO_NATIONAL_SCENARIOS":
            audits.All(a=>a.Status is "DEVICE_ELECTRICITY_MATCHED_THERMAL_BASIS_INDEPENDENT" or "DEVICE_ELECTRICITY_MATCHED_PHYSICAL_HEAT_NEED_BASIS")?
                "ALL_DECLARED_NATIVE_DEVICES_MATCHED_H505X_THERMAL_REBASE_REQUIRED":
                "NATIVE_COMPONENT_PROVENANCE_PARTIAL_NO_REPOST",
            audits.AsReadOnly(),true,nationalUsesPhysicalHeatNeed,
            nationalUsesPhysicalHeatNeed?
                "STAGE5D_NATIVE_PROVENANCE_NONADDITIVE; STAGE5E_PHYSICAL_ISO_USEFUL_HEAT_NEED_BRIDGE_NON_CERTIFYING":Boundary);
    }
}
