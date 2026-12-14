# EPB Standard Integration Workflow

This workflow is mandatory for every standard added after Phase 7.

## 1. Source intake

Before implementation, request only the material needed for the next standard. The primary source is the normative PDF. Depending on the standard, also request:

- accompanying Technical Report / explanation document;
- national annex or national application document if the standard delegates choices;
- official validation examples, reference tables or worked examples;
- existing Python/Matlab/spreadsheet equations only as secondary implementation evidence;
- physical input files required by the standard (for example EPW weather files);
- product/material data needed to exercise the kernel;
- known benchmark cases from the current AT2025 implementation when equivalence or specialization mapping is required.

No implementation may treat secondary code or a benchmark output as a substitute for the normative source.

## 2. Standard study / impact assessment

Before changing code, produce an integration assessment containing:

- normative scope and exclusions;
- EPB module/sub-module ownership;
- required inputs and produced outputs;
- equation/table/annex census;
- normative options and nationally determined parameters;
- dependencies on already integrated standards;
- components/contracts to add;
- existing components/contracts to extend;
- existing components that become redundant and should be replaced;
- data-source changes (hard-coded -> calculated/data-derived where appropriate);
- validation strategy and acceptance corpus;
- effects on BuildingCreator, Grasshopper UX, serialization, charts and diagnostics;
- new priorities/blockers exposed by the standard.

Implementation starts only after this architecture is explicit.

## 3. Integration

Implement the standard as a single formula owner under `src/EPB/Standards` (or under the appropriate validated national specialization when the source is national).

Mandatory rules:

- typed contracts between standard kernels;
- no formula duplication in EPB module folders;
- no hidden national defaults in generic kernels;
- source provenance down to clause/equation/table when applicable;
- fail-closed behavior for missing normative inputs;
- no hard-coded result tables when the integrated standard provides a calculation path from available physical/source data;
- any derived cache must be reproducible from its source data and tagged as derived;
- no dependence from a production kernel on validation targets.

## 4. Revalidation / stable package gate

After every standard integration:

1. run the new standard's unit/equation/fixture validation;
2. replay all affected upstream/downstream contracts;
3. replay the existing AT2025 validated corpus if the integration touches shared contracts;
4. compare numerical outputs against the previous baseline for explicitly unaffected paths;
5. verify serialization and Grasshopper compilation where affected;
6. produce a clean source archive, inventory and SHA-256 manifest;
7. record remaining blockers before starting the next standard.

The package at the end of each integration step must be a usable, internally coherent calculation complex, not a partially wired branch.

## 5. Climate-specific invariant

When EPW/ISO 52010 climate integration is introduced, the generic path must consume weather-source data and calculate the required temporal/orientation quantities. Existing AT2025 tabular climate values remain valid only inside the AT2025 specialization when required by the Austrian normative method. They must not become generic EPB defaults.

Example target behavior: monthly façade/orientation irradiation values are derived from the weather series and the integrated ISO 52010 solar/climate transformation, not copied from a hidden hard-coded directional table.
