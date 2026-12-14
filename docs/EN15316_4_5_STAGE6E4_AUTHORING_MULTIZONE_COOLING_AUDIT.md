# Stage 6E.4 — EN 15316-4-5 District Energy: Zone Manager Authoring, Multi-Zone Meter Closure & District Cooling Hold

Release: 2026-10-31. Baseline: Stage 6E.3 full source ZIP, SHA-256 `7ace4fcce252ad0d63235afe57f033c835ad2a9464d0b44977fe6349ffda3a93`. This audit describes actual source-level integration, not an independent national certification or an executed Rhino 8 UI scenario.

## 1. Source changes and ownership

- `Components/StageGZoneAssignmentComponents.cs` adds an optional **District Energy Networks** generic input and **District Networks** generic output at append-only indices, and a **District** tab in the native Windows/Grasshopper Zone Manager. The UI edits a JSON array of fully sourced `En15316Part45DistrictAuthoring`, persists it in the GH document with `GH_IWriter`/`GH_IReader` (`StageGDistrictNetworkAuthoringJson`) and rejects invalid configurations during authoring. No default supplier factors are supplied. Separate JSON-to-frozen GH component supports authored inputs without the UI. Each *physical meter* must have one unique owner. Multiple meters may share the **same** physical district energy system ID and network boundary ID.
- `Components/Stage6E4DistrictAuthoringComponents.cs` adds **District Energy Network Authoring** and **District Energy Monthly Receipt** components. The former creates `En15316Part45FrozenDistrictEnergyContract` once in the static authoring stage. The latter accepts explicitly sourced, scenario-specific twelve monthly `En15316Part45DeliveryRequest` and `En15316Part45NumericalIndicators` records; it never estimates missing measurements or factors. Panel-based JSON is currently the input format; this is not a spreadsheet-like user editor.
- `Runtime/StageDSystemPresetMaterializer.cs` and `Runtime/StageGZoneAssignmentRuntime.cs` preserve the frozen district configurations and include them in source fingerprints. This fixes a Stage6E3 source wiring omission: previously the new field existed in the data model but could be dropped during materialization/zone-assignment resolution.
- `Components/StageCEpbModelComponent.cs` appends optional **District Meter Receipts**; refuses untyped candidates or candidates whose frozen network is not exactly the one authored by Zone Manager. Site and reference receipts must be independent, complete, and scenario-consistent. Receipt changes affect the EPB Model fingerprint.
- `Orchestration/H5050NativeDistrictEnergyCoupling.cs` extends Stage6E3 source-closed routine to **multi-zone**. Each H5056 district-heated zone must have one own physical meter and twelve month-specific building-side receipts. Each zone is independently passed through the existing Stage6E3 validation. The monthly sum of confirmed *zone heat and DHW* is reconciled with the pre-existing, aggregate H5050 heating and DHW lines. No allocations by area, demand-share or guessed fractions. Only one independently sourced **national district-heat class** across this aggregated national ledger is supported. Multiple non-additive evidence entries are retained with supplier, network, meter and zone identifiers.
- `Runtime/Phase44ComponentRuntime.cs` reports `DistrictMeterDelivery` as the **sum across distinct per-zone delivery meters** rather than throwing on `.Single()`; individual supplier PEF/CO2, RER/WHR/CHR remain typed non-additive evidence. Mixed regulatory partition routes fail closed rather than discard evidence.
- `tests/IVANCALC.Eaw.EN15316Part45Stage6E4.MultiZone.Tests` contains physical two-zone/one-network, separate-meter source-reconciliation and rejection tests; previous Stage6E3 regression cases are retained.

## 2. Conservation and source invariants

1. Frozen static Zone Manager selections and dynamically generated/provided receipts remain separate; Calculate never chooses a supplier, method, default efficiency or legal class.
2. The meter boundary is the external supplier-to-building handoff. Imported energy posted by H5056/H5050 is **not** increased by upstream CHP fuel, network losses, external pumping or electricity export.
3. Each building meter ID must be unique. Multiple meters may legitimately share `DistrictEnergySystemId`, `DistrictNetworkBoundaryId` and a supplier, and their independently metered delivery is summed **once**. Supplier factors for the same physical network and month must agree.
4. Each scenario has 12 unique chronological `yyyy-MM` values. Every zone must have separate site/reference climate source receipts. Within each aggregate ledger, all zones use the same 12-month accounting period.
5. H5050 monthly heating and DHW carrier rows are invariant in energy value and number. Only an explicitly evidenced and homogeneous national district-heating **carrier classification** may be changed. Site and reference scenarios are never merged.
6. CO2 and primary factors calculated from EN15316-4-5 are retained as supplier evidence, not substituted for nationally sanctioned H5050 conversion factors.
7. Source failures — ambiguous meter, partial zone coverage, mismatched national selection, heterogeneous carrier classes, different accounting periods, inconsistent supplier factors, unmatched H5056/H5050 values, or repeated posting — are terminal diagnostics, not zero defaults.

## 3. District cooling — explicit normative HOLD

**Not closed for national H5050 posting.** Current national H5050 ledger does not contain a separately verified district cooling carrier and conversion factor; nor is the H5058 service-delivery ownership/handoff source-closed for this external supply. Consequently an EN15316-4-5 *supplier-side* district-cooling dataset can be frozen and described, but **cannot** be mapped to `Electricity`, a district-heating carrier, or arbitrary Austrian primary/CO2 factors. Such a candidate fails with `COOLING_CARRIER_HOLD`. Completing this requires a reliable national primary source for the legal district cooling carrier and factors plus H5058-native cooling service/auxiliary ownership implementation and independent source tests. This limitation is intentional, not a claim that cooling was completed.

## 4. Explicit limits and release blockers

- The new native WinForms Zone Manager editor is present in source but Windows/Rhino 8 **was not available for UI validation**. Linux `.NET 8` Grasshopper API-stub compile excludes native-only WinForms code; user-side build/open/save and cold-load must be verified before claiming production GUI reliability.
- The UI is a validated **JSON editor**, not a fully field-by-field form. Source receipts require external evidence or a valid upstream EN15316-4-5 calculation; they are not auto-generated by a supplier connection.
- Aggregated national H5050 lines cannot represent multiple different national district-heat classes for different zones, or estimated zone shares from a single central non-submetered building receipt. Those cases remain blocked until H5050 supports per-zone source-owned carrier rows.
- `AT_NORMATIVE` model, independent real site and reference climates are required. Mixed regulatory/partition routes do not silently drop district data.
- Full legacy `.sln` regression remains impacted by historical `CS0433` duplicate types in separate Stage6D3 tests. A targeted release build and tests are possible, but **do not** claim entire `.sln` PASS.
- Original-2017 equation visual audit, national choice-sheet evidence, installation in live Rhino and actual billing data testing are still necessary before legal certification.

## 5. Reproduction

From repository root, with .NET SDK 8:

```bash
dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
dotnet run -c Release --project tests/IVANCALC.Eaw.EN15316Part45Stage6E4.MultiZone.Tests
dotnet run -c Release --project tests/IVANCALC.Eaw.EN15316Part45Stage6E3.NativeCoupling.Tests
dotnet run -c Release --project tests/IVANCALC.Epb.EN15316Part45Stage6E2.Tests
dotnet run -c Release --project tests/IVANCALC.Epb.EN15316Part45Stage6E1.Tests
dotnet run -c Release --project tests/IVANCALC.Eaw.EN15316Part5Stage6C9.SharedPlant.Tests
```

For native Rhino, run original `build.bat` / `install.bat` on the supported Windows machine and verify new components and Zone Manager document persistence; these Windows steps **were not executed** here. Exact release test outputs and source ZIP digest are given in the separate release manifest.

## 6. Release claim

**Stage6E4 source integration passes its C# numerical/identity regression suites and a Linux monolithic API-stub build. Multi-zone *metered district heating* with one legal carrier class is source-closed; district cooling, heterogeneous national zone classes, and Rhino native UI testing are explicitly on HOLD.**
