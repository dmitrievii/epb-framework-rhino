# EPB Rhino 0.7.23-alpha.45 — partial topology integration candidate

Base: alpha.44 CLEAN Q, SHA-256 05bd37355ec9e1fa969e1044d78282deff6bed5defba0b2c3d2bad91c720e5ec.

## Delivered
- Split general physical paired-AHU topology validation from the existing common-pair execution gate. Independently assigned heating and cooling generators, including partial sharing, can be stored in the profile passport. Existing paired-section, exact-zone ownership and physical ID constraints are preserved. No new generator is synthesized.
- Added `AhuWorkspace.RebindPlantGroup`, editing only the selected source link(s) with physical generator choices, and an AHU workspace Windows UI action `Rebind selected AHU service…` (native UI not executed). The existing common-pair editor remains compatible; groups can be merged using the new operation.
- `H505xMonthlyGeneratorRequests.ResolveGraphConnections` derives exact branch/source/owner identities from the existing Core topology resolver for space heating, air heating, space cooling and air cooling. `BindGraph` binds already-calculated inlet vectors to these paths; test vectors are synthetic. Multiple upstream generators require dispatch allocation, and direct DHW is not a conditioned emission path. No inference of inlet energy from useful demand or hourly aggregation.
- The existing mixed NWG H5057 diagnostic boundary now consumes the graph-derived connection roster while retaining its common-source restriction and nonposting status. No parallel solver or new statutory admission is added.
- Bumped the product/file version to alpha.45 / 0.7.23.45, retaining CLR identities.

## Boundaries
This is not completion of the planned Universal MONTHLY Topology & AHU Integration. The ordinary Calculate gate still refuses active shared AHU topologies outside the qualified route, and the existing hourly solver still requires its common source pair. The new general topology currently covers paired active sections, not arbitrary passive/one-section rosters or reversible generator IDs serving both heating and cooling. The graph binder does not compute generation, capacity, loss feedback, auxiliary energy, carrier balance or H5050. H5057 common fan/treatment and mixed NWG receipts still have source-open boundaries. No new end-to-end statutory scenarios are claimed. No new normative equations.

## Checks
Managed dependency closure: 25 assemblies, version checks passed, 0 errors/warnings. New managed tests: 16/16 independent rebind and 15/15 typed graph binding; original request module 35/35. History verification: original 20,516, D2 7,141, E 5,325 files. All new tests are included in VALIDATE (quick/full). See qualification directory for actual run status. Native Windows compilation and GH persistence/interaction require native host acceptance.

## Use
Same one-package installation and validation commands. Independent source assignments can be staged per AHU/service and saved via Apply inventory in the native UI, subject to native host acceptance. Do not treat successful authoring as calculation admission. The remaining substantive task is owner-specific H5057 monthly source-closed receipts and connection to qualified H5056/H5058 generation/distribution and H5050 settlement, with no bypass of existing normative guards.

## Completed regression
Full defined managed validation passed on the locked alpha.45 input tree: 44 historical MONTHLY configurations, 88 exact full reports, 528 exact state records, 15 ordinary projects (90 states, 155 targeted checks), 24 guards, 3 annual HOURLY runs (280 checks, 432 monthly vectors, 15 byte-identical exports). Archived D2 HF14 public fixture was also compiled against alpha.45 libraries and executed with the existing HF12 native mixed diagnostic flags; it retained the explicit coupled nonposting receipt and rejected missing evidence. This is diagnostic regression, not new statutory admission. All original 20,516 files and the D2/E snapshots verify. Qualification artifacts: `validation/compact/qualification/alpha45/`. Final package differs from the qualified input tree only in added evidence and this README update.
