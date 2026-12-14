# Ventilation duct-correction contract

## Scope

`B8110HeatRecoveryDuctCorrectionCalculator` implements equations (28) to (35) for single-layer
insulated round and rectangular ducts.

## Internal unit placement

Input:

- effective air volume;
- mechanical air-change rate;
- outdoor-air duct;
- exhaust-air duct;
- volumetric heat capacity of air.

Output: `f_WRG` according to equation (31), with separate thermal results for both ducts.

## External or unconditioned unit placement

Input additionally includes:

- indoor, outdoor and installation-location temperatures;
- heat-recovery temperature efficiency;
- extract-air and supply-air ducts;
- explicit supply-duct denominator air-change rate.

Output includes the intermediate temperatures from equations (32) to (34) and `f_WRG` from equation
(35).

## Equation (34) policy

The printed denominator uses `n_L,nL,h`, although the surrounding external-unit calculation concerns
mechanical ventilation. The implementation does not silently substitute another symbol. The caller
must supply the denominator rate explicitly, and the trace records:

```text
equation34DenominatorPolicy = ExplicitCallerSuppliedBecausePrintedEquationUses_n_L_nL_h
```

This policy remains open for final validation resolution against the official worked examples and B
8110-6-2 evidence.

## Geometric constraints

Round duct:

```text
0 < inner diameter < outer insulation diameter
```

Rectangular duct:

```text
width > 0
height > 0
insulation thickness > 0
```

Duct length may be zero; conductivity and all flow denominators must be positive.
