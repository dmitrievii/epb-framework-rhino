# Stage 6F.1 — EN 15316-4-8:2017 — Normative Audit & Frozen Air/Radiant/Local Heating Contract

**Baseline:** Stage 6E.5R1 Source ZIP (`2f9eac26a0ab2a6b593d6b2f8d7ed325314763bfe1508c65a71103c32001f69f`).

**Primary standard:** BS EN 15316-4-8:2017 (66-page publication), user Library original. **Informative companion:** PD CEN/TR 15316-6-9:2017. **Independent implementation:** user-supplied Python `EN15316_4_8_2017_standard_package_v1.1_final_2017_spreadsheet_validation.zip` (SHA-256 `198dd8060ced72ef2380b16c032eb3f9375dee78fa8473d1d23c415b22e73415`).

## Standard → audit inventory → contract → tests

| Standard requirement | Frozen C# treatment | Numerical execution status |
| --- | --- | --- |
| §5.1 / Tables 4, 6/7, 9/10 output: Qmax, room heat, fuel input, recoverable generation losses, auxiliary electricity | Output boundaries and owners documented; no energy values posted | Future 6F.2 |
| §5.2 LRH_CTRL_POW / LRH_WCONN selection | Explicit control; Clause 6 / Clause 7 / Clause 8.3+6 route derived from frozen fields | Route selection complete; numerical kernels deferred |
| §5.3 installation room and neighbouring spaces | Installation room required; dedicated transfer equipment, positive capacity, receiving room distinct | Load distribution proportional to rated power deferred |
| §5.4 Annex A choices | National/application sheet reference mandatory, external data not invented | 22 Annex A populated table choices remain external |
| §5.5 Eqs. (1)–(3) net/gross fuel heating values | Explicit calorific basis and two values for gross conversion; no input conversion at freeze | Future 6F.2 |
| §6 on/off, §7 high-low/modulating | Separate control paths, source-specific static parameters with frozen provenance | No fuel/heat calculations in Stage 6F.1 |
| §8.2 local stoves without water | Clause 6 or Clause 7 selected from frozen power control | Future 6F.2 |
| §8.3 water-connected stove | Clause 6 path, separate rated air/water outputs and unique hydronic heat owner | Eq. (77)–(81) deferred; no independent water control invented |
| §9 quality control | Individual validations and origin checks | Numerical §9 report deferred |
| Informative Annex B default values | Explicit opt-in and exact Annex B selection reference required | Never auto-populate product values |
| Informative Annex C ecodesign mapping | Python reference retained as non-normative mapping, not automatically selected | Future integration |

### Audit inventory integrity (from Python v1.1; NOT C# equation-completeness claims)

- 174 clause-register records: 157 normative, 17 informative.
- 99 equation/rule records: 81 numbered equations and 18 informative Annex C mapping rules. These are implemented in **Python reference**, not in new C# numerical kernels.
- 60 table records: 35 implemented as data; 3 notation/context (no executable code); 22 Annex A template tables require national/application selection.
- 21 procedures: 20 implemented in **Python reference**, one external Annex A application-data procedure.
- 23 external dependencies = 22 Annex A template tables plus one Annex A application-data procedure.
- 37 source-issue records. Each retains Python v1.1 disposition, not a change to the normative text.
- Python v1.1 `pytest -q`: **526/526 PASS** locally in this run. The Python package's release status is `CLASSIFIED_COMPLETE_WITH_EXTERNAL_DEPENDENCIES`.

**Validation authority boundary:** the v1.1 candidate accompanying workbook was confirmed byte-identical to a 2014 pre-publication spreadsheet. Thus a **distinct final-2017 spreadsheet validation has not been established**. The accompanying CEN/TR is informative; the printed Annex C example and spreadsheet formula chain are supporting evidence, not proof of legal conformity. No source-defined numerical energy acceptance tolerance has been established. See the packaged read-only Python report and `source_issue_register.csv`.

## Frozen contract in EPB Core

`src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part48FrozenAirRadiantLocalContract.cs`

1. Immutable snapshot of static heater identity, installation room, fuel, family, method, evidence, selected parameters, dedicated neighbour transfer, optional water circuit and auxiliary owners.
2. A heater belonging to the shared AHU must identify that ventilation owner; independent equipment must not reuse the fan's device ID. No double-posting of blower/fan or pump electricity.
3. A stove's room-air output and hydronic output are separate physical services. The water output is coupled to the room heating in §8.3; this release does not invent independent water-demand control.
4. No static late read-back from Calculate. `En15316Part48RoomDemandReceipt` validates dynamic demand identity and time basis without changing the frozen configuration.
5. Static device parameters use typed identifiers and traceable evidence. This is a **Stage 6F.1 contract**, not a claim that all §6/7 numerical input quantities are yet covered or calculated by C#.
6. New Zone Manager editing UI and actual Calculate source wiring are **not implemented**; Stage 6F.1 validates the software boundary only.
7. Any missing applicable Annex A/national choice remains a source blocker for certification-grade calculation. Informative Annex B cannot silently stand in.

## Physical and normative source risks retained for 6F.2+

- §6.4.5.3 editorial cross-references (e.g. iteration Eq. (37) versus quoted Eq. (38)) and §6.3.1.2.9 auxiliary factor mismatch are recorded in Python source-issue inventory; only one physically consistent future executable route should be used.
- Potential overlapping combustion/air-transport/space-ventilation heat and electricity streams must be reconciled with EN 15316-2 and ventilation ownership before posting results.
- §5.3 multiple heaters in one room require rated-power proportional load allocation; this contract alone does not assign energy or introduce fictitious shares.
- §8.3.5 Eq. (80) room/water output ratio requires nonzero rated direct room heat; zero would make the calculation singular and is rejected.
- For a mixed static warm-air/ventilation system, AHU air-mover power is owned by ventilation, while combustion/heater internal auxiliaries remain generator-owned; separate device IDs are required.
- Native Rhino 8 on Windows, end-user Zone Manager editor, numerical outputs, H5056/H5050 postings, and integration with ISO 52016 are **not verified** in this stage.

## Verification commands

Python reference was executed outside the source ZIP with `python -m pytest -q`, yielding **526 passed**.

For the new C# contract on Windows (with .NET SDK 8):

```bat
scripts\RUN_STAGE6F1_EN15316_4_8_CONTRACT.bat
```

Or cross-platform:

```bash
dotnet run --project tests/IVANCALC.Epb.EN15316Part48Stage6F1.FrozenContract.Tests/IVANCALC.Epb.EN15316Part48Stage6F1.FrozenContract.Tests.csproj -c Release
```

The immutable inventories and Python v1.1 ZIP are preserved within the Source ZIP under `audit_inventory/en15316_4_8` and `references/en15316_4_8_2017`. Licensed original PDFs are not redistributed.

**Next stage:** Stage 6F.2 — EN 15316-4-8 Clause 6/7/8 Numerical Heating Physics & Independent Python Parity; detailed split of recoverable losses, auxiliary ownership and system-source coupling before Calculate.
