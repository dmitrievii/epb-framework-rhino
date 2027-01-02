using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Monthly service posting authority. Equipment operators supply physical carrier
/// contributions; this layer assembles and freezes them before H5050 conversion. It does not
/// select an equipment family or promote source closure. Preserve row order, source metadata,
/// scope markers and zero-row conventions of the frozen operators.</summary>
internal sealed class H5050MonthlyServiceSettlement
{
    private readonly List<H5050MonthlyEnergyFlow> rows = new();
    internal H5050MonthlyServiceSettlement() { }
    internal H5050MonthlyServiceSettlement(IEnumerable<H5050MonthlyEnergyFlow> existing) => PostRange(existing);
    internal IReadOnlyList<H5050MonthlyEnergyFlow> Rows => rows.AsReadOnly();

    // Each selected machine supplies a single service input. The auxiliary
    // and charging rows keep their existing H5050 service classification.
    // CHP generation and the building electrical load are settled afterwards.
    internal static H5050MonthlyServiceSettlement SelectThermalServices(
        IReadOnlyList<H5050MonthlyEnergyFlow> heat,H5050MonthlyEnergyFlow water,
        IReadOnlyList<H5050MonthlyEnergyFlow> auxiliaries)
    {
        if(heat.Count==0||heat.Any(f=>f.Use!=H5050EnergyUse.SpaceHeating||f.IsExport)||
           water.Use!=H5050EnergyUse.DomesticHotWater||water.Carrier!=H5050EnergyCarrier.Electricity||water.IsExport||
           auxiliaries.Any(f=>f.IsExport||f.Carrier!=H5050EnergyCarrier.Electricity||
               f.Use!=H5050EnergyUse.HeatingAuxiliary))
            throw new InvalidOperationException("Invalid independent heating, water or auxiliary service.");
        var selected=heat.Append(water).Concat(auxiliaries).ToArray();
        if(selected.Any(f=>string.IsNullOrWhiteSpace(f.SourceId))||
           heat.Append(water).Select(f=>f.SourceId).Distinct(StringComparer.Ordinal).Count()!=heat.Count+1||
           auxiliaries.Select(f=>f.SourceId).Distinct(StringComparer.Ordinal).Count()!=auxiliaries.Count)
            throw new InvalidOperationException("Missing or repeated independent thermal service owner.");
        return new H5050MonthlyServiceSettlement(selected);
    }

    // Select columns only after both independently calculated plants have
    // provided a physical generator and storage receipt. Never substitute HEB.
    internal static H5050EnergyCarrierLedger? SelectReferencePair(H5050ReferenceEquipmentPlan plan,
        H5050ReferencePlantReceipt space,H5050ReferencePlantReceipt water)
    {
        if(space.ConnectedInlets is not {FixedHeatingOwner:string h,TankId:string heatTank} ||
           water.ConnectedInlets is not {WaterOwner:string w,TankId:string waterTank} ||
           space.AuxiliaryHeating is not {} heatingAux||water.AuxiliaryDhw is not {} waterAux||
           water.ElectricityDhw is not {} drive)return null;
        if(h==w||heatTank==waterTank||space.ReferenceTechnology!=plan.ReferenceGenerator?.ToString()||
           water.ReferenceTechnology!=nameof(H5050ReferenceGenerator.AirWaterHeatPump)||
           plan.DirectElectricBenchmark is not {HeatingApplies:false,DhwApplies:true}||
           space.StorageLitres is not >0||water.StorageLitres is not >0)
            throw new InvalidOperationException("Reference service owner, topology or storage mismatch.");
        var carrier=plan.ReferenceGenerator switch {
            H5050ReferenceGenerator.AirWaterHeatPump=>H5050EnergyCarrier.Electricity,
            H5050ReferenceGenerator.GasCondensing=>H5050EnergyCarrier.GaseousFossil,
            H5050ReferenceGenerator.Pellet=>H5050EnergyCarrier.SolidBiogenic,
            _=>(H5050EnergyCarrier?)null};
        if(carrier is null)return null;
        var heat=carrier==H5050EnergyCarrier.Electricity?space.ElectricityHeating:space.FuelHeating;
        if(heat is null)return null;
        // A physically capacity-sized benchmark supplies only the selected
        // service. The other compressor column and its auxiliary energy
        // cannot enter a mixed reference settlement.
        RequireCapacityOwnedDrive(space,heat,true);
        RequireCapacityOwnedDrive(water,drive,false);
        return SelectThermalServices(new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.SpaceHeating,carrier.Value,new MonthlyValues<EnergyKWh>(heat),h)},
            new(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,new MonthlyValues<EnergyKWh>(drive),w),
            new H5050MonthlyEnergyFlow[]{
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,new MonthlyValues<EnergyKWh>(heatingAux),h),
                new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,new MonthlyValues<EnergyKWh>(waterAux),w)
            }).Freeze();
    }

    private static void RequireCapacityOwnedDrive(H5050ReferencePlantReceipt plant,double[] drive,bool heating)
    {
        if(!plant.CapacitySizedExecution)return;
        if(plant.HeatPumpCapacityDesign is not {} design||
           design.Sizing.ExecutedNominalKw!=plant.CombinedRatingKw||
           drive.Length!=12||plant.PairedHeatPumpCapacityKw is double paired&&paired!=plant.CombinedRatingKw||
           Enumerable.Range(1,12).Any(m=>!double.IsFinite(drive[m-1])||
               Math.Abs(drive[m-1]-design.Intervals.Where(c=>c.Month==m).Sum(c=>heating?c.HeatingDrive:c.DhwDrive))>1e-6))
            throw new InvalidOperationException("Mixed reference selected energy from a foreign compressor execution.");
    }

    internal void Post(H5050MonthlyEnergyFlow flow)
    {
        ValidateFlow(flow);
        rows.Add(flow);
    }
    internal void Post(H5050EnergyUse use,H5050EnergyCarrier carrier,MonthlyValues<EnergyKWh> values,string source,bool export=false,bool retainZero=false)
    {
        var flow=new H5050MonthlyEnergyFlow(use,carrier,values,source,export);
        ValidateFlow(flow);
        if(retainZero || values.AnnualSum>0) rows.Add(flow);
    }
    internal void PostRange(IEnumerable<H5050MonthlyEnergyFlow> flows)
    {
        var snapshot=flows.ToArray();
        foreach(var f in snapshot) ValidateFlow(f);
        rows.AddRange(snapshot);
    }
    /// <summary>One strict H5058/H5057-to-H5050 carrier boundary for independently
    /// calculated physical cooling states. No aggregate fallback, duplicate cooling-fan
    /// import or reinterpretation of useful cooling as purchased energy.</summary>
    internal IReadOnlyList<H5058CoolingAllocationReceipt> PostPhysicalCooling(H5058CoolingResult cooling,
        MonthlyValues<EnergyKWh> coolingFan,string provenancePrefix)
    {
        ArgumentNullException.ThrowIfNull(cooling);
        if(cooling.Zones.Count==0||cooling.Zones.Select(z=>z.ZoneId).Distinct().Count()!=cooling.Zones.Count||
            cooling.Zones.Any(z=>z.Eq61To64 is null)||cooling.ResidentialFanOnly.Count!=0)
            throw new InvalidOperationException("Physical cooling requires unique complete component ledgers, not aggregate fallback.");
        if(Enumerable.Range(0,12).Any(m=>!double.IsFinite(coolingFan[m])||coolingFan[m]<0||
            Math.Abs(cooling.Zones.Sum(z=>z.Eq61To64!.MonthlyAirTransportCoolingElectricity[m])-coolingFan[m])>1e-8))
            throw new InvalidOperationException("Physical cooling fan ownership mismatch H5057/H5058.");
        var carrierRows=new H5058CoolingCalculator().ToH5050Transfer(cooling).CarrierResolvedFlows??Array.Empty<H5050MonthlyEnergyFlow>();
        if(Enumerable.Range(0,12).Any(m=>!double.IsFinite(cooling.TotalFinalEnergy[m])||cooling.TotalFinalEnergy[m]<0||
            Math.Abs(carrierRows.Sum(f=>f.EnergyKilowattHours[m])-cooling.TotalFinalEnergy[m])>1e-8))
            throw new InvalidOperationException("Physical cooling carrier settlement does not equal QKEB.");
        var allocations=cooling.Zones.Select(z=>H5058CoolingAllocationReceipt.Create(z)).ToArray();
        PostRange(carrierRows.Select(f=>f with {SourceId=provenancePrefix+f.SourceId}));
        return Array.AsReadOnly(allocations);
    }
    internal void AnnotateLast(Func<H5050MonthlyEnergyFlow,H5050MonthlyEnergyFlow> annotate)
    {
        if(rows.Count==0) throw new InvalidOperationException("Monthly service annotation requires an existing posting.");
        var old=rows[^1];var updated=annotate(old);
        ValidateFlow(updated);
        if(updated.Use!=old.Use || updated.Carrier!=old.Carrier || updated.IsExport!=old.IsExport ||
            updated.SourceId!=old.SourceId || !updated.EnergyKilowattHours.ToArray().SequenceEqual(old.EnergyKilowattHours.ToArray()))
            throw new InvalidOperationException("Monthly service annotation cannot change energy ownership or amounts.");
        rows[^1]=updated;
    }
    internal MonthlyValues<EnergyKWh> SumUses(params H5050EnergyUse[] uses) =>
        new(Enumerable.Range(0,12).Select(m=>rows.Where(f=>!f.IsExport && uses.Contains(f.Use)).Sum(f=>f.EnergyKilowattHours[m])));
    internal H5050EnergyCarrierLedger Freeze(H5050EnergyCarrierLedger? basis=null)
    {
        var snapshot=Array.AsReadOnly(rows.ToArray());
        return basis is null?new(snapshot):basis with {Flows=snapshot};
    }
    internal static H5050EnergyCarrierLedger FromNative(EawProject project,H5056HeatingDhwResult? heating,
        H5059LightingResult? lighting,H5050ExternalSystemEnergy? external,IReadOnlyList<double> weights,List<Diagnostic> diagnostics)
    {
        var ledger=H5050EnergyFlowFactory.Build(project,heating,lighting,external,weights,diagnostics);
        return new H5050MonthlyServiceSettlement(ledger.Flows).Freeze(ledger);
    }
    private static void ValidateFlow(H5050MonthlyEnergyFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        if(!Enum.IsDefined(flow.Use)||!Enum.IsDefined(flow.Carrier)||
            flow.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))
            throw new InvalidOperationException("Monthly service posting has invalid carrier, use or energy: "+flow.SourceId);
    }
    internal static H5050ScenarioResult Calculate(H5050ScenarioInput input,
        Func<H5050EnergyCarrier,H5050ConversionFactorProfile>? factors=null)
    {
        ArgumentNullException.ThrowIfNull(input);
        var assembly=new H5050MonthlyServiceSettlement(input.Ledger.Flows);
        var baseLoad=assembly.SumUses(H5050EnergyUse.HouseholdElectricity,H5050EnergyUse.OperationalElectricity);
        for(int m=0;m<12;m++)
        {
            var expected=input.HouseholdOrOperationalElectricity[m];
            if(!double.IsFinite(expected)||expected<0||Math.Abs(baseLoad[m]-expected)>1e-8*Math.Max(1,Math.Abs(expected)))
                throw new InvalidOperationException("Monthly base electricity posting does not match the state service demand.");
        }
        // The independent reference binder authenticates the original ledger by object identity.
        return new H5050ScenarioCalculator().Calculate(input,factors);
    }
}
