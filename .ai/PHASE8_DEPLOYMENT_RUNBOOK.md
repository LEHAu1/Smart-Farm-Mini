# Phase 8 local rehearsal and public deployment gate

## Current local rehearsal

The only reviewed startup scripts are `scripts/phase8-local-demo/Build-Phase8LocalDemo.ps1`, `Start-Phase8LocalDemo.ps1`, and `Stop-Phase8LocalDemo.ps1`. The production Frontend uses same-origin `/`; the local proxy binds `127.0.0.1:5288`, Backend `127.0.0.1:5287`, and Ollama only `127.0.0.1:11434`. SQL Server and Ollama are never reverse-proxied. Swagger/OpenAPI/health and dotfiles return 404 through the proxy. Commands, dispatch, ACK and MQTT remain off; automatic irrigation remains dry-run.

Build/start/stop sequence on the authorized local machine:

```powershell
.\scripts\phase8-local-demo\Build-Phase8LocalDemo.ps1
.\scripts\phase8-local-demo\Start-Phase8LocalDemo.ps1
# Browser: http://127.0.0.1:5288
.\scripts\phase8-local-demo\Stop-Phase8LocalDemo.ps1
```

The startup is a loopback acceptance rehearsal, not a production deployment. It uses a test acceptance DB and temporary snapshot/log paths. Independent review found process-orphan cleanup and process-identity improvements still required before public use. No immutable release/rollback rehearsal has been done.

## Cloudflare template

`deploy/cloudflare/phase8-tunnel-config.example.yml` is a placeholder only. Do not insert tunnel credentials into Git. Domain ownership/Cloudflare zone, DNS changes, Named Tunnel activation, external HTTPS, WebSocket and external auth have not been verified. Obtain explicit operator approval before DNS/tunnel activation.

## Public deployment blockers

1. No sanitized demo database or public-account privilege policy is prepared.
2. Real-image citation/diagnosis grounding failed; either disable Plant Doctor for public release or pass a new reviewed evaluation.
3. Current in-process AI rate/concurrency controls are not distributed abuse controls.
4. Launcher orphan cleanup/process identity, body/connection limits, CSP, logs/snapshot retention and rollback need an independent pass.
5. Domain/Cloudflare credentials and authorization are unavailable; no DNS/tunnel change was made.
6. External HTTPS/SignalR/browser acceptance has not been run.
7. Current workflow has no verified secret-scanning job, automated migration-drift gate, or immutable release/rollback artifact pipeline; no GitHub CI result is claimed.
