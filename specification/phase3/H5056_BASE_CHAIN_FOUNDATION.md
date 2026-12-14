# H5056 base-chain foundation — Phase 3.1

The common monthly energy-level spine is now explicit and typed:

`useful demand -> emission input -> distribution input -> storage input -> generation input`

Each transition adds exactly one loss family. Recoverable-loss allocation and the formulas generating each loss vector remain separate submodel responsibilities.

## Implemented contracts

- `H5056BaseChainStage`
- `H5056BaseChainLossInput`
- `H5056BaseChainResult`
- `H5056BaseChainCalculator`

The calculator preserves source closure from its inputs and does not elevate incomplete loss submodels to source-closed status.

## Compiled controls

- exact stage order;
- exact monthly additive composition;
- zero-loss identity;
- rejection of negative losses.

Result: `4/4 PASS`.

## First compiled H5056 baseline

Before the Phase-3 fix, all 20 currently executable real-climate cases were blocked before a usable numerical report.

The first defect was localized to H5056 Eq.(61): finite negative signed `Ql` values were rejected before the standard's subsequent negative-`gamma_H` replacement rule could execute. The implementation now rejects only zero/non-finite denominators and allows finite negative gamma values to enter the printed cyclic replacement rule.

After this repair:

- 10 reference-climate cases execute numerically and reach `FAIL_NORMATIVE_CALC` rather than runtime blocking;
- 10 site-climate cases remain blocked by the missing validation KGNR fixture;
- full H5056-2 acceptance remains `0/20` for this executable subset;
- source-coverage remains fail-closed.

The next reconstruction unit is **emission losses**, followed by distribution, storage and generation. Current numerical deltas prove that the existing full-system arithmetic still contains proxy/incomplete branches and must not be accepted as H5056-1 closure.
