using System;
using System.Collections.Generic;
using System.Linq;

using IVANCALC.Eaw.Grasshopper.Runtime;
using Model = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.Model;
using SourceType = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.SourceType;
using ServiceType = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.ServiceType;
using Definition = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.Definition;
using State = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.State;
using Source = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.Source;
using Demand = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.Demand;
using Request = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.Request;
using SourceResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.SourceResult;
using DemandResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.DemandResult;
using StepResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime.StepResult;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage;

/// <summary>
/// Stage 6C.6 normative-equation-backed storage calculation for EN 15316-5:2017.
/// A: finite-volume stratification (§6.4.3); B: homogeneous temperature (§6.4.4).
/// The layer advection, exchanger transfer sequencing and controller settlement below
/// are explicit physical numerical interpretations, NOT a certified literal implementation
/// of every EN 15316-5 formula (especially A (5)-(9), (13), B (19)-(27)).
/// Does not silently post to H5056. A single physical tank owns the entire loss ledger.
/// </summary>
public static class En15316ThermalStorageModel
{





    /// <summary>Each generator has a stable device ID, physical input location, and measured
    /// thermal and electrical parameters. Indirect heat input is bounded by HX UA, not assumed ideal.</summary>

    /// <summary>Direct draw uses cold/return inlet. HX delivery uses an authored UA.
    /// The charge-then-discharge controller order is an explicit model choice.</summary>





    private static bool Valid(double x)=>double.IsFinite(x);
    private static void Require(bool ok,string code,string message)
    { if(!ok) throw new InvalidOperationException($"EN15316-5-6C6-{code}: {message}"); }
    /// <summary>Normative Method A step 0: each volume starts at the authored
    /// control set temperature, unless an explicit carry-over state is provided.</summary>
    public static State InitializeAtSetPoint(Definition d)
    {
        d.Validate();
        return new State(Enumerable.Repeat(d.SetC,d.LayerVolumesL.Count).ToArray());
    }
    public static double StoredEnergy(Definition definition, State state)
    {
        definition.Validate();state.Validate(definition);
        return definition.KwhPerLitreK*definition.LayerVolumesL.Select((v,i)=>v*state.TemperaturesC[i]).Sum();
    }
    public static StepResult Step(Definition d,State state,Request r)
    {
        ArgumentNullException.ThrowIfNull(d);ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(r);
        d.Validate();state.Validate(d);
        Require(Valid(r.DurationHours)&&r.DurationHours>0&&r.DurationHours<=24,"DURATION","Invalid step duration");
        Require(Valid(r.RoomLossFraction)&&r.RoomLossFraction>=0&&r.RoomLossFraction<=1&&
                Valid(r.AuxiliaryRecoveredToMediumFraction)&&r.AuxiliaryRecoveredToMediumFraction>=0&&r.AuxiliaryRecoveredToMediumFraction<=1,
                "RECOVERY","Explicit recovery fractions must be in [0,1]");
        ArgumentNullException.ThrowIfNull(r.Sources);
        ArgumentNullException.ThrowIfNull(r.Demands);
        var sources=r.Sources;
        var demands=r.Demands;
        Require(sources.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==sources.Count,"DUPLICATE-SOURCE","Each physical source must appear exactly once");
        Require(sources.Where(x=>x.PumpPowerKw>0).All(x=>!string.IsNullOrWhiteSpace(x.PumpDeviceId)),
            "PUMP-OWNER","Auxiliary power requires independent physical pump identity");
        Require(sources.Where(x=>x.PumpPowerKw>0).Select(x=>x.PumpDeviceId).Distinct(StringComparer.Ordinal).Count()==sources.Count(x=>x.PumpPowerKw>0),
            "DUPLICATE-PUMP","Physical pump electricity must be owned once");
        foreach(var s in sources)
        {
            Require(!string.IsNullOrWhiteSpace(s.DeviceId)&&!string.IsNullOrWhiteSpace(s.Evidence)&&
                Valid(s.OfferedKwh)&&s.OfferedKwh>=0&&Valid(s.SupplyC)&&
                Valid(s.MaximumPowerKw)&&s.MaximumPowerKw>=0&&
                Valid(s.PumpPowerKw)&&s.PumpPowerKw>=0&&Valid(s.PumpOperatingHours)&&s.PumpOperatingHours>=0&&s.PumpOperatingHours<=r.DurationHours&&
                s.LayerIndex>=0&&s.LayerIndex<d.LayerVolumesL.Count &&
                (!s.ExchangerUaWK.HasValue||(Valid(s.ExchangerUaWK.Value)&&s.ExchangerUaWK.Value>0)),
                "SOURCE","Invalid generator power, temperature, exchanger, evidence or position");
            Require(s.Authorized || (s.OfferedKwh==0&&s.PumpOperatingHours==0),"CONTROL","Unauthorized source offered heat or operated pump");
        }
        foreach(var x in demands)
            Require(!string.IsNullOrWhiteSpace(x.Evidence)&&Valid(x.RequiredKwh)&&x.RequiredKwh>=0&&
                Valid(x.MinimumOutletC)&&Valid(x.ReturnC)&&x.ReturnC<x.MinimumOutletC&&
                Valid(x.MaximumPowerKw)&&x.MaximumPowerKw>=0&&x.LayerIndex>=0&&x.LayerIndex<d.LayerVolumesL.Count &&
                (!x.ExchangerUaWK.HasValue||(Valid(x.ExchangerUaWK.Value)&&x.ExchangerUaWK.Value>0)),
                "DEMAND","Invalid service port or temperature quality");
        var t=state.TemperaturesC.ToArray();
        var initial=StoredEnergy(d,state);
        double loss=0;
        if(d.Method==Model.HomogeneousB)
        {
            // EN 15316-5 (30): use declared SET temperature, not instantaneous mean.
            var q=d.StandbyUaWK*d.StandbyFactor*d.ConnectionLossFactor*(d.SetC-d.AmbientC)*r.DurationHours/1000;
            t[0]-=q/(d.KwhPerLitreK*d.VolumeL);loss+=q;
        }
        else
        {
            // EN 15316-5 §6.4.3.10: each control volume has its own loss to ambient;
            // volume-weighted UA distribution is a documented discretization.
            for(int i=0;i<t.Length;i++)
            {
                var q=d.StandbyUaWK*(d.LayerVolumesL[i]/d.VolumeL)*d.StandbyFactor*
                    d.ConnectionLossFactor*(t[i]-d.AmbientC)*r.DurationHours/1000;
                t[i]-=q/(d.LayerVolumesL[i]*d.KwhPerLitreK);loss+=q;
            }
        }
        // Temperature inversions are mixed by enthalpy, not by unweighted averaging.
        void RestoreStratification()
        {
            if(d.Method!=Model.StratifiedA)return;
            for(int i=0;i<t.Length-1;)
            {
                if(t[i]<=t[i+1]+1e-12){i++;continue;}
                int low=i;
                while(low>0&&t[low-1]>t[low]+1e-12)low--;
                var j=i+1;
                var volume=0.0;var heat=0.0;
                for(int k=low;k<=j;k++){volume+=d.LayerVolumesL[k];heat+=d.LayerVolumesL[k]*t[k];}
                var mixed=heat/volume;
                for(int k=low;k<=j;k++)t[k]=mixed;
                i=Math.Max(0,low-1);
            }
        }
        RestoreStratification();
        var srcResults=new List<SourceResult>(sources.Count);
        // Explicit order: solar -> other generators -> backup. Controller overrides
        // may demand another sequencing; such configurations require another contract.
        foreach(var s in sources.OrderBy(x=>x.Type==SourceType.Solar?0:x.Type==SourceType.Other?1:2))
        {
            var layer=s.LayerIndex;
            var uaLimit=s.ExchangerUaWK.HasValue?
                Math.Max(0,s.ExchangerUaWK.Value*(s.SupplyC-t[layer])*r.DurationHours/1000):double.PositiveInfinity;
            var temperatureLimit=Math.Max(0,(Math.Min(d.MaximumC,Math.Min(d.SetC,s.SupplyC))-t[layer])*
                d.LayerVolumesL[layer]*d.KwhPerLitreK);
            var accepted=s.Authorized?Math.Min(s.OfferedKwh,
                Math.Min(s.MaximumPowerKw*r.DurationHours,Math.Min(uaLimit,temperatureLimit))):0;
            t[layer]+=accepted/(d.LayerVolumesL[layer]*d.KwhPerLitreK);
            srcResults.Add(new(s.DeviceId,s.Type,s.OfferedKwh,accepted,s.OfferedKwh-accepted,
                s.PumpPowerKw*s.PumpOperatingHours));
            RestoreStratification();
        }
        var demandResults=new List<DemandResult>(demands.Count);
        foreach(var x in demands.OrderBy(x=>x.Service==(r.DhwFirst?ServiceType.Dhw:ServiceType.Heating)?0:1))
        {
            var layer=x.LayerIndex;
            var allowed=Math.Min(x.RequiredKwh,x.MaximumPowerKw*r.DurationHours);
            var delivered=0.0;
            if(x.ExchangerUaWK.HasValue)
            {
                // Indirect withdrawal: finite UA across service exchanger, no mass flow.
                var byUa=Math.Max(0,x.ExchangerUaWK.Value*(t[layer]-x.ReturnC)*r.DurationHours/1000);
                var byTemperature=Math.Max(0,(t[layer]-x.MinimumOutletC)*d.LayerVolumesL[layer]*d.KwhPerLitreK);
                delivered=Math.Min(allowed,Math.Min(byUa,byTemperature));
                t[layer]-=delivered/(d.LayerVolumesL[layer]*d.KwhPerLitreK);
            }
            else if(d.Method==Model.StratifiedA)
            {
                // Direct withdrawal at the upper connection. Replacement enters bottom
                // at authored return/cold temperature, per §6.4.3 steps 2-3.
                // Substep upwind transport retains exactly the energy removed.
                var maximumStepL=d.LayerVolumesL.Min()/8;
                var maxIterations=(int)Math.Ceiling(d.VolumeL/maximumStepL)*8;
                for(int n=0;n<maxIterations && delivered+1e-10<allowed;n++)
                {
                    if(t[layer]+1e-10<x.MinimumOutletC)break;
                    var delta=Math.Min(maximumStepL,(allowed-delivered)/
                        Math.Max(1e-12,d.KwhPerLitreK*(t[layer]-x.ReturnC)));
                    delta=Math.Min(delta,d.VolumeL);
                    if(delta<=1e-12||t[layer]<=x.ReturnC)break;
                    var leaving=t[layer];
                    var old=(double[])t.Clone();
                    // Controlled direct withdrawal: by definition the output port is
                    // the uppermost layer and the return port enters the lowest layer.
                    Require(layer==t.Length-1,"DIRECT-PORT","Direct layer withdrawal must be from uppermost volume");
                    for(int k=0;k<t.Length;k++)
                    {
                        var inlet=k==0?x.ReturnC:old[k-1];
                        t[k]=old[k]+delta/d.LayerVolumesL[k]*(inlet-old[k]);
                    }
                    delivered+=d.KwhPerLitreK*delta*(leaving-x.ReturnC);
                }
            }
            else
            {
                // Method B homogeneous temperature change; service quality is an
                // explicit minimum, not a fabricated constant supply temperature.
                var byQuality=Math.Max(0,(t[0]-x.MinimumOutletC)*d.Capacity);
                delivered=Math.Min(allowed,byQuality);
                t[0]-=delivered/d.Capacity;
            }
            demandResults.Add(new(x.Service,x.RequiredKwh,delivered,x.RequiredKwh-delivered));
            RestoreStratification();
        }
        var final=StoredEnergy(d,new State(t));
        var totalAccepted=srcResults.Sum(x=>x.AcceptedKwh);
        var totalDelivered=demandResults.Sum(x=>x.DeliveredKwh);
        var residual=initial+totalAccepted-loss-totalDelivered-final;
        Require(Valid(residual)&&Math.Abs(residual)<=1e-8*Math.Max(1,Math.Abs(initial)+totalAccepted+Math.Abs(loss)),
            "FIRST-LAW","Storage exchange does not conserve energy");
        var auxiliary=srcResults.Sum(x=>x.PumpElectricKwh);
        return new(new State(t),srcResults.AsReadOnly(),demandResults.AsReadOnly(),loss,
            loss*r.RoomLossFraction,auxiliary,auxiliary*r.AuxiliaryRecoveredToMediumFraction,
            final-initial,residual,d.PhysicalStorageId,
            "EN15316-5:2017 §§6.4.3/6.4.4/6.4.5/6.4.6 — operational physical interpretation; source/backup/aux identity; not yet normative certified or H5056 posted");
    }
}
