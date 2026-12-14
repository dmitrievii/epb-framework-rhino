# Method 3 iteration and Clause 7 quality-control traceability — v0.6_method3_iteration_and_quality_control

## Method 3 storage-coupled iteration

The source-default pathway is implemented as exactly four collector/storage calls. `Nsol;it` is emitted as 0, 1, 2, 3 and the fourth call carries `SOL_FINAL = true`. Formula (51) is initialized from the final collector-loop inlet temperature of hour h-1. Formulae (52)–(58) are then replayed across the storage-coupled passes.

Immediately after Formula (57), the source minimum-output threshold is evaluated. Below it, the package sets the absorber heat, collector heat output, collector-loop heat loss, and collector-loop output to zero before calling storage. The proposed storage heat input is normally the loop output. On the final pass, if loop output exceeds the explicitly supplied source quantity `Qsto;sol;in,h-1`, the request is capped at that previous-hour accepted-storage heat.

The storage module is an explicit M3-7/M8-7 callback. It returns storage-bottom temperature, collector-loop inlet temperature, and accepted storage heat. When collector-loop output is zero, the returned collector-loop inlet is replaced by the storage-bottom temperature per the source rule. Formulae (59)–(61) are evaluated only after the final pass.

Annex A.3.3 permits optional alternative finalization criteria and requires at least two steps. Because it supplies no numerical minimum-change-rate equation or tolerance, v0.6 exposes only validation of an externally resolved count and does not fabricate convergence logic.

## Clause 7 quality control

`standard_core.quality_control.build_clause7_quality_control_report` implements the source reporting/evidence contract for all six methods. Method 1 requires a reference to an EN 12976-2 or EN 12977-2 test report. Methods 2 and 3 require model validation against examples in the accompanying Technical Report. In v0.8, the supplied CEN/TR 15316-6-6:2017 examples are package-local validation references. Their replay yields `validation_reference_available_review_required` because the TR is informative and Clause 12 gives no validation-test results or numerical tolerance; a caller that supplies no TR evidence still receives `external_reference_required`.

PV Method 4 requires annual `ftlt`/`fperf` factor-table evidence for country latitudes and the building location. Method 5 additionally records the direct-incidence-angle and isotropic-diffuse basis checks and can perform the source-described opposite/symmetrical-orientation equality test. Method 6 performs annual summation of hourly electricity/climate series and requires the symmetry check.

The source gives no numerical tolerance for “same”; exact equality is used and no tolerance is invented.

## Validation status

The runnable v0.6 JSON case is a software smoke case with deterministic storage responses. It is not an accompanying-Technical-Report benchmark and is not promoted to a normative validation example.


## v0.8 companion-TR update

See `docs/companion_tr_validation_and_external_reference_resolution.md` and `reports/validation_report.*`. The Method 2/3 examples are now replayed locally, while the three Clause 11 spreadsheets and source conflicts remain explicit dependencies/limitations.
