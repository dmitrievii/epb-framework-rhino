using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Bind the single declared physical source into the existing monthly worker.
/// Neither a second numerical path nor implicit replacement of an independently installed
/// generator is permitted. The compatibility catalog is internal to the materializer.</summary>
public static class PhysicalAuthoringRuntime
{
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,H5056InstalledPhysicalSelection source)
    {
        if(plan.IsPlaceholder || plan.HebStudy is not null || plan.InstalledCatalogInputs is not null || plan.InstalledPhysicalSelection is not null || plan.SharedMonthlyPlan is not null)
            throw new InvalidOperationException("REF9D: exactly one ready installed equipment owner required.");
        var frozen=source.Freeze();
        if(plan.Rows.Count>0 && (plan.Rows.Count!=1 || plan.Rows[0].ZoneId!=frozen.ZoneId.Value || plan.Rows[0].UseProfileId!=frozen.Equipment.UsageProfileId))
            throw new InvalidOperationException("REF10A: installed equipment must match the single Assignment Plan zone and usage profile.");
        return plan with {InstalledPhysicalSelection=frozen,ValueFingerprint=EawFingerprint.Of(new {plan.ValueFingerprint,PhysicalEquipment=frozen})};
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? plan)
    {
        if(plan?.InstalledPhysicalSelection is not {} selection)return model;
        if(plan.IsPlaceholder || plan.HebStudy is not null || plan.InstalledCatalogInputs is not null || model.HebStudy is not null || model.InstalledCatalogInputs is not null || model.CoreProject is null || model.AuthoringRoute!="AT_NORMATIVE" || model.RegulatoryPartitions.Count>1 || plan.SharedMonthlyPlan is not null || model.SharedMonthlyPlan is not null)
            throw new InvalidOperationException("REF9D: exactly one ready native AT equipment owner required.");
        var frozen=selection.Freeze();
        var zones=model.CoreProject.UseZones;
        if(zones.Count!=1 || zones[0].Id!=frozen.ZoneId || zones[0].UsageProfileId.Value!=frozen.Equipment.UsageProfileId)
            throw new InvalidOperationException("REF9D: physical equipment does not match the model zone/use profile.");
        // The Stage-C regulatory partition is a second view of the same installed
        // equipment, not another owner. Refuse stale/conflicting views before binding.
        RequirePartitionParity(model);
        var definition=frozen.Materialize();
        if(model.HeatingDhwDefinitions.Count>0)
        {
            if(model.HeatingDhwDefinitions.Count!=1)throw new InvalidOperationException("REF9E: competing installed equipment owners.");
            var existing=model.HeatingDhwDefinitions.Single();
            var control=existing.HeatingEmissionAuthoring;
            // The ordinary editor may own the emission/control choice on the same
            // installation. Do not copy any conflicting generator or network fields.
            if(EawFingerprint.Of(existing with {DirectEquipmentRows=null,HeatingEmissionAuthoring=null}) !=
                EawFingerprint.Of(definition with {DirectEquipmentRows=null}))
                throw new InvalidOperationException("REF9D: conflicting installed equipment definitions; remove the competing owner, not its physical parameters.");
            if(existing.DirectEquipmentRows is not null && EawFingerprint.Of(existing.DirectEquipmentRows)!=EawFingerprint.Of(definition.DirectEquipmentRows))
                throw new InvalidOperationException("REF9E: conflicting direct equipment rows.");
            if(control is not null)
            {
                var e=frozen.Equipment.Emission;
                var original=H5056PhysicalOperatorResolution.DescribeLegacyOperator(definition.Preset).Emission;
                if((control.EmitterType is {} emitter && emitter!=e.EmitterType) || (control.HeatingCostAccountingType is {} accounting && e.HeatingCostAccountingType!=original.HeatingCostAccountingType && accounting!=e.HeatingCostAccountingType) ||
                    (control.RoomControlType is {} room && e.RoomControlType!=original.RoomControlType && room!=e.RoomControlType))
                    throw new InvalidOperationException("REF9E: conflicting or unsupported Zone Manager emission parameters.");
                if(control.HasOverrides)
                {
                    frozen=(frozen with {Equipment=frozen.Equipment with {Emission=e with {RoomControlType=control.RoomControlType??e.RoomControlType,HeatingCostAccountingType=control.HeatingCostAccountingType??e.HeatingCostAccountingType}}}).Freeze();
                    definition=frozen.Materialize();
                }
            }
        }
        var bound=BindLocalHeatingPayload(model,definition) with {InstalledPhysicalSelection=frozen,InstalledCatalogInputs=frozen.ClimateAndAssessment,
            ValueFingerprint=EawFingerprint.Of(new {model.ValueFingerprint,PhysicalEquipment=frozen,Definition=definition})};
        var installed=bound.HeatingDhwDefinitions;
        var partitions=bound.RegulatoryPartitions.ToArray();
        var finalDiagnostics=bound.AuthoringDiagnostics.Select(d=>d.Code switch
        {
            DiagnosticCodes.AustrianHeatingNotInstalledDemand=>d with {Message="Final saved physical equipment owns H5056 heating/DHW for the single zone; the earlier empty system-template state is superseded."},
            "EAW-GH-MIXED-101" when partitions.Length==1=>d with {Message=$"Regulatory partition {partitions[0].PartitionId}: category={partitions[0].BuildingCategory}; zones={partitions[0].ZoneIds.Count}; BGF={partitions[0].GrossFloorAreaSquareMetres:0.###} m²; H5056={installed.Count}; H5057={partitions[0].RltDefinitions.Count}; H5058={partitions[0].CoolingDefinitions.Count}; H5059={partitions[0].LightingDefinitions.Count}."},
            _=>d
        }).ToArray();
        return bound with {AuthoringDiagnostics=finalDiagnostics};
    }
    // A single release mechanism for the local numerical provider, independent
    // of catalog, fuel-cell or other installed generation technology. Existing
    // owner-specific checks decide whether replacement of the prior row is legal.
    internal static EawModel BindLocalHeatingPayload(EawModel model,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingDhwDefinition definition)
    {
        RequirePartitionParity(model);
        if(model.CoreProject?.UseZones is not {Count:1} zones||zones[0].Id!=definition.ZoneId)
            throw new InvalidOperationException("Local physical equipment does not match the model zone.");
        var installed=Array.AsReadOnly(new[]{definition});
        var bound=model with{HeatingDhwDefinitions=installed,RegulatoryPartitions=Array.AsReadOnly(model.RegulatoryPartitions.Select(p=>p with{HeatingDhwDefinitions=installed}).ToArray())};
        RequirePartitionParity(bound);
        return bound;
    }

    /// <summary>One authoritative H5056 definition, represented identically in the
    /// model and its optional single regulatory partition. No calculations or oracle access.</summary>
    public static void RequirePartitionParity(EawModel model)
    {
        if(model.RegulatoryPartitions.Count==0)return;
        if(model.CoreProject is null || model.RegulatoryPartitions.Count!=1)
            throw new InvalidOperationException("REF10A: one native regulatory partition required.");
        var p=model.RegulatoryPartitions[0];
        var ids=model.CoreProject.UseZones.Select(z=>z.Id.Value).ToArray();
        if(ids.Length!=1 || !p.ZoneIds.SequenceEqual(ids) || !p.Project.UseZones.Select(z=>z.Id.Value).SequenceEqual(ids) ||
            EawFingerprint.Of(p.HeatingDhwDefinitions)!=EawFingerprint.Of(model.HeatingDhwDefinitions))
            throw new InvalidOperationException("REF10A: regulatory partition and model H5056 ownership disagree.");
    }
}
