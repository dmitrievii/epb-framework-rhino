# Rounding policy

1. All internal calculations use IEEE 754 binary64 (`double`) and remain unrounded.
2. Monthly values are retained before presentation rounding.
3. Annual values are calculated by summing the twelve unrounded monthly values.
4. Normative display rounding is applied only by a reporting/comparison policy tied to an exact normative table.
5. Validation must compare each monthly value and the independently calculated annual aggregate.
6. A passed annual value cannot compensate for a failed month.
7. JSON evidence may contain full-precision values and separate rounded display values.
8. Midpoint rounding mode must be explicitly registered before numerical validation; it is not silently assumed in alpha.1.
