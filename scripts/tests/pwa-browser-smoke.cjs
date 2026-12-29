// Run with CHROMIUM=/path/to/chrome node scripts/tests/pwa-browser-smoke.cjs
// Uses an isolated browser profile and a local server with two published versions.
const http = require('node:http');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const crypto = require('node:crypto');
const { spawn } = require('node:child_process');
const assert = require('node:assert/strict');

const root = path.resolve(__dirname, '../..', 'Webassembly/wwwroot');
const worker = fs.readFileSync(path.join(root, 'service-worker.published.js'));
const registrator = fs.readFileSync(path.join(root, 'sw-registrator.js'));
let version = 1;
let unavailable = false;
function assets() {
    const files = {
        'index.html': Buffer.from(`<!doctype html><html><head><base href="/"></head><body data-version="${version}"><script src="sw-registrator.js"></script></body></html>`),
        'sw-registrator.js': registrator,
        '_content/PassistFrame.html': Buffer.from('<!doctype html><html><body><script src="PassistFrame.js"></script></body></html>'),
        '_content/PassistFrame.js': Buffer.from('window.passistFrame = { mount: () => "ready" };'),
        '_framework/runtime.js': Buffer.from('runtime-' + version)
    };
    return files;
}
const server = http.createServer((req, res) => {
    if (unavailable) { res.writeHead(503).end(); return; }
    const name = new URL(req.url, 'http://example.test').pathname.slice(1);
    const files = assets();
    let body;
    if (name === 'service-worker.js') body = worker;
    else if (name === 'service-worker-assets.js') {
        const manifest = {
            version: String(version),
            assets: Object.entries(files).map(([url, bytes]) => ({
                url, hash: 'sha256-' + crypto.createHash('sha256').update(bytes).digest('base64')
            }))
        };
        body = 'self.assetsManifest = ' + JSON.stringify(manifest) + ';';
    } else if (name.endsWith('.html.dat')) {
        body = files[name.slice(0, -4)];
    } else {
        body = files[name || 'index.html'];
        // Simulate a CDN injecting a script into HTML responses.
        if (body && (!name || name.endsWith('.html'))) body = Buffer.concat([body, Buffer.from('<script>/* CDN */</script>')]);
    }
    if (!body) { res.writeHead(404).end(); return; }
    res.setHeader('Cache-Control', 'no-store');
    let contentType = 'text/html';
    if (name.endsWith('.js')) contentType = 'text/javascript';
    if (name.endsWith('.dat')) contentType = 'application/octet-stream';
    res.setHeader('Content-Type', contentType);
    res.end(body);
});
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
async function run() {
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
    const port = server.address().port;
    const origin = 'http://pwa.test:' + port;
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'juggling-pwa-'));
    const browser = spawn(process.env.CHROMIUM || 'chromium', [
        '--headless', '--no-sandbox', '--disable-dev-shm-usage', '--remote-debugging-port=0',
        '--user-data-dir=' + profile, '--host-resolver-rules=MAP pwa.test 127.0.0.1',
        '--no-proxy-server', '--unsafely-treat-insecure-origin-as-secure=' + origin, 'about:blank'
    ], { stdio: 'ignore' });
    const browserExited = new Promise(resolve => {
        browser.once('exit', resolve);
        browser.once('error', resolve);
    });
    let socket;
    try {
        let endpoint;
        for (let i = 0; i < 100; i++) {
            try {
                const [debugPort] = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n');
                endpoint = 'http://127.0.0.1:' + debugPort;
                break;
            } catch { await delay(100); }
        }
        if (!endpoint) throw new Error('Chromium did not start');
        const target = await (await fetch(endpoint + '/json/new?about:blank', { method: 'PUT' })).json();
        socket = new WebSocket(target.webSocketDebuggerUrl);
        await new Promise((resolve, reject) => {
            socket.addEventListener('open', resolve, { once: true });
            socket.addEventListener('error', reject, { once: true });
        });
        let id = 0;
        const pending = new Map();
        socket.addEventListener('message', event => {
            const message = JSON.parse(event.data);
            const callback = pending.get(message.id);
            if (callback) {
                pending.delete(message.id);
                if (message.error) callback.reject(new Error(message.error.message));
                else callback.resolve(message.result);
            }
        });
        function command(method, params = {}) {
            return new Promise((resolve, reject) => {
                const key = ++id;
                pending.set(key, { resolve, reject });
                socket.send(JSON.stringify({ id: key, method, params }));
            });
        }
        async function evaluate(expression) {
            const result = await command('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
            if (result.exceptionDetails) throw new Error(result.exceptionDetails.text);
            return result.result.value;
        }
        async function until(expression) {
            for (let i = 0; i < 200; i++) {
                try { if (await evaluate(expression)) return; } catch { }
                await delay(100);
            }
            throw new Error('Timed out: ' + expression);
        }
        await command('Page.navigate', { url: origin });
        await until('!!navigator.serviceWorker.controller && !!window.appUpdate');
        assert.equal(await evaluate('document.body.dataset.version'), '1');
        await evaluate(`(() => { const frame = document.createElement('iframe'); frame.src = '_content/PassistFrame.html'; document.body.appendChild(frame); })()`);
        await until('document.querySelector("iframe")?.contentWindow?.passistFrame?.mount?.() === "ready"');
        version = 2;
        const status = await evaluate('window.appUpdate.checkForUpdates().then(x => x.status)');
        assert.equal(status, 'UpdateAvailable');
        // Reload before accepting: the active worker must still serve version 1.
        await command('Page.reload');
        await until('document.readyState === "complete" && !!window.appUpdate && document.body.dataset.version === "1"');
        assert.equal(await evaluate('fetch("_framework/runtime.js").then(r => r.text())'), 'runtime-1');
        await evaluate('void window.appUpdate.applyUpdate()');
        await until('document.body?.dataset.version === "2" && !!window.appUpdate');
        assert.equal(await evaluate('fetch("_framework/runtime.js").then(r => r.text())'), 'runtime-2');
        await evaluate(`(() => { const frame = document.createElement('iframe'); frame.src = '_content/PassistFrame.html'; document.body.appendChild(frame); })()`);
        await until('document.querySelector("iframe")?.contentWindow?.passistFrame?.mount?.() === "ready"');
        unavailable = true;
        await command('Page.reload');
        await until('document.readyState === "complete" && document.body?.dataset.version === "2"');
        assert.equal(await evaluate('fetch("_framework/runtime.js").then(r => r.text())'), 'runtime-2');
        console.log('PWA browser smoke passed: update, activation, consistent cache and offline reload.');
    } finally {
        if (socket?.readyState === WebSocket.OPEN) {
            socket.send(JSON.stringify({ id: 0, method: 'Browser.close' }));
            await Promise.race([browserExited, delay(5000)]);
        }
        socket?.close();
        browser.kill();
        server.close();
        server.closeAllConnections();
        await browserExited;
        fs.rmSync(profile, { recursive: true, force: true, maxRetries: 30, retryDelay: 200 });
    }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
