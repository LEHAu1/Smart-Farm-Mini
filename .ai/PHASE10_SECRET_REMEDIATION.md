# Phase 10 secret scan exception register

The full-history CI scan remains enabled. Each entry below is an exact Gitleaks v8.24.3 fingerprint. The rule for all five entries is `generic-api-key`. No matched values are recorded here.

| ID | Exact fingerprint | Classification and evidence | Remediation and review |
|---|---|---|---|
| F1 | `e212e1571b5e5347ce3ab9f83c6dd0546903995f:frontend/smartfarm-web/src/services/manual-irrigation-service.test.ts:generic-api-key:19` | Synthetic idempotency input to mocked START POST. | Exact exception. Independently verified. |
| F2 | `e212e1571b5e5347ce3ab9f83c6dd0546903995f:frontend/smartfarm-web/src/services/manual-irrigation-service.test.ts:generic-api-key:25` | Assertion for the same START fixture. | Exact exception. Independently verified. |
| F3 | `e212e1571b5e5347ce3ab9f83c6dd0546903995f:frontend/smartfarm-web/src/services/manual-irrigation-service.test.ts:generic-api-key:35` | Synthetic idempotency input to mocked STOP POST. | Exact exception. Independently verified. |
| F4 | `e212e1571b5e5347ce3ab9f83c6dd0546903995f:frontend/smartfarm-web/src/services/manual-irrigation-service.test.ts:generic-api-key:40` | Assertion for the same STOP fixture. | Exact exception. Independently verified. |
| F5 | `6c4120ffef6bc5e35b717e1bc34c51949a30fcaa:.ai/PROGRESS.md:generic-api-key:11` | False positive. The match is a public device code in a historical telemetry status note. | Exact exception. Independently verified. |

The two idempotency values occur only in the mocked test file in both the historical snapshot and the current tree. Neither value is linked to an external account or service. The public device code needs no report sanitization. The accepted application artifact remains `7f4c71d1719b9b05c6a2fdb5019ada0457acde09`.
