# Validation execution assumptions — beta.4

## n50 in heat-recovery residential cases
B 8110-6-2 does not state an exact n50 value for the heat-recovery residential variants. B 8110-6-1 equations (22)-(24) reduce n50 to an infiltration branch. The materialized validation projects retain `n50 = 2.0 1/h` only as a representative value selecting the `n50 > 1.50` branch, hence `nInf = 0.11 1/h`. A successful oracle sweep can validate the branch, but cannot identify a unique exact n50 inside that branch.

## Standortklima
The nationwide NAT/NAT-T13 index is repaired in beta.4. Schladming KG 67612 is present with ST / ZA, ELEV_MIN 731 m, ELEV_MAX 1027 m, NAT(ELEV_MIN) -13.4 °C and T13(ELEV_MIN) 20.2134 °C. The previous validation-only Schladming override is therefore no longer required for source-data availability.
