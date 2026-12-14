# M — canonical physical model and ordinary authoring

**Branch:** `feature/monthly-model`. Base: exact Master-approved integration commit. No new solver. Ensure actual model assembled by Zone Manager can express M01–M04 with correct ownership and no hidden validation-specific inputs.

**Own:** `src/IVANCALC.Eaw.Grasshopper/Runtime/Ventilation/Ahu/`, `.../Runtime/Authoring/Systems/`, `.../Runtime/Identity/BuildingEquipmentGraph.cs`, `.../Runtime/National/AT/CanonicalH505xNumericalAdapterRuntime.cs`, `.../Components/Systems/Ahu/`, `.../Components/Systems/ZoneManagerAndAssignmentComponents.cs`, `validation/suites/monthly-integration/model/`. In abbreviated paths `...` is the Grasshopper project. Shared core graph contracts, serialization keys, other editors and `ProfileBoundaries`/`CanonicalHeating`/`EpbModelComponent`/Calculate gate need Master approval. `AhuSourceRegistry` topology methods yours; execution gate remains Master's sequenced responsibility.

Read `AhuSourceRegistry.ResolveTopology/ValidateAuthoringResolved`, `CanonicalH505xNumericalAdapterRuntime`, `ZoneAssignmentRuntime`, `TechnicalSystemTopologyResolver`, existing independent graph probe in `validation/suites/ahu-monthly-handoff`. Preserve existing physical generator IDs and source rosters. No added dummy heater/chiller, no implicit first-device ownership, no duplicate AHU. Support passive, heating-only, cooling-only, paired where physically valid; document actual restrictions. System Sets are flat editable defaults.

**Deliver:** exact materialized ordinary user model for cases M01–M04 (or shared reference inputs agreed with Master), independent hot/cold group connections, each physical owner and served zone distinct, roundtrip and parameter sensitivity. Native controls may require Windows; report managed vs native explicitly. Do not loosen solver guard merely because physical graph validates.

**Acceptance:** actual canonical graph resolution for paired, heating-only/cooling-only and passive supported configurations; shared and independent groups; edit, rebind, remove and roundtrip; missing source/duplicate IDs rejected; no extraneous static cooler for RLT-only. Preserve GUIDs/ports. Positive graph tests are necessary but never equivalent to numerical admission. Give Master typed model and fixture construction instructions for M01 first.

**Prompt:**
> Work only on M at the stated base SHA. Use ordinary Zone Manager materialization and canonical topology. Complete real authoring for shared and independent AHUs and individual service connections, with graph and persistence tests. Do not rewrite the normative operators, calculation dispatch, or solver admission. Submit reviewed PR and model construction recipe for M01–M04.
