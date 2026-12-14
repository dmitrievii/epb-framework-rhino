using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Check the actual immutable monthly operator input, not a second equipment registry.
/// Only explicit shared direct DHW is covered. No normative row is synthesized.</summary>
public static class DhwMonthlyBinding
{
    public static IReadOnlyList<EawDiagnosticEntry> Validate(EawZoneAssignmentPlan plan)
    {
        var systems=plan.Systems;
        if(systems is null||plan.DefaultDhwServiceMode!="SHARED_HEATING_GENERATOR")return Array.Empty<EawDiagnosticEntry>();
        var ds=systems.Dhw.Where(d=>!d.IsPlaceholder&&d.Data?.ResolvedHourlyDirectDhw is not null).Select(d=>d.Data!).ToArray();
        if(ds.Length==0)return Array.Empty<EawDiagnosticEntry>();
        void Need(bool condition,string detail){if(!condition)throw new InvalidOperationException("REF15B3-HF7-MONTHLY-HOLD: "+detail);}
        Need(ds.Length==1&&systems.Heating.Count==1,"one explicit direct service group required");
        var d=ds.Single();var direct=d.ResolvedHourlyDirectDhw!;
        var h=systems.Heating.Single().Data??throw new InvalidOperationException("REF15B3-HF7-MONTHLY-HOLD: missing heating owner");
        _=DhwTankSource.ResolveDirect(systems,h);
        var frozen=systems.ZoneManagerFinalDefinitions;
        if(frozen is null)return new[]{EawDiagnosticsFactory.Warning(DiagnosticCodes.DhwMonthlyTopologyUnverified,"No frozen Zone Manager H5056 definition available for direct DHW topology audit; existing monthly admission is not evidence of full physical equivalence.")};
        var zones=d.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal);
        var rows=frozen.HeatingDhw.Where(x=>zones.Contains(x.ZoneId.Value)).ToArray();
        Need(rows.Length==zones.Count&&rows.Select(x=>x.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones),"missing or duplicate frozen monthly service row");
        foreach(var row in rows)
        {
            var t=row.DhwTopology;
            Need(t is not null&&t.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&t.GeneratorPhysicalId==BuildingModelComponentRuntime.GeneratorIdentity(d.Generator),"frozen DHW generator does not match shared physical owner: "+row.ZoneId.Value);
            var loss=t!.LossInput;
            Need(loss.StorageType==H5056DhwStorageType.None&&loss.StorageVolumeLitres.GetValueOrDefault()==0&&!row.StorageTopology.Any(s=>s.ServiceRole is H5056StorageServiceRole.DomesticHotWater or H5056StorageServiceRole.Combined),"direct physical DHW cannot use a frozen monthly storage topology: "+row.ZoneId.Value);
            Need(loss.HasCirculation==(direct.Circulation is not null),"frozen monthly circulation contradicts physical loop: "+row.ZoneId.Value);
            if(direct.Recovery is not null)Need(loss.DistributionLocation==H5056PipeLocation.Conditioned&&loss.RiserLocation==H5056PipeLocation.Conditioned,"frozen monthly pipe location contradicts explicit conditioned recipient: "+row.ZoneId.Value);
        }
        var diagnostics=new List<EawDiagnosticEntry>{EawDiagnosticsFactory.Info(DiagnosticCodes.DhwMonthlyTopologyVerified,"Frozen H5056 actual input agrees with shared generator, storage-free DHW and circulation presence; normative and physical demand remain distinct.")};
        if(direct.Pipe is not null)diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.DhwPipeMethodPropertyBoundary,"Physical pipe UA, on-flow and temperature limit are not H5056 pipe length/insulation inputs. Monthly retains existing source-specific dimensions; these fields are not dual-method bindings."));
        if(direct.Circulation is not null)diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.DhwPumpMethodPropertyBoundary,"Physical pump pressure, flow, efficiency, duty and water heat fraction are hourly inputs; H5056 auxiliary energy remains the existing normative operator."));
        return diagnostics.AsReadOnly();
    }
}
