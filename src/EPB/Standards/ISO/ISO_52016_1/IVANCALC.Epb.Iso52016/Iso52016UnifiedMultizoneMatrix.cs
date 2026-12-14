using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core;

namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// WP-05 R3: monolithic air + exterior envelope + unique shared-interzone-wall
/// implicit thermal matrix. An explicitly constrained research/qualification
/// execution route, NOT a drop-in replacement for the complete HVAC/lighting/
/// adaptive-envelope Calculate runtime. Disallows unsupported controllers.
/// The wall capacitance is included once per PhysicalWallId.
/// </summary>
public static class Iso52016UnifiedMultizoneMatrix
{
    public sealed record LightingGain(double ReplacedProfileWatts,double ConvectiveWatts,double RadiantWatts);
    public sealed record EnvelopeHour(IReadOnlyDictionary<string,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>> States,IReadOnlyDictionary<string,LightingGain>? Lighting);
    public interface IEnvelopeControl
    {
        EnvelopeHour Resolve(int hour,IReadOnlyDictionary<string,Iso52016HourlyControlObservation> provisional);
        void Accept(int hour,HourResult result);
    }
    public sealed record AirExchange(string ZoneA, string ZoneB, double HeatTransferWattsPerKelvin);
    public sealed record PhysicalFaceOwnership(string PhysicalWallId,string ZoneAFaceElementId,string ZoneBFaceElementId);

    public sealed record HourResult(
        IReadOnlyDictionary<string,double> AirTemperatureCelsius,
        IReadOnlyDictionary<string,double> MeanRadiantTemperatureCelsius,
        IReadOnlyDictionary<string,double> OperativeTemperatureCelsius,
        IReadOnlyDictionary<string,double> FreeFloatingOperativeTemperatureCelsius,
        IReadOnlyDictionary<string,double> DeliveredHvacWatts,
        IReadOnlyDictionary<string,double> SolarGainsWatts,
        IReadOnlyDictionary<string,double> InsideSurfaceTemperatureCelsius,
        IReadOnlyDictionary<string,IReadOnlyList<double>> SharedWallNodeTemperatures,
        double PhysicalStoredEnergyJoules,
        double ExternalAndGeneratedEnergyJoules,
        double HourEnergyBalanceResidualJoules)
    {
        /// <summary>Thermostat request before physical plant curtailment; signed W. Set only in the opt-in physical feedback path.</summary>
        public IReadOnlyDictionary<string,double>? RequestedPhysicalHvacWatts {get;init;}
        public IReadOnlyDictionary<string,double>? PhysicalPlantGainWatts {get;init;}
        public IReadOnlyDictionary<string,LightingGain>? PhysicalLightingGains {get;init;}
        public IReadOnlyDictionary<string,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>>? PhysicalEnvelopeStates {get;init;}
        /// <summary>Unmet operative heating setpoint due to rated/actual capacity limitation; K.</summary>
        public IReadOnlyDictionary<string,double> UnmetHeatingSetpointKelvin {get;init;} =
            new Dictionary<string,double>(StringComparer.Ordinal);
        /// <summary>Unmet operative cooling setpoint due to rated/actual capacity limitation; K.</summary>
        public IReadOnlyDictionary<string,double> UnmetCoolingSetpointKelvin {get;init;} =
            new Dictionary<string,double>(StringComparer.Ordinal);
    }

    private sealed class ThermalReceiptCodec : IAcceptedBinaryCodec<HourResult>
    {
        public void Write(BinaryWriter w,HourResult x)
        {
            AcceptedBinaryFields.Map(w,x.AirTemperatureCelsius);AcceptedBinaryFields.Map(w,x.MeanRadiantTemperatureCelsius);
            AcceptedBinaryFields.Map(w,x.OperativeTemperatureCelsius);AcceptedBinaryFields.Map(w,x.FreeFloatingOperativeTemperatureCelsius);
            AcceptedBinaryFields.Map(w,x.DeliveredHvacWatts);AcceptedBinaryFields.Map(w,x.SolarGainsWatts);AcceptedBinaryFields.Map(w,x.InsideSurfaceTemperatureCelsius);
            w.Write(x.SharedWallNodeTemperatures.Count);foreach(var a in x.SharedWallNodeTemperatures){w.Write(a.Key);w.Write(a.Value.Count);foreach(double t in a.Value)w.Write(t);}
            w.Write(x.PhysicalStoredEnergyJoules);w.Write(x.ExternalAndGeneratedEnergyJoules);w.Write(x.HourEnergyBalanceResidualJoules);
            AcceptedBinaryFields.OptionalMap(w,x.RequestedPhysicalHvacWatts);AcceptedBinaryFields.OptionalMap(w,x.PhysicalPlantGainWatts);
            AcceptedBinaryFields.JsonField(w,x.PhysicalLightingGains);AcceptedBinaryFields.JsonField(w,x.PhysicalEnvelopeStates);
            AcceptedBinaryFields.Map(w,x.UnmetHeatingSetpointKelvin);AcceptedBinaryFields.Map(w,x.UnmetCoolingSetpointKelvin);
        }
        public HourResult Read(BinaryReader r)
        {
            var a=AcceptedBinaryFields.Map(r);var b=AcceptedBinaryFields.Map(r);var c=AcceptedBinaryFields.Map(r);var d=AcceptedBinaryFields.Map(r);var e=AcceptedBinaryFields.Map(r);var f=AcceptedBinaryFields.Map(r);var g=AcceptedBinaryFields.Map(r);
            var walls=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);int n=AcceptedBinaryFields.Count(r);
            for(int i=0;i<n;i++){var key=r.ReadString();int m=AcceptedBinaryFields.Count(r);var t=new double[m];for(int j=0;j<m;j++)t[j]=r.ReadDouble();walls.Add(key,t);}
            return new(a,b,c,d,e,f,g,walls,r.ReadDouble(),r.ReadDouble(),r.ReadDouble()){
                RequestedPhysicalHvacWatts=AcceptedBinaryFields.OptionalMap(r),PhysicalPlantGainWatts=AcceptedBinaryFields.OptionalMap(r),
                PhysicalLightingGains=AcceptedBinaryFields.JsonField<IReadOnlyDictionary<string,LightingGain>>(r),
                PhysicalEnvelopeStates=AcceptedBinaryFields.JsonField<IReadOnlyDictionary<string,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>>>(r),
                UnmetHeatingSetpointKelvin=AcceptedBinaryFields.Map(r),UnmetCoolingSetpointKelvin=AcceptedBinaryFields.Map(r)};
        }
    }

    public sealed record Result(
        IReadOnlyList<HourResult> Hours,
        double PhysicalWallHeatCapacityJoulesPerKelvin,
        double InitialStoredEnergyJoules,
        double MaxAbsoluteHourlyResidualJoules)
    {
        public IReadOnlyList<int> CoupledIterationsByHour {get;init;} = Array.Empty<int>();
    }

    // Immutable run-local key layout. The hourly values retain no private hash table.
    // Enumeration order is the original dictionary insertion order (export contract).
    private sealed class ReceiptLayout
    {
        private readonly string[] keys;
        private readonly IReadOnlyList<string> publicKeys;
        private readonly Dictionary<string,int> index;
        internal ReceiptLayout(IEnumerable<string> source)
        {
            keys=source.ToArray();publicKeys=Array.AsReadOnly(keys);
            index=keys.Select((key,i)=>(key,i)).ToDictionary(x=>x.key,x=>x.i,StringComparer.Ordinal);
        }
        internal IReadOnlyDictionary<string,T> Pack<T>(IReadOnlyDictionary<string,T> source)
        {
            if(source.Count!=keys.Length || !source.Keys.SequenceEqual(keys,StringComparer.Ordinal))
                throw new InvalidOperationException("E4E2-HOLD: accepted receipt layout mismatch");
            var values=new T[keys.Length];for(int i=0;i<keys.Length;i++)values[i]=source[keys[i]];
            return new Packed<T>(this,values);
        }
        private sealed class Packed<T>(ReceiptLayout layout,T[] values):IReadOnlyDictionary<string,T>
        {
            public int Count=>values.Length;
            public IEnumerable<string> Keys=>layout.publicKeys;
            // Do not expose the underlying array through the public interface.
            public IEnumerable<T> Values {get {foreach(var v in values)yield return v;}}
            public T this[string key]=>values[layout.index[key]];
            public bool ContainsKey(string key)=>layout.index.ContainsKey(key);
            public bool TryGetValue(string key,out T value)
            {if(layout.index.TryGetValue(key,out int i)){value=values[i];return true;}value=default!;return false;}
            public IEnumerator<KeyValuePair<string,T>> GetEnumerator()
            {for(int i=0;i<values.Length;i++)yield return new(layout.keys[i],values[i]);}
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
        }
    }

    private sealed record Element(int OwnerZone, Iso52016ElementInput Input, int Offset,
        double[] Capacitances, double[] Conductances, double ExternalConductance,
        double ExternalRadiativeConductance, double SolarTransmittance, double SolarAbsorptance);
    private sealed record Wall(Iso52016SharedInterzoneNetwork.Wall Input, int Offset,
        double[] Capacitances,double[] Conductances);
    private sealed record Surface(int StateNode, double Area, double Hci,double Hri, string Id);

    /// <summary>
    /// Inputs use already materialized ISO 52016 hourly contracts: exterior/ground
    /// elements, irradiance, thermal bridge, ventilation supply and setpoints.
    /// Shared wall faces are identified by PairId; they MUST NOT be included as
    /// independent thermal elements. The legacy OpaqueInterzone elements in
    /// input.Elements are recognized for identity checking and omitted from the
    /// matrix, not counted twice. Dynamic transparent controls require separate
    /// preview/commit integration and are rejected rather than skipped.
    /// </summary>
    // Preserve the original binary entrypoint for existing callers compiled against E3B.
    public static Result Calculate(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange,
        int maximumMatrixNodes,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership,
        IIso52016MultizoneHourSource? physicalHourlySource,
        IIso52016PhysicalPlantFeedback? plantFeedback,
        IIso52016OperativeControl? operativeControl,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting,IEnvelopeControl? envelope,CancellationToken cancellationToken)
        =>Calculate(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope:null);

    public static Result Calculate(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange=null,
        int maximumMatrixNodes=192,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership=null,
        IIso52016MultizoneHourSource? physicalHourlySource=null,
        IIso52016PhysicalPlantFeedback? plantFeedback=null,
        IIso52016OperativeControl? operativeControl=null,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting=null,IEnvelopeControl? envelope=null,CancellationToken cancellationToken=default,Func<string,IDisposable?>? phaseScope=null)
        =>CalculateCore(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope,false,false);

    /// <summary>Guarded E4C candidate. Preserve dense arithmetic through 192 nodes; larger
    /// networks use sparse pivoted elimination. forceSparse is for matched qualification.
    /// maximumMatrixNodes is an explicit resource ceiling, not an accuracy tolerance.</summary>
    public static Result CalculateScalable(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange=null,
        int maximumMatrixNodes=4096,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership=null,
        IIso52016MultizoneHourSource? physicalHourlySource=null,
        IIso52016PhysicalPlantFeedback? plantFeedback=null,
        IIso52016OperativeControl? operativeControl=null,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting=null,IEnvelopeControl? envelope=null,
        CancellationToken cancellationToken=default,Func<string,IDisposable?>? phaseScope=null,bool forceSparse=false)
        =>CalculateCore(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope,true,forceSparse);

    /// <summary>Experimental E4C2 path; not selected by native Calculate. Full-state Schur elimination with constrained minimum-degree ordering.</summary>
    public static Result CalculateCondensed(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange=null,
        int maximumMatrixNodes=4096,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership=null,
        IIso52016MultizoneHourSource? physicalHourlySource=null,
        IIso52016PhysicalPlantFeedback? plantFeedback=null,
        IIso52016OperativeControl? operativeControl=null,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting=null,IEnvelopeControl? envelope=null,
        CancellationToken cancellationToken=default,Func<string,IDisposable?>? phaseScope=null)
        =>CalculateCore(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope,true,true,true);

    public enum SolverStrategy { Auto,Dense,NaturalSparse,Condensed }

    /// <summary>Guarded E4C3 strategy; fixed run-local policy. All modes use the same
    /// compensated incremental first-law calculation and exact symbolic support reuse.</summary>
    public static Result CalculateAdaptive(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange=null,
        int maximumMatrixNodes=4096,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership=null,
        IIso52016MultizoneHourSource? physicalHourlySource=null,
        IIso52016PhysicalPlantFeedback? plantFeedback=null,
        IIso52016OperativeControl? operativeControl=null,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting=null,IEnvelopeControl? envelope=null,
        CancellationToken cancellationToken=default,Func<string,IDisposable?>? phaseScope=null,SolverStrategy strategy=SolverStrategy.Auto)
        =>CalculateCore(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope,true,false,false,true,strategy);

    public static Result CalculateAdaptiveWithEvidence(
        AcceptedEvidenceArchive archive,
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange=null,
        int maximumMatrixNodes=4096,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership=null,
        IIso52016MultizoneHourSource? physicalHourlySource=null,
        IIso52016PhysicalPlantFeedback? plantFeedback=null,
        IIso52016OperativeControl? operativeControl=null,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting=null,IEnvelopeControl? envelope=null,
        CancellationToken cancellationToken=default,Func<string,IDisposable?>? phaseScope=null,SolverStrategy strategy=SolverStrategy.Auto)
        =>CalculateCore(zoneInputs,sharedWalls,symmetricAirExchange,maximumMatrixNodes,faceOwnership,physicalHourlySource,plantFeedback,operativeControl,lighting,envelope,cancellationToken,phaseScope,true,false,false,true,strategy,archive);

    // Explicit no-shared-wall physical plant route; existing callers retain their admission.
    public static Result CalculateIndependentPlant(IReadOnlyList<Iso52016HourlySolverInput> zoneInputs, IIso52016MultizoneHourSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return CalculateCore(zoneInputs,Array.Empty<Iso52016SharedInterzoneNetwork.Wall>(),null,4096,null,source,null,null,null,null,default,null,true,false,false,true,allowIndependent:true);
    }

    private static Result CalculateCore(
        IReadOnlyList<Iso52016HourlySolverInput> zoneInputs,
        IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> sharedWalls,
        IReadOnlyList<AirExchange>? symmetricAirExchange,int maximumMatrixNodes,
        IReadOnlyList<PhysicalFaceOwnership>? faceOwnership,IIso52016MultizoneHourSource? physicalHourlySource,
        IIso52016PhysicalPlantFeedback? plantFeedback,IIso52016OperativeControl? operativeControl,
        IReadOnlyList<IReadOnlyDictionary<string,LightingGain>>? lighting,IEnvelopeControl? envelope,
        CancellationToken cancellationToken,Func<string,IDisposable?>? phaseScope,bool scalable,bool forceSparse,bool condensed=false,bool adaptive=false,SolverStrategy strategy=SolverStrategy.Auto,AcceptedEvidenceArchive? archive=null,bool allowIndependent=false)
    {
        ArgumentNullException.ThrowIfNull(zoneInputs);
        ArgumentNullException.ThrowIfNull(sharedWalls);
        if(zoneInputs.Count==0 || (!allowIndependent && (zoneInputs.Count<2 || sharedWalls.Count==0)))
            throw new InvalidOperationException("WP05-R3-HOLD: require at least two coupled zones and a physical interzone wall");
        if(maximumMatrixNodes<2)throw new ArgumentOutOfRangeException(nameof(maximumMatrixNodes));
        var zones=zoneInputs.ToArray();
        var ids=zones.Select(z=>z.Zone.ZoneId).ToArray();
        var byId=ids.Select((id,i)=>(id,i)).ToDictionary(p=>p.id,p=>p.i,StringComparer.Ordinal);
        if(byId.Count!=zones.Length)throw new InvalidOperationException("WP05-R3-DUPLICATE-ZONE-ID");
        foreach(var z in zones)
        {
            z.Validate();
            if(z.InteractiveInternalGainsController is not null || z.InteractiveTransparentStateController is not null ||
               z.InteractiveDetailedTransparentStateController is not null || z.DynamicDetailedTransparentStatesByElementId is not null)
                throw new NotSupportedException("WP05-R3-HOLD: stateful or detailed controllers have no unified-matrix preview/commit protocol");
            if(z.InitialStateSnapshot is not null)
                throw new NotSupportedException("WP05-R3-HOLD: imported legacy zone node snapshots cannot be projected onto unique shared-wall states");
        }
        var nHours=zones[0].Boundary.Count;
        if(envelope is not null && lighting is not null)throw new InvalidOperationException("D2C-HOLD: competing lighting owners");
        if(lighting is not null)
        {
            if(lighting.Count!=nHours)throw new InvalidOperationException("D2B-HOLD: lighting chronology");
            for(int h=0;h<nHours;h++)foreach(var (id,gain) in lighting[h])
                if(!byId.TryGetValue(id,out var z)||!double.IsFinite(gain.ReplacedProfileWatts)||gain.ReplacedProfileWatts<0||gain.ReplacedProfileWatts>zones[z].Boundary.InternalHeatGainsWatts[h]||!double.IsFinite(gain.ConvectiveWatts)||gain.ConvectiveWatts<0||!double.IsFinite(gain.RadiantWatts)||gain.RadiantWatts<0)
                    throw new InvalidOperationException("D2B-HOLD: invalid lighting replacement or gain");
        }
        if(zones.Any(z=>z.Boundary.Count!=nHours || z.InitializationHours!=zones[0].InitializationHours ||
                       z.AnnualHours!=zones[0].AnnualHours))
            throw new InvalidOperationException("WP05-R3-TIME-AXIS-MISMATCH");
        if(sharedWalls.Select(w=>w.PhysicalWallId).Distinct(StringComparer.Ordinal).Count()!=sharedWalls.Count)
            throw new InvalidOperationException("WP05-R3-DUPLICATE-PAIR-ID");
        var faces=new List<Surface>[zones.Length];
        for(var z=0;z<zones.Length;z++)faces[z]=new();
        var excluded=new HashSet<string>(StringComparer.Ordinal);
        var explicitFaces=(faceOwnership??Array.Empty<PhysicalFaceOwnership>()).ToDictionary(f=>f.PhysicalWallId,StringComparer.Ordinal);
        if(explicitFaces.Count!=(faceOwnership?.Count??0))throw new InvalidOperationException("WP05-R3-DUPLICATE-PHYSICAL-FACE-OWNERSHIP");
        if(explicitFaces.Keys.Except(sharedWalls.Select(w=>w.PhysicalWallId),StringComparer.Ordinal).Any())
            throw new InvalidOperationException("WP05-R3-FACE-OWNERSHIP-UNKNOWN-PAIR");
        var next=zones.Length;
        var elements=new List<Element>();
        for(var z=0;z<zones.Length;z++)
        {
            foreach(var e in zones[z].Elements)
            {
                if(e.Kind==Iso52016ElementKind.OpaqueInterzone)
                {
                    excluded.Add(ids[z]+"/"+e.ElementId);
                    continue;
                }
                var (caps,conductances,ext,extRad,tau,absorptance)=Prepare(e);
                var element=new Element(z,e,next,caps,conductances,ext,extRad,tau,absorptance);
                next+=caps.Length;
                elements.Add(element);
                faces[z].Add(new(next-1,e.AreaSquareMetres,e.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
                    e.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,ids[z]+"/"+e.ElementId));
            }
        }
        var walls=new List<Wall>();
        var owned=new HashSet<string>(StringComparer.Ordinal);
        var mass=0d;
        foreach(var w in sharedWalls)
        {
            if(!byId.TryGetValue(w.ZoneA,out var a) || !byId.TryGetValue(w.ZoneB,out var b) || a==b)
                throw new InvalidOperationException("WP05-R3-INVALID-PAIR-ZONES: "+w.PhysicalWallId);
            if(!(w.AreaSquareMetres>0) || !double.IsFinite(w.AreaSquareMetres))
                throw new InvalidOperationException("WP05-R3-INVALID-WALL-AREA: "+w.PhysicalWallId);
            double[] cap,conductance;
            if(w.LayeredDiscretization is { } layered)
            {
                layered.Validate(w.ArealHeatCapacityJoulesPerSquareMetreKelvin,w.ComponentThermalResistanceSquareMetreKelvinPerWatt);
                cap=layered.NodeArealCapacitiesJoulesPerSquareMetreKelvin.ToArray();
                conductance=layered.InterNodeConductancesWattsPerSquareMetreKelvin.ToArray();
            }
            else
            {
                cap=Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(
                    w.ArealHeatCapacityJoulesPerSquareMetreKelvin,w.MassDistribution).ToArray();
                conductance=Iso52016HourlyNodeProperties.OpaqueNodeConductancesEq43(
                    w.ComponentThermalResistanceSquareMetreKelvinPerWatt).ToArray();
            }
            var wa=new Wall(w,next,cap,conductance);walls.Add(wa);
            faces[a].Add(new(next,w.AreaSquareMetres,w.ConvectiveCoefficientA,w.RadiativeCoefficientA,w.PhysicalWallId+"/A"));
            faces[b].Add(new(next+cap.Length-1,w.AreaSquareMetres,w.ConvectiveCoefficientB,w.RadiativeCoefficientB,w.PhysicalWallId+"/B"));
            next+=cap.Length;mass+=w.AreaSquareMetres*cap.Sum();
            // A single physical pair may own exactly one source face on each side.
            var pairA=zones[a].Elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone).ToArray();
            var pairB=zones[b].Elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone).ToArray();
            if(pairA.Length==0 || pairB.Length==0)
                throw new InvalidOperationException("WP05-R3-MISSING-MIRRORED-INTERZONE-FACE: "+w.PhysicalWallId);
            var ma=pairA.Where(e=>Math.Abs(e.AreaSquareMetres-w.AreaSquareMetres)<1e-7).ToArray();
            var mb=pairB.Where(e=>Math.Abs(e.AreaSquareMetres-w.AreaSquareMetres)<1e-7).ToArray();
            if(explicitFaces.TryGetValue(w.PhysicalWallId,out var declared))
            {
                ma=ma.Where(e=>e.ElementId==declared.ZoneAFaceElementId).ToArray();
                mb=mb.Where(e=>e.ElementId==declared.ZoneBFaceElementId).ToArray();
            }
            if(ma.Length!=1 || mb.Length!=1)
                throw new InvalidOperationException("WP05-R3-AMBIGUOUS-PHYSICAL-FACE: "+w.PhysicalWallId);
            if(!owned.Add(ids[a]+"/"+ma[0].ElementId) || !owned.Add(ids[b]+"/"+mb[0].ElementId))
                throw new InvalidOperationException("WP05-R3-DUPLICATE-PHYSICAL-FACE: "+w.PhysicalWallId);
        }
        if(!excluded.SetEquals(owned))
            throw new InvalidOperationException("WP05-R3-UNOWNED-INTERZONE-SURFACE: all IZ faces must map to one physical PairId");
        // Layouts are private to this calculation. Do not alter legacy entry points.
        var zoneReceiptLayout=adaptive?new ReceiptLayout(ids):null;
        var surfaceReceiptLayout=adaptive?new ReceiptLayout(faces.SelectMany(f=>f.Select(x=>x.Id))):null;
        var wallReceiptLayout=adaptive?new ReceiptLayout(walls.Select(w=>w.Input.PhysicalWallId)):null;
        if(faces.Any(f=>f.Count==0))throw new InvalidOperationException("WP05-R3-ZONE-HAS-NO-SURFACES");
        if(next>maximumMatrixNodes)throw new NotSupportedException($"WP05-R3-HOLD: matrix {next} nodes exceeds {(scalable?"candidate scalable resource limit":"qualified dense limit")} {maximumMatrixNodes}");
        if(adaptive && !Enum.IsDefined(strategy))throw new ArgumentOutOfRangeException(nameof(strategy));
        // Conservative measured heuristic: dense below its qualified limit; natural
        // sparse on trees/pairs; constrained ordering for sufficiently cyclic wall graphs.
        // Count unique physical zone pairs (parallel walls do not create graph cycles).
        if(adaptive && strategy==SolverStrategy.Auto)
        {
            if(next<=192)strategy=SolverStrategy.Dense;
            else
            {
                var parent=Enumerable.Range(0,zones.Length).ToArray();
                int Root(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
                var pairs=new HashSet<(int,int)>();int cycles=0;
                foreach(var w in sharedWalls)
                {
                    int i=byId[w.ZoneA],j=byId[w.ZoneB];if(i>j)(i,j)=(j,i);
                    if(!pairs.Add((i,j)))continue;
                    int x=Root(i),y=Root(j);if(x==y)cycles++;else parent[x]=y;
                }
                strategy=cycles>=Math.Max(1,zones.Length/8)?SolverStrategy.Condensed:SolverStrategy.NaturalSparse;
            }
        }
        if(adaptive && strategy==SolverStrategy.Dense && next>192)throw new NotSupportedException("E4C3-HOLD: dense limit 192 nodes");
        if(adaptive)condensed=strategy==SolverStrategy.Condensed;
        bool sparse=adaptive?strategy!=SolverStrategy.Dense:scalable&&(forceSparse||next>192);
        if(adaptive){using var scope=phaseScope?.Invoke("matrix_strategy_"+strategy); }
        if(sparse&&(next>4096||zones.Length>512))throw new NotSupportedException("E4C-HOLD: sparse candidate resource limit (4096 nodes / 512 zones)");
        var airflow=symmetricAirExchange??Array.Empty<AirExchange>();
        foreach(var f in airflow)
            if(!byId.ContainsKey(f.ZoneA) || !byId.ContainsKey(f.ZoneB) || f.ZoneA==f.ZoneB ||
               f.HeatTransferWattsPerKelvin<0 || !double.IsFinite(f.HeatTransferWattsPerKelvin))
                throw new ArgumentException("WP05-R3-AIR-EXCHANGE-INVALID");
        var prev=new double[next];
        for(var i=0;i<zones.Length;i++)prev[i]=zones[i].InitialStateTemperatureCelsius;
        foreach(var e in elements)for(var j=0;j<e.Capacitances.Length;j++)prev[e.Offset+j]=zones[e.OwnerZone].InitialStateTemperatureCelsius;
        foreach(var w in walls)for(var j=0;j<w.Capacitances.Length;j++)
        {
            if(Math.Abs(zones[byId[w.Input.ZoneA]].InitialStateTemperatureCelsius-zones[byId[w.Input.ZoneB]].InitialStateTemperatureCelsius)>1e-9)
                throw new InvalidOperationException("WP05-R3-HOLD: different initial zone temperatures require explicit source-backed common-wall initial state");
            prev[w.Offset+j]=zones[byId[w.Input.ZoneA]].InitialStateTemperatureCelsius;
        }
        double Stored(double[] x)
        {
            var sum=0d;
            for(var i=0;i<zones.Length;i++)sum+=zones[i].Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin*x[i];
            foreach(var e in elements)for(var j=0;j<e.Capacitances.Length;j++)sum+=e.Input.AreaSquareMetres*e.Capacitances[j]*x[e.Offset+j];
            foreach(var w in walls)for(var j=0;j<w.Capacitances.Length;j++)sum+=w.Input.AreaSquareMetres*w.Capacitances[j]*x[w.Offset+j];
            return sum;
        }
        var firstEnergy=Stored(prev);var lastEnergy=firstEnergy;var results=new AcceptedReceiptBuffer<HourResult>(archive,nHours,new ThermalReceiptCodec());double maxResidual=0;
        var coupledCounts=new List<int>(nHours);
        if(plantFeedback is not null && physicalHourlySource is not null &&
           (physicalHourlySource is not IIso52016CausalVentilationWithPlant || physicalHourlySource is IIso52016IterativeMultizoneHourSource))
            throw new InvalidOperationException("R7H6A-HOLD: competing or mutable physical source");
        plantFeedback?.Settings.Validate();
        var localSurface=physicalHourlySource as IIso52016LocalSurfaceFeedback;
        if(localSurface?.HasPredictiveSurfacePhysics==true)
        {
            if(plantFeedback is null)throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: predictive surface feedback requires coupled plant transaction");
            localSurface.ValidateSurfaceGeometry(ids.Select((id,z)=>(id,z)).ToDictionary(x=>x.id,x=>(IReadOnlyDictionary<string,double>)faces[x.z].ToDictionary(f=>f.Id,f=>f.Area,StringComparer.Ordinal),StringComparer.Ordinal));
        }
        var coupled=physicalHourlySource as IIso52016IterativeMultizoneHourSource;
        coupled?.CoupledSettings.Validate();
        // Private run-local workspaces. Nothing referenced by an accepted receipt
        // is reset here. The factor owns its coefficient copy; only the exact
        // previous matrix is eligible for reuse, including across hour boundaries.
        bool[]? interior=null;
        if(condensed)
        {
            interior=Enumerable.Repeat(true,next).ToArray();
            for(int z=0;z<zones.Length;z++){interior[z]=false;foreach(var face in faces[z])interior[face.StateNode]=false;}
        }
        var matrixWorkspace=new E4CThermalMatrix(next,sparse);E4CThermalMatrix? previousMatrix=null;
        var rhsWorkspace=new double[next];var solar=new double[zones.Length];
        var surfaceArea=faces.Select(f=>f.Sum(s=>s.Area)).ToArray();
        var source=new double[next];var loads=new double[zones.Length];
        // One parallel level only, on independent read-only factored RHS solves.
        // Runtime CPU allocation is respected; tiny and legacy runs stay serial.
        int activeControlZones=zones.Count(z=>z.Zone.MaximumHeatingPowerWatts>0||z.Zone.MaximumCoolingPowerWatts>0);
        // Decide only when rebuilding sensitivities, using the actual factored
        // component size rather than treating disconnected zones as one block.
        bool responseEligible=adaptive&&zones.Length>=16&&activeControlZones>=4;
        Func<double[],double[]>? cachedFactor=null;
        double[][,]? cachedResponses=null;
        int[][]? responseZones=null;int[]? responseIndex=null;
        for(var h=0;h<nHours;h++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // All zones are previewed together from the SAME previously accepted
            // thermal state. No source can observe a partially executed current hour.
            var previousAir=ids.Select((id,i)=>(id,Value:prev[i])).ToDictionary(x=>x.id,x=>x.Value,StringComparer.Ordinal);
            Iso52016RuntimeObservation.Emit(h,0,"hour.begin","iso52016",quantity:"zones",value:ids.Length);
            var authoredBands=ids.Select((id,z)=>(id,band:new Iso52016OperativeBand(zones[z].Boundary.HeatingSetpointCelsius[h],zones[z].Boundary.CoolingSetpointCelsius[h]))).ToDictionary(x=>x.id,x=>x.band,StringComparer.Ordinal);
            var bands=operativeControl?.Resolve(h,authoredBands)??authoredBands;
            if(bands.Count!=ids.Length||ids.Any(id=>!bands.TryGetValue(id,out var band)||!double.IsFinite(band.HeatingCelsius)||!double.IsFinite(band.CoolingCelsius)||band.HeatingCelsius>band.CoolingCelsius))
                throw new InvalidOperationException("R7H6D2A-HOLD: invalid operative thermostat bands");
            var heatSet=ids.Select(id=>bands[id].HeatingCelsius).ToArray();var coolSet=ids.Select(id=>bands[id].CoolingCelsius).ToArray();
            var physicalHour=physicalHourlySource?.Preview(h,previousAir);
            Iso52016RuntimeObservation.Emit(h,0,"source.preview","iso52016",
                quantity:"zoneCount",value:physicalHour?.ByZone.Count??0,
                evidence:physicalHourlySource?.GetType().Name??"NO_PHYSICAL_SOURCE");
            physicalHour?.Validate(h,ids);
            var dt=zones[0].Boundary.DurationSeconds[h];
            if(!double.IsFinite(dt)||dt<=0 || zones.Any(z=>z.Boundary.DurationSeconds[h]!=dt))
                throw new InvalidOperationException("WP05-R3-HOUR-DURATION-MISMATCH");
            var settings=plantFeedback?.Settings??coupled?.CoupledSettings;
            if(plantFeedback is not null && Math.Abs(dt-3600)>1e-9)
                throw new InvalidOperationException("R7H6A-HOLD: one-hour thermal calendar required");
            var guessConv=new double[zones.Length];var guessRad=new double[zones.Length];
            double[]? lastRequest=null,lastDelivery=null;
            Iso52016PlantTrial? acceptedPlant=null;
            var guessAir=previousAir.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            var guessMrt=ids.Select((id,z)=>(id,Value:faces[z].Sum(s=>s.Area*prev[s.StateNode])/faces[z].Sum(s=>s.Area)))
                .ToDictionary(x=>x.id,x=>x.Value,StringComparer.Ordinal);
            IReadOnlyDictionary<string,double>? previousTrialAir=null;
            HourResult? acceptedHour=null;
            double[]? acceptedState=null;
            var acceptedEnergy=0d;
            var acceptedIteration=0;
            EnvelopeHour? envelopeHour=null;
            IReadOnlyDictionary<string,LightingGain>? hourLighting=lighting?[h];
            for(var trial=envelope is null?1:0;trial<=(settings?.MaximumIterations??1);trial++)
            {
            cancellationToken.ThrowIfCancellationRequested();
            Iso52016RuntimeObservation.Emit(h,trial,"candidate.begin","iso52016");
            var a=matrixWorkspace;var b=rhsWorkspace;
            a.Clear();Array.Clear(b);Array.Clear(solar);
            using(phaseScope?.Invoke("matrix_assembly"))
            {
            foreach(var e in elements)
            {
                var boundary=zones[e.OwnerZone].Boundary;
                var irradiation=e.Input.Kind==Iso52016ElementKind.StrictGround ? 0 : boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.Input.SolarOrientationId][h];
                if(!double.IsFinite(irradiation)||irradiation<0)throw new InvalidOperationException($"WP05-R3-NEGATIVE-OR-NONFINITE-IRRADIANCE: hour={h},zone={ids[e.OwnerZone]},element={e.Input.ElementId},orientation={e.Input.SolarOrientationId},value={irradiation:R}");
                var nativeOptics=physicalHour?.ByZone[ids[e.OwnerZone]].SolarTransmittanceByElementId;
                Iso52016HourlyTransparentState? active=null;
                if(envelopeHour?.States.TryGetValue(ids[e.OwnerZone],out var stateRows)==true)stateRows.TryGetValue(e.Input.ElementId,out active);
                if(active is not null && nativeOptics?.ContainsKey(e.Input.ElementId)==true)throw new InvalidOperationException("D2C-HOLD: competing physical optical owner");
                var tau=active?.TotalSolarEnergyTransmittance??(nativeOptics is not null && nativeOptics.TryGetValue(e.Input.ElementId,out var activeGTot)
                    ?activeGTot:DynamicSolarTransmittance(zones[e.OwnerZone],e,h));
                var conductances=active is null?e.Conductances:Prepare(e.Input with {ThermalTransmittanceWattsPerSquareMetreKelvin=active.ThermalTransmittanceWattsPerSquareMetreKelvin}).H;
                solar[e.OwnerZone]+=tau*e.Input.AreaSquareMetres*irradiation;
                for(var j=0;j<e.Capacitances.Length;j++)
                {
                    var row=e.Offset+j;var c=e.Input.AreaSquareMetres*e.Capacitances[j]/dt;
                    a[row,row]+=c;b[row]+=c*prev[row];
                }
                for(var j=0;j<conductances.Length;j++)Link(a,e.Offset+j,e.Offset+j+1,e.Input.AreaSquareMetres*conductances[j]);
                var externalTemp=e.Input.Kind==Iso52016ElementKind.StrictGround
                    ?e.Input.VirtualGroundTemperaturesCelsiusByMonth![boundary.MonthIndexOneBased![h]-1]
                    :boundary.OutdoorAirTemperatureCelsius[h];
                a[e.Offset,e.Offset]+=e.Input.AreaSquareMetres*e.ExternalConductance;
                b[e.Offset]+=e.Input.AreaSquareMetres*e.ExternalConductance*externalTemp;
                if(e.Input.Kind!=Iso52016ElementKind.StrictGround)
                {
                    b[e.Offset]-=e.Input.AreaSquareMetres*e.Input.SkyViewFactor*e.ExternalRadiativeConductance*zones[e.OwnerZone].Zone.ExternalSkyTemperatureDifferenceKelvin;
                    b[e.Offset]+=e.Input.AreaSquareMetres*e.SolarAbsorptance*irradiation;
                }
            }
            foreach(var w in walls)
            {
                for(var j=0;j<w.Capacitances.Length;j++)
                {
                    var row=w.Offset+j;var c=w.Input.AreaSquareMetres*w.Capacitances[j]/dt;
                    a[row,row]+=c;b[row]+=c*prev[row];
                }
                for(var j=0;j<w.Conductances.Length;j++)Link(a,w.Offset+j,w.Offset+j+1,w.Input.AreaSquareMetres*w.Conductances[j]);
            }
            for(var z=0;z<zones.Length;z++)
            {
                var zi=zones[z].Zone;var v=zones[z].Boundary;
                var c=zi.InternalEnvironmentHeatCapacityJoulesPerKelvin/dt;
                var lg=hourLighting?.GetValueOrDefault(ids[z]);
                var gain=v.InternalHeatGainsWatts[h]-(lg?.ReplacedProfileWatts??0);
                var physical=physicalHour?.ByZone[ids[z]];
                var conv=v.AdditionalSystemConvectiveHeatWatts?[h]??0d;
                var rad=v.AdditionalSystemRadiantHeatWatts?[h]??0d;
                if(physical is not null){conv+=physical.AdditionalConvectiveHeatWatts;rad+=physical.AdditionalRadiantHeatWatts;}
                conv+=guessConv[z]+(lg?.ConvectiveWatts??0);rad+=guessRad[z]+(lg?.RadiantWatts??0);
                var bridge=zi.ThermalBridgeHeatTransferCoefficientWattsPerKelvin;
                var vent=physical?.VentilationHWattsPerKelvin??v.VentilationHeatTransferCoefficientWattsPerKelvin[h];
                var supply=physical?.EquivalentSupplyAirTemperatureCelsius??v.SupplyAirTemperatureCelsius[h];
                if(!double.IsFinite(gain)||!double.IsFinite(conv)||!double.IsFinite(rad)||!double.IsFinite(vent)||vent<0 ||
                   !double.IsFinite(v.OutdoorAirTemperatureCelsius[h]) || !double.IsFinite(supply))
                    throw new InvalidOperationException("WP05-R3-INVALID-HOURLY-BOUNDARY");
                a[z,z]+=c+bridge+vent;
                b[z]+=c*prev[z]+bridge*v.OutdoorAirTemperatureCelsius[h]+vent*supply+
                    zi.InternalGainsConvectiveFraction*gain+zi.SolarGainsConvectiveFraction*solar[z]+conv;
                var radiant=(1-zi.InternalGainsConvectiveFraction)*gain+(1-zi.SolarGainsConvectiveFraction)*solar[z]+rad;
                foreach(var s in faces[z])
                {
                    Link(a,z,s.StateNode,s.Area*s.Hci);
                    b[s.StateNode]+=s.Area/surfaceArea[z]*radiant;
                }
                if(physical?.LocalSurfaceHeatWatts is { } local)
                    foreach(var (id,watts) in local)
                    {
                        var face=faces[z].SingleOrDefault(f=>f.Id==id)??throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: unknown thermal surface "+id);
                        b[face.StateNode]+=watts;
                    }
                // Symmetric long-wave thermal exchange; pairwise fluxes cancel exactly in global energy.
                for(var i=0;i<faces[z].Count;i++)for(var j=i+1;j<faces[z].Count;j++)
                {
                    var si=faces[z][i];var sj=faces[z][j];
                    Link(a,si.StateNode,sj.StateNode,si.Area*sj.Area/surfaceArea[z]*(si.Hri+sj.Hri)/2);
                }
            }
            foreach(var flow in airflow)Link(a,byId[flow.ZoneA],byId[flow.ZoneB],flow.HeatTransferWattsPerKelvin);
            }
            // Simultaneous zone setpoint regulation, including cross-zone thermal sensitivity.
            // Direction and limits are always source-backed by the materialized zone contracts.
            // Reassemble all physical coefficients on every trial. Reuse factors
            // only after a complete raw-bit equality check, not a state label,
            // approximate comparison, or hash. A changed envelope/airflow/dt
            // necessarily triggers a new factorization when coefficients change.
            bool same;
            using(phaseScope?.Invoke("matrix_exact_reuse_check"))same=previousMatrix is not null&&a.ExactEquals(previousMatrix);
            if(!same)
            {
                using(phaseScope?.Invoke(sparse?"matrix_sparse_factorization":"matrix_factorization"))
                {
                    try {cachedFactor=a.Factor(cancellationToken,interior,adaptive,phaseScope);}
                    catch(NotSupportedException ex) when(adaptive && condensed &&
                        (ex.Message=="E4C2-HOLD: unsafe construction pivot"||ex.Message=="E4C2-HOLD: symbolic fill limit"))
                    {
                        // Retry only before any RHS or source commit. Do not swallow numeric,
                        // cancellation or resource failures on the natural sparse path.
                        using var fallback=phaseScope?.Invoke("matrix_strategy_fallback_natural");
                        condensed=false;interior=null;responseZones=null;responseIndex=null;
                        cachedFactor=a.Factor(cancellationToken,null,true,phaseScope);
                    }
                }
                previousMatrix??=new E4CThermalMatrix(next,sparse);previousMatrix.CopyFrom(a);cachedResponses=null;
                if(condensed)
                {
                    responseZones=new int[zones.Length][];responseIndex=new int[zones.Length];
                    var blocks=a.ConnectedBlocks();
                    var blockId=new int[next];
                    for(int bi=0;bi<blocks.Length;bi++)foreach(int node in blocks[bi])blockId[node]=bi;
                    // Operative control and radiant emission may span several blocks
                    // if an authored film coefficient is zero. Use full responses then.
                    if(Enumerable.Range(0,zones.Length).Any(z=>faces[z].Any(f=>blockId[f.StateNode]!=blockId[z])))
                    {responseZones=null;responseIndex=null;}
                    else foreach(var block in blocks)
                    {
                        var members=block.Where(i=>i<zones.Length).ToArray();
                        for(int i=0;i<members.Length;i++){responseZones[members[i]]=members;responseIndex[members[i]]=i;}
                    }
                }
            }
            var factor=cachedFactor!;
            double[] free;
            using(phaseScope?.Invoke("matrix_rhs_solve"))free=factor(b);
            var freeOp=Enumerable.Range(0,zones.Length).Select(z=>Operative(free,z,faces[z],surfaceArea[z])).ToArray();
            if(trial==0)
            {
                var observations=ids.Select((id,z)=>(id,obs:new Iso52016HourlyControlObservation(h,zones[z].Boundary.OutdoorAirTemperatureCelsius[h],freeOp[z],free[z],faces[z].Sum(s=>s.Area*free[s.StateNode])/surfaceArea[z],solar[z]))).ToDictionary(x=>x.id,x=>x.obs,StringComparer.Ordinal);
                envelopeHour=envelope!.Resolve(h,observations);
                foreach(var (id,rows) in envelopeHour.States)
                {
                    if(!byId.TryGetValue(id,out var z))throw new InvalidOperationException("D2C-HOLD: unknown envelope zone");
                    foreach(var (elementId,opticalState) in rows)
                    {
                        var e=zones[z].Elements.SingleOrDefault(e=>e.ElementId==elementId);
                        if(e is null||e.Kind!=Iso52016ElementKind.TransparentExterior||zones[z].DynamicTransparentStatesByElementId?.ContainsKey(elementId)==true||physicalHour?.ByZone[id].SolarTransmittanceByElementId?.ContainsKey(elementId)==true)throw new InvalidOperationException("D2C-HOLD: invalid or competing adaptive element");
                        opticalState.Validate();
                    }
                }
                hourLighting=envelopeHour.Lighting;
                if(hourLighting is not null)foreach(var (id,gain) in hourLighting)
                    if(!byId.TryGetValue(id,out var z)||!double.IsFinite(gain.ReplacedProfileWatts)||gain.ReplacedProfileWatts<0||gain.ReplacedProfileWatts>zones[z].Boundary.InternalHeatGainsWatts[h]||!double.IsFinite(gain.ConvectiveWatts)||gain.ConvectiveWatts<0||!double.IsFinite(gain.RadiantWatts)||gain.RadiantWatts<0)throw new InvalidOperationException("D2C-HOLD: invalid lighting gain");
                continue;
            }
            Array.Clear(loads);
            // The response RHS uses only run-local face geometry and fixed
            // emission fractions. Invalidate it together with the factorization.
            if(cachedResponses is null)
            {
            int responseWorkers=responseEligible
                ?E4D2CpuScheduler.Recommend(zones.Length,a.LargestFactoredBlockNodes,1024,4,operatorPhase:"matrix_response_parallel_batch"):1;
            using(phaseScope?.Invoke("matrix_response_workers_"+responseWorkers)){}
            var responseRows=new double[zones.Length][,];
            void FillResponse(int z,double[] scratch,bool serial)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var members=responseZones?[z];
                var row=new double[2,members?.Length??zones.Length];
                for(var direction=0;direction<2;direction++)
                {
                    Array.Clear(scratch);
                    var f=direction==0?zones[z].Zone.HeatingEmissionConvectiveFraction:zones[z].Zone.CoolingEmissionConvectiveFraction;
                    scratch[z]=f;
                    foreach(var s in faces[z])scratch[s.StateNode]+=s.Area/surfaceArea[z]*(1-f);
                    double[] response;using(serial?phaseScope?.Invoke("matrix_rhs_solve"):null)response=factor(scratch);
                    for(var k=0;k<row.GetLength(1);k++)
                    {int target=members?[k]??k;row[direction,k]=Operative(response,target,faces[target],surfaceArea[target]);}
                }
                responseRows[z]=row;
            }
            bool parallel=false;
            if(responseWorkers>1)
            {
                using var scratch=new ThreadLocal<double[]>(()=>new double[next]);
                parallel=E4D2CpuScheduler.TryFor(zones.Length,responseWorkers,cancellationToken,
                    z=>FillResponse(z,scratch.Value!,false),phaseScope,"matrix_response_parallel_batch");
            }
            if(!parallel)for(var z=0;z<zones.Length;z++)FillResponse(z,source,true);
            cachedResponses=responseRows;
            }
            var responses=cachedResponses;
            // Bounded Gauss-Seidel active-set on HVAC W; no ideal heating/cooling beyond rated capacities.
            using(phaseScope?.Invoke("thermostat_active_set"))
            for(var iteration=0;iteration<120;iteration++)
            {
                var biggestChange=0d;
                for(var z=0;z<zones.Length;z++)
                {
                    var predicted=freeOp[z];
                    if(responseZones is null)
                        for(var k=0;k<zones.Length;k++)predicted+=loads[k]*responses[k][loads[k]>=0?0:1,z];
                    else foreach(int k in responseZones[z])predicted+=loads[k]*responses[k][loads[k]>=0?0:1,responseIndex![z]];
                    var hs=heatSet[z];var cs=coolSet[z];
                    if(!double.IsFinite(hs)||!double.IsFinite(cs)||hs>cs)throw new InvalidOperationException("WP05-R3-INVALID-THERMOSTAT-SETPOINT");
                    var target=predicted<hs?hs:predicted>cs?cs:predicted;
                    var current=loads[z];
                    var delta=target-predicted;
                    if(Math.Abs(delta)<1e-8)continue;
                    var dir=delta>=0?0:1;
                    var slope=responses[z][dir,responseIndex?[z]??z];
                    if(slope<=0||!double.IsFinite(slope))throw new InvalidOperationException("WP05-R3-THERMOSTAT-SENSITIVITY-INVALID");
                    // Source-exact plant availability can only REDUCE the physical
                    // nameplate. An absent receipt does NOT qualify production
                    // plant dispatch; it preserves the previous thermal-need route.
                    var plant=physicalHour?.ByZone[ids[z]];
                    var availableHeat=Math.Min(zones[z].Zone.MaximumHeatingPowerWatts,
                        plant?.ActualAvailableHeatingWatts??zones[z].Zone.MaximumHeatingPowerWatts);
                    var availableCool=Math.Min(zones[z].Zone.MaximumCoolingPowerWatts,
                        plant?.ActualAvailableCoolingWatts??zones[z].Zone.MaximumCoolingPowerWatts);
                    var proposed=Math.Clamp(current+delta/slope,-availableCool,availableHeat);
                    biggestChange=Math.Max(biggestChange,Math.Abs(proposed-current));
                    loads[z]=proposed;
                }
                if(biggestChange<1e-6)break;
                if(iteration==119)throw new InvalidOperationException("WP05-R3-THERMOSTAT-COUPLING-NONCONVERGENCE");
            }
            var requested=(double[])loads.Clone();
            Iso52016PlantTrial? plantTrial=null;
            double plantChange=0;
            if(plantFeedback is not null)
            {
                plantTrial=plantFeedback.Evaluate(h,Dictionary(z=>requested[z]),
                    Dictionary(z=>guessAir[ids[z]]),Dictionary(z=>guessMrt[ids[z]]));
                foreach(var map in new[]{plantTrial.DeliveredWatts,plantTrial.ConvectiveGainWatts,plantTrial.RadiantGainWatts})
                    if(map.Count!=ids.Length||ids.Any(id=>!map.TryGetValue(id,out var value)||!double.IsFinite(value)))
                        throw new InvalidOperationException("R7H6A-HOLD: incomplete or invalid physical receipt");
                for(var z=0;z<zones.Length;z++)
                {
                    var id=ids[z];var delivered=plantTrial.DeliveredWatts[id];
                    if(Math.Abs(delivered)>Math.Abs(requested[z])+1e-6 || delivered*requested[z]<0 || (requested[z]==0&&delivered!=0))
                        throw new InvalidOperationException("R7H6A-HOLD: delivery exceeds or opposes thermostat request");
                    loads[z]=delivered;
                    var dc=plantTrial.ConvectiveGainWatts[id]-guessConv[z];
                    var dr=plantTrial.RadiantGainWatts[id]-guessRad[z];
                    b[z]+=dc;
                    foreach(var surface in faces[z])b[surface.StateNode]+=surface.Area/surfaceArea[z]*dr;
                    plantChange=Math.Max(plantChange,Math.Max(Math.Abs(dc),Math.Abs(dr)));
                    if(lastRequest is not null&&lastDelivery is not null)
                        plantChange=Math.Max(plantChange,Math.Max(Math.Abs(lastRequest[z]-requested[z]),Math.Abs(lastDelivery[z]-delivered)));
                }
            }
            if(plantTrial?.Ventilation is { } revised)
            {
                revised.Validate(h,ids);
                if(physicalHour is null)throw new InvalidOperationException("D1B-HOLD: missing ventilation baseline");
                for(int z=0;z<ids.Length;z++)
                {
                    var old=physicalHour.ByZone[ids[z]];var now=revised.ByZone[ids[z]];
                    if(Math.Abs(old.VentilationHWattsPerKelvin-now.VentilationHWattsPerKelvin)>1e-9)throw new InvalidOperationException("D1B-HOLD: variable airflow not qualified");
                    var change=now.VentilationHWattsPerKelvin*(now.EquivalentSupplyAirTemperatureCelsius-old.EquivalentSupplyAirTemperatureCelsius);b[z]+=change;plantChange=Math.Max(plantChange,Math.Abs(change));
                }
                physicalHour=revised;
            }
            var rhs=(double[])b.Clone();
            for(var z=0;z<zones.Length;z++)
            {
                var f=loads[z]>=0?zones[z].Zone.HeatingEmissionConvectiveFraction:zones[z].Zone.CoolingEmissionConvectiveFraction;
                rhs[z]+=f*loads[z];
                foreach(var s in faces[z])rhs[s.StateNode]+=s.Area/surfaceArea[z]*(1-f)*loads[z];
            }
            double[] state;using(phaseScope?.Invoke("matrix_rhs_solve"))state=factor(rhs);
            if(state.Any(x=>!double.IsFinite(x)))throw new InvalidOperationException("WP05-R3-NONFINITE-STATE");
            var wattInput=loads.Sum();
            for(var z=0;z<zones.Length;z++)
            {
                var v=zones[z].Boundary;var zi=zones[z].Zone;
                var physical=physicalHour?.ByZone[ids[z]];
                var lg=hourLighting?.GetValueOrDefault(ids[z]);
                wattInput+=v.InternalHeatGainsWatts[h]-(lg?.ReplacedProfileWatts??0)+(lg?.ConvectiveWatts??0)+(lg?.RadiantWatts??0)+(v.AdditionalSystemConvectiveHeatWatts?[h]??0d)+
                    (v.AdditionalSystemRadiantHeatWatts?[h]??0d)+solar[z]+
                    (physical?.AdditionalConvectiveHeatWatts??0d)+(physical?.AdditionalRadiantHeatWatts??0d);
                if(physical?.LocalSurfaceHeatWatts is { } local)wattInput+=local.Values.Sum();
                if(plantTrial is not null)wattInput+=plantTrial.ConvectiveGainWatts[ids[z]]+plantTrial.RadiantGainWatts[ids[z]];
                wattInput+=zi.ThermalBridgeHeatTransferCoefficientWattsPerKelvin*(v.OutdoorAirTemperatureCelsius[h]-state[z]);
                wattInput+=(physical?.VentilationHWattsPerKelvin??v.VentilationHeatTransferCoefficientWattsPerKelvin[h])*
                    ((physical?.EquivalentSupplyAirTemperatureCelsius??v.SupplyAirTemperatureCelsius[h])-state[z]);
            }
            foreach(var e in elements)
            {
                var v=zones[e.OwnerZone].Boundary;
                var theta=e.Input.Kind==Iso52016ElementKind.StrictGround
                    ?e.Input.VirtualGroundTemperaturesCelsiusByMonth![v.MonthIndexOneBased![h]-1]:v.OutdoorAirTemperatureCelsius[h];
                wattInput+=e.Input.AreaSquareMetres*e.ExternalConductance*(theta-state[e.Offset]);
                if(e.Input.Kind!=Iso52016ElementKind.StrictGround)
                {
                    wattInput-=e.Input.AreaSquareMetres*e.Input.SkyViewFactor*e.ExternalRadiativeConductance*zones[e.OwnerZone].Zone.ExternalSkyTemperatureDifferenceKelvin;
                    wattInput+=e.Input.AreaSquareMetres*e.SolarAbsorptance*v.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.Input.SolarOrientationId][h];
                }
            }
            var stored=Stored(state);var residual=stored-lastEnergy-wattInput*dt;
            if(condensed||adaptive)
            {
                // Sum energy increments rather than subtracting absolute stored energies.
                double sum=0,correction=0;
                void Add(double term){double t=sum+term;correction+=Math.Abs(sum)>=Math.Abs(term)?(sum-t)+term:(term-t)+sum;sum=t;}
                for(int i=0;i<zones.Length;i++)Add(zones[i].Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin*(state[i]-prev[i]));
                foreach(var e in elements)for(int j=0;j<e.Capacitances.Length;j++)Add(e.Input.AreaSquareMetres*e.Capacitances[j]*(state[e.Offset+j]-prev[e.Offset+j]));
                foreach(var w in walls)for(int j=0;j<w.Capacitances.Length;j++)Add(w.Input.AreaSquareMetres*w.Capacitances[j]*(state[w.Offset+j]-prev[w.Offset+j]));
                Add(-wattInput*dt);residual=sum+correction;
            }
            maxResidual=Math.Max(maxResidual,Math.Abs(residual));
            var air=Dictionary(z=>state[z]);
            var mrt=Dictionary(z=>faces[z].Sum(s=>s.Area*state[s.StateNode])/surfaceArea[z]);
            var op=Dictionary(z=>Operative(state,z,faces[z],surfaceArea[z]));
            var freeOperative=Dictionary(z=>freeOp[z]);
            var load=Dictionary(z=>loads[z]);
            var suns=Dictionary(z=>solar[z]);
            var surf=faces.SelectMany(fs=>fs.Select(s=>(s.Id,T:state[s.StateNode]))).ToDictionary(x=>x.Id,x=>x.T,StringComparer.Ordinal);
            var wallNodes=walls.ToDictionary(w=>w.Input.PhysicalWallId,w=>(IReadOnlyList<double>)Array.AsReadOnly(
                Enumerable.Range(0,w.Capacitances.Length).Select(i=>state[w.Offset+i]).ToArray()),StringComparer.Ordinal);
            var unmetHeat=Dictionary(z=>Math.Max(0,heatSet[z]-op[ids[z]]));
            var unmetCool=Dictionary(z=>Math.Max(0,op[ids[z]]-coolSet[z]));
            var accepted=new HourResult(air,mrt,op,freeOperative,load,suns,surf,wallNodes,stored,wattInput*dt,residual)
            {
                RequestedPhysicalHvacWatts=plantFeedback is null?null:Dictionary(z=>requested[z]),
                PhysicalPlantGainWatts=plantTrial is null?null:Dictionary(z=>plantTrial.ConvectiveGainWatts[ids[z]]+plantTrial.RadiantGainWatts[ids[z]]),
                PhysicalLightingGains=hourLighting,PhysicalEnvelopeStates=envelopeHour?.States,
                UnmetHeatingSetpointKelvin=unmetHeat,
                UnmetCoolingSetpointKelvin=unmetCool
            };
            // No source commit until the hour is finite and conserves energy.
            if(!double.IsFinite(residual) || Math.Abs(residual)>1e-3)
                throw new InvalidOperationException("WP05-R4-FIRST-LAW-HOLD: physical hour not accepted");
            acceptedHour=accepted;
            acceptedState=state;
            acceptedEnergy=stored;
            acceptedIteration=trial;
            Iso52016RuntimeObservation.Emit(h,trial,"candidate.solved","iso52016",
                quantity:"firstLawResidualJ",value:residual);
            if(plantFeedback is not null)
            {
                var error=ids.Max(id=>Math.Max(Math.Abs(air[id]-guessAir[id]),Math.Abs(mrt[id]-guessMrt[id])));
                var nextSurface=localSurface?.HasPredictiveSurfacePhysics==true?localSurface.RefineSurfaceTrial(h,accepted):null;
                if(nextSurface is not null){nextSurface.Validate(h,ids);physicalHour=nextSurface;}
                if(trial>1&&nextSurface is null&&error<=settings!.TemperatureToleranceKelvin&&plantChange<=settings.SensibleSourceToleranceWatts&&plantTrial!.MoistureConverged)
                {acceptedPlant=plantTrial;break;}
                if(trial==settings!.MaximumIterations)
                    throw new InvalidOperationException($"R7H6A-COUPLED-HOUR-NONCONVERGENCE: hour={h}; temperature={error:R}; sourceW={plantChange:R}");
                for(var z=0;z<zones.Length;z++)
                {
                    var id=ids[z];guessAir[id]+=settings.Relaxation*(air[id]-guessAir[id]);guessMrt[id]+=settings.Relaxation*(mrt[id]-guessMrt[id]);
                    guessConv[z]+=settings.Relaxation*(plantTrial!.ConvectiveGainWatts[id]-guessConv[z]);
                    guessRad[z]+=settings.Relaxation*(plantTrial.RadiantGainWatts[id]-guessRad[z]);
                }
                lastRequest=requested;lastDelivery=(double[])loads.Clone();continue;
            }
            if(coupled is null)break;
            // Global trial values are damped together. All physical providers see
            // every zone at the SAME trial iteration, never partially committed zones.
            foreach(var id in ids)
            {
                guessAir[id]+=settings!.Relaxation*(accepted.AirTemperatureCelsius[id]-guessAir[id]);
                guessMrt[id]+=settings.Relaxation*(accepted.MeanRadiantTemperatureCelsius[id]-guessMrt[id]);
            }
            var nextPreview=coupled is IIso52016LoadAwareHourSource loadAware
                ? loadAware.PreviewLoadCandidate(h,previousAir,guessAir,guessMrt,accepted.DeliveredHvacWatts,trial)
                : coupled.PreviewCandidate(h,previousAir,guessAir,guessMrt,trial);
            nextPreview.Validate(h,ids);
            Iso52016RuntimeObservation.Emit(h,trial,"source.preview_candidate","iso52016",
                quantity:"zoneCount",value:nextPreview.ByZone.Count,
                evidence:physicalHourlySource?.GetType().Name??"");
            var (sourceChange,ventilationChange)=Iso52016CoupledHourComparator.Difference(physicalHour!,nextPreview);
            var airChange=previousTrialAir is null?double.PositiveInfinity:
                ids.Max(id=>Math.Abs(accepted.AirTemperatureCelsius[id]-previousTrialAir[id]));
            var fixedPointTemperatureError=ids.Max(id=>Math.Max(
                Math.Abs(accepted.AirTemperatureCelsius[id]-guessAir[id]),
                Math.Abs(accepted.MeanRadiantTemperatureCelsius[id]-guessMrt[id])));
            Iso52016RuntimeObservation.Emit(h,trial,"candidate.residual","iso52016",
                quantity:"fixedPointTemperatureK",value:fixedPointTemperatureError);
            Iso52016RuntimeObservation.Emit(h,trial,"candidate.residual","iso52016",
                quantity:"sourceDeltaW",value:sourceChange);
            Iso52016RuntimeObservation.Emit(h,trial,"candidate.residual","iso52016",
                quantity:"ventilationDeltaWK",value:ventilationChange);
            if(trial>1 &&
               airChange<=settings!.TemperatureToleranceKelvin &&
               fixedPointTemperatureError<=settings.TemperatureToleranceKelvin &&
               sourceChange<=settings.SensibleSourceToleranceWatts &&
               ventilationChange<=settings.VentilationToleranceWattsPerKelvin)
                break;
            previousTrialAir=accepted.AirTemperatureCelsius;
            physicalHour=nextPreview;
            if(trial==settings!.MaximumIterations)
            {
                Iso52016RuntimeObservation.Emit(h,trial,"hour.rejected","iso52016",
                    quantity:"fixedPointTemperatureK",value:fixedPointTemperatureError,
                    evidence:"NONCONVERGENCE");
                throw new InvalidOperationException($"WP05-R5-COUPLED-HOUR-NONCONVERGENCE: hour={h}; iterations={trial}; heatDeltaW={sourceChange:R}; ventDelta={ventilationChange:R}; airChange={airChange:R}; fixedPoint={fixedPointTemperatureError:R}; thermal/source state not committed");
            }
            } // Picard candidate iterations: accepted previous-hour state remains immutable
            if(acceptedHour is null || acceptedState is null)
                throw new InvalidOperationException("WP05-R5-HOLD: missing accepted coupled-hour state");
            Iso52016RuntimeObservation.Emit(h,acceptedIteration,"hour.commit.begin","iso52016");
            if(plantFeedback is not null)plantFeedback.Accept(h,acceptedPlant??throw new InvalidOperationException("R7H6A-HOLD: no converged plant trial"));
            physicalHourlySource?.CommitAcceptedHour(h,previousAir,acceptedHour);
            operativeControl?.Accept(h,acceptedHour);
            envelope?.Accept(h,acceptedHour);
            Iso52016RuntimeObservation.Emit(h,acceptedIteration,"hour.commit.end","iso52016");
            // Pack only after every accepted-hour consumer has committed. Trial and callback
            // dictionaries retain the inherited representation and numerical behavior.
            if(zoneReceiptLayout is { } zr)
            {
                var ar=acceptedHour;
                acceptedHour=ar with {
                    AirTemperatureCelsius=zr.Pack(ar.AirTemperatureCelsius),
                    MeanRadiantTemperatureCelsius=zr.Pack(ar.MeanRadiantTemperatureCelsius),
                    OperativeTemperatureCelsius=zr.Pack(ar.OperativeTemperatureCelsius),
                    FreeFloatingOperativeTemperatureCelsius=zr.Pack(ar.FreeFloatingOperativeTemperatureCelsius),
                    DeliveredHvacWatts=zr.Pack(ar.DeliveredHvacWatts),SolarGainsWatts=zr.Pack(ar.SolarGainsWatts),
                    InsideSurfaceTemperatureCelsius=surfaceReceiptLayout!.Pack(ar.InsideSurfaceTemperatureCelsius),
                    SharedWallNodeTemperatures=wallReceiptLayout!.Pack(ar.SharedWallNodeTemperatures),
                    RequestedPhysicalHvacWatts=ar.RequestedPhysicalHvacWatts is null?null:zr.Pack(ar.RequestedPhysicalHvacWatts),
                    PhysicalPlantGainWatts=ar.PhysicalPlantGainWatts is null?null:zr.Pack(ar.PhysicalPlantGainWatts),
                    UnmetHeatingSetpointKelvin=zr.Pack(ar.UnmetHeatingSetpointKelvin),
                    UnmetCoolingSetpointKelvin=zr.Pack(ar.UnmetCoolingSetpointKelvin)
                };
            }
            results.Add(acceptedHour);
            Iso52016RuntimeObservation.Emit(h,acceptedIteration,"hour.accepted","iso52016",
                quantity:"firstLawResidualJ",value:acceptedHour.HourEnergyBalanceResidualJoules);
            coupledCounts.Add(acceptedIteration);
            prev=acceptedState;lastEnergy=acceptedEnergy;
        }
        return new(results.AsReadOnly(),mass,firstEnergy,maxResidual){CoupledIterationsByHour=coupledCounts};

        IReadOnlyDictionary<string,double> Dictionary(Func<int,double> value)
            =>ids.Select((id,i)=>(id,Value:value(i))).ToDictionary(x=>x.id,x=>x.Value,StringComparer.Ordinal);
    }

    private static double Operative(double[] state,int zone,IReadOnlyList<Surface> surfaces,double totalArea)
        =>0.5*(state[zone]+surfaces.Sum(s=>s.Area*state[s.StateNode])/totalArea);

    private static void Link(E4CThermalMatrix matrix,int i,int j,double h)
    {
        matrix[i,i]+=h;matrix[j,j]+=h;matrix[i,j]-=h;matrix[j,i]-=h;
    }
    private static double DynamicSolarTransmittance(Iso52016HourlySolverInput source,Element element,int step)
    {
        if(source.DynamicTransparentStatesByElementId is not { } states ||
           !states.TryGetValue(element.Input.ElementId,out var rows))return element.SolarTransmittance;
        if(element.Input.Kind!=Iso52016ElementKind.TransparentExterior || rows.Count!=source.Boundary.Count)
            throw new InvalidOperationException("WP05-R3-DYNAMIC-TRANSPARENT-INVALID");
        rows[step].Validate();
        if(Math.Abs(rows[step].ThermalTransmittanceWattsPerSquareMetreKelvin-element.Input.ThermalTransmittanceWattsPerSquareMetreKelvin!.Value)>1e-12)
            throw new NotSupportedException("WP05-R3-HOLD: dynamic window U-value requires rebuilding the monolithic matrix for each transparent state");
        return rows[step].TotalSolarEnergyTransmittance;
    }
    private static (double[] C,double[] H,double External,double ExternalRad,double Tau,double Abs) Prepare(Iso52016ElementInput e)
    {
        if(e.Kind==Iso52016ElementKind.TransparentExterior)
        {
            var u=e.ThermalTransmittanceWattsPerSquareMetreKelvin!.Value;
            var inside=e.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin;
            var outside=e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin;
            var rc=1/u-1/inside-1/outside;
            if(!(rc>0))throw new InvalidOperationException("WP05-R3-TRANSPARENT-RESISTANCE-INVALID");
            return(new[]{0d,0d},new[]{Iso52016HourlyNodeProperties.TransparentNodeConductanceEq51(rc)},outside,
                e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,e.TotalSolarEnergyTransmittance,0);
        }
        if(e.Kind==Iso52016ElementKind.StrictGround)
            return(Iso52016HourlyNodeProperties.GroundNodeHeatCapacitiesEq50(e.ArealHeatCapacityJoulesPerSquareMetreKelvin,e.GroundArealHeatCapacityJoulesPerSquareMetreKelvin!.Value,e.MassDistributionClass).ToArray(),
                Iso52016HourlyNodeProperties.GroundNodeConductancesEq48(e.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value,e.GroundLayerThermalResistanceSquareMetreKelvinPerWatt!.Value).ToArray(),
                Iso52016HourlyNodeProperties.VirtualGroundCombinedConductanceEq49(e.VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt!.Value),0,0,0);
        return(Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(e.ArealHeatCapacityJoulesPerSquareMetreKelvin,e.MassDistributionClass).ToArray(),
            Iso52016HourlyNodeProperties.OpaqueNodeConductancesEq43(e.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value).ToArray(),
            e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
            e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,0,e.SolarAbsorptance);
    }
}
