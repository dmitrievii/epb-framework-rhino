# Transmission dependency and transfer contract

```text
PreparedEawProject
        +
BuildingGeometryResult
        +
TransmissionCalculationOptions
        |
        v
B8110TransmissionConductanceCalculator
        |
        +-- element and boundary audit contributions
        +-- detailed unconditioned-space equation traces
        +-- L_e / L_u / L_g
        +-- L_psi / L_chi or combined default
        +-- L_T,h / L_T,c
        +-- U_m,h / U_m,c
        v
TransmissionConductanceResult
```

The next monthly-loss kernel will consume `TransmissionConductanceResult` together with monthly
indoor/outdoor temperatures and month duration. It must not recompute section 6.
