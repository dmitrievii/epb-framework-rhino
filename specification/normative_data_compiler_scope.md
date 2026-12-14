# Normative data compiler scope — beta.4

`IVANCALC.Eaw.NormDataCompiler` recompiles the official OIB NAT and NAT-T13 legacy BIFF8 workbooks into one joined Austrian cadastral-community dataset.

## Repaired source strategy
The previous compiler read worksheet `XXX`. That sheet is a selection-dependent view whose cached state happened to be Niederösterreich, producing 3040 records all marked `N`. It is not a nationwide source table.

Beta.4 reads the nine source worksheets directly: `B, K, N, O, S, ST, T, V, W`. The reader additionally decodes BIFF8 `MULRK` records, which contain the compact ELEV_MIN, ELEV_MAX and NAT/T13 numeric cells.

Expected rows: **7847**. Federal-state counts: {'B': 328, 'K': 746, 'N': 3040, 'O': 1213, 'S': 381, 'ST': 1593, 'T': 350, 'V': 107, 'W': 89}.

The joined dataset is keyed by KGNR; NAT and NAT-T13 rows must agree on name, Bundesland, elevation range and climate region. Any mismatch is a hard error.
