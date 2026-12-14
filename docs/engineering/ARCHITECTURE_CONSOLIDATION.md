# Architecture consolidation — source-qualified decisions

Baseline: 7b0a9fd70d4c593c54fa921a26da0c6385c8084d (semantic audit PASS, 989/989 source files). Master integration is separate and not yet a qualified production baseline. This branch is an isolated refactoring candidate, not an admission or merge.

## Evidence correction

Source-location grouping of both extracted contexts gives 4,061 primary type locations and 70,551 distinct directed source-type/kind relationships. The 3,478 earlier foundation-to-host flags were classification artifacts: host-owned Runtime/Standards/EN15316 was classified as normative before the host rule. Corrected source-level direct foundation-to-host edge count is zero. This does not certify that the host architecture is clean. The 84 identical-body groups occupy 290 distinct physical method locations; many are validation helpers, not equations. Native monolithic linking does not imply duplicate implementation. Retain assembly-qualified raw evidence separately from the compact source viewer.

## Source-specific decisions

| Priority | Source owner(s) | Decision | Qualification |
|---|---|---|---|
| P0 | TechnicalSystemContracts.cs:145–385; TechnicalSystemValidator.cs | Retain sealed device contracts and move shared identity/port validation from emission sibling to existing general validator. No new inheritance or execution layer. Implemented here. | Physical contract tests, negative owner/port tests, unchanged public signatures |
| P0 | Runtime/Host/EawContractRuntime.cs:58–208 | Keep task-capable and ordinary host base classes because Rhino SDK requires distinct base types; centralize registration policy in existing EawContractRuntime through ordinary delegates. The SDK's protected parameter-manager types and calls remain within the derived host components. Preserve protected entry points and port contracts. Implemented here. | Frozen and public Grasshopper contracts; managed and native compilation |
| P1 | H5050IndependentProductionExecution.cs:10; H5050SharedProductionExecution.cs:7; AustrianEnergyAssessmentCoordinator.cs:1572,1660 | Both separately collect states and build six-state receipts. Consolidate common state assembly and publication in existing H5050 orchestration after Master baseline passes. Group size is topology, not a normative route. Preserve state eligibility, independent Zul sizing and holds. | Ordinary 44 cases, M01 multi-owner, six climate/scenario states, negative controls |
| P1 | H5050ScenarioMaterializer.cs:735–945; H5056UnifiedStorageSharedPlantClosure; H5056UnifiedStorageAtomicClosure; H5050NativeBoilerReplacement; H5050NativeHeatPumpReplacement | The source shows distinct competing-posting guards, exclusive-owner assumptions and conditional ledger rebuild/replacement. Integrate ownership transaction into existing H5050MonthlyServiceSettlement with owner-keyed source contributions only after parity. Do not delete gates or infer boiler/HP equivalence. | Complete generation/DHW/cooling/auxiliary balances; source IDs and once-only posting; compare every 12-month ledger |
| P1 | H5058MonthlyOwnerCooling.cs:14; H5058CommonRltLiveBoundary; H5058CoolingCalculator | Retain calculator as normative equation owner. Owner cooling currently explicitly limits topology and returns nonposting receipts; must not be promoted or removed based on zero incoming type edges. Integrate only through approved Master source/ownership binding. | Multi-AHU and common machine RK/SK; fan electricity once; all selector and capacity controls |
| P2 | BuildingEquipmentGraph.cs:10–19; ResolvedEpbModel.cs:81,200; TechnicalSystemContracts.cs:257,300,370 | Retain general graph and resolved model; distinguish host readback/identity, materialization, physical topology. Move only host-independent assembly code, not host-specific geometry. | Stable equipment IDs, zone assignments, persistence and cross-state graph parity |
| P2 | Runtime/Standards/EN15316 | Host-owned standard runtime is a relocation candidate, not an illegal reverse dependency. Separate pure numerical operators from host/receipt adapters only with source provenance and hourly regression. | Per-standard edition applicability and independent numerical tests |
| P3 | ZoneManagerAndAssignmentComponents.cs; CanonicalComponents.cs | Remaining REF-named private fields are naming migration candidates; preserve persisted keys and public GUIDs, do not introduce new compatibility classes. | Native authoring and serialization regressions |

No inheritance redesign is justified merely by depth: managed maximum depth is 3 and native deepest classes are Grasshopper SDK/component types (depth 6). No claim that all equations are duplicates. Identical token bodies are candidates requiring semantic and normative review.

## Admission

Run existing physical/core and Grasshopper public/frozen contract tests plus both semantic extraction contexts. This branch changes only shared validation and registration implementation and audit tooling. No numerical operators, normative data, calibration or historical evidence modified. A green audit is not numeric qualification. Rebase/cherry-pick the two reviewed refactors onto the final integrated baseline only after Master qualification; run the full 44-case and native-host regressions before production admission. No new REF/HF calculation routes.

## SDK boundary correction

Initial CI exposed CS0122 on the protected GH_InputParamManager/GH_OutputParamManager types. The corrected shared registration takes typed delegates instead of inaccessible SDK manager objects; both derived bases retain their protected registration signatures, call the original SDK methods with the same arguments, and set input Optional from the original contract. No reflection, dynamic dispatch, API stub edits or access bypass. Initial physical contract suite passed 138/138; both compilation configurations and frozen/public contract suites must pass again.
