# EPB reconstruction review • December 2026

## Evidence boundaries

| Input | What was actually measured |
|---|---|
| 31c06c0, Actions 49382477463 | Roslyn managed/native aggregate covered 989 source files, 4,061 primary type locations and 70,546 typed edge kinds. 83 identical-body groups, 286 sites. A duplicate body can have distinct dimensional, validation or scope contracts. |
| 18b2518, Actions 49553973831 | 44 exact historical configurations across 88 receipts, 528 both-path records and 264 reported states. No state in the replay reported source closure. Master stopped at CS0103 in M01Acceptance.cs, line 702. |
| 25225e4, Actions 49550469713 | Last pre-change complete M01 engineering output examined below. Managed host, four-zone office. This is separate from the 44 configurations. |
| 019b375 | Seven Eq. 65 input assemblies replaced, common heating curve lookup, compilation repair, two-execution reference check, semantic extractor and independent evidence reader. |

31c06c0 and 18b2518 diverge from 20b4efa. The 41 Master-side commits touch 28 production files. Five audit-side commits include changes absent on Master. Reuse the extractor by blob identity. Do not copy entire older source files onto the current branch.

Run 49559141316 at 019b375 built Master with zero errors and warnings. The three emitter curves, emission losses, absent-type rejection and zero days passed. All 88 historical receipts remained exact. All 72 EEB entries, peak bounds and in-period shortfalls match the pre-change values. Ref RK/SK and Zul RK/SK now report HWB of 21.79481, 33.14153, 11.20945 and 17.58298 kWh/(m² a). 35 of 36 Master checks passed. The source-admission check still reports four HP rating questions, one active-period cooling shortfall, two reference requirement boundaries and one dependent annual requirement.

Review of caller symbols in SemanticEdges.csv revealed an eighth production assembly of Eq. 65 in H5050T59ApSelection. The follow-up moves it to the same operator. StaticPhysicalSystemResolver and ZoneManagerAndAssignmentComponents display individual contributions so they retain the component lookups. The interval check now rejects equality for positive heating duty while accepting zero runtime in zero-day bins. Neither change grants statutory status.

## Fresh semantic comparison

Actions 49559128940 extracted 991 source file hashes in both contexts at 019b375. The 26 managed projects contain 4,018 type declarations by compilation identity. The 27 native projects contain 6,622, including linked assembly copies. The union has 4,081 primary file/line locations. Both unresolved-symbol lists were empty. Managed reported no compiler errors. Native reported CS0136 in EnvironmentalEquipmentDialog.cs line 53. Empty unresolved lists do not guarantee compilation.

Both contexts identified the same two direct Eq. 65 callers at 019b375, the new catalog and the remaining fuel-cell selection. Both identified the hourly circuit resolver as a direct consumer of the same exponent method used by the monthly heating calculator. f6db544 redirects the fuel-cell selection, with no change to the caller's calendar or service ownership.

All four files in the prior dialog, equipment validation and host registration patches matched their pre-change Git blobs at f6db544. Restore the verified cellText rename from 7b0a9fd and the shared physical identity, port ownership and Grasshopper parameter registration implementation from 31c06c0. The remaining comparative six-state prototype was excluded because its older execution paths diverge from Master.

The 019b375 static graph reports 71,483 typed edge kinds and 84 duplicate body groups at 290 locations. These counts precede the native and contract fixes. The four equivalent host registration bodies represented the largest group. Two other duplicate groups handled shading mode and residential unit inference. The hourly bridge now reuses the authoring rules for both. The existing dwelling inference remains a profile fallback and does not determine the physical dwelling count when a project declares it.

Weather grouping was duplicated across the ISO 52016 materializer, ISO 52010 and the AT bridge. EpbWeatherCalendar now assigns the source month once by timestamp semantics. End-labelled midnight belongs to the prior interval, including at a leap day or year boundary. This grouping rule does not aggregate calculated hourly results into a normative monthly result.

## Dependency and ownership review

The prior graph contains 502 core, 76 contracts/services, 277 integration, 1,288 normative, 356 orchestration and 1,562 host type locations. The direction of dependencies is already useful. No direct foundation-to-host edge was reported. Yet the host has 4,297 typed dependencies on normative code and 1,352 on orchestration. These are grouped static references, not call counts. Moving classes without changing who chooses inputs would leave the route split intact.

| Existing boundary | Preserve | Required change and test |
|---|---|---|
| Zone Manager, PhysicalSystemLibraryRuntime, CanonicalGroupGraph | Authoring, persistent IDs, presets, override provenance and GH ports | Expand presets into editable physical properties once. Compare resolved properties before and after removing the preset label and saving/reloading. |
| EawTechnicalSystemTopologyResolver, EawBuildingOwnershipProjection | Ports, service-specific paths, building ownership and zone assignments | Resolve once per physical revision. Join assignment to equipment by ID, preserve fraction or priority, reject a second physical owner. Keep a combined appliance as one owner with distinct heat and cold service ports. |
| EawCalculationRequest, At2025EawCalculationOrchestrator | Climate and scenario isolation, conflicting-owner checks | Migrate the eight installed input alternatives (T59, CHP, air, physical, catalog, shared, independent, district) into the same ordinary model before execution. Also cover grouped NWG evidence and native candidates. Never silently choose the first of two owners. |
| PhysicalGraphExecution, H505xMonthlyGeneratorRequests | Existing generator grouping and provenance | A graph alone does not establish a monthly inlet. Supply emitter, distribution, storage and air-treatment quantities before dispatch. Aggregate by building, device, service and time. Settle shared auxiliaries and generation once. |
| H5050CommonMonthlyPublication, H5050SixStateProductionReceipt, Results | Independent state identity and reporting | Commit the same calculated state to chart, CSV and Results. Track balances, capacity coverage, validated interpretation and statutory eligibility separately. |
| ISO 52016, EawIso52016TerminalCapacitySource, En15316C4HourlyCouplingRuntime | Dynamic zone state, terminal ceiling and explicit capacity limitations | Connect the same equipment path before solving. The existing post-solve C.4 calculation cannot by itself feed unmet capacity back into room temperature. Preserve simultaneous lighting/terminal and shared-wall guards until coupled tests pass. |

### Time model and dependency order

1. Freeze one physical graph per authored revision. Resolve shared ownership independently of calculation duration. Physical emitter ID, circuit ID, zone assignment, source ID and service remain traceable for every posting.
2. Materialize actual, reference and allowable definitions independently. Apply scenario substitutions before resolving operating periods. Bind each evaluation to one climate fingerprint. Do not size installed equipment again when changing climate.
3. Compute schedules, lighting, gains and air pre-balance. Resolve useful loads by B 8110 monthly or ISO 52016 hourly. Keep the interface explicit about kW, kWh, duration, temperature and zone.
4. Calculate required emission, distribution, storage and generation. Feed recoverable losses back into the thermal and air balance until the existing convergence criteria hold. Intermediate iterations create no additional carrier postings. Hourly storage state advances only on accepted steps.
5. Record accepted supply, unmet demand, imported energy, ambient energy, losses, exports and storage change separately. Allocate downstream shares without duplicating building totals. Scope each failure to its dependent results. Compare the first differing intermediate before annual totals.

A single shared emitter definition does not imply a common numerical timestep. An hourly controller needs an available power limit and achieved delivery. The monthly calculation needs the applicable loss characteristics and calendar. The code change here unifies one characteristic and the monthly loss lookup. It does not complete the entire equipment graph migration.

## Recovered mathematical decisions

Targeted review used the 2025-10-15 editions and OIB RL6 September 2025. Keep source documents outside Git. Only checked scopes are described below.

| Boundary | Executable rule or evidence | Remaining distinction |
|---|---|---|
| B 8110-6-1 §10, H 5050-1 §7.2.7 | Preserve independent RK/SK demand and the certificate heating baseline for each reference state. M01 checks all four baselines from both outer executions. | The heating-only nonresidential analogue cannot stand in for equipment cooling demand. |
| H 5056-1 Tables 3 and 22–24, Eqs. 64–65 | Room control, emission and accounting contributions sum in W/m². Multiply by heated days, daily hours and reference floor area, then divide by 1000 for kWh. Use the existing kernel. | The prior hourly fallback conflated fan coil and radiator. The table lookup rejects an absent type. Monthly loss, curve exponent and physical output capacity are different properties. |
| H 5056-1 §§8.5 and 9, OIB §8.3 | Separate the combined boiler design candidate from heat-pump duty bounds. Reconstruct temperature-class capacity and simultaneous DHW occupancy. | Section 9.2.1 requires runtime below available interval duration. A feasible engineering minimum alone does not establish a unique prescribed reference rating. |
| H 5057-1 §7 and REF11F/G recovery | Retain Eq. 10 hygienic transfer, Eq. 11 night term, Eq. 104 process correction and once-only fan ownership. | Signed cooling characteristic support must be tested separately for heating and humidification before widening applicability. |
| H 5058-1 §§6.1–6.2 | Distinguish air-handler output, room contribution, duct losses, and available static cooling. Eq. 9 is a period boundary. | Outside-period demand and positive in-period shortfall require different evidence. Do not create a static terminal for an air-only system. |
| H 5059-1 §§5–6 | Keep lighting electricity and thermal gains tied to one profile, area and calendar. | Confirm each monthly posting and gain against the independent fixture before replacing its supplier. |
| H 5050-1 and OIB §§8.2–8.3 | Preserve humidification as its own carrier use outside the M01 EEB sum. Select conventional RH and the direct-electric TW expenditure from the combined benchmark. | Avoid counting unselected benchmark RH a second time. H5050ReferenceRequirementBoundary.NormativeLimitAvailable currently returns false unconditionally. H5050ReferenceServicePair.StatutoryAdmission also returns false. Replace capability flags only with proof derived from the selected services and independently qualified policies. |

### First divergences

The 44 records include 28 conventional and nine local catalog configurations, one local fuel-cell T59 and six NWG air configurations. Nine site sizing extensions involve 4, 11, 12, 32, 33 and four variants of 35. Cases 11 and 12 also account for the two historical accounting states. All six shortfall states belong to 41. All six declared physical engineering states belong to the fuel cell. The remaining 241 states are comparative. Test these families by physical properties. Never dispatch by the case number.

For M01 at 25225e4, 72 monthly final-energy reconciliations and 72 cooling allocations passed independently. Maximum monthly EEB residual was 9.095e-13 kWh. Actual RK and SK were source closed. Both executions returned identical maps of the four certificate baselines.

| State | EEB kWh/(m² a) | Combined candidate kW | January joint bound kW | January heating-duty bound kW |
|---|---:|---:|---:|---:|
| Actual RK | 146.05946 | — | — | — |
| Actual SK | 176.96313 | — | — | — |
| Ref RK | 129.94161 | 4.54830 | 3.92265 | 5.35208 |
| Ref SK | 153.46755 | 4.54830 | 5.83370 | 8.47986 |
| Zul RK | 119.63411 | 3.51764 | 3.09667 | 3.93612 |
| Zul SK | 135.94749 | 3.51764 | 4.58663 | 6.26559 |

All four peak bounds occur in January and are driven by heating duty. Check temperature-bin day counts, daily operating hours, sink temperature and allocation of combined service time before changing capacity. The executed capacity uses a numerical margin. The mixed-service allowance checks alone cannot close the reference requirement.

Zul RK in-period unserved cooling is 942.63304 kWh. June, July, August and September contribute 182.09883, 209.26370, 235.36820 and 315.90240 kWh respectively. June corrected demand of 404.50462 kWh exceeds RLT room delivery of 222.40579 kWh with zero static delivery. Trace the upstream reference air characteristics and period allocation. Changing the annual EEB arithmetic cannot correct this difference.

## Reproduction and retirement criteria

Run the semantic workflow in both compilation contexts. Extract the qualification artifact and its nested EVIDENCE.zip files. Run the evidence reader with any available subset of the following arguments.

```sh
python tools/architecture/reconcile_evidence.py --architecture architecture-evidence --historical validation/monthly-comparison/44-case-route-census.json --m01 integration/master/m01
```

This reader checks the saved M01 no-export contract only. It rejects duplicate states, altered postings, inconsistent climate baselines and exports. It cannot certify a new calculation or another carrier boundary. The reconstructed curves should be tested at 20 days, 10 h/day and 100 m² with thermostatic control and individual billing. Expected losses are 27.5, 30 and 35 kWh for fan coil, radiator and surface heating.

Retire each legacy supplier only when ordinary authoring, direct property entry and round-trip persistence produce the same physical graph, intermediate vectors and independently assessed outputs. Keep historical receipt checks separate from the ≤0.01 kWh/(m² a) indicator check. Exercise device renaming, reordered zones, split and shared services, partial heating/cooling coverage, missing inputs and an unseen topology. Require actual Windows/Rhino execution before claiming native acceptance.
