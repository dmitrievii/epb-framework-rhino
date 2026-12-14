# Usage-profile service contract — v0.2.0-beta.1

The service resolves the twelve profiles transcribed from B 8110-5:2025 Tables 4–9.

## Preserved normative values

- monthly usage days;
- daily usage duration;
- humidity class and moisture excess;
- RLT duration and air-change parameters;
- day/night lighting hours;
- heating and cooling setpoints;
- heating/cooling operation parameters;
- maintained illuminance;
- heating/cooling internal-gain densities;
- person/equipment shares;
- daily DHW heat demand.

## Derived values

Only exact, interpretation-free derivations are produced:

- monthly usage hours = monthly usage days × daily usage hours;
- annual usage days = sum of monthly usage days;
- annual usage hours = sum of monthly usage hours;
- person/equipment gain densities = total gain density × normative share.

Annual heating, cooling and RLT days are retained as scalar normative inputs. They are not
redistributed across months in this service. That allocation belongs to the B 8110-6-1/H modules
that define the corresponding calculation context.
