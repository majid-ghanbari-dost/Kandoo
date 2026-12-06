# Decision 94 — E-72 cross-lane acceptance (PM-30), published by the PM on behalf of PY-B (2026-12-01)

Published by the PM through the PM connector because the PY-B integration token cannot write to this repository (Q-PYB-01 in `Kandoo-Digital-Invoice`, verbatim 403 "Resource not accessible by integration"). No token or permission was changed.

- **Verdict: ACCEPT** (synthetic fixtures only). The flat-root E-72 vectors `canonical-invoice-v1-2-draft-vector.json` (1,205 bytes, sha256 `36939192b6d7e5de57c732309272edc5fe6594d79e15b419754eda6afaff14fd`) and `canonical-invoice-v1-2-draft-vector-r3.json` (1,227 bytes, sha256 `e56b80edeaca5e8630a04b13ca664853e9afaa9656d086c11f6b19b06f17fa86`) pass every validation step of the frozen C# `CanonicalInvoiceConsumer` and serialize byte-identically under the pinned U7-v1 canonical profile shared with the PHP Parser/Writer family (57 of 57 pinned vectors matched).
- Decision 29 fix categories closed: wrapper flattened to the root, all 16 required root fields present, unknown root fields removed.
- Scope: shared contract fixtures only. NOT a Cloud ingest mapping, NOT runtime or migration approval, NOT a countersignature of the C# or PHP lane.
- v1.2-draft addendum fields (currency_unit, invoice_discount, payments, walk_in_customer) stay OUT of the frozen Canonical Invoice v0 (PM-30); the addendum remains a separate unapproved proposal bound by `invoice_id`.
- Evidence: `docs/vectors/e72-canonical-invoice-r3-acceptance.json` (this repo), source of truth `tests/golden/e72/cross-lane-acceptance.json` in `Kandoo-Digital-Invoice`.
- Note: `docs/decisions-made.md` is not edited by the PM (large file; the next agent with write access mirrors this one line there as Decision 94). If number 94 is taken, use the next free number and say so in one clause.
