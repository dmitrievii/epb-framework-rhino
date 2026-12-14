# B 8110-6-2 executable case materialization contract

- Exactly 38 scenario projects are committed.
- Oracle fixtures and project inputs are physically separate.
- `expected` is forbidden in every project JSON.
- Heating cases 3/4 receive H 5056 `QTW,beh`.
- Every NWG heating/cooling/external-cooling project receives the independently materialized H 5059 lighting vector; B 8110 equation (64) applies its own heating factor.
- Heating case 2 uses the H 5050 reference ventilation definition.
- All cases use `TemporaryPercentageDefault` thermal bridges because B 8110-6-2 does not provide individual psi/chi entries.
- Standortklima validation uses the B 8110-6-2-declared Schladming/ZA/750 m/-13.4 °C input directly rather than the incomplete legacy location index.
