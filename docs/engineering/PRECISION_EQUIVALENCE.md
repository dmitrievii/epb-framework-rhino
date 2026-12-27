# Precision-aware numerical equivalence

Frozen receipt comparison remains byte-exact and unchanged. It detects any
serialization or arithmetic drift and is the regression-integrity metric.

The independent precision metric reports numeric leaf differences separately:

- absolute error in the quantity's unit;
- relative error against the expected value;
- IEEE-754 binary64 ULP distance;
- structural and textual/serialization differences;
- an analysis-only roundoff bound.

The bound is `64 * 2^-52 * max(|expected|, |actual|, 1)`. The factor 64 is an
explicit accumulation-depth budget for the monthly receipt path, not a fitted
coefficient and not a normative tolerance. It is used only to classify whether
an observed difference is consistent with binary64 evaluation. A source-defined
normative tolerance, when available, remains authoritative and is reported
separately.

The negative tests prove that a meaningful physical change is rejected by this
metric, while a four-to-eight-ULP difference is classified as numerical noise.
Run them with:

```powershell
python -m unittest build/test_precision_equivalence.py
```

For a pair of JSON receipts:

```powershell
python build/precision_equivalence.py expected.json actual.json --output report.json
```

This tool never changes receipts, baselines, production inputs, admission
guards, or the byte-exact regression comparator.
