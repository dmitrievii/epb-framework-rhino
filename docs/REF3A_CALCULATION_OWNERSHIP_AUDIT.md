# Calculation ownership audit — REF3A

Status: partial canonical integration; NOT a fully unified calculation tree.

| Boundary | Source path / class | Finding | Action |
|---|---|---|---|
| Canonical ownership | Core/TechnicalSystems/TechnicalSystemContracts.cs; EawTechnicalSystemModel, EawEmissionSystem | Neutral IDs, ports, circuit/plant/generator relationships exist. EawEmissionSystem does not itself contain rated power, exponent and control physics. | Preserve this graph; attach a typed immutable equipment passport, not a second registry. |
| Monthly numerical authority | Orchestration/At2025EawCalculationOrchestrator.cs; H5056HeatingDhwDefinition | H5056 definitions are still separate per-zone numerical payloads with preset/overrides. H5057/H5058 have analogous route boundaries. | Materialize from a canonical actual graph; retain distinct normative scenario overlays, not duplicate installed equipment. |
| Monthly distribution/auxiliary | H5056FullSystemCalculator.cs | Distribution and auxiliary previously selected differing equipment rows. | FIXED for typed hydronic routes; retain legacy fallback explicitly open. |
| Hourly graph | Grasshopper/Runtime/Generation/R7H6CanonicalGraph.cs; Terminal/TerminalPhysics; R7H6NativeCalculate.cs | Physical terminal data is projected from the Zone Manager plan. Graph IDs are reused, but the hourly physics state is not the H5056 numerical row. | Verify all projections against one equipment ID and canonical parameter snapshot. |
| Hourly pipe bridge | Grasshopper/Runtime/StageGHourlyHeatingCircuitResolver.cs | Existing bridge explicitly consumes H5056 authoring for pipe UA, emitter class and design temperatures. | Extend to shared resolved input / explicit property precedence; verify native path. |
| Static UI | Grasshopper/Runtime/StageGStaticPhysicalSystemResolver.cs | Independently resolves preset and authoring; pipe lengths use row.EmitterType while emission is resolved separately. Potential authored emitter drift. Temperature display also has a separate Overrides precedence. | Audit UI/static/monthly/hourly precedence with discriminating tests before a GH change. |
| Final monthly release | Grasshopper/Runtime/StageGCanonicalH505xCalculateRuntime.cs | Canonical adapter validates final provider payload and ownership, not a single class for all physics. Null adapter preserves legacy route. | Inventory reachable legacy paths and remove only after parity and migration. |
| Trace | tools/IVANCALC.Eaw.REF2.ScenarioRunner | Aggregated service observations, non-posting; no individual owner inferred. | Add physical equipment identity, scenario/timebase, allocation and provenance. |
| Aux recovery | H5056AuxiliaryEnergyCalculator.cs; H5056NormativeEquationKernel.cs; H5056FullSystemCalculator.cs | Eq22 is computed post-generation as a receipt. Existing source explicitly excludes it from Eq19/Eq127. Eq243 timebase remains open for HP distribution. | Verify normative clause composition independently; separate hourly physical heat recovery from statutory ledger. No fitted 80% duty and no unconditional feedback. |

## Target design
One actual building-system graph and one authoritative typed passport per installed component. Monthly and hourly operators are projections of the same frozen equipment inputs with different timebases, standard-specific parameters and states. The actual graph is not mutated by a reference/allowable scenario. Shared kernels are reused where equations are identical; monthly normative and hourly physical equations need not be forced into one implementation when definitions differ. Every declared property must have a consumer or an explicit unsupported/unused reason. One energy flow can have only one posting owner.

## Limitations
Static source audit only for Grasshopper; no complete reachable-call-graph proof or native Rhino execution. The REF3A correction does not itself migrate hourly equipment classes, all generators, all storage or all reporting routes.
