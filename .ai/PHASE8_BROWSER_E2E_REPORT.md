# Phase 8 Browser MCP acceptance

Browser MCP used Chrome at the guarded local proxy (`127.0.0.1:5288`), not ChatGPT’s embedded browser. Historical runtime evidence in the Phase 8 image manifest/README covers fresh login, Dashboard, authorized camera/snapshot selection, manual scan, scan history, chat, alert resolution and reload persistence. Cross-owner profile scan was rejected with 404.

In this recovery, the authenticated Browser session called `POST /api/Auth/logout-all`: profile lookup returned 200, logout-all returned 200 and revoked 2 active refresh sessions. Session storage was cleared. A subsequent `sqlcmd` read-only query with exact database guard reported zero active refresh sessions for the same authenticated account.

The guarded runtime was stopped after checks. A final post-restart browser page test is not claimed: stopping the owned proxy made the last page reload return connection refused, as expected. Earlier console evidence includes a WebGL shader error; Google OAuth is separately misconfigured and was not used. Therefore “console clean” is **NOT VERIFIED**.
