# C — H5058 common and independent cooling settlement

**Branch:** `feature/monthly-cooling`. Base: exact Master-approved integration commit. Start with shared RLT-only machine for M01, then independent and partially shared sources, static + air combinations as applicable.

**Own:** `src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/`, `src/IVANCALC.Eaw.Orchestration/National/H5058/`, `validation/suites/monthly-integration/cooling/`. Coordinate `H5057H5058ApEquivalentBoundary.cs` with V via Master, do not edit H5056, shared request contract or H5050/orchestrator.

Read `H5058CoolingCalculator.Calculate`, `.CalculateSharedDiagnostic`, `.CalculateSharedHeatingOnlyDiagnostic`, `.CalculateSharedDxComparison`, `.ToH5050Transfer`, `H5058SharedRltBinding`, `H5058CoolingAllocationReceipt`, `H5058SharedCoolingReceipt`, capacity/part-load catalog. Reuse existing machine and monthly operating-time calculations. Diagnostic receipt may not be posted as statutory energy. RLT-only means no invented static cooling; retain ownership if combined cooling. Preserve thermal absorption feedback contract with H and Master.

**Deliver:** real physical H5058 generation and distribution/aux energy for shared and independent chillers with typed input from V and thermal demand, one carrier receipt per physical machine and service; no duplication of equipment, electricity or losses. Document boundaries of absorption/reversible equipment, no unsupported summation of heating and cooling. Interface to Master for H5050.

**Acceptance:** positive air cooling for two AHUs, shared source balance, then distinct source cases; static cooling present/absent controls, correct capacity/part-load and service split, monthly/annual reconciliation, perturb EER of one independent source, reject unresolved/duplicate/missing input. Source closed only for supported authoritative inputs. Tests under own suite, ordinary Calculate admission by Master.

**Prompt:**
> Work only on C at the given base SHA. Read AGENTS and energy contracts, inspect the existing H5058 code, and finish real shared/independent monthly cooling settlement using qualified operators. Provide executable numerical tests and actual output evidence; do not rewrite H5057/H5056/H5050 or bypass admission. Submit PR to integration/monthly.
