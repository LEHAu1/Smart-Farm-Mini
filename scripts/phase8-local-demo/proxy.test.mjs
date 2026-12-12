import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import net from 'node:net';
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
  const child = spawn(node, [path.join(scriptDir, 'proxy.mjs')], {
    cwd: repoRoot,
    env: {
      ...process.env,
      PHASE8_PROXY_HOST: '127.0.0.1',
      PHASE8_PROXY_PORT: String(port),
      PHASE8_BACKEND_PORT: '5287',
      PHASE8_FRONTEND_DIST: path.join(repoRoot, 'frontend', 'smartfarm-web', 'dist'),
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

    const hidden = await fetch(`${base}/health/ready`);
    assert.equal(hidden.status, 404);
    assert.doesNotMatch(await hidden.text(), /databaseName|mqttHost|commandDispatchEnabled/i);
    assert.equal((await fetch(`${base}/swagger/index.html`)).status, 404);
    assert.equal((await fetch(`${base}/swagger/`)).status, 404);
    assert.equal((await fetch(`${base}/openapi/v1.json`)).status, 404);
  } finally {
    const exited = new Promise(resolve => child.once('exit', resolve));
    child.kill('SIGTERM');
    await exited;
  }
});
