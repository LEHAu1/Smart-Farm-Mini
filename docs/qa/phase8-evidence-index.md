# Phase 8 evidence index

| Evidence | Result / boundary | Location |
|---|---|---|
| Recovery and Git state | Local merge/WIP preserved; not yet a completed release commit | `.ai/PHASE8_RECOVERY_CHECKPOINT.md` |
| Acceptance verdicts | Local conditional; public NO-GO; actuator NO-GO | `.ai/PHASE8_FINAL_ACCEPTANCE_REPORT.md` |
| Plant Doctor implementation/Browser evidence | Local inference, Browser flows and caveats | `.ai/PHASE8_PLANT_DOCTOR_REPORT.md`, `.ai/PHASE8_BROWSER_E2E_REPORT.md` |
| AI measurements | Actual host/model observations; small samples | `.ai/PHASE8_AI_BENCHMARK_REPORT.md` |
| Image provenance | Commons titles/licenses/hash manifest; images not redistributed | `evidence/phase8-real-image-20261212/manifest.json` |
| Semantic grounding | Unsupported claims observed; NO-GO | `.ai/PHASE8_RAG_GROUNDING_REPORT.md`, `.ai/PHASE8_REAL_PLANT_EVALUATION_REPORT.md` |
| Database | Isolated migration/rollback/session fixture evidence; no live DB | `.ai/PHASE8_DATABASE_REHEARSAL_REPORT.md` |
| Security | Sanitized logs, patched runtime, account session revocation; public gaps remain | `.ai/PHASE8_SECURITY_REMEDIATION_REPORT.md` |
| Independent QA | Independent findings by security, AI, abuse-control and deployment reviewers | `.ai/PHASE8_INDEPENDENT_QA_REPORT.md` |
| Deployment | Loopback-only runbook and placeholder tunnel template; no DNS/tunnel activation | `.ai/PHASE8_DEPLOYMENT_RUNBOOK.md`, `deploy/cloudflare/phase8-tunnel-config.example.yml` |

Raw TRX files and runtime logs stay outside the repository under the current user’s `%TEMP%`. Screenshots/PDFs are not OCR-completely scanned; binary review remains a publication gate.
