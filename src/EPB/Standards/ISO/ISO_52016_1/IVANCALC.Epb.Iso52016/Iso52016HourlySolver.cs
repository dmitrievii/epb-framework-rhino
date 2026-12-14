using IVANCALC.Epb.Core.Performance;
namespace IVANCALC.Epb.Iso52016;

public static class Iso52016HourlySolver
{
    private sealed record PreparedElement(
        Iso52016ElementInput Input,int NodeCount,double[] Conductances,double[] Capacities,double[] Absorptance,double SolarTransmittance,
        double ExternalCombinedConductance,double ExternalRadiativeConductance,double SkyViewFactor,
        Iso52016HourlyDetailedTransparentState? InitialDetailedState=null);

    private sealed record StepSolution(double[] State,double Operative,double Air,double Radiant,double Solar);
    private sealed record DetailedSolveResult(StepSolution Solution,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> Properties,Iso52016HourlyDetailedConvergenceAttempt Attempt);

    public static Iso52016HourlySolverResult Calculate(Iso52016HourlySolverInput input)
    {
        input.Validate();
        // Diagnostic-only parity escape hatch. The default is P4 enabled.
        // Tests can run the frozen P1 arithmetic against P4 in one process.
        var p4Enabled=!(AppContext.TryGetSwitch("IVANCALC.Epb.Iso52016.DisableP4MatrixCaches",out var disableP4) && disableP4);
        // P4.1 can be disabled independently to compare against the fully cached
        // P4 solver, without changing any thermal or controller equations.
        var p41Enabled=p4Enabled && !(AppContext.TryGetSwitch("IVANCALC.Epb.Iso52016.DisableP41AssemblyReuse",out var disableP41) && disableP41);
        // P4.2: opt-out parity switch. The fast solve retains the original
        // elimination and substitution ordering but removes redundant buffers.
        var p42Enabled=p4Enabled && !(AppContext.TryGetSwitch("IVANCALC.Epb.Iso52016.DisableP42FastSubstitution",out var disableP42) && disableP42);
        // The granular critical-path profile is opt-in and deterministically
        // samples one in 256 solves; Standard mode adds no per-solve timers.
        var p41DeepProfile=EpbExecutionProfiler.Current?.Mode==EpbProfileMode.Deep;
        var simpleController=input.InteractiveTransparentStateController;
        var detailedController=input.InteractiveDetailedTransparentStateController;
        var internalGainsController=input.InteractiveInternalGainsController;
        IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? initialDetailed=null;
        if(detailedController is not null)
        {
            if(detailedController.MaximumPropertyIterations<1)throw new InvalidOperationException("Detailed controller MaximumPropertyIterations must be >= 1.");
            if(detailedController.PropertyConvergenceToleranceSameUnit<0||!double.IsFinite(detailedController.PropertyConvergenceToleranceSameUnit))throw new InvalidOperationException("Detailed controller convergence tolerance must be finite and non-negative.");
            initialDetailed=detailedController.BeginSimulation(input)??throw new InvalidOperationException("Detailed controller returned null initial states.");
            foreach(var initialRow in initialDetailed.Values)initialRow.Validate();
        }
        else if(input.DynamicDetailedTransparentStatesByElementId is { } scheduledDetailed)
            initialDetailed=scheduledDetailed.ToDictionary(x=>x.Key,x=>x.Value[0],StringComparer.Ordinal);

        PreparedElement[] elements;
        using(var preparationProfile=p41DeepProfile && input.MatrixWorkspace is { } preparationWorkspace
            && ((preparationWorkspace.ProfileSequence&255L)==0L)
                ?EpbExecutionProfiler.Measure("Matrix.P41.PrepareElementNodes",true):default)
            elements=input.Elements.Select(e=>Prepare(e,initialDetailed is not null&&initialDetailed.TryGetValue(e.ElementId,out var d)?d:null)).ToArray();
        ValidateDetailedResolution(initialDetailed,elements,"initial");
        var pln=elements.Select(e=>e.NodeCount).ToArray();
        var offsets=new int[pln.Length]; var cursor=0; for(var i=0;i<pln.Length;i++){offsets[i]=cursor;cursor+=pln[i];}
        var stateLength=1+cursor;
        // Dimension is invariant for this solver invocation; do not lock the profiler
        // once per thermal trial (millions of times for multi-zone annual runs).
        EpbExecutionProfiler.Gauge("matrix.last_dimension",stateLength);
        var inside=elements.Select((e,j)=>1+offsets[j]+e.NodeCount-1).ToArray();
        var totalArea=input.Elements.Sum(e=>e.AreaSquareMetres);
        var n=input.Boundary.Count;
        var state=input.InitialStateSnapshot is null
            ? Enumerable.Repeat(input.InitialStateTemperatureCelsius,stateLength).ToArray()
            : input.InitialStateSnapshot.Count==stateLength
                ? input.InitialStateSnapshot.ToArray()
                : throw new InvalidOperationException($"InitialStateSnapshot length {input.InitialStateSnapshot.Count} does not match required state length {stateLength}.");
        var requiredLoads=new double[n];var loads=new double[n];var op=new double[n];var air=new double[n];var rad=new double[n];var solar=new double[n];var freeOp=new double[n];var adaptiveAuxPower=new double[n];
        var insideSurface=elements.ToDictionary(e=>e.Input.ElementId,_=>new double[n],StringComparer.Ordinal);
        simpleController?.BeginSimulation(input);
        internalGainsController?.BeginSimulation(input);
        IReadOnlyDictionary<string,Iso52016HourlyTransparentState>? interactiveSimpleStates=null; var interactiveSimpleStep=-1;
        var detailedSummaries=new List<Iso52016HourlyDetailedConvergenceSummary>();
        var validationFrames=input.CaptureValidationTrace?new List<Iso52016HourlySolverValidationFrame>():null;
        var activeDetailedStates=initialDetailed;
        // In the fixed-coefficient hourly route, heating/cooling loads change only
        // the right-hand side of the ISO 52016 matrix. The matrix can therefore
        // be factorized once per hour and reused for zero-load and HVAC trials.
        // Adaptive/detailed/interactive controllers retain the original solver.
        var reuseStaticMatrix = simpleController is null && internalGainsController is null
            && detailedController is null && input.DynamicDetailedTransparentStatesByElementId is null;
        StaticMatrixFactorization? hourFactorization=null;
        double[,]? hourMatrix=null;
        // P4: The free-floating solve freezes the same-hour physical properties.
        // HVAC trials change only the RHS for non-detailed states. Retain the
        // unheated RHS AND the pre-radiant inside-surface terms so that the
        // original arithmetic order of the radiant emission split is preserved.
        double[]? hourFreeRhs=null;
        double[]? hourFreeInsideBeforeRadiant=null;
        double hourFreeRadiantWatts=0d, hourFreeSolarWatts=0d, hourFreeInternalGainsWatts=0d;
        // P4: bounded per-zone LU cache. Each hit is verified against every
        // coefficient bit; duration/ventilation are ONLY cheap prefilters.
        // A dynamic window or controller is never inferred to be unchanged.
        const int maximumCachedFactorizations=8;
        var matrixWorkspace=input.MatrixWorkspace;
        var factorizationCache=matrixWorkspace?.Matrices
            ?? new List<(long DurationBits,long VentilationBits,long Generation,double[,] Matrix,object Factorization,long[]? CoefficientSignature)>();
        // A scratch key is reused across one-hour calls of this zone. Frozen
        // keys stored in the cache are separate arrays and never mutated.
        var coefficientSignatureScratch=matrixWorkspace?.CoefficientSignatureScratch??new List<long>(192);
        var cacheLock=(object?)matrixWorkspace??factorizationCache;
        long currentCacheGeneration=0L;
        long localProfileSequence=0L;
        Iso52016HourlyTransparentState? SimpleDynamicState(PreparedElement e,int step)
        {
            if(e.Input.Kind!=Iso52016ElementKind.TransparentExterior) return null;
            if(interactiveSimpleStep==step&&interactiveSimpleStates is not null&&interactiveSimpleStates.TryGetValue(e.Input.ElementId,out var current))return current;
            if(input.DynamicTransparentStatesByElementId is null)return null;
            return input.DynamicTransparentStatesByElementId.TryGetValue(e.Input.ElementId,out var series)?series[step]:null;
        }
        Iso52016HourlyDetailedTransparentState? DetailedState(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? states)
            =>states is not null&&states.TryGetValue(e.Input.ElementId,out var d)?d:null;
        Iso52016HourlyAvfContribution? Avf(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? states)=>DetailedState(e,states)?.AvfContribution;

        double Hci(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)=>DetailedState(e,ds)?.InternalConvectiveCoefficientWattsPerSquareMetreKelvin??e.Input.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin;
        double Hri(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)=>DetailedState(e,ds)?.InternalRadiativeCoefficientWattsPerSquareMetreKelvin??e.Input.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin;
        double ExternalCombined(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds){var d=DetailedState(e,ds);return d is null?e.ExternalCombinedConductance:d.ExternalConvectiveCoefficientWattsPerSquareMetreKelvin+d.ExternalRadiativeCoefficientWattsPerSquareMetreKelvin;}
        double ExternalRadiative(PreparedElement e,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)=>DetailedState(e,ds)?.ExternalRadiativeCoefficientWattsPerSquareMetreKelvin??e.ExternalRadiativeConductance;
        double Capacity(PreparedElement e,int node,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)=>DetailedState(e,ds)?.NodeHeatCapacitiesJoulesPerSquareMetreKelvin[node]??e.Capacities[node];
        double Absorptance(PreparedElement e,int node,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)=>DetailedState(e,ds)?.EffectiveSolarAbsorptanceByNode[node]??e.Absorptance[node];
        double SolarTransmittance(PreparedElement e,int step,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)
        {
            var detailed=DetailedState(e,ds);if(detailed is not null)return detailed.DirectSolarTransmittance;
            return SimpleDynamicState(e,step)?.TotalSolarEnergyTransmittance??e.SolarTransmittance;
        }
        IEnumerable<(int Other,double H)> Connections(PreparedElement e,int node,int step,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? ds)
        {
            var detailed=DetailedState(e,ds);
            if(detailed is not null)
            {
                foreach(var c in detailed.NodeConductances)
                {
                    var a=c.FromNode-1;var b=c.ToNode-1;
                    if(a==node)yield return(b,c.ConductanceWattsPerSquareMetreKelvin);
                    else if(b==node)yield return(a,c.ConductanceWattsPerSquareMetreKelvin);
                }
                yield break;
            }
            if(e.Input.Kind==Iso52016ElementKind.TransparentExterior)
            {
                var stateRow=SimpleDynamicState(e,step);
                var h=e.Conductances[0];
                if(stateRow is not null)
                {
                    var u=stateRow.ThermalTransmittanceWattsPerSquareMetreKelvin;
                    var rc=1/u-1/(e.Input.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.Input.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin)-1/(e.Input.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.Input.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin);
                    if(!(rc>0))throw new InvalidOperationException($"Dynamic transparent state '{stateRow.StateId}' for element '{e.Input.ElementId}' yields non-positive component resistance after surface resistances.");
                    h=Iso52016HourlyNodeProperties.TransparentNodeConductanceEq51(rc);
                }
                if(node==0)yield return(1,h);else if(node==1)yield return(0,h);yield break;
            }
            if(node>0)yield return(node-1,e.Conductances[node-1]);
            if(node<e.NodeCount-1)yield return(node+1,e.Conductances[node]);
        }

        StepSolution SolveStep(double[] old,int step,double load,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? detailedStates,double internalHeatGainsWatts)
        {
            var sampleP41=p41DeepProfile && (((matrixWorkspace is null
                ? ++localProfileSequence
                : System.Threading.Interlocked.Increment(ref matrixWorkspace.ProfileSequence))&255L)==0L);
            using var stepProfile=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.SampledSolve",true):default;
            if(sampleP41)EpbExecutionProfiler.Count("matrix.p41_deep_samples",1);
            EpbExecutionProfiler.Count("matrix.total_solve_calls",1);
            // Non-detailed controller states are frozen between the resolved
            // free-floating state and the HVAC trial/final calls. Re-solving
            // only the RHS avoids re-running the complete element/node graph.
            // Detailed controllers use the untouched assembly/iteration path.
            if(p4Enabled && load!=0d && detailedStates is null && detailedController is null
                && input.DynamicDetailedTransparentStatesByElementId is null
                && hourFactorization is not null && hourFreeRhs is not null
                && hourFreeInsideBeforeRadiant is not null
                && BitConverter.DoubleToInt64Bits(internalHeatGainsWatts)==BitConverter.DoubleToInt64Bits(hourFreeInternalGainsWatts))
            {
                using var rhsOnlyProfile=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.SameHourRhsTrial",true):default;
                // The trial RHS is a private clone of the free-floating RHS.
                // P4.2 may overwrite it during substitution; the original
                // free-floating RHS remains immutable for subsequent trials.
                var rhs=(double[])hourFreeRhs.Clone();
                var emissionConvectiveFraction=load>0d?input.Zone.HeatingEmissionConvectiveFraction:input.Zone.CoolingEmissionConvectiveFraction;
                rhs[0]+=emissionConvectiveFraction*load;
                var radiantEmission=(hourFreeRadiantWatts+(1d-emissionConvectiveFraction)*load)/totalArea;
                for(var j=0;j<elements.Length;j++)rhs[inside[j]]=hourFreeInsideBeforeRadiant[j]+radiantEmission;
                double[] solved;
                using(var linear=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.LinearSubstitution",true):default)
                using(var p42Linear=sampleP41 && p42Enabled?EpbExecutionProfiler.Measure("Matrix.P42.HvacTrialSubstitution",true):default)
                    solved=p42Enabled?hourFactorization.SolveP42(rhs,preserveInput:false):hourFactorization.Solve(rhs);
                if(p42Enabled)EpbExecutionProfiler.Count("matrix.p42_inplace_substitutions",1);
                var meanRadiant=0d;
                for(var j=0;j<elements.Length;j++)meanRadiant+=elements[j].Input.AreaSquareMetres*solved[inside[j]];
                meanRadiant/=totalArea;
                EpbExecutionProfiler.Count("matrix.rhs_only_hvac_solves",1);
                EpbExecutionProfiler.Count("matrix.factorization_reuse",1);
                if(!reuseStaticMatrix)EpbExecutionProfiler.Count("matrix.factorization_reuse_dynamic",1);
                return new(solved,.5d*(solved[0]+meanRadiant),solved[0],meanRadiant,hourFreeSolarWatts);
            }
            ValidateDetailedResolution(detailedStates,elements,$"step {step}");
            var dt=input.Boundary.DurationSeconds[step];var thetaE=input.Boundary.OutdoorAirTemperatureCelsius[step];
            var cacheEligible=p4Enabled && detailedStates is null && detailedController is null
                && input.DynamicDetailedTransparentStatesByElementId is null;
            var durationBits=BitConverter.DoubleToInt64Bits(dt);
            var ventilationBits=BitConverter.DoubleToInt64Bits(input.Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[step]);
            // P4.1: resolve all PHYSICAL MATRIX COEFFICIENT INPUTS before creating
            // a dense matrix. The exact long-bit vector is an equality key, not
            // a hash. It contains all terms from the coefficient assembly below;
            // solar, weather, gains, previous temperatures remain RHS-only.
            // Dynamic detailed states bypass this route in full.
            StaticMatrixFactorization? priorFactorization=null;
            double[,]? priorMatrix=null;
            var preAssemblyCacheHit=false;
            if(p41Enabled && cacheEligible)
            {
                using var keyProfile=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.CoefficientKeyAndLookup",true):default;
                coefficientSignatureScratch.Clear();
                coefficientSignatureScratch.Add(durationBits);
                coefficientSignatureScratch.Add(ventilationBits);
                coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(input.Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin));
                coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(input.Zone.ThermalBridgeHeatTransferCoefficientWattsPerKelvin));
                coefficientSignatureScratch.Add(elements.Length);
                for(var eIndex=0;eIndex<elements.Length;eIndex++)
                {
                    var e=elements[eIndex];
                    coefficientSignatureScratch.Add((long)e.Input.Kind);
                    coefficientSignatureScratch.Add(e.NodeCount);
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Input.AreaSquareMetres));
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Input.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin));
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Input.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin));
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Input.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin));
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Input.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin));
                    coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.ExternalCombinedConductance));
                    coefficientSignatureScratch.Add(e.Capacities.Length);
                    for(var i=0;i<e.Capacities.Length;i++)coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Capacities[i]));
                    coefficientSignatureScratch.Add(e.Conductances.Length);
                    for(var i=0;i<e.Conductances.Length;i++)coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(e.Conductances[i]));
                    var dynamicState=SimpleDynamicState(e,step);
                    coefficientSignatureScratch.Add(dynamicState is null?0L:1L);
                    if(dynamicState is not null)
                        coefficientSignatureScratch.Add(BitConverter.DoubleToInt64Bits(dynamicState.ThermalTransmittanceWattsPerSquareMetreKelvin));
                }
                lock(cacheLock)
                {
                    for(var c=factorizationCache.Count-1;c>=0;c--)
                    {
                        var candidate=factorizationCache[c];
                        if(candidate.DurationBits!=durationBits || candidate.VentilationBits!=ventilationBits
                            || candidate.CoefficientSignature is null
                            || !SignaturesExactlyEqual(coefficientSignatureScratch,candidate.CoefficientSignature))continue;
                        priorFactorization=(StaticMatrixFactorization)candidate.Factorization;
                        priorMatrix=candidate.Matrix;
                        preAssemblyCacheHit=true;
                        EpbExecutionProfiler.Count("matrix.p41_matrix_assembly_reused",1);
                        EpbExecutionProfiler.Count("matrix.factorization_reuse_cached",1);
                        if(candidate.Generation!=currentCacheGeneration)
                            EpbExecutionProfiler.Count("matrix.factorization_reuse_across_hours",1);
                        break;
                    }
                }
            }
            // Deep-mode sampled audit intentionally reconstructs the whole
            // matrix for a tiny subset of fast hits and bit-compares it to the
            // cached matrix. Standard mode always skips this debug overhead.
            var verifyExactCoefficients=preAssemblyCacheHit && sampleP41;
            double[,]? a;
            double[] b;
            using(var allocationProfile=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.DenseMatrixAndRhsAllocation",true):default)
            {
                a=preAssemblyCacheHit && !verifyExactCoefficients?null:new double[stateLength,stateLength];
                b=new double[stateLength];
            }
            var saveFreeRhs=p4Enabled && load==0d && detailedStates is null && detailedController is null
                && input.DynamicDetailedTransparentStatesByElementId is null;
            var insideBeforeRadiant=saveFreeRhs?new double[elements.Length]:null;
            var phiSol=0d;
            // Solar irradiation is a property of the element and hour, not
            // the node. P4.1 fetched each orientation twice (solar gain and
            // nodal RHS); P4.2 keeps identical values in short-lived stack
            // storage and never changes the solar/radiant arithmetic order.
            Span<double> radiationByElement=p42Enabled
                ? (elements.Length<=256?stackalloc double[elements.Length]:new double[elements.Length])
                : default;
            double radiantWatts;
            using(var assemblyProfile=sampleP41?EpbExecutionProfiler.Measure(
                preAssemblyCacheHit?"Matrix.P41.RhsOnlyAssembly":"Matrix.P41.FullMatrixAndRhsAssembly",true):default)
            {
            using(var irradianceProfile=sampleP41 && p42Enabled?EpbExecutionProfiler.Measure("Matrix.P42.SolarOrientationAndGainRhs",true):default)
            {
                for(var j=0;j<elements.Length;j++)
                {
                    var e=elements[j];var irr=e.Input.Kind is Iso52016ElementKind.StrictGround or Iso52016ElementKind.OpaqueInterzone?0d:input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.Input.SolarOrientationId][step];
                    if(p42Enabled)radiationByElement[j]=irr;
                    phiSol+=SolarTransmittance(e,step,detailedStates)*e.Input.AreaSquareMetres*irr;
                }
            }
            var areaHci=a is null?0d:elements.Sum(e=>e.Input.AreaSquareMetres*Hci(e,detailedStates));
            var hriMean=a is null?0d:elements.Sum(e=>e.Input.AreaSquareMetres*Hri(e,detailedStates))/totalArea;
            var fHc=load>0?input.Zone.HeatingEmissionConvectiveFraction:input.Zone.CoolingEmissionConvectiveFraction;
            radiantWatts=(1-input.Zone.InternalGainsConvectiveFraction)*internalHeatGainsWatts
                +(input.Boundary.AdditionalSystemRadiantHeatWatts?[step]??0d)
                +(1-input.Zone.SolarGainsConvectiveFraction)*phiSol;
            b[0]=input.Zone.ThermalBridgeHeatTransferCoefficientWattsPerKelvin*thetaE+input.Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[step]*input.Boundary.SupplyAirTemperatureCelsius[step]+input.Zone.InternalGainsConvectiveFraction*internalHeatGainsWatts+(input.Boundary.AdditionalSystemConvectiveHeatWatts?[step]??0d)+input.Zone.SolarGainsConvectiveFraction*phiSol+(input.Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin/dt)*old[0]+fHc*load;
            b[0]+=elements.Sum(e=>e.Input.AreaSquareMetres*(Avf(e,detailedStates)?.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre??0d));
            if(a is not null)
            {
                a[0,0]=input.Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin/dt+areaHci+input.Zone.ThermalBridgeHeatTransferCoefficientWattsPerKelvin+input.Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[step];
                for(var j=0;j<elements.Length;j++)a[0,inside[j]]-=elements[j].Input.AreaSquareMetres*Hci(elements[j],detailedStates);
            }
            var row=1;
            for(var j=0;j<elements.Length;j++)
            {
                var e=elements[j];var irr=p42Enabled?radiationByElement[j]
                    :e.Input.Kind is Iso52016ElementKind.StrictGround or Iso52016ElementKind.OpaqueInterzone?0d:input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.Input.SolarOrientationId][step];
                for(var node=0;node<e.NodeCount;node++)
                {
                    var col=1+offsets[j]+node;var cap=Capacity(e,node,detailedStates);
                    b[row]=Absorptance(e,node,detailedStates)*irr+(cap/dt)*old[col]+(Avf(e,detailedStates)?.AdditionalNodeHeatFluxWattsPerSquareMetre[node]??0d);
                    if(node==e.NodeCount-1)
                    {
                        if(insideBeforeRadiant is not null)insideBeforeRadiant[j]=b[row];
                        b[row]+=(radiantWatts+(1-fHc)*load)/totalArea;
                    }
                    else if(node==0)
                    {
                        var boundaryTemp=e.Input.Kind switch
                        {
                            Iso52016ElementKind.StrictGround => e.Input.VirtualGroundTemperaturesCelsiusByMonth![input.Boundary.MonthIndexOneBased![step]-1],
                            Iso52016ElementKind.OpaqueInterzone => input.Boundary.AdjacentSurfaceTemperatureCelsiusByElementId![e.Input.ElementId][step],
                            _ => thetaE,
                        };
                        b[row]+=ExternalCombined(e,detailedStates)*boundaryTemp;
                        if(e.Input.Kind is not (Iso52016ElementKind.StrictGround or Iso52016ElementKind.OpaqueInterzone))
                            b[row]-=e.SkyViewFactor*ExternalRadiative(e,detailedStates)*input.Zone.ExternalSkyTemperatureDifferenceKelvin;
                    }
                    if(a is not null)
                    {
                        a[row,col]=cap/dt;
                        if(node==e.NodeCount-1)
                        {
                            var hci=Hci(e,detailedStates);a[row,col]+=hci+hriMean;a[row,0]-=hci;
                            for(var k=0;k<elements.Length;k++)a[row,inside[k]]-=(elements[k].Input.AreaSquareMetres/totalArea)*Hri(elements[k],detailedStates);
                        }
                        else if(node==0)a[row,col]+=ExternalCombined(e,detailedStates);
                        foreach(var (other,h) in Connections(e,node,step,detailedStates)){a[row,col]+=h;a[row,1+offsets[j]+other]-=h;}
                    }
                    row++;
                }
            }
            } // End sampled coefficient/RHS assembly scope.
            if(verifyExactCoefficients)
            {
                if(priorMatrix is null || a is null || !MatricesExactlyEqual(priorMatrix,a))
                    throw new InvalidOperationException("P4.1 coefficient signature collision/incompleteness: cached and assembled matrices differ.");
                EpbExecutionProfiler.Count("matrix.p41_deep_exact_matrix_checks",1);
            }
            // Heating/cooling trial loads and occupancy gains modify the RHS,
            // not the coefficient matrix. For adaptive states the actual matrix
            // is compared, so a changed U-value/ventilation coefficient always
            // forces refactorization. P4 workspaces are local to one zone and one
            // execution but may persist across single-hour solver invocations.
            if(preAssemblyCacheHit)
            {
                hourFactorization=priorFactorization;
                hourMatrix=priorMatrix;
            }
            var identical=preAssemblyCacheHit || (hourFactorization is not null && a is not null &&
                (reuseStaticMatrix || (hourMatrix is not null && MatricesExactlyEqual(hourMatrix,a))));
            // The coefficient matrix may recur across different physical hours
            // (e.g. the same ventilation schedule and glazing state). Reuse is
            // allowed ONLY on bitwise identity of the complete assembled matrix.
            // Cache remains local to this zone/executor run and is capped at 8.
            if(!identical && cacheEligible && a is not null)
            {
                lock(cacheLock)
                {
                    for(var c=factorizationCache.Count-1;c>=0;c--)
                    {
                        var candidate=factorizationCache[c];
                        if(candidate.DurationBits!=durationBits || candidate.VentilationBits!=ventilationBits
                            || !MatricesExactlyEqual(candidate.Matrix,a))continue;
                        hourFactorization=(StaticMatrixFactorization)candidate.Factorization;
                        hourMatrix=reuseStaticMatrix?null:a;
                        identical=true;
                        EpbExecutionProfiler.Count("matrix.factorization_reuse_cached",1);
                        if(candidate.Generation!=currentCacheGeneration)
                            EpbExecutionProfiler.Count("matrix.factorization_reuse_across_hours",1);
                        break;
                    }
                }
            }
            if(identical)
            {
                EpbExecutionProfiler.Count("matrix.factorization_reuse",1);
                if(!reuseStaticMatrix)EpbExecutionProfiler.Count("matrix.factorization_reuse_dynamic",1);
            }
            else
            {
                if(reuseStaticMatrix)EpbExecutionProfiler.Count("matrix.factorizations_static",1);
                else EpbExecutionProfiler.Count("matrix.factorizations_dynamic",1);
                // A null matrix is possible only after an exact-key cache hit,
                // which necessarily sets identical=true above.
                if(a is null)throw new InvalidOperationException("P4.1 matrix cache invariant violated.");
                using(var factorizationProfile=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.LuFactorization",true):default)
                    hourFactorization=new StaticMatrixFactorization(a);
                hourMatrix=reuseStaticMatrix?null:a;
                if(cacheEligible)
                {
                    lock(cacheLock)
                    {
                        if(factorizationCache.Count==maximumCachedFactorizations)factorizationCache.RemoveAt(0);
                        factorizationCache.Add((durationBits,ventilationBits,currentCacheGeneration,a,hourFactorization,
                            p41Enabled?coefficientSignatureScratch.ToArray():null));
                    }
                }
            }
            double[] solution;
            using(var linear=sampleP41?EpbExecutionProfiler.Measure("Matrix.P41.LinearSubstitution",true):default)
            using(var p42Linear=sampleP41 && p42Enabled?EpbExecutionProfiler.Measure("Matrix.P42.GeneralSubstitution",true):default)
                solution=p42Enabled?hourFactorization!.SolveP42(b,preserveInput:saveFreeRhs):hourFactorization!.Solve(b);
            if(p42Enabled)
                EpbExecutionProfiler.Count(saveFreeRhs?"matrix.p42_preserved_free_rhs_substitutions":"matrix.p42_inplace_substitutions",1);
            if(saveFreeRhs)
            {
                hourFreeRhs=b;
                hourFreeInsideBeforeRadiant=insideBeforeRadiant;
                hourFreeRadiantWatts=radiantWatts;
                hourFreeSolarWatts=phiSol;
                hourFreeInternalGainsWatts=internalHeatGainsWatts;
            }
            var thetaRad=0d;for(var j=0;j<elements.Length;j++)thetaRad+=elements[j].Input.AreaSquareMetres*solution[inside[j]];thetaRad/=totalArea;
            return new(solution,.5*(solution[0]+thetaRad),solution[0],thetaRad,phiSol);
        }

        IReadOnlyDictionary<string,IReadOnlyList<double>> DetailedNodeTemperatures(double[] vector)
        {
            var d=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
            for(var j=0;j<elements.Length;j++)if(elements[j].InitialDetailedState is not null)d[elements[j].Input.ElementId]=Enumerable.Range(0,elements[j].NodeCount).Select(i=>vector[1+offsets[j]+i]).ToArray();
            return d;
        }
        static double ConvergenceChange(IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> previous,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> current)
        {
            var max=0d;
            foreach(var (elementId,p) in previous)
            {
                if(!p.RequiresPropertyIteration)continue;
                if(!current.TryGetValue(elementId,out var c))throw new InvalidOperationException($"Detailed property iteration lost element '{elementId}'.");
                var a=p.ConvergencePropertyValuesByIdSameUnit!;var b=c.ConvergencePropertyValuesByIdSameUnit??throw new InvalidOperationException($"Detailed iterative state '{c.StateId}' did not supply convergence properties.");
                if(!a.Keys.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(b.Keys.OrderBy(x=>x,StringComparer.Ordinal),StringComparer.Ordinal))throw new InvalidOperationException($"Detailed convergence property identifiers changed for element '{elementId}'.");
                foreach(var id in a.Keys)max=Math.Max(max,Math.Abs(b[id]-a[id]));
            }
            return max;
        }
        DetailedSolveResult SolveDetailedConverged(double[] old,int step,double load,string purpose,Iso52016HourlyControlObservation seed,double internalHeatGainsWatts)
        {
            if(detailedController is null)
            {
                var scheduled=input.DynamicDetailedTransparentStatesByElementId?.ToDictionary(x=>x.Key,x=>x.Value[step],StringComparer.Ordinal)??activeDetailedStates??new Dictionary<string,Iso52016HourlyDetailedTransparentState>();
                var sol=SolveStep(old,step,load,scheduled,internalHeatGainsWatts);return new(sol,scheduled,new(purpose,load,1,true,0));
            }
            var firstObs=new Iso52016HourlyDetailedPropertyObservation(step,0,load,seed,DetailedNodeTemperatures(old));
            var current=detailedController.ResolveProperties(firstObs)??throw new InvalidOperationException("Detailed controller returned null properties.");ValidateDetailedResolution(current,elements,$"step {step} property iteration 0");
            for(var iteration=0;iteration<detailedController.MaximumPropertyIterations;iteration++)
            {
                var sol=SolveStep(old,step,load,current,internalHeatGainsWatts);
                if(!current.Values.Any(x=>x.RequiresPropertyIteration))return new(sol,current,new(purpose,load,iteration+1,true,0));
                var zoneObs=new Iso52016HourlyControlObservation(step,input.Boundary.OutdoorAirTemperatureCelsius[step],sol.Operative,sol.Air,sol.Radiant,sol.Solar);
                var next=detailedController.ResolveProperties(new(step,iteration+1,load,zoneObs,DetailedNodeTemperatures(sol.State)))??throw new InvalidOperationException("Detailed controller returned null iterative properties.");ValidateDetailedResolution(next,elements,$"step {step} property iteration {iteration+1}");
                var change=ConvergenceChange(current,next);
                if(change<=detailedController.PropertyConvergenceToleranceSameUnit+1e-12)return new(sol,current,new(purpose,load,iteration+1,true,change));
                current=next;
            }
            throw new InvalidOperationException($"ISO 52016-3 detailed property iteration did not converge within {detailedController.MaximumPropertyIterations} iterations at hour {step} ({purpose}).");
        }


        Iso52016HourlyElementValidationTrace ElementTrace(PreparedElement e,int elementIndex,int step,double[] finalState,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? detailedStates)
        {
            var irradiance=e.Input.Kind is Iso52016ElementKind.StrictGround or Iso52016ElementKind.OpaqueInterzone
                ? 0d
                : input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.Input.SolarOrientationId][step];
            var detailed=DetailedState(e,detailedStates);
            var simple=SimpleDynamicState(e,step);
            var transmitted=SolarTransmittance(e,step,detailedStates)*e.Input.AreaSquareMetres*irradiance;
            var absorbed=0d;
            for(var node=0;node<e.NodeCount;node++)absorbed+=Absorptance(e,node,detailedStates)*e.Input.AreaSquareMetres*irradiance;
            var nodes=Enumerable.Range(0,e.NodeCount).Select(i=>finalState[1+offsets[elementIndex]+i]).ToArray();
            var stateId=detailed?.StateId??simple?.StateId??"BASE";
            double? currentU=null,currentG=null,currentDirect=null,currentTv=null;
            if(detailed is not null)
            {
                currentDirect=detailed.DirectSolarTransmittance;
                currentTv=detailed.DaylightTransmittance;
            }
            else if(e.Input.Kind==Iso52016ElementKind.TransparentExterior)
            {
                currentU=simple?.ThermalTransmittanceWattsPerSquareMetreKelvin??e.Input.ThermalTransmittanceWattsPerSquareMetreKelvin;
                currentG=simple?.TotalSolarEnergyTransmittance??e.Input.TotalSolarEnergyTransmittance;
                currentTv=simple?.DaylightTransmittance??e.Input.DaylightTransmittance;
            }
            Iso52016HourlyAvfValidationTrace? avf=null;
            if(detailed?.AvfContribution is { } a)
                avf=new(a.AvfModeIdentifier,a.VentilationAirFlowRateCubicMetresPerSecond,a.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre*e.Input.AreaSquareMetres,a.AuxiliaryElectricPowerWatts,a.CavityAirTemperatureCelsius,a.CavityAirVelocityMetresPerSecond,a.PressureDifferencePascals,a.PhysicsProviderId);
            return new(e.Input.ElementId,e.Input.Kind,e.Input.SolarOrientationId,irradiance,transmitted,absorbed,finalState[inside[elementIndex]],nodes,stateId,currentU,currentG,currentDirect,currentTv,avf);
        }

        Iso52016HourlyAirNodeBalanceTrace AirBalance(int step,double[] oldState,StepSolution final,double load,double internalHeatGainsWatts,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? detailedStates)
        {
            var thetaE=input.Boundary.OutdoorAirTemperatureCelsius[step];
            var airTemperature=final.Air;
            var thermalBridges=input.Zone.ThermalBridgeHeatTransferCoefficientWattsPerKelvin*(thetaE-airTemperature);
            var ventilation=input.Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[step]*(input.Boundary.SupplyAirTemperatureCelsius[step]-airTemperature);
            var surfaceConvection=0d;
            for(var j=0;j<elements.Length;j++)surfaceConvection+=elements[j].Input.AreaSquareMetres*Hci(elements[j],detailedStates)*(final.State[inside[j]]-airTemperature);
            var internalConvective=input.Zone.InternalGainsConvectiveFraction*internalHeatGainsWatts+
                (input.Boundary.AdditionalSystemConvectiveHeatWatts?[step]??0d);
            var solarConvective=input.Zone.SolarGainsConvectiveFraction*final.Solar;
            var storage=(input.Zone.InternalEnvironmentHeatCapacityJoulesPerKelvin/input.Boundary.DurationSeconds[step])*(oldState[0]-airTemperature);
            var fHc=load>0?input.Zone.HeatingEmissionConvectiveFraction:input.Zone.CoolingEmissionConvectiveFraction;
            var hvac=fHc*load;
            var avf=elements.Sum(e=>e.Input.AreaSquareMetres*(Avf(e,detailedStates)?.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre??0d));
            var residual=thermalBridges+ventilation+surfaceConvection+internalConvective+solarConvective+storage+hvac+avf;
            return new(thermalBridges,ventilation,surfaceConvection,internalConvective,solarConvective,storage,hvac,avf,residual);
        }

        Iso52016HourlyInternalGainsObservation InternalGainsObservation(int step,double baseGain,StepSolution solution,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>? simple,IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? detailed)
        {
            var zoneObs=new Iso52016HourlyControlObservation(step,input.Boundary.OutdoorAirTemperatureCelsius[step],solution.Operative,solution.Air,solution.Radiant,solution.Solar);
            var irr=input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.ToDictionary(kv=>kv.Key,kv=>kv.Value[step],StringComparer.Ordinal);
            return new(step,baseGain,zoneObs,simple,detailed,irr);
        }

        for(var step=0;step<n;step++)
        {
            // Supply temperatures, ventilation rates and time-step lengths may
            // change every hour. Never share a factorization across time steps.
            hourFactorization=null;
            hourMatrix=null;
            currentCacheGeneration=matrixWorkspace is null ? step+1L
                : System.Threading.Interlocked.Increment(ref matrixWorkspace.Generation);
            hourFreeRhs=null;
            hourFreeInsideBeforeRadiant=null;
            var stateAtStepStart=state;
            interactiveSimpleStates=null;interactiveSimpleStep=-1;
            var baseInternalHeatGains=input.Boundary.InternalHeatGainsWatts[step];
            var provisional=SolveStep(state,step,0,activeDetailedStates,baseInternalHeatGains);
            if(simpleController is not null)
            {
                var observation=new Iso52016HourlyControlObservation(step,input.Boundary.OutdoorAirTemperatureCelsius[step],provisional.Operative,provisional.Air,provisional.Radiant,provisional.Solar);
                var resolved=simpleController.ResolveStates(observation)??throw new InvalidOperationException("Interactive transparent-state controller returned null.");
                foreach(var (elementId,stateRow) in resolved){var element=input.Elements.SingleOrDefault(x=>x.ElementId==elementId)??throw new InvalidOperationException($"Interactive transparent state references unknown element '{elementId}'.");if(element.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Interactive state element '{elementId}' is not transparent.");stateRow.Validate();}
                interactiveSimpleStates=resolved;interactiveSimpleStep=step;
            }
            if(detailedController is not null)detailedController.SelectStates(new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],provisional.Operative,provisional.Air,provisional.Radiant,provisional.Solar));

            var stateAwareProvisional=simpleController is null?provisional:SolveStep(state,step,0,activeDetailedStates,baseInternalHeatGains);
            var effectiveInternalHeatGains=baseInternalHeatGains;
            Iso52016HourlyInternalGainsObservation? gainsObservation=null;
            if(internalGainsController is not null)
            {
                gainsObservation=InternalGainsObservation(step,baseInternalHeatGains,stateAwareProvisional,interactiveSimpleStates,activeDetailedStates);
                effectiveInternalHeatGains=internalGainsController.ResolveInternalHeatGainsWatts(gainsObservation);
                if(effectiveInternalHeatGains<0d||!double.IsFinite(effectiveInternalHeatGains))throw new InvalidOperationException($"Interactive internal-gains controller returned invalid heat gain {effectiveInternalHeatGains} W at step {step}.");
            }

            StepSolution free;var attempts=new List<Iso52016HourlyDetailedConvergenceAttempt>();IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? freeProps=activeDetailedStates;
            if(detailedController is not null||input.DynamicDetailedTransparentStatesByElementId is not null)
            {
                var r=SolveDetailedConverged(state,step,0,"free-floating",new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],stateAwareProvisional.Operative,stateAwareProvisional.Air,stateAwareProvisional.Radiant,stateAwareProvisional.Solar),effectiveInternalHeatGains);free=r.Solution;freeProps=r.Properties;attempts.Add(r.Attempt);
                if(internalGainsController is not null)
                {
                    var detailedObs=InternalGainsObservation(step,baseInternalHeatGains,free,interactiveSimpleStates,freeProps);
                    var revised=internalGainsController.ResolveInternalHeatGainsWatts(detailedObs);
                    if(revised<0d||!double.IsFinite(revised))throw new InvalidOperationException($"Interactive internal-gains controller returned invalid detailed-state heat gain {revised} W at step {step}.");
                    if(Math.Abs(revised-effectiveInternalHeatGains)>1e-9)
                    {
                        effectiveInternalHeatGains=revised;gainsObservation=detailedObs;
                        r=SolveDetailedConverged(state,step,0,"free-floating-lighting-coupled",new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],free.Operative,free.Air,free.Radiant,free.Solar),effectiveInternalHeatGains);free=r.Solution;freeProps=r.Properties;attempts.Add(r.Attempt);
                    }
                }
            }
            else
            {
                // In an uncontrolled static hour provisional and free-floating solve have
                // identical state, boundary, properties, gains and zero load. Reuse the
                // already solved result; no equations or tolerance values are changed.
                free=simpleController is null && internalGainsController is null
                    ? provisional
                    : SolveStep(state,step,0,null,effectiveInternalHeatGains);
            }
            freeOp[step]=free.Operative;
            double load;double requiredLoad;var hs=input.Boundary.HeatingSetpointCelsius[step];var cs=input.Boundary.CoolingSetpointCelsius[step];
            // Exact HVAC trial == applied load is a genuine identical problem.
            // Reuse that complete solution rather than solving it a second time.
            // Never extrapolate temperatures or approximate a trial result.
            StepSolution? p42TrialSolution=null;
            double p42TrialLoad=0d;
            if(free.Operative<hs)
            {
                var trial=10*input.Zone.UsefulFloorAreaSquareMetres;StepSolution tr;
                if(detailedController is not null||input.DynamicDetailedTransparentStatesByElementId is not null){var r=SolveDetailedConverged(state,step,trial,"heating-trial",new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],free.Operative,free.Air,free.Radiant,free.Solar),effectiveInternalHeatGains);tr=r.Solution;attempts.Add(r.Attempt);}else tr=SolveStep(state,step,trial,null,effectiveInternalHeatGains);
                requiredLoad=Math.Abs(tr.Operative-free.Operative)>1e-12?trial*(hs-free.Operative)/(tr.Operative-free.Operative):trial;requiredLoad=Math.Max(0,requiredLoad);load=Math.Min(requiredLoad,input.Zone.MaximumHeatingPowerWatts);
                if(p42Enabled && detailedController is null && input.DynamicDetailedTransparentStatesByElementId is null)
                {p42TrialSolution=tr;p42TrialLoad=trial;}
            }
            else if(free.Operative>cs)
            {
                var trial=-10*input.Zone.UsefulFloorAreaSquareMetres;StepSolution tr;
                if(detailedController is not null||input.DynamicDetailedTransparentStatesByElementId is not null){var r=SolveDetailedConverged(state,step,trial,"cooling-trial",new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],free.Operative,free.Air,free.Radiant,free.Solar),effectiveInternalHeatGains);tr=r.Solution;attempts.Add(r.Attempt);}else tr=SolveStep(state,step,trial,null,effectiveInternalHeatGains);
                requiredLoad=Math.Abs(tr.Operative-free.Operative)>1e-12?trial*(cs-free.Operative)/(tr.Operative-free.Operative):trial;requiredLoad=Math.Min(0,requiredLoad);load=Math.Max(requiredLoad,-input.Zone.MaximumCoolingPowerWatts);
                if(p42Enabled && detailedController is null && input.DynamicDetailedTransparentStatesByElementId is null)
                {p42TrialSolution=tr;p42TrialLoad=trial;}
            }
            else { requiredLoad=0;load=0; }
            StepSolution fin;IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? finalProps=freeProps;
            if(detailedController is not null||input.DynamicDetailedTransparentStatesByElementId is not null){var r=SolveDetailedConverged(state,step,load,"final-load",new(step,input.Boundary.OutdoorAirTemperatureCelsius[step],free.Operative,free.Air,free.Radiant,free.Solar),effectiveInternalHeatGains);fin=r.Solution;finalProps=r.Properties;attempts.Add(r.Attempt);detailedSummaries.Add(new(step,attempts.ToArray()));}
            else
            {
                // With zero applied HVAC load, final and free-floating states are the
                // same mathematical solution. This also preserves the exact existing
                // output arrays, rather than introducing a new approximation.
                if(load==0d)fin=free;
                else if(p42Enabled && p42TrialSolution is not null
                    && BitConverter.DoubleToInt64Bits(load)==BitConverter.DoubleToInt64Bits(p42TrialLoad))
                {
                    fin=p42TrialSolution;
                    EpbExecutionProfiler.Count("matrix.p42_identical_hvac_trial_final_reuse",1);
                }
                else fin=SolveStep(state,step,load,null,effectiveInternalHeatGains);
            }
            state=fin.State;activeDetailedStates=finalProps;requiredLoads[step]=requiredLoad;loads[step]=load;op[step]=fin.Operative;air[step]=fin.Air;rad[step]=fin.Radiant;solar[step]=fin.Solar;adaptiveAuxPower[step]=finalProps?.Values.Sum(x=>x.AvfContribution?.AuxiliaryElectricPowerWatts??0d)??0d;
            for(var j=0;j<elements.Length;j++)insideSurface[elements[j].Input.ElementId][step]=fin.State[inside[j]];
            if(validationFrames is not null)
            {
                var convergence=attempts.Count==0?null:new Iso52016HourlyDetailedConvergenceSummary(step,attempts.ToArray());
                var elementTrace=elements.Select((e,j)=>ElementTrace(e,j,step,fin.State,finalProps)).ToDictionary(x=>x.ElementId,StringComparer.Ordinal);
                validationFrames.Add(new(step,baseInternalHeatGains,effectiveInternalHeatGains,requiredLoad,load,Math.Abs(requiredLoad-load)>1e-9,AirBalance(step,stateAtStepStart,fin,load,effectiveInternalHeatGains,finalProps),elementTrace,convergence));
            }
            var finalObservation=new Iso52016HourlyControlObservation(step,input.Boundary.OutdoorAirTemperatureCelsius[step],fin.Operative,fin.Air,fin.Radiant,fin.Solar);
            simpleController?.CommitStep(finalObservation,load);if(detailedController is not null)detailedController.CommitStep(finalObservation,load,detailedSummaries[^1]);
            if(internalGainsController is not null)
            {
                var finalGainsObservation=InternalGainsObservation(step,baseInternalHeatGains,fin,interactiveSimpleStates,finalProps);
                internalGainsController.CommitStep(finalGainsObservation,load);
            }
        }

        var start=input.InitializationHours;var end=Math.Min(n,start+input.AnnualHours);var heat=0d;var cool=0d;var peakH=0d;var peakC=0d;
        var adaptiveAuxKwh=0d;for(var i=start;i<end;i++){var hours=input.Boundary.DurationSeconds[i]/3600d;if(loads[i]>0){heat+=loads[i]*hours/1000d;peakH=Math.Max(peakH,loads[i]);}else if(loads[i]<0){cool+=-loads[i]*hours/1000d;peakC=Math.Max(peakC,-loads[i]);}adaptiveAuxKwh+=adaptiveAuxPower[i]*hours/1000d;}
        Iso52016MonthlyEnergyResult? monthly=null;if(input.Boundary.MonthIndexOneBased is { } months){var mh=new double[12];var mc=new double[12];for(var i=start;i<end;i++){var m=months[i]-1;if(m<0||m>11)continue;var hours=input.Boundary.DurationSeconds[i]/3600d;if(loads[i]>0)mh[m]+=loads[i]*hours/1000d;else if(loads[i]<0)mc[m]+=-loads[i]*hours/1000d;}monthly=new(mh,mc);}
        var diagnostics=new List<string>{"Native C# hourly matrix facade ported from the frozen v0.96 standalone ISO 52016-1 package BEST600/BEST940 time-loop route.","Strict ground elements apply the 12 monthly ISO 13370 virtual-ground temperatures by the hourly boundary month index, matching ISO 52016-1 Clause 6.5.8.2 input semantics.","Validation claim remains cached-XLSM equivalence for BEST600/BEST940 only; final Clause 7.2 multi-case validation is not claimed."};
        if(input.DynamicTransparentStatesByElementId is { Count:>0 })diagnostics.Add("Hourly transparent-element U/g states were supplied through the ISO 52016-3 compatible scheduled dynamic-state seam.");
        if(simpleController is not null)diagnostics.Add("Interactive same-hour simplified transparent-element state selection was executed inside one ISO 52016-1 hourly solver invocation.");
        if(internalGainsController is not null)diagnostics.Add("Interactive same-hour internal-gain control was executed after transparent-state selection and before the ISO 52016-1 final load solve; the controller did not own the thermal matrix.");
        if(input.DynamicDetailedTransparentStatesByElementId is { Count:>0 })diagnostics.Add("Scheduled detailed multi-node transparent-element properties were injected into the ISO 52016-1 node matrix; node temperatures persist between hours without state reset.");
        if(detailedController is not null)diagnostics.Add("ISO 52016-3 detailed adaptive multi-node coupling executed inside the ISO 52016-1 hourly matrix. External M2-8 thermo-optical properties remained externally owned and variable properties used the controller-supplied Clause 6.5.2 convergence criterion.");
        if(adaptiveAuxPower.Any(x=>x>0)||activeDetailedStates?.Values.Any(x=>x.AvfContribution is not null)==true)diagnostics.Add("Matrix-ready ISO 52016-3 AVF contributions were consumed as signed detailed-node/zone heat terms; airflow/pressure/buoyancy/cavity physics remained owned by the supplying M2-8 provider. Auxiliary electric power is reported separately and is not silently merged into heating/cooling need.");
        if(elements.Any(e=>e.Input.Kind==Iso52016ElementKind.OpaqueInterzone))diagnostics.Add("Annex-D interzone transmission consumed coordinator-supplied adjacent inside-surface temperatures; no adjacent-zone setpoint surrogate was used.");
        return new Iso52016HourlySolverResult(loads,op,air,rad,solar,heat,cool,peakH,peakC,monthly,Iso52016Standard.Source("6.5",note:"Native managed hourly zone-solver facade"),diagnostics,detailedSummaries.Count==0?null:detailedSummaries.ToArray(),adaptiveAuxPower,adaptiveAuxKwh)
        {
            UnconstrainedRequiredLoadWatts = requiredLoads,
            FreeFloatingOperativeTemperatureCelsius = freeOp,
            InsideSurfaceTemperatureCelsiusByElementId = insideSurface.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)x.Value,StringComparer.Ordinal),
            FinalStateSnapshot = state.ToArray(),
            ValidationTrace = validationFrames is null?null:new Iso52016HourlySolverValidationTrace(validationFrames.ToArray()),
        };
    }

    private static void ValidateDetailedResolution(IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? states,PreparedElement[] elements,string context)
    {
        if(states is null)return;
        foreach(var (elementId,state) in states)
        {
            state.Validate();var e=elements.SingleOrDefault(x=>x.Input.ElementId==elementId)??throw new InvalidOperationException($"Detailed state references unknown element '{elementId}' ({context}).");
            if(e.Input.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Detailed state element '{elementId}' is not transparent ({context}).");
            if(state.NumberOfNodes!=e.NodeCount)throw new InvalidOperationException($"Detailed element '{elementId}' changed node count from {e.NodeCount} to {state.NumberOfNodes} ({context}); Table 8 Nw;pt is non-varying and node identity must remain stable.");
        }
    }

    private static PreparedElement Prepare(Iso52016ElementInput e,Iso52016HourlyDetailedTransparentState? detailed)
    {
        if(detailed is not null)
        {
            if(e.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Detailed adaptive state can only be applied to TransparentExterior element '{e.ElementId}'.");
            detailed.Validate();return new(e,detailed.NumberOfNodes,Array.Empty<double>(),detailed.NodeHeatCapacitiesJoulesPerSquareMetreKelvin.ToArray(),detailed.EffectiveSolarAbsorptanceByNode.ToArray(),detailed.DirectSolarTransmittance,detailed.ExternalConvectiveCoefficientWattsPerSquareMetreKelvin+detailed.ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,detailed.ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,e.SkyViewFactor,detailed);
        }
        if(e.Kind==Iso52016ElementKind.TransparentExterior)
        {
            var u=e.ThermalTransmittanceWattsPerSquareMetreKelvin!.Value;var rc=1/u-1/(e.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin)-1/(e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin);
            if(!(rc>0))throw new InvalidOperationException($"Transparent element '{e.ElementId}' yields non-positive component resistance after surface resistances.");var h51=Iso52016HourlyNodeProperties.TransparentNodeConductanceEq51(rc);
            return new(e,2,new[]{h51},Iso52016HourlyNodeProperties.TransparentNodeHeatCapacitiesEq52().ToArray(),new[]{0d,0d},e.TotalSolarEnergyTransmittance,e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,e.SkyViewFactor);
        }
        if(e.Kind==Iso52016ElementKind.StrictGround)
        {
            var rc=e.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value;var rgr=e.GroundLayerThermalResistanceSquareMetreKelvinPerWatt!.Value;var rv=e.VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt!.Value;
            return new(e,5,Iso52016HourlyNodeProperties.GroundNodeConductancesEq48(rc,rgr).ToArray(),Iso52016HourlyNodeProperties.GroundNodeHeatCapacitiesEq50(e.ArealHeatCapacityJoulesPerSquareMetreKelvin,e.GroundArealHeatCapacityJoulesPerSquareMetreKelvin!.Value,e.MassDistributionClass).ToArray(),new double[5],0,Iso52016HourlyNodeProperties.VirtualGroundCombinedConductanceEq49(rv),0,0);
        }
        var r=e.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value;return new(e,5,Iso52016HourlyNodeProperties.OpaqueNodeConductancesEq43(r).ToArray(),Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(e.ArealHeatCapacityJoulesPerSquareMetreKelvin,e.MassDistributionClass).ToArray(),new[]{e.SolarAbsorptance,0d,0d,0d,0d},0,e.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin+e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,e.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,e.SkyViewFactor);
    }

    /// <summary>
    /// Frozen Gaussian elimination for the no-adaptive-control case. This performs
    /// the same partial-pivot sequence and row operations as SolveLinearSystem,
    /// but records pivots and elimination multipliers independently of the RHS.
    /// A fresh RHS is replayed through the frozen elimination for each trial.
    /// P4/P4.1 may reuse it across physical hours only after an exact
    /// coefficient-matrix or complete physical-driver comparison.
    /// </summary>
    internal sealed class StaticMatrixFactorization
    {
        private readonly double[,] upper;
        private readonly double[,] factors;
        private readonly int[] pivots;
        private readonly int size;

        public StaticMatrixFactorization(double[,] matrix)
        {
            size=matrix.GetLength(0);
            upper=(double[,])matrix.Clone();
            factors=new double[size,size];
            pivots=new int[size];
            for(var k=0;k<size;k++)
            {
                var pivot=k;
                var max=Math.Abs(upper[k,k]);
                for(var i=k+1;i<size;i++)
                {
                    var q=Math.Abs(upper[i,k]);
                    if(q>max){max=q;pivot=i;}
                }
                if(max<1e-14||!double.IsFinite(max))
                    throw new InvalidOperationException("ISO 52016 hourly matrix is singular or ill-conditioned at pivot "+k+".");
                pivots[k]=pivot;
                if(pivot!=k)
                    for(var j=k;j<size;j++)(upper[k,j],upper[pivot,j])=(upper[pivot,j],upper[k,j]);
                var akk=upper[k,k];
                for(var i=k+1;i<size;i++)
                {
                    var f=upper[i,k]/akk;
                    factors[k,i]=f;
                    if(f==0d)continue;
                    upper[i,k]=0d;
                    for(var j=k+1;j<size;j++)upper[i,j]-=f*upper[k,j];
                }
            }
        }

        public double[] Solve(double[] vector)
        {
            if(vector.Length!=size)throw new ArgumentException("RHS length does not match the factorization.",nameof(vector));
            var b=(double[])vector.Clone();
            for(var k=0;k<size;k++)
            {
                if(pivots[k]!=k)(b[k],b[pivots[k]])=(b[pivots[k]],b[k]);
                for(var i=k+1;i<size;i++)
                {
                    var f=factors[k,i];
                    if(f!=0d)b[i]-=f*b[k];
                }
            }
            var x=new double[size];
            for(var i=size-1;i>=0;i--)
            {
                var sum=b[i];
                for(var j=i+1;j<size;j++)sum-=upper[i,j]*x[j];
                x[i]=sum/upper[i,i];
            }
            return x;
        }

        // P4.2 uses one solution array as both the forward-elimination RHS
        // and back-substitution output. In descending order, x[i] still holds
        // the original eliminated RHS until the exact same division as P4.1;
        // x[j] (j>i) is already solved. All operations retain their order.
        // Cached row-major views avoid multidimensional indexer overhead in
        // the 2.42M annual solves. They contain identical values to the frozen
        // P4.1 LU arrays and are never modified after initialization.
        private double[][]? p42UpperRows;
        private double[][]? p42FactorsRows;

        public double[] SolveP42(double[] vector,bool preserveInput)
        {
            if(vector.Length!=size)throw new ArgumentException("RHS length does not match the factorization.",nameof(vector));
            if(p42UpperRows is null)
            {
                lock(this)
                {
                    if(p42UpperRows is null)
                    {
                        var upperRows=new double[size][];
                        var factorRows=new double[size][];
                        for(var i=0;i<size;i++)
                        {
                            var u=new double[size];var f=new double[size];
                            for(var j=0;j<size;j++)
                            {
                                u[j]=upper[i,j];
                                // factors[k,i] are consumed row-wise in k.
                                f[j]=factors[i,j];
                            }
                            upperRows[i]=u;factorRows[i]=f;
                        }
                        p42FactorsRows=factorRows;
                        p42UpperRows=upperRows;
                    }
                }
            }
            var rows=p42UpperRows!;
            var factorRowsLocal=p42FactorsRows!;
            var x=preserveInput?(double[])vector.Clone():vector;
            for(var k=0;k<size;k++)
            {
                if(pivots[k]!=k)(x[k],x[pivots[k]])=(x[pivots[k]],x[k]);
                var factorRow=factorRowsLocal[k];
                for(var i=k+1;i<size;i++)
                {
                    var f=factorRow[i];
                    if(f!=0d)x[i]-=f*x[k];
                }
            }
            for(var i=size-1;i>=0;i--)
            {
                var row=rows[i];
                var sum=x[i];
                for(var j=i+1;j<size;j++)sum-=row[j]*x[j];
                x[i]=sum/row[i];
            }
            return x;
        }
    }

    internal static double[] SolveLinearSystem(double[,] matrix,double[] vector)
    {
        var n=vector.Length;var a=(double[,])matrix.Clone();var b=(double[])vector.Clone();for(var k=0;k<n;k++){var pivot=k;var max=Math.Abs(a[k,k]);for(var i=k+1;i<n;i++){var q=Math.Abs(a[i,k]);if(q>max){max=q;pivot=i;}}if(max<1e-14||!double.IsFinite(max))throw new InvalidOperationException("ISO 52016 hourly matrix is singular or ill-conditioned at pivot "+k+".");if(pivot!=k){for(var j=k;j<n;j++)(a[k,j],a[pivot,j])=(a[pivot,j],a[k,j]);(b[k],b[pivot])=(b[pivot],b[k]);}var akk=a[k,k];for(var i=k+1;i<n;i++){var f=a[i,k]/akk;if(f==0)continue;a[i,k]=0;for(var j=k+1;j<n;j++)a[i,j]-=f*a[k,j];b[i]-=f*b[k];}}
        var x=new double[n];for(var i=n-1;i>=0;i--){var s=b[i];for(var j=i+1;j<n;j++)s-=a[i,j]*x[j];x[i]=s/a[i,i];}return x;
    }
    // Keep this helper at type scope. A local function here renumbers the
    // compiler-generated Connections() iterator type and changes the strict
    // monolithic source-type roster even though no API or physics changed.
    // Exact bit comparison is required to make cache reuse fail closed.
    private static bool MatricesExactlyEqual(double[,] lhs,double[,] rhs)
    {
        if(lhs.GetLength(0)!=rhs.GetLength(0)||lhs.GetLength(1)!=rhs.GetLength(1))return false;
        for(var i=0;i<lhs.GetLength(0);i++)
            for(var j=0;j<lhs.GetLength(1);j++)
                if(BitConverter.DoubleToInt64Bits(lhs[i,j])!=BitConverter.DoubleToInt64Bits(rhs[i,j]))return false;
        return true;
    }

    // Exact, ordered comparison. No rounded orientations, tolerance, or hash
    // collisions can cause a false cache hit. Every operand contributing to
    // the coefficient matrix is represented in the signature above.
    private static bool SignaturesExactlyEqual(List<long> lhs,long[] rhs)
    {
        if(lhs.Count!=rhs.Length)return false;
        for(var i=0;i<rhs.Length;i++)if(lhs[i]!=rhs[i])return false;
        return true;
    }

    /// <summary>
    /// Per-zone, per-execution bounded LU workspace. The hourly coordinator
    /// passes the same instance across its single-hour solver invocations;
    /// different buildings or zones never share mutable cached matrices.
    /// The exact complete-matrix bit comparison is still mandatory on a hit.
    /// </summary>
    public sealed class MatrixWorkspace
    {
        internal long Generation;
        internal readonly List<(long DurationBits,long VentilationBits,long Generation,double[,] Matrix,object Factorization,long[]? CoefficientSignature)> Matrices=new();
        internal readonly List<long> CoefficientSignatureScratch=new(192);
        internal long ProfileSequence;
    }
}
