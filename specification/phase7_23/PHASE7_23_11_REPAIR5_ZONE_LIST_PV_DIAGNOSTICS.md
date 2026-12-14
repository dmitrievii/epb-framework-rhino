# Phase 7.23.11 Repair5 — Zone List / PV Diagnostics

## Zone Manager

The adaptive Zone Manager panel must never grow until every zone is visible. `MaxVisibleZoneRowCount = 16` is the upper bound. On shorter canvases the visible count is reduced by viewport height. Rows outside the visible slice are accessed through `_scrollOffset` and the existing vertical scrollbar.

## Photovoltaic diagnostics

`IGH_DataAccess` fallback candidates are collected on every solve and therefore cannot be used as evidence that fallback was selected. `EAW-STAGED-PV-013` is emitted only when `volatileSurfaces.Count == 0` and fallback geometry is actually used. Successful raw/live-reference paths remain identified by `EAW-STAGED-PV-105` and `EAW-STAGED-PV-106`.

For a vertical face, reversing active-face orientation changes azimuth by 180° and reverses XY normal direction while tilt stays 90°.
