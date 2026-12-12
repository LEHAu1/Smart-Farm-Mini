import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import net from 'node:net';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(scriptDir, '../..');
const node = process.execPath;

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
  const backend = http.createServer((req, res) => {
    observedHeaders = req.headers;
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ ok: true }));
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
    const csp = root.headers.get('content-security-policy');
    assert.ok(csp, 'static HTML should carry a CSP');
    assert.match(csp, /script-src 'self' https:\/\/accounts\.google\.com(?:;| )/);
    assert.doesNotMatch(csp, /script-src[^;]*'unsafe-(?:inline|eval)'/);

    const malformedPath = await fetch(`${base}/%E0%A4%A`);
    assert.equal(malformedPath.status, 400);
    assert.equal((await fetch(base)).status, 200, 'malformed path must not terminate the proxy');

    const hidden = await fetch(`${base}/health/ready`);
    assert.equal(hidden.status, 404);
    assert.doesNotMatch(await hidden.text(), /databaseName|mqttHost|commandDispatchEnabled/i);
    assert.equal((await fetch(`${base}/swagger/index.html`)).status, 404);
    assert.equal((await fetch(`${base}/swagger/`)).status, 404);
    assert.equal((await fetch(`${base}/openapi/v1.json`)).status, 404);
    assert.equal((await fetch(`${base}/openapi.json`)).status, 404);
    assert.equal((await fetch(`${base}/OpenAPI.json`)).status, 404);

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
  } finally {
    const exited = new Promise(resolve => child.once('exit', resolve));
    child.kill('SIGTERM');
    await exited;
    await new Promise(resolve => backend.close(resolve));
  }
});
