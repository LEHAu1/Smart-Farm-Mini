import http from 'node:http';
import net from 'node:net';
import { Transform } from 'node:stream';
import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';
import { proxyLimits } from './proxy-limits.mjs';

const host = process.env.PHASE8_PROXY_HOST ?? '127.0.0.1';
const port = Number(process.env.PHASE8_PROXY_PORT ?? '5288');
const backendPort = Number(process.env.PHASE8_BACKEND_PORT ?? '5287');
const root = path.resolve(process.env.PHASE8_FRONTEND_DIST ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '../../frontend/smartfarm-web/dist'));
const trustCloudflareClientIp = process.env.PHASE9_TRUST_CLOUDFLARE_CLIENT_IP === 'true';
let activeRequests = 0;
let activeSignalRConnections = 0;

if (host !== '127.0.0.1' || !Number.isInteger(port) || port < 1024 || port > 65535 ||
    !Number.isInteger(backendPort) || backendPort < 1024 || backendPort > 65535 || port === backendPort) {
  throw new Error('Phase 8 local proxy requires loopback binding and distinct valid ports.');
}
if (!fs.existsSync(path.join(root, 'index.html'))) throw new Error('Production frontend index was not found.');

function resolveApplicationOrigin() {
  const configured = process.env.PHASE10_PUBLIC_ORIGIN;
  if (trustCloudflareClientIp && !configured) {
    throw new Error('Trusted tunnel mode requires an explicit HTTPS PHASE10_PUBLIC_ORIGIN.');
  }
  const value = configured ?? `http://${host}:${port}`;
  let parsed;
  try { parsed = new URL(value); } catch { throw new Error('Configured application origin is invalid.'); }
  if (parsed.origin !== value || parsed.username || parsed.password || parsed.pathname !== '/' || parsed.search || parsed.hash ||
      (trustCloudflareClientIp ? parsed.protocol !== 'https:' : !['http:', 'https:'].includes(parsed.protocol))) {
    throw new Error('Application origin must be a canonical origin; trusted tunnel mode requires HTTPS.');
  }
  return parsed.origin;
}
const applicationOrigin = resolveApplicationOrigin();
const publicHttpsOrigin = applicationOrigin.startsWith('https://');
const websocketOrigin = new URL(applicationOrigin);
websocketOrigin.protocol = websocketOrigin.protocol === 'https:' ? 'wss:' : 'ws:';
// These hashes authorize only the static inline scripts used by the sandboxed
// decorative srcdoc scene. Keep the main app free of unsafe-inline/eval and GSI.
const sceneInlineScriptHashes = [
  "'sha256-riitXBKGtl5y5ccA7GF6ccqJuwEVP5tm8j0ff/fbw9U='",
  "'sha256-il9ySZA7VNMPefcIaZ0v7S1qHQdBpM1BN30fAbtaInE='",
  "'sha256-OSBXF+BoTHodQOT2rLWwGkoDHMk1CYxMnuylH/SPWiA='",
  "'sha256-Oi1Aoc2dTI+k4YIl8vlwy9EoJDu0aWu68u4BU3jlMbQ='",
  "'sha256-yTmZICE51USAqoOySEbNR6J0E7xAlbISCVna+5wC+7A='",
  "'sha256-KRUAEY8h6/RXd0oImeERd9IIQ2ApvzHCb6/qibFWups='",
  "'sha256-xp5ftji3uD1Irjj6poQbxgjD0ZcRY+02hvHy1CH4dwk='",
  "'sha256-M/QWKAFhB9oOsWUhBMOsOHczvQ+x2gVu1lJIvJ4WSAg='",
  "'sha256-x/CCKpEjscW1kLsy04G09YwzhfMygOpfX6LlQ1ewLhY='",
  "'sha256-MSyPxWc+jemr+yT2ziC6EDWkqOU2OCDJ6uazYFfvcpo='",
  "'sha256-qPmo2VeCQAcBx+rgjOe88wvVx2/0daF+kWvfv8lxIJM='",
].join(' ');
const contentSecurityPolicy = `default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; script-src 'self' ${sceneInlineScriptHashes}; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self' ${websocketOrigin.origin}; frame-src 'self'; worker-src 'self' blob:; upgrade-insecure-requests`;

const mime = new Map([
  ['.html', 'text/html; charset=utf-8'], ['.js', 'text/javascript; charset=utf-8'],
  ['.css', 'text/css; charset=utf-8'], ['.svg', 'image/svg+xml'], ['.png', 'image/png'],
  ['.jpg', 'image/jpeg'], ['.jpeg', 'image/jpeg'], ['.webp', 'image/webp'],
  ['.woff', 'font/woff'], ['.woff2', 'font/woff2'], ['.ico', 'image/x-icon'],
]);
function isPrivatePath(pathname) {
  const normalized = pathname.toLowerCase();
  const blockedRoots = ['/swagger', '/openapi', '/api-docs', '/docs', '/private', '/snapshots'];
  return normalized === '/openapi.json' || blockedRoots.some((root) => normalized === root || normalized.startsWith(`${root}/`));
}

function securityHeaders(res, isHtml = false) {
  res.setHeader('X-Content-Type-Options', 'nosniff');
  res.setHeader('X-Frame-Options', 'DENY');
  res.setHeader('Referrer-Policy', 'no-referrer');
  res.setHeader('Permissions-Policy', 'camera=(), microphone=(), geolocation=()');
  res.setHeader('Cache-Control', 'no-store');
  if (publicHttpsOrigin) res.setHeader('Strict-Transport-Security', 'max-age=31536000');
  if (isHtml) {
    res.setHeader('Content-Security-Policy', contentSecurityPolicy);
  }
}

function safeUpstreamHeaders(headers, hostname, remoteAddress) {
  const forwarded = { ...headers, host: hostname };
  for (const key of Object.keys(forwarded)) {
    const lower = key.toLowerCase();
    if (lower === 'forwarded' || lower === 'x-real-ip' || lower === 'cf-connecting-ip' || lower.startsWith('x-forwarded-')) delete forwarded[key];
  }
  if (trustCloudflareClientIp) {
    const clientIp = headers['cf-connecting-ip'] === undefined
      ? String(remoteAddress ?? '').trim()
      : String(headers['cf-connecting-ip']).trim();
    if (!net.isIP(clientIp)) return null;
    forwarded['x-forwarded-for'] = clientIp;
    forwarded['x-forwarded-proto'] = 'https';
  }
  return forwarded;
}

function proxyApi(req, res) {
  const upstreamHeaders = safeUpstreamHeaders(req.headers, `127.0.0.1:${backendPort}`, req.socket.remoteAddress);
  if (upstreamHeaders === null) { securityHeaders(res); res.writeHead(400, { 'Content-Type': 'text/plain; charset=utf-8' }); res.end('Trusted client address is missing or invalid.'); return; }
  const declaredLength = req.headers['content-length'] === undefined ? null : Number(req.headers['content-length']);
  if ((declaredLength !== null && (!Number.isSafeInteger(declaredLength) || declaredLength < 0 || declaredLength > proxyLimits.maxRequestBytes))) {
    securityHeaders(res); res.writeHead(413, { 'Content-Type': 'text/plain; charset=utf-8' }); res.end('Request body too large.'); return;
  }
  const upstream = http.request({
    hostname: '127.0.0.1', port: backendPort, method: req.method, path: req.url,
    headers: upstreamHeaders, timeout: proxyLimits.upstreamTimeout,
  }, (upstreamRes) => {
    securityHeaders(res);
    res.writeHead(upstreamRes.statusCode ?? 502, upstreamRes.headers);
    upstreamRes.pipe(res);
  });
  upstream.on('timeout', () => upstream.destroy(new Error('Upstream request timed out.')));
  upstream.on('error', () => {
    if (!res.headersSent) { securityHeaders(res); res.writeHead(502, { 'Content-Type': 'text/plain; charset=utf-8' }); }
    res.end('Local API unavailable.');
  });
  let received = 0;
  let exceeded = false;
  const bodyLimit = new Transform({
    transform(chunk, encoding, callback) {
      received += chunk.length;
      if (received > proxyLimits.maxRequestBytes) { exceeded = true; callback(new Error('Request body exceeds the local demo limit.')); return; }
      callback(null, chunk);
    },
  });
  bodyLimit.on('error', () => {
    upstream.destroy();
    if (!res.headersSent) { securityHeaders(res); res.writeHead(exceeded ? 413 : 400, { 'Connection': 'close', 'Content-Type': 'text/plain; charset=utf-8' }); res.shouldKeepAlive = false; res.end(exceeded ? 'Request body too large.' : 'Invalid request body.'); }
    else res.destroy();
  });
  req.pipe(bodyLimit).pipe(upstream);
}

function serveFile(req, res, pathname) {
  let requested;
  try { requested = decodeURIComponent(pathname === '/' ? '/index.html' : pathname); }
  catch { securityHeaders(res); res.writeHead(400, { 'Content-Type': 'text/plain; charset=utf-8' }); res.end('Malformed URL path.'); return; }
  const normalizedPath = path.posix.normalize(requested.replace(/\\/g, '/'));
  if (isPrivatePath(normalizedPath) || normalizedPath.startsWith('/.')) { securityHeaders(res); res.writeHead(404); res.end(); return; }
  const resolved = path.resolve(root, `.${requested}`);
  if (!resolved.startsWith(`${root}${path.sep}`) && resolved !== path.join(root, 'index.html')) { res.writeHead(404); res.end(); return; }
  const candidate = fs.existsSync(resolved) && fs.statSync(resolved).isFile() ? resolved : path.join(root, 'index.html');
  const type = mime.get(path.extname(candidate).toLowerCase()) ?? 'application/octet-stream';
  securityHeaders(res, type.startsWith('text/html'));
  if (candidate !== path.join(root, 'index.html') && /-[A-Za-z0-9_-]{8,}\./.test(path.basename(candidate)))
    res.setHeader('Cache-Control', 'public, max-age=31536000, immutable');
  res.setHeader('Content-Type', type);
  if (req.method === 'HEAD') { res.writeHead(200); res.end(); return; }
  fs.createReadStream(candidate).on('error', () => { if (!res.headersSent) res.writeHead(404); res.end(); }).pipe(res);
}

const server = http.createServer({ maxHeaderSize: proxyLimits.maxHeaderSize }, (req, res) => {
  if (activeRequests >= proxyLimits.maxConcurrentRequests) {
    securityHeaders(res); res.writeHead(503, { 'Retry-After': '2', 'Content-Type': 'text/plain; charset=utf-8' }); res.end('Local demo is busy.'); return;
  }
  activeRequests++;
  let released = false;
  const release = () => { if (!released) { activeRequests--; released = true; } };
  res.once('close', release);
  res.once('finish', release);
  let pathname;
  try { pathname = new URL(req.url ?? '/', 'http://127.0.0.1').pathname; }
  catch { res.writeHead(400); res.end(); return; }
  // Readiness contains database and runtime configuration details. Keep it on the
  // loopback backend for the launcher; never expose it through the demo proxy.
  if (pathname === '/health' || pathname.startsWith('/health/')) {
    securityHeaders(res);
    res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('Not found.');
    return;
  }
  if (pathname.startsWith('/api/') || pathname.startsWith('/hubs/')) proxyApi(req, res);
  else serveFile(req, res, pathname);
});

server.on('upgrade', (req, client, head) => {
  const pathname = new URL(req.url ?? '/', 'http://127.0.0.1').pathname;
  if (!pathname.startsWith('/hubs/')) { client.write('HTTP/1.1 404 Not Found\r\nConnection: close\r\n\r\n'); client.destroy(); return; }
  if (activeSignalRConnections >= proxyLimits.maxSignalRConnections) { client.write('HTTP/1.1 503 Service Unavailable\r\nConnection: close\r\nRetry-After: 2\r\n\r\n'); client.destroy(); return; }
  activeSignalRConnections++;
  let released = false;
  const release = () => { if (!released) { activeSignalRConnections--; released = true; } };
  client.once('close', release);
  const upstream = net.connect(backendPort, '127.0.0.1', () => {
    const forwarded = safeUpstreamHeaders(req.headers, `127.0.0.1:${backendPort}`, req.socket.remoteAddress);
    if (forwarded === null) { client.write('HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n'); client.destroy(); upstream.destroy(); release(); return; }
    upstream.write(`${req.method} ${req.url} HTTP/${req.httpVersion}\r\n`);
    for (const [name, value] of Object.entries(forwarded)) {
      if (value !== undefined) upstream.write(`${name}: ${Array.isArray(value) ? value.join(', ') : value}\r\n`);
    }
    upstream.write('\r\n');
    if (head.length) upstream.write(head);
    upstream.pipe(client); client.pipe(upstream);
  });
  const connectTimer = setTimeout(() => upstream.destroy(new Error('SignalR upstream connection timed out.')), 10_000);
  upstream.once('connect', () => clearTimeout(connectTimer));
  upstream.on('error', () => { release(); client.destroy(); });
  upstream.once('close', release);
  client.on('error', () => upstream.destroy());
});

server.maxConnections = proxyLimits.maxConnections;
server.requestTimeout = proxyLimits.requestTimeout;
server.headersTimeout = proxyLimits.headersTimeout;
server.keepAliveTimeout = proxyLimits.keepAliveTimeout;
server.timeout = proxyLimits.socketTimeout;
server.maxRequestsPerSocket = 1000;
server.listen(port, host, () => process.stdout.write(`Phase 8 local proxy ready at http://${host}:${port}\n`));
process.on('SIGINT', () => server.close(() => process.exit(0)));
process.on('SIGTERM', () => server.close(() => process.exit(0)));
