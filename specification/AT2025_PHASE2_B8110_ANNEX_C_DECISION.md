# AT2025 Phase 2 — B 8110-5 Annex C decision

Phase 2 does **not** replace the source-literal Annex-C interpolation with an invented discrete-centroid reconstruction.

The normative text says that the daily mean temperature is obtained by linear interpolation through the temperature on the 15th day of each month, with constant monthly slope, and that the intersection of adjacent monthly lines lies on the last day of the month. The corresponding literal cyclic relation already implemented is:

`(MT_i - 15) * k_i + 15 * k_(i+1) = T_(i+1) - T_i`.

The same prose also says the linear adjustment must remain `mittelwertstreu`. For actual calendar months (28/30/31 days), interpreting `mittelwertstreu` as exact arithmetic equality of the discrete daily samples conflicts with the literal day-15 construction. A Phase-2 trial that moved the line anchor to the discrete centroid `(N+1)/2` and required daily-sample continuity produced a rank-deficient/inconsistent 12-month cyclic system for arbitrary monthly means. That trial was rejected and is not present in production.

Therefore `AT25-B5-003` is reclassified from a production digital policy to **ExplicitlyOpen**. The current production code keeps the literal Annex-C day-15 construction and does not claim exact discrete-calendar mean closure. No Part-2 validation example resolves this issue.
