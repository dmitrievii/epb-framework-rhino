# Stage 6C.3.1 — Explicit PV System Performance Factor Choice

## Change requested
Both methods for PV modules with a free rear surface are retained as **explicitly selectable** alternatives in Stage-D Photovoltaic -> Installation:

| Persistent Installation token | Grasshopper label | factor | source |
|---|---|---:|---|
| FREE_STANDING | Free-standing · H 5056 (fPVA = 0.82) | 0.82 | ÖNORM H 5056-1:2025, Table 53 |
| REAR_FREE_EN15316_METHOD6 | Rear surface free · EN 15316-4-3 Method 6 (fperf = 1.00) | 1.00 | EN 15316-4-3:2017, §6.2.4.7.2 |

The existing six other H 5056 installation choices remain unchanged. The default is still `ROOF_MOUNTED` (0.80). The new method is **not** selected automatically by climate, calculation step, use profile, or geography. The author explicitly chooses the token. All dependent energy calculations use the same common PV gross-production equation and the selected numeric factor. PV peak power and module area are unchanged by switching factor.

## UI and persistence
- The `Installation` input has eight alternatives in **new** Photovoltaic components.
- Older Grasshopper definitions can have a preattached `Installation` Value List containing only the original seven. A new additive, name-checked scheduled-list upgrade **appends the missing choice without clearing or resetting the previously selected item**. Non-ValueList sources, renamed lists, multiple sources, and user-provided incompatible controls are left untouched.
- The full selected factor, installation token and normative source are carried in typed `EawPhotovoltaicData`/`SourceNote` and subsequently through existing Zone Manager / Calculate paths.
- An explicit selection of EN Method 6 emits `EAW-STAGED-PV-109` explaining the 0.82 vs 1.00 conflict. No legal `SolG/Komp/Opt` partition or H5056/H5050 posting is fabricated. Existing Stage6C.3 numerical-posting blockers stay in force.

## Validation
- Phase6.7 PV workflow test: PASS, including both selectable tokens, both factors, unchanged peak power, different normative provenance, common PV equation and the exact 1/0.82 production ratio for matched irradiation.
- Stage-H: 114/114 PASS.
- Stage6B.6: 30/30 PASS.
- .NET 8 monolithic stub compilation: 0 warnings/errors (completed before subsequent nonmonolithic regression runs).
- Native Windows/Rhino 8 Value List additive upgrade: not executable in this environment; user acceptance pending.
- The separate older Stage-D suite has unrelated existing fixture failures (e.g. its old thermal-system assumptions) and is **not** claimed as fully passing. The changed PV catalog assertions within it reached PASS.

## Traceability
EN 15316-4-3:2017 §6.2.4.7.2 defines free-rear fperf=1.00 in Method 6; ÖNORM H 5056-1:2025 Table 53 specifies the free-standing fPVA=0.82 national category. They are distinct input methods. The shared gross PV equation is mathematically the same; only the selected input factor differs. The engineering selection must not be misrepresented as a generally accepted national default.

## No silent numerical changes
This release does not alter the common PV equation, solar-thermal equations, storage, H5056/H5050 energy posting, building geometry, or ISO 52016 numerical solver.
