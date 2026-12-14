# B 8110-6-1 geometry kernel contract

## Scope

The kernel consumes prepared B 1800 / B 8110 geometry. It does not derive areas or volumes from
Rhino geometry. It resolves the stable quantities required by later transmission, ventilation,
internal-gain and result-normalization kernels.

## Normative outputs

- conditioned gross floor area BGF;
- conditioned gross volume V;
- reference floor area BF;
- thermal-envelope area A;
- characteristic length `l_c = V / A` according to equation (1);
- compactness `A / V`;
- envelope/reference-area ratio;
- deterministic zone and boundary area breakdowns.

## Reference floor area

- Residential: `BF = 0.8 × BGF`.
- Non-residential: explicit project choice between `0.8 × BGF` and prepared conditioned NGF.
- For the NGF method, every use zone carries a conditioned NGF and the sum closes to the building
  value. No proportional allocation is invented by the kernel.

## Envelope boundary

Included in the thermal envelope:

- outdoor air;
- ground;
- unconditioned spaces.

Excluded from the external thermal envelope:

- conditioned adjacent zones;
- conditioned adjacent buildings/building parts.

Opaque inputs are already prepared net areas. Transparent elements contribute gross opening area.
The declared building envelope area is the normative basis for equation (1); the resolved element
sum is retained as an independent closure/evidence quantity.

## Failure behaviour

The calculator consumes `PreparedEawProject`. If project validation contains any error, no geometry
result is returned and diagnostic `EAW-GEO-CALC-001` is emitted. Warnings are propagated without
being converted into silent input corrections.
