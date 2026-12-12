# Phase 8 RAG grounding assessment

- The retriever supplies bounded local knowledge chunks and stable IDs.
- The model schema constrains returned citation IDs to IDs supplied in that request; absent evidence types are constrained to empty lists.
- A real-image chat still repeated an unverified scene detail and cited all retrieved references. A scan described unsupported visual context.
- Current validation checks citation membership/shape, **not whether a cited source semantically entails the sentence**. A model statement that no source was supplied despite stored source IDs was also observed earlier.

**Verdict:** citation integrity at the identifier level is partially verified; semantic grounding **FAIL / BLOCKED**. Keep uncertainty visible and label answers as advisory. Public Plant Doctor exposure is not approved.
