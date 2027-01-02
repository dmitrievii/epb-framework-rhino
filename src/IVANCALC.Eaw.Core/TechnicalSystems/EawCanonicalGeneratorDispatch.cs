using IVANCALC.Eaw.Core.Primitives;
namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>Bind the authored physical connection and its existing plant control
/// policy to dispatch. No synthetic connection, nominal rating or alternate
/// numerical timebase. A multi-source graph is not in itself a valid allocation.
/// The national provider must supply interval availability or its prescribed
/// shares; temperature-bin and joint-service schedules remain provider-owned.</summary>
public static class EawCanonicalGeneratorDispatch
{
    private static void Need(bool condition,string detail)
    {if(!condition)throw new InvalidOperationException("Canonical generator dispatch: "+detail);}
    public sealed record Candidate(string GeneratorId,int Priority,double? DeclaredShare,double? NominalKw);
    public sealed class Binding
    {
        internal Binding(EawResolvedTechnicalServicePath path,string? plantId,EawDispatchMode mode,
            IReadOnlyList<Candidate> candidates,IReadOnlyList<EawDispatchConstraint> constraints,string? policyId)
        {Path=path;PlantId=plantId;Mode=mode;Candidates=candidates;Constraints=constraints;PolicyId=policyId;}
        public EawResolvedTechnicalServicePath Path {get;}
        public string? PlantId {get;}
        public EawDispatchMode Mode {get;}
        public IReadOnlyList<Candidate> Candidates {get;}
        public IReadOnlyList<EawDispatchConstraint> Constraints {get;}
        public string? PolicyId {get;}

        public string RequireSingleGenerator()
        {
            Need(Candidates.Count==1,"provider requires one physically connected generator; dispatch of multiple sources must be explicit");
            // A single connected source needs no invented priority. Explicit
            // control constraints cannot be ignored by the existing one-source provider.
            Need(Constraints.Count==0,"explicit control constraints require a qualified provider");
            return Candidates[0].GeneratorId;
        }
        public void VerifySingleRating(string generatorId,double ratedKw,bool requireGraphRating)
        {
            Need(RequireSingleGenerator()==generatorId&&double.IsFinite(ratedKw)&&ratedKw>0,"physical generator identity or provider rating mismatch");
            var rating=Candidates[0].NominalKw;
            Need(rating.HasValue?Math.Abs(rating.Value-ratedKw)<=1e-8+1e-10*Math.Abs(ratedKw):!requireGraphRating,
                "canonical nameplate differs from the numerical provider");
        }
        // Only independent energy capacities already resolved for the same
        // operating interval may be supplied. This is not monthly HP sizing.
        public EawGeneratorDispatch.Allocation AllocatePriority(double requiredEnergy,IEnumerable<EawGeneratorDispatch.Capacity> available)
        {
            Need((Candidates.Count==1||Mode==EawDispatchMode.AlternatePriority)&&Constraints.Count==0,
                "priority capacity dispatch is not the declared control strategy");
            var rows=available.ToArray();
            Need(rows.Length==Candidates.Count&&rows.Select(x=>x.GeneratorId).Distinct(StringComparer.Ordinal).Count()==rows.Length&&
                rows.Select(x=>x.GeneratorId).ToHashSet(StringComparer.Ordinal).SetEquals(Candidates.Select(x=>x.GeneratorId)),
                "availability roster differs from connected generators");
            return AllocateBoundInterval(new[]{this},new[]{new IntervalRequest(Path.EmissionId,Path,requiredEnergy)},rows)
                .Services.Single().Allocation;
        }
        // Allocation by a prescribed share is accounting, not an assurance of
        // capacity sufficiency. Nominal capacity fractions must be supplied by
        // the national equation operator, and agree with authored nameplates.
        public EawGeneratorDispatch.Allocation AllocatePrescribedShares(double requiredEnergy,IEnumerable<EawGeneratorDispatch.Share> shares)
        {
            Need((Mode is EawDispatchMode.ParallelDeclaredShare or EawDispatchMode.ParallelProportionalCapacity)&&Constraints.Count==0,
                "proportional accounting is not the declared control strategy");
            var rows=shares.ToArray();
            Need(rows.Length==Candidates.Count&&rows.Select(x=>x.GeneratorId).Distinct(StringComparer.Ordinal).Count()==rows.Length&&
                rows.Select(x=>x.GeneratorId).ToHashSet(StringComparer.Ordinal).SetEquals(Candidates.Select(x=>x.GeneratorId)),
                "share roster differs from connected generators");
            var capacity=Mode==EawDispatchMode.ParallelProportionalCapacity;
            Need(!capacity||Candidates.All(c=>c.NominalKw is double k&&k>0),"positive authored nameplates required for capacity-proportional accounting");
            var sum=capacity?Candidates.Sum(c=>c.NominalKw!.Value):0;
            Need(!capacity||double.IsFinite(sum)&&sum>0,"invalid total nominal capacity");
            foreach(var c in Candidates)
            {
                double? expected=capacity?c.NominalKw!.Value/sum:c.DeclaredShare;
                Need(expected.HasValue&&Math.Abs(rows.Single(r=>r.GeneratorId==c.GeneratorId).Fraction-expected.Value)<=1e-12,
                    "prescribed allocation differs from authored policy");
            }
            return EawGeneratorDispatch.AllocateProportional(requiredEnergy,Candidates.Select(c=>rows.Single(r=>r.GeneratorId==c.GeneratorId)));
        }
        /// <summary>Dispatch a resolved bivalent operating class using explicit
        /// available energy in the same interval. Ineligible generators remain
        /// in the returned roster with zero delivery; no nameplate is treated
        /// as interval availability. Technology-specific runtime, temperature
        /// and performance calculations precede this boundary.</summary>
        public EawGeneratorDispatch.Allocation AllocateTemperaturePriority(double requiredEnergy,
            double temperature,bool secondaryAtEquality,IEnumerable<EawGeneratorDispatch.Capacity> available)
        {
            ArgumentNullException.ThrowIfNull(available);
            var eligible=EligibleTemperatureClass(temperature,secondaryAtEquality).ToHashSet(StringComparer.Ordinal);
            var capacities=available.ToArray();
            EawGeneratorDispatch.RequireMachineRoster(Candidates.Select(c=>c.GeneratorId),capacities.Select(c=>c.GeneratorId));
            Need(capacities.All(c=>double.IsFinite(c.AvailableEnergy)&&c.AvailableEnergy>=0),
                "invalid resolved operating-class availability");
            return EawGeneratorDispatch.AllocatePriority(requiredEnergy,Candidates.Select(c=>
                new EawGeneratorDispatch.Capacity(c.GeneratorId,eligible.Contains(c.GeneratorId)?
                    capacities.Single(a=>a.GeneratorId==c.GeneratorId).AvailableEnergy:0)));
        }

        public IReadOnlyList<string> EligibleTemperatureClass(double temperature,bool secondaryAtEquality)
        {
            Need((Mode is EawDispatchMode.BivalentAlternative or EawDispatchMode.BivalentParallel)&&Candidates.Count==2,
                "two explicitly ordered bivalent generators required");
            Need(Constraints.Count==1&&Constraints[0].Kind==EawDispatchConstraintKind.BalancePointTemperature&&
                Constraints[0].Value.HasValue&&(Constraints[0].Unit is "degC" or "°C"),"explicit bivalence temperature required; other controls need their own operator");
            Need(Mode!=EawDispatchMode.BivalentParallel||!secondaryAtEquality,"parallel degree-day equality belongs to primary");
            var cold=EawGeneratorDispatch.SecondaryOwnsTemperature(temperature,Constraints[0].Value!.Value,secondaryAtEquality);
            return Array.AsReadOnly(Mode==EawDispatchMode.BivalentParallel&&cold?
                Candidates.Select(c=>c.GeneratorId).ToArray():new[]{Candidates[Mode==EawDispatchMode.BivalentAlternative&&cold?1:0].GeneratorId});
        }
    }

    public sealed record IntervalRequest(string RequestId,EawResolvedTechnicalServicePath Path,
        double RequiredEnergy,double? TemperatureCelsius=null,bool SecondaryAtEquality=false);

    /// <summary>Dispatch all supplied paths on one explicitly resolved common
    /// energy timebase. The caller supplies the qualified service order and
    /// interval availability; each generator budget is consumed only once.
    /// Share accounting and technology-specific temperature-bin integration
    /// are distinct numerical policies and cannot be substituted here.</summary>
    public static EawGeneratorDispatch.ServiceDispatch AllocatePriorityInterval(
        EawTechnicalSystemTopologyResolution topology,IReadOnlyList<IntervalRequest> orderedRequests,
        IEnumerable<EawGeneratorDispatch.Capacity> available)
    {
        ArgumentNullException.ThrowIfNull(topology);ArgumentNullException.ThrowIfNull(orderedRequests);
        ArgumentNullException.ThrowIfNull(available);
        Need(orderedRequests.Count>0&&orderedRequests.Select(x=>x.Path).Distinct().Count()==orderedRequests.Count,
            "unique physical service paths required");
        var bindings=orderedRequests.Select(x=>Bind(topology,x.Path)).ToArray();
        return AllocateBoundInterval(bindings,orderedRequests,available);
    }

    private static EawGeneratorDispatch.ServiceDispatch AllocateBoundInterval(
        IReadOnlyList<Binding> bindings,IReadOnlyList<IntervalRequest> orderedRequests,
        IEnumerable<EawGeneratorDispatch.Capacity> available)
    {
        var capacities=available.ToArray();
        EawGeneratorDispatch.RequireMachineRoster(bindings.SelectMany(b=>b.Candidates)
            .Select(c=>c.GeneratorId).Distinct(StringComparer.Ordinal),capacities.Select(c=>c.GeneratorId));
        var demands=orderedRequests.Select((request,i)=>{
            var binding=bindings[i];
            IReadOnlyList<string> eligible;
            if(binding.Candidates.Count==1)
            {
                eligible=new[]{binding.RequireSingleGenerator()};
            }
            else if(binding.Mode is EawDispatchMode.BivalentAlternative or EawDispatchMode.BivalentParallel)
            {
                Need(request.TemperatureCelsius.HasValue,"bivalent operating class requires explicit temperature");
                eligible=binding.EligibleTemperatureClass(request.TemperatureCelsius!.Value,request.SecondaryAtEquality);
            }
            else
            {
                Need(binding.Mode==EawDispatchMode.AlternatePriority&&binding.Constraints.Count==0,
                    "priority dispatch does not match declared control strategy");
                eligible=binding.Candidates.Select(c=>c.GeneratorId).ToArray();
            }
            return new EawGeneratorDispatch.ServiceRequest(request.RequestId,request.RequiredEnergy,eligible);
        }).ToArray();
        return EawGeneratorDispatch.AllocatePriorityServices(capacities,demands);
    }

    /// <summary>Resolve the complete requested physical service roster before
    /// selecting a numerical method. Retain every connected machine and the
    /// declared plant policy, including independent DHW and bivalent paths.</summary>
    public static IReadOnlyList<Binding> BindServices(EawTechnicalSystemTopologyResolution topology,
        IReadOnlyCollection<EawTechnicalService> services)
    {
        ArgumentNullException.ThrowIfNull(topology);ArgumentNullException.ThrowIfNull(services);
        Need(topology.IsTopologicallyResolved,"complete canonical service graph required");
        Need(services.Count>0&&services.Distinct().Count()==services.Count&&services.All(s=>
            s is EawTechnicalService.SpaceHeating or EawTechnicalService.AirHeating or
            EawTechnicalService.DomesticHotWater or EawTechnicalService.SpaceCooling or EawTechnicalService.AirCooling),
            "explicit distinct physical service roster required");
        var paths=topology.Paths.Where(p=>services.Contains(p.Service)).ToArray();
        Need(services.All(s=>paths.Any(p=>p.Service==s)),"missing requested service paths");
        return Array.AsReadOnly(paths.Select(p=>Bind(topology,p)).ToArray());
    }

    public static Binding Bind(EawTechnicalSystemTopologyResolution topology,EawResolvedTechnicalServicePath path)
    {
        Need(topology.IsTopologicallyResolved&&topology.Paths.Contains(path)&&path.IsComplete&&path.GeneratorUnitIds.Count>0,
            "a resolved service path in the same graph is required");
        var graph=topology.Model;
        Need(path.PlantIds.Count<=1,"multiple plant dispatch not inferred");
        var plant=path.PlantIds.Count==1?graph.Plants.Single(p=>p.Id==path.PlantIds[0]):null;
        var policy=plant?.DispatchPolicyId is {} policyId?graph.DispatchPolicies.Single(p=>p.Id==policyId):null;
        var ids=path.GeneratorUnitIds.ToHashSet(StringComparer.Ordinal);
        Need(ids.Count==path.GeneratorUnitIds.Count&&
            (plant is null||ids.IsSubsetOf(plant.GeneratorUnitIds)),"duplicate or foreign generator");
        Need(ids.Count==1||policy is not null,"multi-generator path requires declared dispatch policy");
        var mode=policy?.Mode??EawDispatchMode.SingleGenerator;
        Need(ids.Count==1||mode is EawDispatchMode.AlternatePriority or EawDispatchMode.ParallelProportionalCapacity or
            EawDispatchMode.ParallelDeclaredShare or EawDispatchMode.BivalentAlternative or EawDispatchMode.BivalentParallel,
            "unsupported multi-generator dispatch policy");
        var rows=policy?.GeneratorPriorities.Where(r=>ids.Contains(r.GeneratorUnitId)&&r.Services.HasFlag(path.Service)).ToArray()
            ??Array.Empty<EawGeneratorDispatchPriority>();
        if(policy is not null)
            EawGeneratorDispatch.RequireMachineRoster(path.GeneratorUnitIds,rows.Select(r=>r.GeneratorUnitId));
        Need(ids.Count==1||mode is EawDispatchMode.ParallelProportionalCapacity or EawDispatchMode.ParallelDeclaredShare||
            rows.Select(r=>r.Priority).Distinct().Count()==rows.Length,"ambiguous generator priority");
        var candidates=path.GeneratorUnitIds.Select(id=>{
            var unit=graph.GeneratorUnits.Single(g=>g.Id==id);
            Need(unit.Services.HasFlag(path.Service),"generator lacks connected service");
            var capacities=unit.Capabilities.Where(c=>c.Services.HasFlag(path.Service)).ToArray();
            // The numerical provider remains responsible for resolving multiple
            // operating points. Never sum or choose one of several ratings.
            double? nominal=capacities.Length==1?capacities[0].NominalOutputKilowatts:null;
            var row=rows.SingleOrDefault(r=>r.GeneratorUnitId==id);
            return new Candidate(id,row?.Priority??0,row?.DeclaredShare,nominal);
        }).OrderBy(c=>c.Priority).ThenBy(c=>c.GeneratorId,StringComparer.Ordinal).ToArray();
        // A plant can switch sources on one service while another has a fixed owner.
        // Unscoped controls remain mandatory on every path, even with one candidate.
        var controls=policy?.Constraints.Where(c=>c.AppliesToServices is not {} scope||
            (scope & path.Service)!=EawTechnicalService.None).ToArray()??Array.Empty<EawDispatchConstraint>();
        return new(path,plant?.Id,mode,Array.AsReadOnly(candidates),Array.AsReadOnly(controls),policy?.Id);
    }
}
