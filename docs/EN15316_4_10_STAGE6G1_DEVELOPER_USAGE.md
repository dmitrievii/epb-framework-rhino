# Stage 6G.1 developer integration and boundaries

The frozen contract is in EPB Core. Create an `En15316Part410WindAuthoring` from static Zone Manager parameters, call `En15316Part410FrozenWindValidator.Freeze`, and persist the returned object via a future explicit Zone Manager schema (not implemented in this stage). Do **not** reconstruct static parameters inside Calculate.

During numerical calculation, call `ValidateMonthlyWind` separately for each monthly weather receipt, and `ValidateElectricalBinding` for the physical wind/PV/CHP bus. Both are input-only validators, not generation formulas or national posting. Air density remains a dynamic sourced quantity; the product route expects explicit speed classes with W power and no invented interpolation. Informative Annex B is never a silent default.

**Conservative constraints:** Scope ≤75 kW; Clause 5.1 Table 4 geometry limits; where product data are absent, Clause 5.5/5.7 speed range 4–16 m/s. Table 6 category dimensions are rough guidance and are not rigid product-size validators. The discrete class-contiguity check is a software completeness gate, not a new formula imposed by the standard.

Example test command from repository root:

```bash
DOTNET_ROOT=/mnt/data/dotnet8 /mnt/data/dotnet8/dotnet run --project tests/IVANCALC.Epb.EN15316Part410Stage6G1.FrozenContract.Tests
```

Do not run the validation code as part of the existing Rhino Calculate until the Zone Manager schema and electrical bus ledger are integrated in Stage 6G.3.
