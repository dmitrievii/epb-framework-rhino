# Phase 7.23.12 — Repair9: DHW Physical Topology + Joint Heat Pump Runtime

## Статус

**SOURCE CANDIDATE; без .NET-компиляции и без независимой численной приёмки H5056-2.** Пакет является кодовой реализацией и набором проверок, но **не сертификатом нормативного соответствия**.

## Base

`IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_REPAIR8A_D_H5056_ROUTING_EFFECT_TRACE_SOURCE_CANDIDATE.zip`.

## Основные изменения

1. Типизированный `H5056DhwPhysicalTopology` с идентификатором физического генератора, привязкой `SharedHeatingGenerator` / `IndependentDirectElectric`, диапазоном фактических геометрических входов Distribution/Riser/Branch/Circulation и StorageVolume. Неизвестные размеры (`null`) разрешаются существующими нормативными формулами; введённые размеры участвуют в `H5056DhwLossCalculator`.
2. Предварительный баланс `H5056HeatingDhwCalculator` и финальный расчёт `H5056FullSystemCalculator` получают одну и ту же топологию, вместо двух отличающихся наследованных записей H5056-2.
3. `Phase43ComponentRuntime` подключает `Advanced DHW System` к Heating при точном соответствии владения зонами даже при отсутствии `StageDSelections`. Обнаружение отсутствующего Heating-владельца и несовместимости генераторов выполняется с адресными ошибками.
4. Для общего электрического теплового насоса Heating+DHW рассчитывается один суммарный интервал доступной работы компрессора, с раздельными требованиями к температурам сервиса, индивидуальными COP и недопущением двойного использования часов. Перегрузка `EAW-H5056-HP-SHARED-CAPACITY-001` блокируется.
5. Для фактического теплового насоса `f0` выбирается по H5056-1 Table 41 для его источника и года выпуска (либо из явного допустимого пользовательского значения); OIB Reference 0.36 не переносится на Actual system.
6. Добавлены целевые тесты `tools/IVANCALC.Eaw.H5056.Repair9Regression`, Windows-скрипт `scripts/RUN_H5056_REPAIR9_GATE.ps1` и source-based статическая проверка.

## Проверка

- `python tests/repair9_dhw_joint_hp_static_gate.py`: **57/57 PASS**. Это статический аудит кода, НЕ запуск численного H5056-расчёта.
- Проверка сохранения неизменённой части Repair8: упаковщик сверяет файлы с базовым ZIP.
- C# `dotnet build`, `dotnet run` и Windows Rhino/Grasshopper `BUILD_GHA.bat`: **NOT RUN** — в текущем окружении не установлен .NET SDK.
- Формальный H5056-2 численный benchmark для общей Heating+DHW HP: **PENDING**. Предложенная интервальная реконструкция §9.3 не может называться нормативно эквивалентной без тестов против первоисточника.
- Cold-load source type census содержит **provisional** ожидаемое количество; реальный GetTypes/PriorityLoad требует нативного прогона.

## Оставшиеся ограничения

- Условный joint-HP route закрывает в коде маршрут единственного компрессора, но сопоставление H5056-2 и всех режимов приоритетного ГВС, модуляции и термического накопления остаётся незавершённым.
- Независимый генератор ГВС с произвольным котлом/HP и многогенераторная DHW-схема не заявлены как численно исполненные; неподтверждённые варианты fail-closed.
- В Zone Manager пока не реализован полный отдельный интерфейс редактирования всех новых параметров `H5056DhwPhysicalTopology`; доступен advanced GH-authoring и диагностический маршрут. UI parity — отдельный acceptance gate.
- Проверить, что сохранение и открытие предыдущих GH-файлов и все 133 component GUID остаются совместимыми с этим source candidate.

## Windows acceptance

В распакованном корне проекта:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\RUN_H5056_REPAIR9_GATE.ps1 -Native
```

Затем дополнительно нужны регрессии на случаях: shared HP Heating+DHW, separate electric DHW, storage/no storage, circulation/no circulation, unknown source/year, source-age Table 41 and capacity overload; сравнение месячных значений с H5056-2.
