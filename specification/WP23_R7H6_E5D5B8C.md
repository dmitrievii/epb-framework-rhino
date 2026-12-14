# WP-23 R7H6 E5D5B8C — stored combined boiler numerical closure

Parent: exact supplied `WP23_R7H6E5D5B8B_DEVELOPMENT_SOURCE.zip`, SHA256 `35f4b00e18f1724743a0f909111aa671fd52a5318ecb4a09e742af2a933756b0`. Development only; statutory admission HOLD. Do not install. The unified hourly physical model is unchanged.

## Findings and scope

Central MFH stored boiler fixture tables 21/26/27/31/33/37/39/41, RK and SK, were investigated first. Four EFH pellet vectors (5/9, RK/SK) were then used as a cross-family extension. The other eight real conventional boiler vectors (storage-free EFH gas 6/10, decentralized MFH gas 29/35) remain at B8B, including Annex D. No reference/allowable equipment, HP, oil, generic authored equipment, district heating, renewable or competing storage/auxiliary topology may use the new guards.

The B8B required thermal inlet, main generator efficiency, available hours, weighted generator temperature, standby fraction, principal loss, storage charge and hydronic pump ownership are retained. The candidate substitutes a common stored-generator cycling state using existing rated combined power, resolved tank volume, 7 K and Table35 final cap. For single-unit storage V [litres], combined rated P [kW], B_F [m2]:

- t_SD = V*7*60/(860*P), minutes.
- f_eh = min(0.5, (150/(1.25*B_F)^0.9)*clamp((15-t_SD)/10,0,1)).
- L_H = f_et*0.5*f_eh*annual_required_H*d_heiz/sum(d_heiz); L_W = f_et*0.5*f_eh*Q_W*; combined cycling = 0.6*(L_H+L_W).
- Eq.27/58 allocates the total principal plus cycling loss once according to required H/DHW inlet shares.
- t_kom = (Q_H*+Q_W*)/P; burner electricity = P_fan*min(1.5*t_kom,24*max(d_nutz,d_heiz)); screw electricity = P_screw*t_kom. Screw and burner runtimes are distinct diagnostics. No fitted coefficients or oracle outputs are model inputs.

## Source adjudication

Original PDFs read from Library; H5056-2 and H5050-2 2025 PDF hashes match the immutable corpora; H5050-2:2026-11-01 directly extracted as a second edition, 28 relevant table pairs identical. Original H5056-1:2025-10 p42 Eq52/53 and Table19 specify the dedicated DHW cycling factor and DHW nominal power. p53 Eq92/93 and Table35 distinguish heating/combined stores; printed upper bound is applied to the complete interpolation (not to its base). p58 Eq118 combines the two service losses by 0.6, but does not explicitly authorize assigning one Table35 state to both services or replacing the DHW tank/power by a combined state. H5056-2 Tables 1/12/19 describe indirect DHW storage, not necessarily a hydraulic combined tank. Thus shared cycling is a strong reference-reconstruction hypothesis, not a normative interpretation admitted for general equipment. The existing pre-interpolation Table35 cap has not been silently changed; the new final-cap method is called only under B8C. Related Table19 limit order remains to be audited separately.

H5056-1 p85 Eq249 states 1.5 times operating hours and does not print the monthly cap in that equation. Eq252 explicitly references the Eq249 auxiliary runtime, not the unmodified boiler runtime. The capped burner and distinct screw runtime match the reference but are source-open; request authoritative clarification, preserve production behavior. The full-active-month branch and combined charging-rating ownership from B8A/B8B are inherited diagnostic assumptions. The 2025 and 2026 numerical tables are not independent simulations. H5056-2 HEB display precision 0.01 kWh/month, strict ±0.005 kWh used for new numerical matches; annual displayed specific tolerance 0.00501 kWh/(m2 a). H5050 component intervals intersect PEB total/nonrenewable/renewable and CO2 rounding bounds. No formal source approval is claimed.

## Execution and reproducibility

`PATH=/path/to/dotnet8:$PATH bash scripts/RUN_WP23_R7H6_E5D5B8C_HEADLESS.sh EMPTY_OUTPUT NORM_PDF_DIRECTORY B8B_PARENT_EVIDENCE_DIRECTORY`

Parent canonical evidence is included in evidence ZIP under `parent/`. All four original licensed PDFs must be present in NORM_PDF_DIRECTORY with exact names recorded in summary. Licensed PDFs are not distributed. Modes default/full/b8b replay inherited states; b8c-cycling isolates shared cycling on 16 MFH cases; b8c enables all three hypotheses on MFH; b8c-extended adds four stored EFH pellet cases. All six modes execute 98/113 vectors and exit 2 by design (HOLD). Context guard is validated independently; forbidden mode with unguarded defaults must reject before creating result directory. Parent receipts compared with fresh parent build, excluding only volatile generatedUtc in census JSON. Unselected vectors and 16 district joint receipts are unchanged. Independent Python reconstructs generation/auxiliary equations at fixed thermal boundary, not the entire building demand model. Original H5050 edition tables are compared only after forward calculation. Source hashes, numerical results and component pass intervals are in evidence.

B8C extended: 20/20 new complete H5056 real stored boiler vectors, 240/240 monthly display intervals, 80/80 annual service/carrier component intervals each edition. 36/113 complete numerical vectors, strict source-exact acceptance remains 0/113 in the census. Remaining scope: eight conventional gas boiler vectors, Annex D topology and Eq114 no-storage, source reconciliation and final normative release; no native Rhino run or annual physical requalification performed.
