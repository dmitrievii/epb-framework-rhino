# Phase 7.23.12 Repair10 Repair1 — cold-load release gate

## Windows-сбой, 16.10.2026

Пользовательский `BUILD_GHA` остановился на этапе `6/7 - cold-load GetTypes/PriorityLoad gate`. Предшествующие MSBuild-компиляции завершились с **0 errors / 0 warnings**. Журнал сообщает **3116 runtime types**; далее тест завершился на `MONOLITHIC GHA TEST FAIL: unexpected cumulative monolithic census release: ...REPAIR10-DHW-EDITOR-SOURCE-CANDIDATE`.

## Root cause

`specification/phase7_23/phase7_23_12_repair10_complete_dhw_authoring_monolithic_component_snapshot.json` задаёт release `...REPAIR10-DHW-EDITOR-SOURCE-CANDIDATE`, но `tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs` для этого snapshot выбирал старый release-префикс `...STAGE-E-RC1-PALETTE-COLDLOAD`. Сбой возникает до проверки `sourceTypeCount`, списка 133 компонентов и GUID.

## Исправлено

- Для текущего Repair10 snapshot задан отдельный release-префикс, строго соответствующий snapshot; старые релизы оставлены без изменений.
- `assemblyTypeCount` в Repair10 snapshot актуализирован с прежней унаследованной записи `3085` до фактически обнаруженных на Windows `3116` (информационное поле: строгий gate проверяет `sourceTypeCount`).
- Сохранён **строгий** `sourceTypeCount=1939`, полный component census, frozen GUID и PriorityLoad. Не добавлены обходы или опции пропуска проверок.
- Добавлен регрессионный `tests/phase72312_repair10_repair1_coldload_release_static_gate.py`.

## Verification

- Original `tests/repair10_dhw_editor_static_gate.py`: **76/76 PASS**.
- New release-prefix regression: **11/11 PASS**.
- No numerical or application C# source modified. This is a packaging/cold-load contract correction.
- **Not executed**: native Windows Rhino 8 / .NET cold-load gate after this fix. The `sourceTypeCount` value of 1939 remains provisional until native `GetTypes()` passes; do not report full 6/7 PASS yet.

## Windows acceptance

Unpack the new full source ZIP to a **new directory** (do not merge over the old extracted Repair10 folder), run the original `scripts/BUILD_GHA.bat` (or current documented Windows build entrypoint) and inspect step 6/7. On success, report type counts, component count and `PriorityLoad: Proceed`. If the next gate fails on `source-defined type count`, provide `artifacts/gate-stub-coldload-run.log` — fix that count only from the actual runtime evidence. If it fails on a missing component or GUID, investigate the actual code rather than masking the failure.
