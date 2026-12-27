# AT2025 two-pipe and bivalent qualification

The ordinary Calculate starting point was `14124dfe834bc59c493edc041eb9701ff7303ea6`. The external library verified 74 of 74 manifest entries by size and SHA-256. Page numbers below are one-based PDF pages in the German editions dated 15 October 2025.

## Physical authority

- Configurations 18 and 24 correspond to H 5056-2 Table 18 (pp. 30–32) and the results in §5.2.11/Table 30 (p. 39) and §5.2.17/Table 36 (pp. 41–42). H 5056-1 Annex C(c) (p. 103) uses a monthly demand-weighted temperature from 60 °C and the heating return. H 5056-2 §5.2.17 Eqs. (1)–(3) use the greater of DHW and mean heating-circuit temperature for the shared mains and risers and weight the losses by a runtime ratio. Equation (3) omits those pipe losses from the numerator to break the circular dependency. Part 1 Annex D (p. 104) scales through the mean dwelling and supplies neither a temperature rule nor a runtime ratio. The building inputs are identified in B 8110-6-2 §5.1 (p. 8).
- The pump recovery boundary is also open. H 5056-1 Eq. (16) (p. 32) deducts half the DHW distribution and exchanger auxiliary terms in final energy. Eqs. (22)–(24) (p. 33) define heating-period pump recovery, and Eq. (225) (p. 81) uses the DHW distribution and storage auxiliary terms for that purpose. The equations identify different components and boundaries. Table 18 does not provide the time-resolved equipment evidence needed to establish a single physical posting for the shared process. Applying both credits to the same pump heat would require an explicit allocation and ownership rule.
- Configuration 33 corresponds to H 5056-2 Tables 47–48 (pp. 49–52), with building inputs under B 8110-6-2 §4.1 (p. 5). Table 47 declares a separate heating buffer and DHW store on an RH/DHW heat pump. H 5056-1 Table 33 (p. 49) gives a heat-pump row without DHW and a note for a combined vessel. Neither explicitly gives the heating-buffer temperature for this dual-service plant with two vessels. Part 1 §9.3 Eq. (145) (p. 62) counts hours in each outdoor temperature interval. The following paragraph (p. 63) requires the sum of the space-heating and DHW runtimes for both interval capacity and part-load checks. It does not specify how to put the heating-day allocation and calendar-hour DHW allocation onto a common interval basis for the bivalent plant. A common climate interval and storage-temperature authority are needed before the generation ledger can close.

## Worked-example replay

The immutable reference is `validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json`, with the original input bindings in `validation/H5056_2_2025/phase5_10/h5056-2-final-recertification-cases.json`. The existing `IVANCALC.Eaw.H5056.Phase510FinalRecertification` runner was compiled with the local SDK. Its unmodified census classified 113 vectors and executed 98. It reported the three priority tables as source conflicts before publishing results for their nine vectors. The following existing forensic modes exercised the reference inputs and recorded intermediate results in `service-balance-trace.json` and comparison results in their monthly CSVs.

| Replay | Vectors run | Monthly matches |
|---|---:|---:|
| Tables 30/36 RK and SK, `E5D5B12F_MODE=shared-geometry` | 4 | 0 |
| Same cases, `E5D5B12F_MODE=shared-geometry-annex-c` | 4 | 0 |
| Table 48 RK and SK, `E5D5B11G_MODE=hp-buffer-rated-dhw` | 2 | 0 |
| Table 48 maximum reference, `E5D5B11D_REFERENCE=cross-class` with `--b11i-t48-max-shared-reference --b11i-t48-declared-rating` | 1 | 0 |

January RK illustrates where the two-pipe replays first diverge. In Table 30 the same 36-unit geometry and 8,010.788 kWh heating and 2,555.900 kWh DHW demand give 60.000 °C on the Part 2 temperature path and 38.831 °C on the Annex C path. The calculated DHW distribution loss is 1,192.826 versus 761.682 kWh, while the 350.523 kWh branch term is the same. January HEB is 18,912.640 versus 18,664.204 kWh against the frozen 19,078.510 kWh. In Table 36, the corresponding temperatures are 60.000 and 41.534 °C and the DHW distribution losses are 931.609 and 671.113 kWh. The two replay modes isolate the temperature rule with common geometry. They do not establish which complete method was used to generate the published outputs.

In the Table 48 RK diagnostic the 200 L heating buffer and 384 L DHW store remain distinct. The selected conditional buffer temperature yields a 12.126 kWh January buffer loss, upstream of the 672.104 kWh heating and 236.030 kWh DHW generator requests. The diagnostic calculates 197.358 and 74.482 hours of compressor operation by service across January. The worked example has no independent buffer-temperature or joint duty trace that can authenticate those intermediate inputs. The first observable HEB residual is January, with 517.531 kWh calculated against 952.910 kWh published. The maximum-reference replay gives 12.264 against 13.450 kWh/(m²·a).

## Ordinary Calculate and receipt formatting

Local quick validation retained the exact same 220 numerically equivalent state identities. Of 264 states requested, 234 published, 14 published with numerical discrepancies and 30 were held. The priority configurations each published two equivalent Allowable states and held the four Actual and Reference states across RK and SK. The two-pipe and bivalent gates were reached before there was a canonical result to compare to the worked example. The forensic intermediate values above locate the authority decisions without giving their assumptions production standing.

The invariant-culture capacity wording removes the exact receipt differences for configurations 11 and 12 caused by decimal commas. Their separate January DHW generator-final residual remains visible in ordinary Calculate. Exact differences for 18 and 24 also remain in the local lane, including the last digits of February published CO₂ in Allowable SK. The comparison still enforces the original exact assertions.
