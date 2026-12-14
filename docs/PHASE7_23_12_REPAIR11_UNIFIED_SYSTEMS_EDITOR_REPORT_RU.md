# Phase 7.23.12 — Repair11: Unified Systems Parameter Editor

## Исходная база

Repair10 Repair1 (`IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_REPAIR10_REPAIR1_COLDLOAD_RELEASE_GATE_ALPHA40_SOURCE.zip`). Исходный полный пакет сохраняет 133 GH component GUIDs и структуру входов/выходов.

## Изменения

- Единый UI для Heating, Cooling, Ventilation, DHW и Lighting: **Parameter | Effective value | Losses / Effect | Value | Calculation | Origin**. Один параметр — одна строка; расчётное следствие рядом со значением; нет повторных абзацев Source/OIB Reference.
- Явный статус TEMPLATE / OVERRIDE / INACTIVE. Длинные значения обрезаются только визуально по границам колонки. Формулы H5056–H5059 остаются текстом без недостоверных чисел.
- Физические параметры **Default System Set** теперь допускают overrides и проходят через StageG solver как слой `int.MinValue`, приоритет которого ниже пользовательских System Sets. Сам Default по-прежнему нельзя удалить, переименовать или переопределить ему отдельные зоны.
- Добавлены редактируемые параметры Heating: учёт затрат на отопление (H5056 Table 24), теплоизоляция распределения (Table 27), КПД генератора, thermodynamic quality factor `f0` и объём отопительного бака. Используются существующие типизированные authoring contracts и численный H5056 payload.
- Новые ключи сериализации добавлены опционально; старые .gh без этих ключей используют TEMPLATE/null.
- Исправлен duplicate Default physical registry: Stage A создаёт один canonical Default, но распознаёт его resolved ownership даже при project override.
- Вентиляция: ηT и SFP показываются непосредственно напротив вариантов выбора; Lighting — установленная мощность; DHW — длины, накопитель и циркуляция; Cooling — H5058 topology/energy traces без вымышленных числовых коэффициентов.

## Честные ограничения

- Static gate, source brace check и ZIP integrity **не являются** .NET компиляцией или нативной проверкой Rhino. Windows `BUILD_GHA.bat` и отдельные расчетные проверки необходимы.
- Строгий `sourceTypeCount=1940` **предварительный**: Repair10=1939 + новый source-defined UI record. Raw assembly count (3116) — измерение Repair10, не Repair11. При расхождении требуется сверка с Windows GetTypes; отключать контроль нельзя.
- Численные годовые результаты H5056/H5057/H5058/H5059 показываются как `Calculated by solver / Pending`, если нет рассчитанного ledger; таблица не выводит выдуманные kWh.
- Не все типы независимого DHW-only и теплоисточников имеют подтверждённый численный маршрут. Cooling Storage H5058 остаётся нормативно без модельных потерь, если соответствующая формула не предусмотрена. Эти границы **не сняты**.
- Отдельный расчётный runtime и совместная работа HP Heating/DHW по §9.3 по-прежнему требуют независимой численной валидации.
- Шестиколоночная таблица требует проверки на фактических размерах viewport Rhino и мониторах HiDPI.

## Acceptance (Windows)

1. Run `scripts/BUILD_GHA.bat`, confirm 7/7 including strict GetTypes/PriorityLoad census and unchanged 133 components.
2. Verify editable Default on Heating/Cooling/Ventilation/DHW/Lighting; special System Set must override Default without side effects on other zones.
3. Change H5056 emitter, control, accounting, pipe insulation, f0 and storage volume individually. Verify typed contracts + monthly energy ledger changes (or explicit physical zero/nonapplicability).
4. Verify DHW circulation, pipe and storage changes, ventilation ηT/SFP and lighting power changes; reference OIB remains separate.
5. Save and reopen GH file, verify all new fields and old files with absent keys.

**Verdict:** Repair11 source candidate for native numerical acceptance; it is not certified numerical equivalence.
