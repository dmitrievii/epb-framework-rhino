using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Post-commit verification of ORIGINAL H5050 (not a second ledger).
/// Missing native source = HOLD; a claimed physical source with changed carrier,
/// amount, owner or month = FAIL. Temporary hourly-to-monthly Stage-H bridge
/// can never be certified as a native Austrian whole-AC result.</summary>
public static class NativeNationalAcceptance
{
    public sealed record Proof(string Status,int AnnualHours,string PhysicalSourceSha256,
        int GeneratorDevicesExpected,int GeneratorDevicesVerified,
        int PumpDevicesExpected,int PumpDevicesVerified,
        int LightingDevicesExpected,int LightingDevicesVerified,
        IReadOnlyList<string> Holds,bool FullAcCertified);
    private static InvalidOperationException Fail(string cause)=>new("WP21-R2D-POSTCOMMIT-HOLD:"+cause);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static Proof Verify(PhysicalNationalCandidates.Prepared physical,
        PhysicalNationalCandidates.LightingPreparation lighting,
        IReadOnlyList<EawScenarioResultData> nationalScenarios,
        bool originalAirNetworkFanSourceAccepted)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(lighting);
        ArgumentNullException.ThrowIfNull(nationalScenarios);
        if(nationalScenarios.Select(x=>x.ScenarioId).Distinct(StringComparer.Ordinal).Count()!=nationalScenarios.Count)
            throw Fail("DUPLICATE_NATIONAL_SCENARIO");
        var site=nationalScenarios.Where(s=>s.CoreScenario==H5050ScenarioKind.RealSiteClimate).ToArray();
        var expectedGenerators=physical.HeatPumps.Count+physical.Boilers.Count;
        var expectedPumps=physical.ExpectedPumpIds.Count;
        var expectedLights=lighting.Candidates.Count+lighting.Holds.Count(h=>h.StartsWith("LIGHTING:NO_FROZEN_SINGLE",StringComparison.Ordinal));
        var holds=physical.Holds.Concat(lighting.Holds).ToList();
        if(lighting.Candidates.Count>0 && lighting.Holds.Count==0)
            holds.RemoveAll(x=>x=="LIGHTING:H5059_PER_LUMINAIRE_DEVICE_SOURCE_NOT_CLOSED");
        if(site.Length!=1)
            return new("NATIONAL_SITE_SOURCE_HOLD",physical.AnnualHours,physical.PhysicalSha256,
                expectedGenerators,0,expectedPumps,0,expectedLights,0,
                holds.Append("AC:NO_UNIQUE_NATIVE_REAL_SITE_H5050").Distinct().ToArray(),false);
        var real=site[0];
        if(real.CarrierLedger.Select(x=>x.Path).Distinct(StringComparer.Ordinal).Count()!=real.CarrierLedger.Count ||
           real.CarrierLedger.Any(x=>x.Values.Count!=12||x.Values.Any(v=>!double.IsFinite(v)||v<0)))
            throw Fail("INVALID_OR_DUPLICATE_NATIONAL_MONTHLY_ROWS");
        var claimedPaths=new HashSet<string>(StringComparer.Ordinal);
        var claimedIds=new HashSet<string>(StringComparer.Ordinal);
        int genVerified=0,pumpVerified=0,lightsVerified=0;
        bool AllMonths(IReadOnlyList<double> actual,Func<int,double> expected)=>
            Enumerable.Range(0,12).All(i=>Near(actual[i],expected(i)));
        foreach(var hp in physical.HeatPumps)
        {
            if(!claimedIds.Add(hp.HeatPumpGeneratorId))throw Fail("DUPLICATE_HP_DEVICE_ID");
            var rows=real.CarrierLedger.Where(r=>!r.IsExport&&
                r.Carrier==H5050EnergyCarrier.Electricity&&r.Use==H5050EnergyUse.SpaceHeating&&
                r.NativeGeneratorComponents.Any(c=>c.GeneratorId==hp.HeatPumpGeneratorId)).ToArray();
            if(rows.Length==0){holds.Add("HP:NOT_NATIVELY_ADMITTED:"+hp.HeatPumpGeneratorId);continue;}
            if(rows.Length!=1||!claimedPaths.Add(rows[0].Path))throw Fail("HP_DUPLICATE_OR_SHARED_ROW");
            var row=rows[0];var native=row.NativeGeneratorComponents;
            if(native.Count!=1||native[0].GeneratorId!=hp.HeatPumpGeneratorId||
               native[0].SystemId!=hp.SystemId||native[0].ZoneId!=hp.ZoneId||
               !native[0].H5056NormativeSourceClosed||!native[0].SingleGeneratorTopologyVerified||
               !AllMonths(row.Values,m=>hp.CompressorElectricityKwh[m])||
               !AllMonths(native[0].MonthlyKilowattHours.ToArray(),m=>hp.CompressorElectricityKwh[m]))
                throw Fail("HP_PHYSICAL_TO_NATIVE_MONTH_OR_DEVICE_MISMATCH");
            genVerified++;
        }
        foreach(var boiler in physical.Boilers)
        {
            if(!claimedIds.Add(boiler.GeneratorId))throw Fail("DUPLICATE_BOILER_DEVICE_ID");
            var rows=real.CarrierLedger.Where(r=>!r.IsExport&&r.Use==H5050EnergyUse.SpaceHeating&&
                r.Carrier==boiler.Carrier&&
                r.NativeGeneratorComponents.Any(c=>c.GeneratorId==boiler.GeneratorId)).ToArray();
            if(rows.Length==0){holds.Add("BOILER:NOT_NATIVELY_ADMITTED:"+boiler.GeneratorId);continue;}
            if(rows.Length!=1||!claimedPaths.Add(rows[0].Path))throw Fail("BOILER_DUPLICATE_OR_SHARED_ROW");
            var row=rows[0];var native=row.NativeGeneratorComponents;
            if(native.Count!=1||native[0].GeneratorId!=boiler.GeneratorId||
               native[0].SystemId!=boiler.SystemId||native[0].ZoneId!=boiler.ZoneId||
               !native[0].H5056NormativeSourceClosed||!native[0].SingleGeneratorTopologyVerified||
               !AllMonths(row.Values,m=>boiler.FuelKilowattHours[m])||
               !AllMonths(native[0].MonthlyKilowattHours.ToArray(),m=>boiler.FuelKilowattHours[m]))
                throw Fail("BOILER_PHYSICAL_TO_NATIVE_MONTH_OR_DEVICE_MISMATCH");
            genVerified++;
        }
        foreach(var p in physical.Pumps)
        {
            if(!claimedIds.Add(p.PumpId))throw Fail("PUMP_REUSED_GENERATOR_OR_OTHER_DEVICE_ID");
            var rows=real.CarrierLedger.Where(r=>!r.IsExport&&r.Use==H5050EnergyUse.HeatingAuxiliary&&
                r.Carrier==H5050EnergyCarrier.Electricity&&r.NativeAuxiliaryComponents.Any(c=>
                   c.SourceComponentPath==p.H5056ComponentPath)).ToArray();
            if(rows.Length==0){holds.Add("PUMP:H5056_COMPONENT_MISSING:"+p.PumpId);continue;}
            if(rows.Length!=1||!claimedPaths.Add(rows[0].Path+"|"+p.H5056ComponentPath))throw Fail("PUMP_DUPLICATE_OR_SHARED_NATIVE_ROW");
            var c=rows[0].NativeAuxiliaryComponents.Where(c=>c.SourceComponentPath==p.H5056ComponentPath).ToArray();
            if(c.Length!=1||c[0].Owner!="DISTRIBUTION"||!c[0].IsSingleDeviceVerified||
               c[0].PhysicalDeviceId!=p.PumpId||c[0].FrozenDeviceEvidence!=p.FrozenDeviceEvidence||
               !AllMonths(c[0].MonthlyKilowattHours.ToArray(),m=>p.AcceptedElectricityKwh[m]))
                throw Fail("PUMP_PHYSICAL_H5056_COMPONENT_MISMATCH");
            pumpVerified++;
        }
        foreach(var light in lighting.Candidates)
        {
            if(!claimedIds.Add(light.DeviceId))throw Fail("LUMINAIRE_REUSES_OTHER_DEVICE_ID");
            var rows=real.CarrierLedger.Where(r=>!r.IsExport&&r.Use==H5050EnergyUse.Lighting&&
                r.Carrier==H5050EnergyCarrier.Electricity&&
                r.NativeLightingComponents.Any(c=>c.ZoneId==light.ZoneId)).ToArray();
            if(rows.Length==0){holds.Add("LIGHTING:H5059_SEGMENT_MISSING:"+light.ZoneId);continue;}
            if(rows.Length!=1||!claimedPaths.Add(rows[0].Path))throw Fail("LIGHTING_DUPLICATE_OR_SHARED_ROW");
            var c=rows[0].NativeLightingComponents;
            if(c.Count!=1||!c[0].IsSingleDeviceVerified||!c[0].SingleH5059Segment||
                c[0].PhysicalDeviceId!=light.DeviceId||
                c[0].H5059SegmentSourceId!=light.H5059SegmentSourceId||
                c[0].FrozenDeviceEvidence!=light.ExclusiveDeviceEvidence||
                c[0].PhysicalReceiptSha256!=light.AcceptedSourceSha256||
                !AllMonths(rows[0].Values,m=>light.AcceptedElectricityKwh[m])||
                !AllMonths(c[0].MonthlyKilowattHours.ToArray(),m=>light.AcceptedElectricityKwh[m]))
                throw Fail("LIGHTING_PHYSICAL_H5059_MONTH_OR_DEVICE_MISMATCH");
            lightsVerified++;
        }
        // A verified subset is not whole-building AC. Existing H5059 rows
        // without accepted physical luminaire owners remain explicit HOLD.
        foreach(var row in real.CarrierLedger.Where(r=>!r.IsExport&&r.Use==H5050EnergyUse.Lighting&&
            r.Carrier==H5050EnergyCarrier.Electricity))
            if(!row.NativeLightingComponents.Any(c=>c.IsSingleDeviceVerified&&
                lighting.Candidates.Any(l=>l.DeviceId==c.PhysicalDeviceId)))
                holds.Add("LIGHTING:UNCLAIMED_NATIVE_H5059_ROW:"+row.Path);
        // Each physically identified device appears in exactly one native row
        // and never in another service's or carrier's component provenance.
        foreach(var id in claimedIds)
        {
            var claims=real.CarrierLedger.Sum(r=>r.NativeGeneratorComponents.Count(c=>c.GeneratorId==id)+
                r.NativeAuxiliaryComponents.Count(c=>c.PhysicalDeviceId==id)+
                r.NativeLightingComponents.Count(c=>c.PhysicalDeviceId==id));
            if(claims>1)throw Fail("DEVICE_CROSS_SERVICE_REPOSTED:"+id);
        }
        if(!originalAirNetworkFanSourceAccepted)
            holds.Add("VENTILATION:PHYSICAL_FAN_NOT_NATIONALLY_ADMITTED");
        if(genVerified!=expectedGenerators)holds.Add("GENERATION:INCOMPLETE_NATIVE_DEVICE_POSTINGS");
        if(pumpVerified!=expectedPumps)holds.Add("PUMPS:INCOMPLETE_NATIVE_DEVICE_POSTINGS");
        if(lightsVerified!=expectedLights)holds.Add("LIGHTING:INCOMPLETE_NATIVE_DEVICE_POSTINGS");
        if(!real.IsComplete)holds.Add("AC:ORIGINAL_H5050_SCENARIO_INCOMPLETE");
        // A monthly bridge is NOT an Austrian full national physical method.
        holds.Add("AC:TEMPORARY_STAGE_H_MONTHLY_BRIDGE_NOT_A_NATIVE_AT_METHOD");
        return new("SOURCE_EXACT_NATIVE_ROWS_AUDITED; FULL_AC_HOLD",physical.AnnualHours,
            physical.PhysicalSha256,expectedGenerators,genVerified,expectedPumps,pumpVerified,
            expectedLights,lightsVerified,holds.Distinct(StringComparer.Ordinal).ToArray(),false);
    }
}
