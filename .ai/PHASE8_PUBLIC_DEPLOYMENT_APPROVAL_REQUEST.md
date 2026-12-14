# Public exposure authorization gate — not ready to request activation

No DNS, Cloudflare Named Tunnel or public service has been activated. The repository contains only a placeholder tunnel configuration at `deploy/cloudflare/phase8-tunnel-config.example.yml`.

Before requesting approval to expose any service, close these blockers:

1. Pass or disable Plant Doctor for public release until real-image/RAG grounding is accepted; current evidence is NO-GO.
2. Implement and independently verify public request/body/concurrency limits and robust process ownership, startup recovery, retention and rollback.
3. Create a sanitized demo database and restricted demo-account policy; current LocalDB fixture contains test data.
4. Complete a full secret/credential review of candidate docs and binary screenshots/PDFs; current scan is text/pattern-only without OCR.
5. Verify custom domain is in the authorized Cloudflare account and external HTTPS, WebSocket/SignalR, auth, rate limits and shutdown/rollback in a controlled deployment rehearsal.

Once these are closed, request separate operator approval for the specific hostname and Named Tunnel/DNS actions. No tunnel token, credential, or domain value belongs in Git or logs.
