const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../../Webassembly/wwwroot/service-worker.published.js'), 'utf8');

function createWorker(failUrl) {
    const requests = [];
    const stored = new Map();
    const self = {
        origin: 'https://example.test',
        importScripts() {},
        registration: { scope: 'https://example.test/pr-preview/pr-1476/' },
        assetsManifest: {
            version: 'new-version',
            assets: [
                { url: 'index.html', hash: 'sha256-YWJj' },
                { url: '_framework/dotnet.js', hash: 'sha256-ZGVm' },
                { url: 'service-worker.js', hash: 'sha256-Z2hp' }
            ]
        },
        addEventListener() {}
    };
    const context = vm.createContext({
        self, URL, Request, Response, Headers,
        importScripts() {},
        caches: { open: async () => ({ put: async (url, response) => stored.set(url, response) }) },
        fetch: async request => {
            requests.push(request);
            return new Response('asset', { status: request.url.includes(failUrl || 'never-match') ? 404 : 200 });
        }
    });
    vm.runInContext(source, context);
    return { install: () => vm.runInContext('onInstall({})', context), requests, stored };
}

test('downloads versioned URLs and stores original URLs within the preview scope', async () => {
    const worker = createWorker();
    await worker.install();
    assert.equal(worker.requests.length, 2);
    for (const request of worker.requests) {
        assert.equal(new URL(request.url).searchParams.get('asset-version'), 'new-version');
        assert.ok(request.integrity.startsWith('sha256-'));
    }
    assert.ok(worker.requests.some(request => request.url.includes('index.html.dat?')));
    assert.ok(worker.stored.has('https://example.test/pr-preview/pr-1476/_framework/dotnet.js'));
    const html = worker.stored.get('https://example.test/pr-preview/pr-1476/index.html');
    assert.equal(html.headers.get('Content-Type'), 'text/html; charset=utf-8');
});

test('rejects a failed download before storing any assets', async () => {
    const worker = createWorker('dotnet.js');
    await assert.rejects(worker.install(), /Could not install _framework\/dotnet.js/);
    assert.equal(worker.stored.size, 0);
});
