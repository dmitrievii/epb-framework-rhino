# WP23 R7H6 E5D4A6 — National assessment admission decision

**DEVELOPMENT ONLY — STATUTORY HOLD.** No production C# or frozen normative oracle changes. This increment adds validation instrumentation and a standalone independent audit. Do not install.

## Source adjudication

- H5056-1:2025 §8.5.7, Eqs. 110–118 and Table 65: the storage-temperature symbol in Eq. 114 is not defined for the storage-free H5056-2 Tables 2/15 gas-combination equipment. Retain existing named pipe-temperature analogy as source-open. Do not infer a boiler-temperature value from HEB. With other receipts frozen, Eq. 116 is monotone in standby coefficient for 0 <= f < 0.3. The 40°C Eq. 114 floor is the most favorable temperature in that conditional calculation. The inverse combined-loss budget is a conditional diagnostic, not an independent intermediate reference.
- H5050-1:2025 §7.4.3, Eqs. 68–77: Eq. 70 uses real gains and reference DHW recovery divided by allowable heat transfer; Eqs. 75–76 explicitly use real-state gamma, while Eqs. 71–74 use allowable-state gamma. The guard alternatives can yield different results in both directions. Retain existing gain-state interpretation IDs and source holds. The six-state export makes all upstream demand and system flow metrics available for audit, but does not establish reference DHW or maximum-reference source completeness.
- H5056-1 Eq. 320: HTEB includes environmental and net solar yields; do not compare HTEB to H5056-2 HEB. The independent audit checks the complete identity and the H5056-to-H5050 HEB transfer.

## Reproduction

The executed focused validation-tool build used .NET 8.0.423 and the existing E5D4A5 compiled normative/orchestration modules and their E5D4A3 dependencies. No production source changed. Run the recertification tool with the project root, output directory, and `--scoped-reference-boilers`. Expected current gate exit code: 2 (statutory failure). The expanded `maximum-reference-trace.json` explicitly reports statutory admission false for every executed maximum-reference vector. Its sibling-state `isComplete` field retains the existing execution-completeness semantics, not statutory certification. Run the standalone audit using:

```sh
python3 scripts/AUDIT_WP23_R7H6_E5D4A6_ADMISSION.py /path/to/scoped /path/to/audit --parent-scoped /path/to/E5D4A5/scoped
```

The evidence archive includes the two parent comparison files in `parent-scoped`. The Python audit succeeds (exit 0) independently of the deliberately failed national gate.

## Decision

The no-storage temperature assumption cannot explain the MFH gas residuals under frozen other inputs. The conditional inverse budget in 21 MFH months is negative; even eliminating all nonnegative combined-generator losses cannot explain these monthly targets under that frozen boundary. This does not uniquely identify a remaining upstream implementation defect. The reference equipment and gain state are still unqualified. No target-derived correction or numerical relaxation is justified. Preserve annual/monthly physical calculation independently; continue H5057/H5058 operator reconciliation with conventional national qualification explicitly open. Seek original H5056-2 intermediate workbooks or official clarifications for Eq. 114, Eq. 75/76 and Annex C. Monthly conversion-factor data remain independently missing.
