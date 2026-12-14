# Calculation dependency graph - Cycle 1

```text
RegulatoryContext + ClimateLocation
                 |
                 v
B 8110-5 ClimateResult + UsageProfile
                 |
                 +-----------------------------+
                 |                             |
                 v                             v
EawProject envelope/volume data     ExternalBalanceTransfers
                 |                  (lighting, recoverable losses)
                 +-------------+---------------+
                               v
                    B 8110-6-1 scenario
                               |
               +---------------+---------------+
               |               |               |
               v               v               v
          Transmission    Ventilation      Heat gains
               \               |               /
                +--------------+--------------+
                               v
                    Monthly heat balance
                               |
                  +------------+------------+
                  v                         v
          Heating demand              Cooling demand
                  \                         /
                   +-----------+-----------+
                               v
                    BuildingDemandResult
                               |
                               v
                    B 8110-6-2 assertions
```

Future H modules may supply transfer vectors but may not call private B 8110 kernels or mutate the project.
