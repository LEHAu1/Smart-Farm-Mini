import http from 'node:http';
import net from 'node:net';
import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';

const host = process.env.PHASE8_PROXY_HOST ?? '127.0.0.1';
const port = Number(process.env.PHASE8_PROXY_PORT ?? '5288');
const backendPort = Number(process.env.PHASE8_BACKEND_PORT ?? '5287');
const root = path.resolve(process.env.PHASE8_FRONTEND_DIST ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '../../frontend/smartfarm-web/dist'));

if (host !== '127.0.0.1' || !Number.isInteger(port) || port < 1024 || port > 65535 ||
    !Number.isInteger(backendPort) || backendPort < 1024 || backendPort > 65535 || port === backendPort) {
  throw new Error('Phase 8 local proxy requires loopback binding and distinct valid ports.');
}
if (!fs.existsSync(path.join(root, 'index.html'))) throw new Error('Production frontend index was not found.');

const mime = new Map([
  ['.html', 'text/html; charset=utf-8'], ['.js', 'text/javascript; charset=utf-8'],
  ['.css', 'text/css; charset=utf-8'], ['.svg', 'image/svg+xml'], ['.png', 'image/png'],
  ['.jpg', 'image/jpeg'], ['.jpeg', 'image/jpeg'], ['.webp', 'image/webp'],
  ['.woff', 'font/woff'], ['.woff2', 'font/woff2'], ['.ico', 'image/x-icon'],
]);
function isPrivatePath(pathname) {
  return pathname === '/swagger' || pathname.startsWith('/swagger/') ||
    pathname === '/openapi' || pathname.startsWith('/openapi/');
}

function securityHeaders(res) {
  res.setHeader('X-Content-Type-Options', 'nosniff');
  res.setHeader('X-Frame-Options', 'DENY');
  res.setHeader('Referrer-Policy', 'no-referrer');
  res.setHeader('Permissions-Policy', 'camera=(self), microphone=(), geolocation=()');
  res.setHeader('Cache-Control', 'no-store');
}

function proxyApi(req, res) {
  const upstream = http.request({
    hostname: '127.0.0.1', port: backendPort, method: req.method, path: req.url,
    headers: { ...req.headers, host: `127.0.0.1:${backendPort}` }, timeout: 245_000,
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
  req.pipe(upstream);
}

function serveFile(req, res, pathname) {
  if (isPrivatePath(pathname) || pathname.startsWith('/.')) { res.writeHead(404); res.end(); return; }
  const requested = decodeURIComponent(pathname === '/' ? '/index.html' : pathname);
  const resolved = path.resolve(root, `.${requested}`);
  if (!resolved.startsWith(`${root}${path.sep}`) && resolved !== path.join(root, 'index.html')) { res.writeHead(404); res.end(); return; }
  const candidate = fs.existsSync(resolved) && fs.statSync(resolved).isFile() ? resolved : path.join(root, 'index.html');
  const type = mime.get(path.extname(candidate).toLowerCase()) ?? 'application/octet-stream';
  securityHeaders(res);
  if (candidate !== path.join(root, 'index.html') && /-[A-Za-z0-9_-]{8,}\./.test(path.basename(candidate)))
    res.setHeader('Cache-Control', 'public, max-age=31536000, immutable');
  res.setHeader('Content-Type', type);
  if (req.method === 'HEAD') { res.writeHead(200); res.end(); return; }
  fs.createReadStream(candidate).on('error', () => { if (!res.headersSent) res.writeHead(404); res.end(); }).pipe(res);
}

const server = http.createServer((req, res) => {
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
  const upstream = net.connect(backendPort, '127.0.0.1', () => {
    upstream.write(`${req.method} ${req.url} HTTP/${req.httpVersion}\r\n`);
    for (const [name, value] of Object.entries(req.headers)) {
      if (value !== undefined) upstream.write(`${name}: ${Array.isArray(value) ? value.join(', ') : value}\r\n`);
    }
    upstream.write('\r\n');
    if (head.length) upstream.write(head);
    upstream.pipe(client); client.pipe(upstream);
  });
  upstream.on('error', () => client.destroy());
  client.on('error', () => upstream.destroy());
});

server.requestTimeout = 245_000;
server.headersTimeout = 15_000;
server.listen(port, host, () => process.stdout.write(`Phase 8 local proxy ready at http://${host}:${port}\n`));
process.on('SIGINT', () => server.close(() => process.exit(0)));
process.on('SIGTERM', () => server.close(() => process.exit(0)));
