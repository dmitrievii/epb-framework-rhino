# Stage 6D.1 — EN 15316-4-4:2017 normative audit and frozen CHP generation contract

**Release scope:** normative crosswalk, immutable source authoring, independent input validation, upstream M10-8 receipt contract, and validation provenance. **No new executable CHP energy calculation or H5056/H5050 posting.** This document is a source audit, not a certification statement.

## Governing sources and evidence hierarchy

1. **EN 15316-4-4:2017**, final published standard (provided original BS EN PDF, 32 pages) governs equations, allowable CHP appliance/fuel/system codes, test-point definitions, and calculation boundaries.
2. Python `standard_package_v0.9_final_audit_original_normative_priority.zip`, independently rerun in this phase: **205/205 pytest PASS**. Its extracted inventories and implementations are the traceable numerical reference for the next phase, NOT an independent final-EN validation oracle.
3. **CEN/TR 15316-6-7:2017** is informative. Its worked numerical example is an imperfect diagnostic fixture. In particular the printed Eq.(12) result conflicts with the final EN equation and supplied inputs.
4. The **2014 Demo prEN spreadsheet** is historical draft evidence, never a replacement for final EN.
5. National ÖNORM H 5056-1:2025 CHP §15 and H5050 govern *national result posting* separately; no implicit substitution of product values or carrier factors.

## Normative mapping (clauses and calculations)

| EN 15316-4-4 clause | Equations / table | Calculation and ownership boundary | Stage 6D.1 status |
|---|---|---|---|
| 5.1, 6.1 | Tables 5–6 | Fuel input by carrier; useful heat, electricity, aux energy, recoverable losses, quality metrics | Frozen output obligations; no posting |
| 6.2–6.3.4 | Tables 7–11 | Product identity and testing (EN 50465 / ISO 3046-1); mCHP test points; control and operating inputs | Typed static source and externally supplied dispatch |
| 6.4.1 | Eq.(1) | Actual heat power limited by tested capacity; required `Q_CHW,gen,out` is external | Numerical stage pending |
| 6.4.2 | Eqs.(2)–(4) | Piecewise electric power and gross electrical output | Numerical stage pending |
| 6.4.3 | Eqs.(5)–(7a) | Explicit aux-power interpolation **or** measured net-output standby alternative | Branch frozen explicitly; numerical stage pending |
| 6.4.4 | Eqs.(8)–(15) | Pilot and standby losses; test-point heat-loss conversion; interpolation of **absolute** test-point losses | Numerical stage pending |
| 6.4.5 | Eqs.(16)–(17) | Only standby loss is recoverable, and only for `CGN_LOC=INT` | Location frozen; recoverability pending |
| 6.4.6 | Eqs.(18)–(24) | Total input = heat + electricity + generation losses; assign *one* explicit fuel carrier | Fuel frozen, carrier posting disabled |
| 6.4.7 | M10-8 | Controller supplies useful heat target; user/system dispatch is external | Required external controller and output receipt |
| 6.4.8 | storage | Storage losses calculated separately, not embedded into CHP test-point losses | External storage owner identity required if present |
| 6.4.9 | temperature | No additional temperature correction in this normative method | No invented correction |
| 7 | Eqs.(25)–(29) | Diagnostic efficiencies, equivalent operating time, expenditure, net electric/heat ratio | No invented acceptance threshold |
| 8 | Checklist | CE, type, supplementary heat source, operating temperature, hydraulic isolation | Compliance verdict not assessed |
| Annex A | A.1–A.4 | Normative selection codes and input template | Exact source code lists enforced |
| Annex B | B.1–B.4 | Informative defaults only where explicitly selected | Opt-in with recorded provenance |

### Package inventory provenance (Python v0.9)

- Equations: **30/30 implemented** in Python; the inventory includes Eq.(7a).
- Tables: **19 classified** (15 data/implementation, 4 no-code).
- Procedures: **11 classified** (8 implemented; 1 external-reference-required; 2 explanatory/no-code).
- Cross-clause interface contracts: **12**; 5 resolved, 5 external references required, the remainder categorized without unresolved implementation blockers.
- Source conflicts: **7 classified**; zero unresolved choice of governing formula.
- Quality of validation: **no independently confirmed clean final-EN end-to-end case**. The Python implementation/audit-integrity gate is PASS, its independently validated-release gate is **BLOCKED**. This status must propagate into C# release reporting.

## Seven CEN/TR source differences

| ID | Issue | Resolution in EPB Rhino |
|---|---|---|
| SC-001 | TR appliance `FC` versus EN Annex A.1 `FCP` / `FCS` | No alias; explicit exact codes only |
| SC-002 | TR Eq.(12) prints **33.431 kW** whereas final EN and disclosed values imply about **33.793 kW** | EN governs; do not adjust hidden parameters to fit TR |
| SC-003 | TR Eq.(25) subtracts auxiliaries whereas EN uses gross electric output | EN governs |
| SC-004 | TR Eq.(27) omits the final time factor / unit inconsistency | EN governs, equivalent full-load hours |
| SC-005 | TR Eq.(28) includes a different denominator | EN governs: useful heat plus generated electricity |
| SC-006 | TR Eq.(29) divides by generation input instead of useful heat | EN governs: net electric output divided by useful heat |
| SC-007 | TR `CN_FUEL`/`CN_LOC` versus EN `CGN_FUEL`/`CGN_LOC` | Only normative identifiers are executable |

No parallel executable `normative_literal` variant or retrospective tuning to the informative worked example is allowed.

## Frozen C# contract

`src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part44FrozenChpContract.cs`

- Exactly one **physical CHP ID**, a frozen `SystemSetId`, normative `CGN_NR` and external **M10-8** controller ID.
- Exact Annex A codes `CGN_TYPE`, `CGN_USE`, `CGN_FUEL`, `CGN_LOC`, `CGN_HCON` and time basis. Unknown or ambiguous codes are rejected.
- Two full Table-8 product test points (**CHP100+Sup0** and **CHP100+Sup100**) plus independently recorded standby, minimum-load and pilot figures. Floating-point inputs are validated against source-listed bounds; no missing input is assigned a fictitious value. For the current interpolation boundary, distinct increasing operating points are required; coincident manufacturer points are explicitly blocked pending method adjudication.
- The standby thermal abscissa must have manufacturer/product evidence **or** the user must explicitly select the TR zero-load interpretation with exact provenance. The latter is *not* a normative Table 8 default.
- Mutually exclusive auxiliary measurement branches: interpolated aux power (Eqs.(5)–(7)) versus measured net-power standby alternative (Eq.(7a)); do not silently mix them.
- Heat service owner, electric bus, independent optional thermal storage ID, generator auxiliary device IDs and downstream auxiliary IDs are frozen. Identical physical auxiliaries across boundaries are rejected.
- `En15316Part44DispatchRequest` separately verifies input `Q_CHW,gen,out` and its M10-8 provenance. It does not infer Eq.(1) input from `Q_CHW,dis,in`; it does not invent a control law, supply a service split, calculate fuel input, or post to H5050.
- All static data originate in `ZONE_MANAGER:` authoring; Calculate may use only a frozen validated snapshot. The implementation does not yet add a completed CHP editor or install new default generation routing into the UI.

### Integrated CHP + supplemental boiler / storage

EN permits a supplementary boiler or storage included within a product-tested mCHP appliance as a *whole*. The two Sup test points describe that integrated **single product test boundary**. An additional separately modelled boiler (EN 15316-4-1) or tank (EN 15316-5) must not be charged again for what the tested combined product already includes. A distinction between **integrated tested supplement** and **external independently metered generator** must remain explicit in the later Stage 6D.2/6D.3 source-selection and physical topology. No automatic merging of both has been activated.

### H5056/H5050 intersection

Existing `H5056ChpSourceSemantics` includes Austrian CHP-specific logic and a previously documented hydrogen fuel-cell preset blocker. This code remains unchanged. The new EN 15316-4-4 source contract is *not* an automatic substitute for H5056 Table 68 or the earlier Stage 6C.9 shared-plant results. Future posting must transact generation input by one fuel carrier, gross electric production, auxiliary electricity and export/self-consumption with one physical owner and no double counting. For combined heating+DHW service, no arbitrary allocation of generator fuel to the two loads is permitted.

## Validation summary — Stage 6D.1

| Gate | Result |
|---|---|
| Python v0.9 reference `pytest` | **205/205 PASS** |
| C# frozen contract and M10-8 receipt tests | **43/43 PASS** |
| Monolithic .NET 8 Grasshopper stub build | **PASS, 0 errors, 0 warnings** |
| Cold-load and source-defined roster | **PASS, 133 components** |
| Native Windows Rhino runtime and GH UI | Not run |
| Normative CHP numerical equations migrated to C# | Not in Stage 6D.1 |
| Independent authoritative end-to-end numerical validation | **BLOCKED by missing clean fixture** |
| H5056/H5050 CHP posting | Not enabled |

## Next stage

**Stage 6D.2 — EN 15316-4-4 Normative Load-Profile Numerical CHP Physics**: port Eqs.(1)–(29) plus (7a), make exact source unit tests, stress both interpolation branches and explicit auxiliary measurement basis, reconcile full first-law energy closure with embedded product supplement, check method-specific stop/go and repeated fuel/electric posting; retain Python v0.9 as a traceable computational comparator, not a clean normative end-to-end oracle. Then **Stage 6D.3 — EN 15316-4-4 Hourly CHP + EN 15316-5 Storage / H5056/H5050 Atomic Coupling**.
