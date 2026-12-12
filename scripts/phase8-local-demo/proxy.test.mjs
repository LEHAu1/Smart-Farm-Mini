import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import net from 'node:net';
import http from 'node:http';
import { randomBytes } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { proxyLimits } from './proxy-limits.mjs';

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(scriptDir, '../..');
const node = process.execPath;
const websocketTestKey = randomBytes(16).toString('base64');

async function freePort() {
  const server = net.createServer();
  await new Promise((resolve, reject) => server.listen(0, '127.0.0.1', resolve).once('error', reject));
  const { port } = server.address();
  await new Promise(resolve => server.close(resolve));
  return port;
}

test('local demo proxy hides readiness metadata and preserves same-origin SPA serving', async () => {
  const port = await freePort();
  const backendPort = await freePort();
  let observedHeaders;
  const slowResponses = [];
  let resolveSlowStarted;
  const slowStarted = new Promise(resolve => { resolveSlowStarted = resolve; });
  const heldUpgrades = [];
  let resolveUpgradesStarted;
  const upgradesStarted = new Promise(resolve => { resolveUpgradesStarted = resolve; });
  const backend = http.createServer((req, res) => {
    observedHeaders = req.headers;
    if (req.url === '/api/slow') {
      slowResponses.push(res);
      if (slowResponses.length === proxyLimits.maxConcurrentRequests) resolveSlowStarted();
      return;
    }
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ ok: true }));
  });
  backend.on('upgrade', (_req, socket) => {
    heldUpgrades.push(socket);
    if (heldUpgrades.length === proxyLimits.maxSignalRConnections) resolveUpgradesStarted();
  });
  await new Promise((resolve, reject) => backend.listen(backendPort, '127.0.0.1', resolve).once('error', reject));
  const child = spawn(node, [path.join(scriptDir, 'proxy.mjs')], {
    cwd: repoRoot,
    env: {
      ...process.env,
      PHASE8_PROXY_HOST: '127.0.0.1',
      PHASE8_PROXY_PORT: String(port),
      PHASE8_BACKEND_PORT: String(backendPort),
      PHASE8_FRONTEND_DIST: path.join(repoRoot, 'frontend', 'smartfarm-web', 'dist'),
      PHASE9_TRUST_CLOUDFLARE_CLIENT_IP: 'true',
      PHASE10_PUBLIC_ORIGIN: 'https://demo.example.test',
    },
    stdio: 'ignore',
  });
  const base = `http://127.0.0.1:${port}`;
  try {
    let started = false;
    for (let i = 0; i < 40; i++) {
      if (child.exitCode !== null) break;
      try { await fetch(base); started = true; break; } catch { await new Promise(resolve => setTimeout(resolve, 100)); }
    }
    assert.equal(started, true, 'proxy should bind to loopback');

    const root = await fetch(base);
    assert.equal(root.status, 200);
    assert.match(await root.text(), /<div id="root">/);
    assert.equal(root.headers.get('x-frame-options'), 'DENY');
    assert.equal(root.headers.get('referrer-policy'), 'no-referrer');
    assert.equal(root.headers.get('permissions-policy'), 'camera=(), microphone=(), geolocation=()');
    assert.equal(root.headers.get('strict-transport-security'), 'max-age=31536000');
    const csp = root.headers.get('content-security-policy');
    assert.ok(csp, 'static HTML should carry a CSP');
    assert.match(csp, /script-src 'self'(?:;| )/);
    assert.match(csp, /'sha256-riitXBKGtl5y5ccA7GF6ccqJuwEVP5tm8j0ff\/fbw9U='/);
    assert.match(csp, /'sha256-il9ySZA7VNMPefcIaZ0v7S1qHQdBpM1BN30fAbtaInE='/);
    assert.match(csp, /'sha256-OSBXF\+BoTHodQOT2rLWwGkoDHMk1CYxMnuylH\/SPWiA='/);
    assert.match(csp, /'sha256-Oi1Aoc2dTI\+k4YIl8vlwy9EoJDu0aWu68u4BU3jlMbQ='/);
    assert.match(csp, /'sha256-yTmZICE51USAqoOySEbNR6J0E7xAlbISCVna\+5wC\+7A='/);
    assert.match(csp, /'sha256-KRUAEY8h6\/RXd0oImeERd9IIQ2ApvzHCb6\/qibFWups='/);
    assert.match(csp, /'sha256-xp5ftji3uD1Irjj6poQbxgjD0ZcRY\+02hvHy1CH4dwk='/);
    assert.match(csp, /'sha256-M\/QWKAFhB9oOsWUhBMOsOHczvQ\+x2gVu1lJIvJ4WSAg='/);
    assert.match(csp, /'sha256-x\/CCKpEjscW1kLsy04G09YwzhfMygOpfX6LlQ1ewLhY='/);
    assert.match(csp, /'sha256-MSyPxWc\+jemr\+yT2ziC6EDWkqOU2OCDJ6uazYFfvcpo='/);
    assert.match(csp, /'sha256-qPmo2VeCQAcBx\+rgjOe88wvVx2\/0daF\+kWvfv8lxIJM='/);
    assert.match(csp, /connect-src 'self' wss:\/\/demo\.example\.test(?:;| )/);
    assert.doesNotMatch(csp, /accounts\.google\.com|connect-src[^;]*\b(?:ws|wss):(?:;|\s)/i);
    assert.doesNotMatch(csp, /script-src[^;]*'unsafe-(?:inline|eval)'/);

    const malformedPath = await fetch(`${base}/%E0%A4%A`);
    assert.equal(malformedPath.status, 400);
    assert.equal((await fetch(base)).status, 200, 'malformed path must not terminate the proxy');

    const hidden = await fetch(`${base}/health/ready`);
    assert.equal(hidden.status, 404);
    assert.doesNotMatch(await hidden.text(), /databaseName|mqttHost|commandDispatchEnabled/i);
    assert.equal((await fetch(`${base}/swagger/index.html`)).status, 404);
    assert.equal((await fetch(`${base}/swagger/`)).status, 404);
    assert.equal((await fetch(`${base}/swaggerish`)).status, 200, 'unrelated SPA paths must keep working');
    assert.equal((await fetch(`${base}/openapi/v1.json`)).status, 404);
    assert.equal((await fetch(`${base}/openapi.json`)).status, 404);
    assert.equal((await fetch(`${base}/OpenAPI.json`)).status, 404);
    for (const privateRoute of [
      '/api-docs', '/api-docs/index.html', '/docs', '/private/', '/snapshots/test.jpg',
      '/%61pi-docs/index.html', '/docs%2Fsecret', '/private%5Cfolder', '/%2e%2e/private',
    ]) {
      const response = await fetch(`${base}${privateRoute}`);
      assert.equal(response.status, 404, `${privateRoute} must not fall through to the SPA document`);
      assert.doesNotMatch(response.headers.get('content-type') ?? '', /text\/html/i);
    }

    const forwarded = await fetch(`${base}/api/identity`, { headers: {
      'cf-connecting-ip': '203.0.113.41',
      'x-forwarded-for': '198.51.100.99',
      'x-real-ip': '198.51.100.98',
      forwarded: 'for=198.51.100.97',
    } });
    assert.equal(forwarded.status, 200);
    assert.equal(observedHeaders['x-forwarded-for'], '203.0.113.41');
    assert.equal(observedHeaders['x-forwarded-proto'], 'https');
    assert.equal(observedHeaders['x-real-ip'], undefined);
    assert.equal(observedHeaders.forwarded, undefined);
    assert.equal(observedHeaders['cf-connecting-ip'], undefined);

    const localFallback = await fetch(`${base}/api/identity`, { headers: {
      'x-forwarded-for': '198.51.100.99',
      'x-real-ip': '198.51.100.98',
    } });
    assert.equal(localFallback.status, 200);
    assert.equal(observedHeaders['x-forwarded-for'], '127.0.0.1');

    const invalidForwarded = await fetch(`${base}/api/identity`, { headers: { 'cf-connecting-ip': 'not-an-ip' } });
    assert.equal(invalidForwarded.status, 400, 'trusted proxy mode should reject missing/malformed client IP');

    const oversized = await fetch(`${base}/api/test-upload`, {
      method: 'POST',
      headers: { 'content-type': 'application/octet-stream', 'cf-connecting-ip': '203.0.113.41' },
      body: new Uint8Array(6 * 1024 * 1024 + 1),
    });
    assert.equal(oversized.status, 413, 'proxy should reject oversized bodies before backend forwarding');

    const pending = Array.from({ length: proxyLimits.maxConcurrentRequests }, () => fetch(`${base}/api/slow`));
    let slowTimeout;
    await Promise.race([
      slowStarted,
      new Promise((_, reject) => { slowTimeout = setTimeout(() => reject(new Error('slow request saturation did not reach the backend')), 5_000); }),
    ]);
    clearTimeout(slowTimeout);
    const overflow = await fetch(`${base}/api/overflow`);
    assert.equal(overflow.status, 503, 'proxy should reject requests after the global in-flight cap');
    assert.equal(overflow.headers.get('retry-after'), '2');
    for (const response of slowResponses) { response.writeHead(200); response.end('released'); }
    const completed = await Promise.all(pending);
    assert.ok(completed.every(response => response.status === 200));
    assert.equal((await fetch(`${base}/api/recovered`)).status, 200, 'proxy should recover after in-flight requests complete');

    const oversizedHeaders = await new Promise((resolve, reject) => {
      const socket = net.connect(port, '127.0.0.1');
      let data = '';
      socket.setTimeout(3_000, () => { socket.destroy(); reject(new Error('oversized header test timed out')); });
      socket.on('connect', () => socket.write(`GET / HTTP/1.1\r\nHost: 127.0.0.1:${port}\r\nX-One: ${'a'.repeat(6_000)}\r\nX-Two: ${'b'.repeat(6_000)}\r\nX-Three: ${'c'.repeat(6_000)}\r\n\r\n`));
      socket.on('data', chunk => { data += chunk.toString('latin1'); });
      socket.on('close', () => resolve(data));
      socket.on('error', reject);
    });
    assert.match(oversizedHeaders, /^HTTP\/1\.1 431 /, 'proxy should reject headers beyond its total header-size cap');

    const upgrades = Array.from({ length: proxyLimits.maxSignalRConnections }, (_, index) => new Promise((resolve, reject) => {
      const socket = net.connect(port, '127.0.0.1');
      socket.setTimeout(3_000, () => { socket.destroy(); reject(new Error('SignalR cap setup timed out')); });
      socket.on('connect', () => {
        socket.setTimeout(0);
        socket.write(`GET /hubs/sensors?id=${index} HTTP/1.1\r\nHost: 127.0.0.1:${port}\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: ${websocketTestKey}\r\n\r\n`);
        resolve(socket);
      });
      socket.once('error', reject);
    }));
    const upgradeSockets = await Promise.all(upgrades);
    let upgradeTimeout;
    await Promise.race([
      upgradesStarted,
      new Promise((_, reject) => { upgradeTimeout = setTimeout(() => reject(new Error('SignalR upstream cap was not reached')), 5_000); }),
    ]);
    clearTimeout(upgradeTimeout);
    const overflowUpgrade = await new Promise((resolve, reject) => {
      const socket = net.connect(port, '127.0.0.1');
      let data = '';
      socket.setTimeout(3_000, () => { socket.destroy(); reject(new Error('SignalR overflow request timed out')); });
      socket.on('connect', () => socket.write(`GET /hubs/sensors?id=overflow HTTP/1.1\r\nHost: 127.0.0.1:${port}\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: ${websocketTestKey}\r\n\r\n`));
      socket.on('data', chunk => { data += chunk.toString('latin1'); });
      socket.on('close', () => resolve(data));
      socket.on('error', reject);
    });
    assert.match(overflowUpgrade, /^HTTP\/1\.1 503 /, 'proxy should reject SignalR upgrades over the connection cap');
    for (const socket of upgradeSockets) socket.destroy();
  } finally {
    for (const response of slowResponses) { if (!response.writableEnded) { response.writeHead(200); response.end('released'); } }
    for (const socket of heldUpgrades) socket.destroy();
    const exited = new Promise(resolve => child.once('exit', resolve));
    child.kill('SIGTERM');
    await exited;
    await new Promise(resolve => backend.close(resolve));
  }
});

test('proxy resource budgets are bounded and tunnel mode requires a canonical HTTPS origin', async () => {
  assert.equal(proxyLimits.maxRequestBytes, 6 * 1024 * 1024);
  assert.equal(proxyLimits.maxConcurrentRequests, 64);
  assert.equal(proxyLimits.maxSignalRConnections, 32);
  assert.equal(proxyLimits.maxConnections, 128);
  assert.equal(proxyLimits.maxHeaderSize, 16 * 1024);
  assert.equal(proxyLimits.requestTimeout, 120_000);
  assert.equal(proxyLimits.headersTimeout, 10_000);
  assert.equal(proxyLimits.socketTimeout, 120_000);

  const port = await freePort();
  const backendPort = await freePort();
  const child = spawn(node, [path.join(scriptDir, 'proxy.mjs')], {
    cwd: repoRoot,
    env: {
      ...process.env,
      PHASE8_PROXY_HOST: '127.0.0.1',
      PHASE8_PROXY_PORT: String(port),
      PHASE8_BACKEND_PORT: String(backendPort),
      PHASE8_FRONTEND_DIST: path.join(repoRoot, 'frontend', 'smartfarm-web', 'dist'),
      PHASE9_TRUST_CLOUDFLARE_CLIENT_IP: 'true',
      PHASE10_PUBLIC_ORIGIN: '',
    },
    stdio: 'ignore',
  });
  const exitCode = await new Promise((resolve) => {
    const timeout = setTimeout(() => { child.kill('SIGTERM'); resolve(null); }, 3_000);
    child.once('exit', code => { clearTimeout(timeout); resolve(code); });
  });
  assert.notEqual(exitCode, null, 'proxy should fail promptly instead of starting without an origin');
  assert.notEqual(exitCode, 0, 'trusted tunnel mode without public origin must fail closed');
});
