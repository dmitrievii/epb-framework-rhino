# Phase 7.23.12 Repair6 — Reference Equipment Specification & H5056 Storage Projection

## Достоверный статус

**SOURCE CANDIDATE / REFERENCE EQUIPMENT DATA CONTRACT COMPLETE / OIB2025 §8.2 AND H5056-2 NUMERICAL CLOSURE BLOCKED.**

Это дополнение к Repair5. Оно не может добросовестно называться «полной нормативной комплектацией по OIB 2025 + H5056», поскольку получить и построчно проверить официальный PDF **OIB RL 6 September 2025 §8.2** в данной среде не удалось (официальная страница доступна, документ по прямой ссылке возвращает timeout), а исполняемая .NET и Windows/Rhino/Grasshopper-среда отсутствует. У H5056-1/H5056-2 есть задокументированные прежние gaps (combined-temperature, generation and heat-pump routes), не устранимые подбором другого пресета.

## Выполнено

1. Добавлен `StageGOibReferenceEquipmentCatalog.cs`: **13** типизированных референсных сценариев (§8.2.1–8.2.12 и отдельное электрическое сравнение §8.3), с идентификацией установки, класса/режима генератора, DHW coupling, вида и возраста DHW/Heating Storage, местоположения, теплоизоляции, циркуляции, статуса первоисточника, H5056 numerical acceptance и provenance.
2. Полная карта **16 существующих проектных** Heating-пресетов на их референсные семейства. Проектный генератор остается независимым: `GAS_STANDARD_BOILER` не подменяется `GAS_CONDENSING_BOILER`, `GROUNDWATER_HEAT_PUMP` не превращается в AIR/WATER, `DIRECT_ELECTRIC` не становится физическим тепловым насосом.
3. Источник OIB §8.1 в численных определениях из Repair5 остается без изменений. Ни один неподтвержденный (§8.2/2025) референсный генератор или накопитель не записывается в фактические `H5056HeatingDhwDefinition`.
4. `ProjectHeatingStorageCandidate()` и `PreviewStorage(BF,kW)`: типизированный **неисполняемый предварительный расчет** по имеющимся формулам **H5056-1** (Heating Storage: Table 29–34; DHW Storage: volume, standby loss). При отсутствии BF и мощности никакое число не придумывается. Preview никогда не используется как подтверждённый energy balance.
5. В редакторе `Systems → Heating → Generation/Storage` и `Systems → DHW → Generation/Distribution/Storage` доступны разделённые read-only `OIB reference` и `Actual H5056` строки, включая статус источника. Указание `NOT ACCEPTED` остаётся видимым.
6. Диагностика `EAW-STAGEG-OIB-802` описывает тип эталонного генератора, отопительного и ГВС-накопителя, непройденные нормативные gates и сохранность проектного источника тепла.
7. Добавлен отдельный cold-load snapshot под новые типы и автономный source-gate (50/50 PASS, static). Назначение snapshot — **проверка ожидаемой полной численности типов при следующем Windows-билде**, а не уже доказанный результат native `GetTypes()`.

## Семейства и границы

| Пункт OIB | Family | Heating storage (reference) | DHW storage (reference) | Status |
|---|---|---|---|---|
| 8.2.1 | Fossil solid, hand-fed | Manually fed | Indirect post-1994 | 2023 source corroborated; 2025 NOT VERIFIED |
| 8.2.2 | Fuel oil | None | Indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.3 | Gas boiler | None | Indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.4 | Biomass | Load balancing | Indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.5 | District heating | None | Indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.6 | Air/water HP | None | Heat-pump indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.7 | Brine/flat collector | None | Heat-pump indirect post-1994 | 2025 NOT VERIFIED; absent from user presets |
| 8.2.8 | Brine/borehole | None | Heat-pump indirect post-1994 | 2025 NOT VERIFIED; absent from user presets |
| 8.2.9 | Groundwater HP | None | Heat-pump indirect post-1994 | 2025 NOT VERIFIED |
| 8.2.10 | Direct evaporator HP | None | Heat-pump indirect post-1994 | 2025 NOT VERIFIED; absent from user presets |
| 8.2.11 | Gas HP | UNRESOLVED | UNRESOLVED | 2025 NOT VERIFIED |
| 8.2.12 | CHP | UNRESOLVED | UNRESOLVED | 2025 NOT VERIFIED; no ordinary Heating preset |
| 8.3 | Electric-direct reference EEB | UNRESOLVED | UNRESOLVED | comparison-only, not installed equipment |

**Важно:** для большинства строк §8.2 схема provisional, основана на доступной редакции **OIB RL6 2023** и требует сверки с **September 2025**. Для 8.2.11, 8.2.12 и 8.3 намеренно не проставлены недоказанные характеристики. «Нет накопителя отопления» не означает «нет ГВС-накопителя».

## Unresolved release gates

- `G1`: complete primary source extraction & clause-by-clause comparison of OIB RL6 September 2025 §8.2 and §8.3. The Austrian Standards publisher metadata does **not** substitute normative table content.
- `G2`: verify H5056-1/H5056-2 generation routes including nominal efficiency curves, automatic sizing, modulating operation, fuels, auxiliary pumps and allocation for every OIB family; heat pump source/temperature/bivalence needs specific oracles.
- `G3`: bind distinct OIB reference DHW and Heating Storage to H5056 numerical definitions **without** replacing the installed generator/storage, and test the actual/reference separation and monthly sensitivity at several BF, P_n and climate cases.
- `G4`: add separately selectable generator technologies absent from project menu (brine flat, borehole, direct evaporator, CHP) only when their real H5056 production routes work; do not mark unsupported as prohibited by OIB.
- `G5`: native Windows/Rhino 8 build, historical GH document roundtrips, `GetTypes/PriorityLoad` and end-to-end H5056 monthly regressions. `.NET` not installed in this container; 1935 source types is a pre-build census prediction, not a measured result.

`CompleteReference.RequireNormativeClosure()` throws `EAW-OIB-2025-82-BLOCKED` until **source-verified 2025 AND H5056 generation/storage/DHW numerical acceptance** are true.

## Primary provenance

- OIB RL6 September 2025 official landing page: https://www.oib.or.at/richtlinien/oib-richtlinien-2025/oib-richtlinie-6/
- OIB RL6 May 2023 previous edition: https://www.oib.or.at/sites/default/files/oib-rl_6_ausgabe_mai_2023.pdf (web-indexed content, direct PDF URL may have moved)
- ÖNORM H5056-1:2025 and H5056-2:2025 typed source implementations bundled in `src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025`.

## How to test

`python scripts/CHECK_REPAIR6_REFERENCE_EQUIPMENT.py` should report **50 PASS**, **0 FAIL**. This is a **static** gate, not a build or certification. After extracting in Windows, run `scripts/BUILD_GHA.bat` (or the Windows Stage E release runner), send its output and inspect the new reference rows under Heating and DHW. The C# native source census must be checked against the Repair6 snapshot.
