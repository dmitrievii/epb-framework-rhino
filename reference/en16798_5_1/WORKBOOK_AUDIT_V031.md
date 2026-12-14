# EN 16798-5-1 — v0.31 full companion workbook validation and conflict adjudication

**Status:** workbook evidence audit completed; full normative numerical qualification **not** claimed.  
**Baseline:** `standard_package_v0.30_authoritative_validation_and_release_readiness.zip`  
**Companion workbook:** `Demo_EN_16798-5-1_2026-05-12.xlsm`  
**Workbook SHA-256:** `2dea94cb5d8f253444e0b3ea86fce8294c8d0934e41ea7f29e8a7602e65e9c8c` (matches v0.30 inventory).  
**Standard:** ÖNORM EN 16798-5-1:2017-12 / EN 16798-5-1:2017.

## 1. Objective and evidence hierarchy

The audit extracts and checks the complete stored workbook formula surface; maps **174** inventoried normative equation relationships to their existing Python implementation and explicitly labelled Excel formulas; reproduces independent Python numerical checks; and documents conflicts without silently changing physical code.

**Three evidence levels must not be confused:**

1. **Independent normative Python–workbook evidence:** execute the traced Python function on independently specified input values and compare its result to the stored workbook cache. There are **13** such comparisons, all exact matches. This is the strongest available numerical evidence but covers only one workbook configuration.
2. **Workbook formula/cache self-consistency:** calculate the value of each formula *using the saved dependencies as inputs* and compare to the saved result. This checks stored spreadsheet computation, not the independently implemented EN standard equation.
3. **Structural relation coverage:** a source equation or procedure is visibly labelled by the workbook or indirectly linked via formulas. A non-active branch is **not validated numerically** merely because a formula is present.

No Excel VBA macro or full calculation engine was executed. The saved workbook results are not independent proof of a complete software run, nor a formal normative corrigendum.

## 2. Workbook inventory and complete formula check

| Evidence category | Number |
|---|---:|
| Worksheets | 10 |
| Formula cells (all sheets) | **36,697** |
| Scalar numerical saved-value matches | **9,666** |
| Scalar textual / blank saved-value matches | **27,017** |
| Blank-to-zero Excel semantics verified | **7** |
| Array-formula anchors independently checked by NumPy linear algebra | **6** |
| Array-formula cached result cells checked | **59** |
| Formula cells with unresolved consistency | **1** |
| Saved time-series intervals configured | **48** |
| Macro-written numeric outputs in these 48 intervals | **1,392** |

Thus **36,696 of 36,697 formula cells have their cached results reconciled** using direct expression evaluation, Excel blank semantics or matrix algebra. This is **not** 36,696 independent checks of EN 16798-5-1; 26,929 of the reconciled results are blank cells, and 72 are `"-"` inactive values. The `Output_series` sheet alone contains 32,037 formula cells, of which 26,929 have no saved value; many are placeholders for up to 10,000 potential intervals. In addition, the 48 displayed output intervals were populated with static values by a macro, not retained as formula chains.

Saved `Method_calculation`: **154** formulas, **94** numeric cached outputs. For branches with `"-"`, the archived workbook provides structural but not numerical evidence.

**One workbook-integrity defect:** `Method_input!E136` includes a literal `#REF!` when `System_configuration!B111=2`. The saved setting is `B111=4`; hence this is a dormant damaged branch. It must be repaired and retested before that operating mode can be admitted. This is a **workbook defect**, not evidence that the 2017 standard is wrong.

**Six array formulas**, verified via independent numerical linear algebra, include `MINVERSE(M)`, `MINVERSE(O)` and four `MMULT(...)` operations. All six pass at `1e-8 * max(1, abs(expected), abs(cached))` elementwise tolerance, with 59 cached elements checked. See `WORKBOOK_ARRAY_FORMULA_VALIDATION.csv`.

## 3. Relation-level coverage (174 equation relationships)

| Evidence status | Relations | Share of total |
|---|---:|---:|
| Independent Python ↔ workbook numeric PASS | **13** | **7.47%** |
| Active cached workbook equation; independent Python comparison missing | **79** | **45.40%** |
| Direct workbook formula present but inactive in saved configuration | **55** | **31.61%** |
| No direct workbook formula mapping | **23** | **13.22%** |
| Source ↔ workbook conflicts, excluded from validation | **4** | **2.30%** |
| **Total** | **174** | **100%** |

**151/174 = 86.78%** have a direct labelled workbook formula. **95/174 = 54.60%** have an active numerical cache in the saved configuration (including three source-conflicted relations); this does not equate to validated Python coverage. **13/174 = 7.47%** have an independent Python numerical comparison from this workbook. In the source package the normative equation inventory is classified as 173 implemented + 1 implemented as validation reference; implementation coverage and workbook evidence coverage are distinct.

The **23 without direct labelled formulas** include all ten Annex C expressions `(C.1)`–`(C.10)`, two Annex D variants `(D.2a/b)`, and main-body operations `(32e)`, `(32f)`, `(34e)`, `(51a/b)`, `(52a/b)`, `(60a/b)`, `(74e)` and `(75e)`.

**Annex D correction to v0.30 wording:** although `Method_calculation` does not itself contain the Annex D method rows, `Product_tech_data` contains explicit Annex D calculation formulas. **11/13** inventoried Annex D equation variants have direct labelled formula links and **9/13** have a numeric cached output. These should be classified as workbook **structural/cache evidence** pending branch-level independent validation, not as absence of all Annex D workbook content.

## 4. Independent Python evidence and regression

Replayed all 13 `selected_cached_value_comparisons` cases by importing the corresponding v0.30 Python functions, passing the stored arguments and comparing to the current workbook cache: **13/13 PASS with zero absolute difference**.

Ran `tests/test_authoritative_validation.py`: **20/20 PASS**.

An attempted run of the *entire* Python suite was interrupted by its execution limit partway through; do not report the entire v0.30 test suite as freshly rerun. The separate target authoritative tests did finish.

## 5. Conflicts requiring clause-level adjudication

**Pre-existing source/workbook conflicts (exclude from independent normative coverage):**

| ID | Scope | Evidence and provisional disposition |
|---|---|---|
| WB-CONFLICT-01 | Table 27 density altitude | `Method_input!E146` uses denominator **288** versus **293** in the frozen 2017 source. Current inputs yield **1.158356364** vs **1.159123986 kg/m³**, an approximately **−0.0662%** difference. Retain frozen 2017 source until an authoritative amendment is established. |
| WB-CONFLICT-02 | (23d)/(24d) variable airflow | Workbook adds `MIN(nominal flow, ...)` clamps not in printed frozen 2017 relation. Branches are numerically active but excluded from authoritative agreement. Physical control limits must be adjudicated separately. |
| WB-CONFLICT-03 | (29c) supply air control | Workbook adds a maximum supply-temperature clamp not present in frozen 2017 relation. Saved branch inactive. Exclude until provenance is resolved. |
| WB-CONFLICT-04 | (77) heat recovery latent term | Workbook `Method_calculation!D153` implements a humidity term using `rho_a,ref/r_w`; frozen source uses a different coefficient involving `r_w/c_p,a`. Do not treat cached equality as independent normative validation. |

**Additional interpretation/quality flags:**

- **(29b):** `Method_calculation!D51` uses multiplication in the outdoor-temperature compensation term; v0.30 explicitly tracks it as `implemented_as_validation_reference` because the published companion workbook supports this interpretation. The saved branch is inactive (`"-"`). **This is not a corrigendum or a successful numerical check of the branch.**
- **Workbook `#REF!` at `Method_input!E136`:** dormant integrity defect requiring repair before selector `System_configuration!B111=2` can be validated.
- **Unexecuted methods:** single stored configuration cannot activate the missing branches of AHU controls, ground Annex C, every rotary Annex D variant, and every source/heat-recovery combination. Companion workbook alone cannot quantitatively certify these without further scenarios and original scope corroboration.

Do not merge competing source and workbook formulas as separate executable branches in EPB Rhino; decide the effective single physical operation with documented priority and clause-level evidence.

## 6. Delivered machine-readable evidence

- `WORKBOOK_ALL_FORMULA_CELLS.csv`: **36,697** formula records, including expanded shared formulas, cached value, interpreted result, discrepancy/tolerance, and worksheet address.
- `WORKBOOK_ARRAY_FORMULA_VALIDATION.csv`: six array expressions and 59 output elements verified.
- `WORKBOOK_SHEET_SUMMARY.csv`: all ten sheets, caches and check statuses.
- `STANDARD_PYTHON_WORKBOOK_RELATION_MATRIX_V031.csv`: each of 174 relationships with Python artifact, workbook coordinates, active/inactive flags, independent Python evidence status and conflict handling.
- `PYTHON_WORKBOOK_INDEPENDENT_NUMERICAL_CASES.csv`: 13 real Python vs workbook checks with inputs, outputs and exact error.
- `CONFLICT_ADJUDICATION_REGISTER_V031.csv`: four source/workbook conflicts plus the (29b) interpretation and the dormant `#REF!` defect.
- `WORKBOOK_48_INTERVAL_CACHED_OUTPUTS.csv`: 48 stored calculation outputs, for controlled future dynamic replays. These are macro-generated cached records, not an independently replayed 48-interval series.
- `audit_v031.py`, `matrix_validation.py`, `verify_python_cases.py`: reproducible read-only evidence extraction and comparison. Source workbook and its VBA are **not bundled or altered**.
- `EN16798_5_1_V031_VALIDATION_EVIDENCE.xlsx`: human-readable multi-sheet index and control matrix (separate deliverable).

## 7. Honest readiness for integration

**Evidence extraction:** completed on all extant formulas and array calculations for the provided workbook snapshot.  
**Full independent EN-to-Python numerical qualification:** **not completed**; currently 13 strict Python comparisons, with 79 additional active relationships offering candidates for new independent checks.  
**Workbook branch exhaustiveness:** **not completed**, due to one saved configuration and 48 macro-generated periods.  
**Conflict adjudication:** source/workbook conflicts isolated with explicit HOLD status; no unapproved normative changes introduced.  
**EPB Rhino production integration:** **not attempted** as part of this v0.31 workbook evidence task.

**Next high-value test:** create controlled alternate workbook scenarios with audited source inputs for currently dormant branches and compare against Python. This requires an Excel-compatible **actual calculation/VBA runtime**, and the correct legal/normative authority for clauses with source/workbook conflicts; never infer those results from cached values alone. Until then, leave the conflicting branches in HOLD.
