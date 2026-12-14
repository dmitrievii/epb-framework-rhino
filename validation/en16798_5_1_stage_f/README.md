# EN 16798-5-1 Stage F — independent evidence

`standard_package_v0.30_authoritative_validation_and_release_readiness.zip` is the unmodified user-provided Python reference. `Demo_EN_16798-5-1_2026-05-12.xlsm` is the original companion workbook (macros are not executed by this validation). Native C# tests use 456 deterministic Python-generated vectors from 19 additional source relations. The MATLAB/Excel workbook cases and all 174 source relationships are **not** certified by those 456 samples.

Regenerate the 456 vectors with:
```
mkdir -p /tmp/en16798-f-oracle
unzip -q validation/en16798_5_1_stage_f/standard_package_v0.30_authoritative_validation_and_release_readiness.zip -d /tmp/en16798-f-oracle
python validation/en16798_5_1_stage_f/generate_stage_f_python_oracle.py /tmp/en16798-f-oracle tests/IVANCALC.Eaw.En16798Part51.StageF.Tests/stage_f_python_oracle.json
```

Run all relevant .NET integration gates with `scripts/RUN_EN16798_5_1_STAGE_F_OFFLINE.sh` after placing the authorized .NET 8 SDK on PATH.
