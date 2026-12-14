# WP-23 R7H6 E5D5B7F — Independent DHW component reconstruction and identifiability

Status: targeted diagnostic completed, national admission HOLD. No production calculation changes. The B7E full-active-month, historical insulation era and combined-exchanger runtime are still nonposting candidates. The current storage-free EFH temperature fallback is historically supported but not uniquely specified in 2025.

## Independent component source crosswalk

Use H5056-1:2025-10 p.29 Eq1 (unconditioned temperature); p.31 Eq8 (useful DHW, BGF); pp.34–35 Eqs28–34 (emission, distribution/riser, branch losses); pp.36–37 Tables7–11 (default lengths, steel branch loss, temperature, insulation, fitting factors); p.40 Eq38 (required DHW thermal energy including 50% auxiliary recovery); p.41 Eq44 (nominal DHW power, BF); p.58 Eq121 (combined district secondary exchanger, 2% of required heat); p.81 Eqs226,229,230 (electricity and daily runtime); pp.32–33 Eqs14,16 (final HEB). H5056-2:2025-10 Tables3 and13 specify EFH and MFH equipment, with respective result Tables7,22,28. BF=0.8 BGF, unrounded MFH geometry 91.39 x 10.74 x 3. Historical equivalents: H5056-1:2019 pp.12,15,22–26,30,32,62,100–101; H5056-1:2024 pp.12,15,22–27,32,34,67,108–109. Historical Table8 explicitly permits 55 C fallback. H5056-1:2025 Table9 drops that wording. Historical 3/3 insulation coefficient 0.24; current edition distinguishes 0.20 modern from 0.24 pre-2025. Installation era is not stated in fixtures.

## Numerical tests

Fresh B7E compiled replay (default, exact-full, exact-fraction) compared byte-for-byte against canonical B7E monthly and service-balance receipts. Independent Decimal forward calculation for 18 DHW-only cells, separate distribution and riser, 11 quantities per cell compared to C# (198). Re-extract 72 current reference cells directly from source PDFs. No target-dependent input to the forward model. Verify source-defined heating/auxiliary identities and rates; runtime simplifies to 2.5/6*(BGF/BF)*days, so changing the daily profile rate and default nominal rating together cancels in runtime, not in useful heat. Input rounding controls are diagnostic only. Historical matched-window replay is conditional on DHW-only operation in older cases; January 2019 profile is a proxy for the missing contemporaneous edition, and not an independent full historical reproduction.

## Identifiability and qualification

Use exact +/-0.005 kWh published rounding intervals. Test single-parameter feasibility without selecting or applying any parameter. 14 hypotheses in each of EFH, MFH, combined groups (42). Linear-in-temperature daily residual strips use pairwise inequalities to establish necessary and sufficient interval for slope; intercept extrema calculated over breakpoints. A feasible inverse interval is not a forward numerical pass; it demonstrates observational consistency only. EFH full-active-month 24 cells admit a daily offset, whereas MFH summer 11 and full-year 48 do not. MFH has feasible affine residual strips. Literal fractional heating balance does not admit a common affine daily residual for either family. None of the 14 component hypotheses independently closes MFH summer or combined family summer. No inverse value selected for production.

The B8110-5 January 2019 and October 2025 reference and 750 m ZA site monthly temperatures are identical (24 comparisons). The January 2019 document was withdrawn 2019-03-15; the successor and March 2024 applicable profile edition remain missing. Historical comparisons use the verified January profile as an explicitly conditional proxy. Published older results must not be used to infer normative input values.

## Reproduction

`bash scripts/RUN_WP23_R7H6_E5D5B7F_HEADLESS.sh <empty evidence dir> <source pdf dir> <B7E canonical evidence dir> <B7D canonical evidence dir>`

Requires .NET8 SDK, Python3 (standard library only), pdftotext and local authorized PDFs. Alternatively, audit existing fresh B7E evidence: `python3 scripts/AUDIT_WP23_R7H6_E5D5B7F.py <output> <source pdf dir> <fresh B7E evidence> <canonical B7E evidence>`. PDFs are not redistributed. All inherited C# and production defaults unchanged. Full physical annual campaign and native Rhino not in scope.

## Admission decision

Retain source equations and declared equipment. Source-exact DHW-only numerical acceptance 0/18, full-year best forward candidate 0/6. Inverse intervals are not reference qualification. Keep H5056 strict admission HOLD (last full default census 0/113). The next step should seek authoritative intermediate DHW auxiliary, distribution, recovery and heating-period values for Table7 and Table22/28, plus the missing historical profile editions, rather than continue unconstrained sensitivity testing. Do not install this checkpoint.
