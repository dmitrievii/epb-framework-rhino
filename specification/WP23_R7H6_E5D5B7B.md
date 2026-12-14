# WP-23 R7H6 E5D5B7B — independent EFH district heating reference replay

## Scope and source contract
Independent scalar Python calculation, no reference targets or C# output supplied to the calculation function. H5056-2:2025 Table 3 (pp.11–13), Table 7 (p.16) Fall 1/3, B8110-6-2 Tables 1–4, B8110-5 Tables 4, 5, 7, 9 and A.1/A.2, B.4, D.4/D.11, E.2. B8110-6-1 Eq.12 minimum thermal bridge allowance, Eq.16, Eq.63, Eq.66, Eq.69/70, Eq.78; H5050-1 Eq.48–57; H5056-1 Eq.2–6, 8, 14–21, 28–34, 38, 44, 56, 59–70, 74, 76/80, 121, 226, 229–230, 243 and corresponding tables. Source PDFs are not redistributed. Table 7 visually checked against original. Comparison tolerance 0.0050001 kWh or kWh/(m²·a) as appropriate, never changed. The full current case census uses inherited criteria and remains 0/113.

## Source ambiguities and assumptions
* Table 3 does not establish insulation era. Both 0.20 (modern) and 0.24 (older) W/(m K) for 3/3 are source-defined alternatives, not fitted. The 1/3 heating branch remains 0.45.
* Table 9 refers EFH circulating DHW temperature to Table 16 storage temperatures although fixture has no storage. 55 °C indirect-storage analogy matches B6; 60 °C sensitivity is not a source-authorized EFH substitution.
* Eq.243 heating pump runtime refers to Eq.80 exchanger rating; actual rating not declared. Eq.76 heating design power reproduces B6, and Eq.44 DHW rating is a separate counterfactual, not admitted. Additional 0.05 h^-1 no-RLT ventilation term is tested as one explicit additive Eq.74 input interpretation, not promoted.
* Site NAT declared in Table 7 is -13.40 °C, B6's location service resolves -13.438 °C. Independent source-case replay uses declared NAT; matched-input parity control alone uses compiled NAT. No climate service correction made.
* Independent RK gains in July/August differ from B6 by 126.359912448 and 63.179956224 kWh, respectively (0.8 times magnitude of signed negative heat transfer). Cause not proven. HEB unaffected in these months; negative-gamma replacement leads to same heating fraction. No change to gains semantics.
* No fit, no inverse target parameters in calculate(). No allowable-reference Fall 2 reconstruction, no complete independent historical replay, no normative admission, no new native qualification. This is a partial completion of B7B; requested first H5056 full-year PASS was not obtained.

## Reproduction
Run `bash scripts/RUN_WP23_R7H6_E5D5B7B_HEADLESS.sh /path/to/empty/evidence` with .NET 8 and Python 3. B6 default strict census is expected to exit 2, while diagnostic launcher returns 0 if reproduction assertions pass. CSV and JSON output describe the complete independent trial; no physical or national production sources modified.
