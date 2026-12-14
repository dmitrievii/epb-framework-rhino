# B7C — historical summer replay and coupled boundary adjudication
Parent: E5D5B7B. No inherited C# or other source changed. All new results are nonposting.

## Sources and scope
- H5056-1:2019 p.26 Table 8 and 2024 p.27 Table 8: 55 C fallback for EFH circulation when storage temperature does not apply. 2025 p.36 Table 9 removes explicit fallback. Historical 55 C is strong provenance, not an unambiguous 2025 default.
- H5056-1:2019/2024 Tables 6–10, Eqs. 6, 32, 37b, 97a, 165, 167a/b; 2025 Eqs. 8, 28–34, 38, 44, 121, 226, 229–230. Identical summer operator for matched physical inputs. Older B8110-5 usage profiles not available; 18 Wh/(m² d) is an explicitly unverified sensitivity, not historical transcription.
- H5056-2 Table 3 fixture and Table 7 targets: 2019 pp.9–10, table p.13; 2024 pp.10–12, table p.14; 2025 pp.11–13, table p.16. Old 3/3 coefficient 0.24 W/(m K) from historical tables; 2025 fixture installation era not declared.
- H5056-1:2025 section 8.5.7 (p.56), Eq. 108 (p.57), Eq.243 and Table 56 (pp.83–84) support checking combined exchanger power rather than independent heating boiler rating. Allocation of shared runtime to heating according to required heat is a scoped candidate. Eq.59 uses full calendar days but Eqs.60–63, 74 and 15 retain fractional balance: full-month alternative is not source-exact.
- B8110-5:2025 Table 9: 21 Wh/(m² d); Eq.8 uses BGF while Eq.44 uses BF. Eq.230 uses Qtw from Eq.8 and PTW,KN from Eq.44. Swapping these area bases *only for auxiliary runtime* produces a 0.64 multiplier; explicitly source-conflicting negative control, not inferred source or production correction. No fitted coefficients or target inputs.

## Differential finding
`H5056AuxiliaryEnergyCalculator.CalculatePostGeneration` chooses nominal generation override or Eq.76 heating power for tH. `H5056FullSystemCalculator` passes January effective ventilation conductance and does not provide a dedicated combined secondary exchanger rating. Existing `H5056CombinedHeatExchangerPowerResolver` is scoped to Eq.43 storage/tertiary two-pipe route; do not reuse it for storage-free secondary exchanger without topology-aware contract.

## Results
Eight modes in each climate (192 monthly comparisons). Compiled existing equation kernels replay independent inputs (2304 assertions); not a fully recoupled compiled production scenario. Full-month + combined rating reduces maximum residual to 0.800 kWh; auxiliary swapped-area negative control gives 7/7 summer cells and 19/24 monthly cells, both annual values round correctly, neither full annual vector passes. No admission. No fresh whole-census or native run; unchanged parent production source. Historical summer with 18 sensitivity still differs; require historical B8110-5 to complete edition-specific replay.
