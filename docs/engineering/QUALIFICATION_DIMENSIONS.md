# Independent qualification dimensions

The EPB qualification contract reports five independent dimensions for every
44-model / 264-state campaign:

1. **Direct physical execution** — the canonical operators execute from declared
   source inputs. Held states remain held; execution is not source closure.
2. **Historical receipt equivalence** — a recalculated result matches an archived
   receipt. Receipt values are comparison evidence only and are never inputs.
3. **Independent normative-oracle equivalence** — the result matches the original
   worked-example/oracle sequence using source inputs and intermediate quantities.
4. **Normative source closure** — all inputs, operating rules and service
   boundaries required for statutory admission are explicitly sourced.
5. **Native runtime qualification** — the compiled native component executes in
   the Rhino host and passes its runtime contract.

These dimensions are not transitive. In particular, historical receipt parity,
monthly service parity, or a diagnostic physical balance cannot establish
normative-oracle equivalence or source closure. Production admission remains
fail-closed when an operating rule is missing or ambiguous. Diagnostic paths may
execute such operators only when their result is explicitly marked non-statutory.

Generate the report for a completed run with:

```powershell
python build/audit_qualification_dimensions.py runs/validation/<run> `
  --output runs/validation/<run>/qualification-dimensions.json
```
