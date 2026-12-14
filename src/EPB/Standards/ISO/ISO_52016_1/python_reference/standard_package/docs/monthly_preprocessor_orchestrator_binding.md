# v0.96 monthly preprocessor orchestrator and contract-to-helper binding

This document records the first executable monthly facade step after the v0.95 monthly contract schemas.

The v0.96 route accepts a typed `MonthlySolverInputContract`, validates that it has twelve months and no long-unoccupied-period branch, maps each monthly array into the existing Clause 6.6 integrated monthly helper input structure, executes `run_monthly_annual_loop_6_6`, and returns a `MonthlySolverResultContract`-compatible report.

## What is now implemented

```text
MonthlySolverInputContract
  -> validate_monthly_contract_for_helper_binding_v0_96
  -> monthly_contract_to_integrated_monthly_cases_v0_96
  -> run_monthly_annual_loop_6_6
  -> MonthlySolverResultContract-compatible result
```

## What is still not claimed

This is not raw workbook validation. It does not parse `Method_input`, `Input_c`, `Input_z`, `Input_p` or `ClimDat_m` from `.xlsm` files. It also does not connect the long-unoccupied-period branch.

## Intended next step

The next step is raw monthly input extraction from BEST600/BEST940 `.xlsm` into the v0.95/v0.96 monthly contracts.
