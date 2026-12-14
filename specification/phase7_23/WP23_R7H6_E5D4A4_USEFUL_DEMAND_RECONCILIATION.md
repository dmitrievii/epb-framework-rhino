# WP23 R7H6 E5D4A4 — validation-only reconciliation

Status: partial development checkpoint, statutory HOLD. All 724 production C# files unchanged from E5D4A3. No release lock advancement.

## Source references
- B8110-5:2025 tables 4, 8, 9: monthly operating days, daily heating hours, useful DHW rates (21/28/9 Wh/(m² BGF d) for EFH/MFH/office).
- H5056-1:2025 Eq. 8, 21, 28, 32, 34, Tables 7–11; Table 10 separates equal-diameter insulation from 2025 (0.20 W/(m K)) and pre-2025 (0.24).
- H5056-2:2025 Table 42 pp.43–45: office, circulation, unconditioned distribution, conditioned riser, steel branch, 3/3 insulation, no tank. Installation era not declared. The embedded transfer uses 0.24, current production uses 0.20. Diagnostic selection is not a normative decision.
- H5056-2 §4.2.1: Fall 2 uses reference equipment. OIB RL6:2025 §8: gaseous and automatically fed biogenic reference boiler coefficients. Existing §18 rows with identical coefficients used in an isolated diagnostic for supported conventional boiler presets. Year merely identifies the coefficient row, not the installed year. Same fixture power, topology and gain state retained; no complete reference-equipment admission.
- H5050-2:2026 corrigendum is Table 126 only. Gas service comparison uses the unchanged 2025 locked oracle (combinations 2, 6, 17, 23), reverse conversion of rounded PEB service columns with OIB 2025 1.10 gas and 1.43 electricity factors. Not an independent monthly service reference.

## Verification
38 scenarios; materialized 456/456 monthly and 38/38 annual numerical PASS; default raw 419/456 and 34/38 FAIL; explicitly historical-insulation diagnostic 456/456 and 38/38 numerical PASS, release exit 2 HOLD. All three independent common monthly audits passed 432 checks each. Useful DHW source audit 780/780 exact. Two H5056 censuses 98/113 executed, 0/113 strict accepted. Reference-coefficient diagnostic 14 evaluated cases, 10 changed; actual equipment unchanged. No new production code or full physical regression. Prior compiled E5D4A3 modular dependencies reused for the fresh tool builds. Full project build attempt timed out; standalone source-based tool build against parent modular binaries succeeded. Reproduction launcher syntax checked only.

Diagnostic runner reports numerical status separately from admission; invalid diagnostic flag without raw replay is rejected. Candidate schema accepts v1.2 receipts and retains numerical shape constraints. Embedded fixture data and both oracle corpora are immutable. No normative PDF content distributed.

Known receipt issue: legacy H5056RecoverableDhwBreakdown.ConditionedPipeEquivalentLengthFactor reports distribution equivalent factor (1.70 in office case) although conditioned riser uses 1.35. Independent audit uses Table 11 factor and actual power, not this mislabeled field. Production receipt correction remains open.
