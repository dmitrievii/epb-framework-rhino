# Settlement correction evidence

Source authority: H5056-1:2025-10, PDF pages 33 (Eq.21) and 40
(Eq.38), inspected directly in the verified external normative library.

The diagnostic Eq.38 field previously omitted deductions and coupled the
auxiliary deduction to gross-runtime selection. It is now populated at full-system
settlement from actual service operands, including solar, environmental heat,
HP drive electricity and WV/WT auxiliary credits, with a nonnegative boundary.
No production energy posting or operating-authority admission was changed.

Stage 13 is actual Eq.14 HEB with separate heating/DHW auxiliary vectors.
For Annex D cases this is the mean-unit result. The evidence exporter checks
against that same boundary and retains the explicit whole-building aggregation.

Executed evidence:
- Phase54 `--hf71d-equations`: 11 scalar checks, exit 0. Decimal independent
  expected calculations include conditioned/unconditioned storage, zero load,
  excess deductions, negative and nonfinite inputs. This is not integrated
  storage-topology qualification.
- Phase510 shared-runtime and gross-runtime: four cases / 48 months each,
  exit 1 each, four SOURCE_GAP cases and zero monthly oracle passes each.
- `export_settled_ledgers.py`: exit 0; all 96 Stage 13 residuals zero.
- Full validator: exit 1, established 14 material monthly discrepancies;
  234 published, 220 monthly-equivalent, 222 annual-equivalent, zero receipt
  blockers. Blind 174/192, 9280 checks. Five integration suites and hourly pass.
  Run directory: runs/validation/20270101T164724_259470Z.

Reproduce the scalar checks with `EPB_LOCAL_SDK=1` and
`python build/local_dotnet.py run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests/IVANCALC.Eaw.H5056.Phase54.Tests.csproj -c Release -- --hf71d-equations`.
Run the existing Phase510 runner with `E5D5B12F_MODE=shared-runtime` and
`gross-runtime`, repository root and output directory as its two arguments.
Feed both service-balance-trace.json files to export_settled_ledgers.py.

Remaining: independent complete Eq.38 HP-boundary oracle, integrated storage
location negative controls, statutory Annex C/Part2 authority and admission,
authoritative CI and native Rhino runtime qualification. No new admission claimed.
