// Release B single-host proxy resource budgets. Keep these aligned with the
// private Kestrel listener limits configured by PublicKestrelLimits.
export const proxyLimits = Object.freeze({
  maxRequestBytes: 6 * 1024 * 1024,
  maxConcurrentRequests: 64,
  maxSignalRConnections: 32,
  maxConnections: 128,
  maxHeaderSize: 16 * 1024,
  requestTimeout: 120_000,
  headersTimeout: 10_000,
  keepAliveTimeout: 5_000,
  socketTimeout: 120_000,
  upstreamTimeout: 110_000,
});
