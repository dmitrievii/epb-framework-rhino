# Remaining equations and source blockers — v0.5

## Scope

This phase addresses the five equation rows left unresolved by v0.4 plus Annex B Tables B.2/B.22. It does not silently repair the source.

## Formula (38)

Direct source reinspection closed the factor order. The implemented relation uses the storage heat-loss coefficient, solar/total storage-volume ratio, an effective storage-to-ambient temperature difference, the temporary solar fraction, and the monthly interval, with the printed `/1000` energy conversion. Negative algebraic results are not clipped.

## Formula (58)

The printed relation combines a loop-output quantity declared in kWh with mass flow in kg/s and water heat capacity in J/(kg·K), while Method 3 fixes the interval to one hour. The implementation therefore exposes the exact unit normalization needed to evaluate the source relation for one hour. This is documented as a source dimensional inconsistency, not hidden as a model coefficient.

## Formulae (59) and (60)

The source declares power in W, interval in h and result in kWh but does not display `/1000`. The implementation performs the explicit W·h→kWh conversion. The source condition applying Formula (60) when collector-loop output equals zero is preserved literally.

## Annex F duplicate Formula (F.5)

Annex F prints Formula label `(F.5)` twice for different branches. The v0.5 inventory retains a separate audit ID for the F.4.3 external heat-pump occurrence and implements its source expression without renumbering. Regulatory/product parameters remain caller-supplied external data.

## Table B.22

The Ecodesign/EU monthly row is now source-closed and cross-checked against the identical Annex F Table F.3 Average row.

## Table B.2

The published worst-case `a1` row contains no fourth value for the evacuated tubular collector with flat absorber. The package stores that exact absence as JSON `null`. The table is implemented as a faithful data transcription, while the missing cell remains an `external_reference_required` source blocker for any calculation that needs it.

## Validation boundary

No complete worked source benchmark with reference output and explicit tolerance was identified. These changes are verified by algebraic, unit, boundary, sign, table consistency, and source-cross-check tests; they are not described as normative numerical validation.
