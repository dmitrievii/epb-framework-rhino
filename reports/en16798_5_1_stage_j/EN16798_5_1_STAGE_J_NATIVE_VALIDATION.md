# EPB Rhino — EN 16798-5-1 Stage J native verification (2026-11-02)

## Materials and environment

- Parent Stage I SHA-256: `60b8a3afc0685aea3410ffdec1e58eeca685555e736b1b728fd85fa996e535fa`.
- Original Stage J source candidate SHA-256: `709064afd46d32bea6b016be214df6a58e02a6f5d35379b4cb45d5660ceb6a92`.
- Offline .NET SDK 8.0.423, .NET runtime 8.0.29, Linux x64; SDK tar integrity PASS.
- Source ZIP CRC PASS.

## Native results

| Gate | Result |
|---|---|
| `dotnet restore` Stage J, offline | PASS |
| Stage J C# compiled tests | 30/30 PASS |
| Source compilation | 0 errors, 0 warnings |
| Independent two-zone Python/SciPy | 42/42 PASS |
| Stage I causal CO2 / annual and leap | 17589/17589 PASS |
| Stage H native AHU | 55/55 PASS |
| Stage G shared AHU | 53/53 PASS |
| Stage F AHU state | 479/479 PASS |
| Stage E native AHU energy | 243/243 PASS |
| EN 16798-7 Stage C | 24/24 PASS |
| Shared Storage R15 | 14/14 PASS |
| Grasshopper strict monolithic stub compile | 0 errors, 0 warnings |
| Grasshopper cold-load | PASS; 4348 assembly types, 2547 source-defined, 135 concrete GH components; 0 external IVANCALC DLL |

## Corrections actually made

1. Corrected escaped comparison operators in C# XML documentation.
2. Strengthened nullable dereference of mandatory zone-demand dictionary after fail-closed input check.
3. Corrected incomplete XML param tag into a summary to maintain 0-warning build.
4. Added a new immutable Stage J monolithic census and precedence in the cold-load runner. The previous Stage I census file is unchanged; the 11 new Stage J source-defined types are exactly the difference between old and new source rosters.

Source-defined SHA-256 without Stage J types (2536): `075997d3e1d08f48539065e6fd2e1a312276fe12142cfea231b728445760ef59`.
New Stage J source-defined SHA-256 (2547): `ee5074b39b8cff004475c1024b6e4963dd742b6c4e0a4e839243be54ffd712da`.

## Remaining blocking interfaces / limitations

- Standard Calculate intentionally refuses Stage J selection (`EN16798-STAGE-J HOLD`); no autonomous same-hour ISO 52016 ↔ AHU ↔ CO2 / moisture iterative dispatch.
- No completed native H5057/H5050 device-level electrical/thermal posting and ledger audit; previous source-only fan receipts cannot be treated as fully accrued annual totals.
- Fan curve is a quadratic, source-backed characteristic with constant efficiency. No full manufacturer Q–Δp–P map or independent VAV damper-control curves.
- The air-pressure graph is isothermal/constant-density with calibrated quadratic resistance; wind/stack/infiltration pressure coupling is not closed.
- No Windows Rhino app-level integration/installation test; stub cold-load is not identical to real Rhino cold-load.

**Release assessment:** Native-verified **source candidate** only; FULL PRODUCTION STAGE J / H5057/H5050 remains HOLD. Do not install as final production GHA.
