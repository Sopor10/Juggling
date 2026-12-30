const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const root = path.resolve(__dirname, '../..');
const read = file => fs.readFileSync(path.join(root, 'Webassembly/wwwroot', file), 'utf8');

class Events {
    constructor() { this.handlers = new Map(); }
    addEventListener(name, fn) {
        if (!this.handlers.has(name)) this.handlers.set(name, new Set());
        this.handlers.get(name).add(fn);
    }
    removeEventListener(name, fn) { this.handlers.get(name)?.delete(fn); }
    emit(name) { for (const fn of [...(this.handlers.get(name) || [])]) fn(); }
}

const flush = () => new Promise(resolve => setImmediate(resolve));

function setup(host = 'siteswaps.passing.zone', base = 'https://siteswaps.passing.zone/') {
    const reg = Object.assign(new Events(), {
        waiting: null, installing: null, checks: 0,
        async update() { this.checks++; }
    });
    const sw = Object.assign(new Events(), {
        controller: {}, registrations: 0,
        async register(url, options) {
            this.registrations++;
            this.url = url;
            this.options = options;
            return reg;
        }
    });
    const document = Object.assign(new Events(), {
        visibilityState: 'visible', querySelector: () => ({ href: base })
    });
    let reloads = 0;
    const window = Object.assign(new Events(), {
        location: { hostname: host, origin: 'https://siteswaps.passing.zone', reload() { reloads++; } }
    });
    let now = 100_000;
    const intervals = [];
    const context = {
        window, document, navigator: { serviceWorker: sw, userAgent: 'Browser' },
        URL, Date: { now: () => now }, console,
        setInterval: fn => intervals.push(fn), setTimeout, clearTimeout
    };
    vm.runInNewContext(read('sw-registrator.js'), context);
    return { reg, sw, document, window, intervals, reloads: () => reloads, advance: ms => { now += ms; } };
}

test('registers once and checks on startup, return to foreground and reconnect', async () => {
    const app = setup();
    await flush();
    assert.equal(app.sw.registrations, 1);
    assert.equal(app.sw.options.updateViaCache, 'none');
    assert.equal(app.reg.checks, 1);
    app.document.visibilityState = 'hidden';
    app.advance(60_000);
    app.intervals[0]();
    await flush();
    assert.equal(app.reg.checks, 1);
    app.document.visibilityState = 'visible';
    app.document.emit('visibilitychange');
    await flush();
    assert.equal(app.reg.checks, 2);
    app.window.emit('focus');
    await flush();
    assert.equal(app.reg.checks, 2);
    app.window.emit('online');
    await flush();
    assert.equal(app.reg.checks, 3);
});

test('manual check waits for installation and applies only after confirmation', async () => {
    const app = setup();
    await flush();
    const worker = Object.assign(new Events(), {
        state: 'installing', postMessage(message) { this.message = message; }
    });
    app.reg.installing = worker;
    app.reg.emit('updatefound');
    let notified = 0;
    app.window.appUpdate.subscribe({ invokeMethodAsync: async () => { notified++; } });
    let completed = false;
    const check = app.window.appUpdate.checkForUpdates().then(result => { completed = true; return result; });
    await flush();
    assert.equal(completed, false);
    app.reg.installing = null;
    app.reg.waiting = worker;
    worker.state = 'installed';
    worker.emit('statechange');
    assert.equal((await check).status, 'UpdateAvailable');
    assert.equal(notified, 1);
    assert.equal(app.reloads(), 0);
    await app.window.appUpdate.applyUpdate();
    assert.equal(worker.message.type, 'SKIP_WAITING');
    app.sw.emit('controllerchange');
    assert.equal(app.reloads(), 1);
    app.sw.emit('controllerchange');
    assert.equal(app.reloads(), 1);
});

test('reports failed installations and allows a later retry', async () => {
    const app = setup();
    await flush();
    const worker = Object.assign(new Events(), { state: 'installing' });
    app.reg.installing = worker;
    const check = app.window.appUpdate.checkForUpdates();
    await flush();
    worker.state = 'redundant';
    worker.emit('statechange');
    await assert.rejects(check, /installation failed/);
    app.reg.installing = null;
    assert.equal((await app.window.appUpdate.checkForUpdates()).status, 'UpToDate');
});

test('local hosts stay unregistered and previews use their own scope', async () => {
    const local = setup('localhost');
    await flush();
    assert.equal(local.sw.registrations, 0);
    assert.equal((await local.window.appUpdate.checkForUpdates()).status, 'Unsupported');
    const preview = setup('siteswaps.passing.zone', 'https://siteswaps.passing.zone/pr-preview/pr-12/');
    await flush();
    assert.equal(preview.sw.url, 'https://siteswaps.passing.zone/pr-preview/pr-12/service-worker.js');
});

function workerAt(scope) {
    const handlers = {};
    const matches = [];
    const self = {
        origin: 'https://siteswaps.passing.zone',
        location: { origin: 'https://siteswaps.passing.zone' },
        registration: { scope },
        assetsManifest: { version: 'v1', assets: [{ url: 'index.html' }, { url: '_framework/dotnet.js' }, { url: '_content/PassistFrame.html' }] },
        importScripts() {},
        addEventListener(name, fn) { handlers[name] = fn; }
    };
    vm.runInNewContext(read('service-worker.published.js'), {
        self, URL, console,
        caches: { async open() { return { async match(key) { matches.push(key); return 'cached'; } }; } },
        async fetch(request) { return 'network:' + request.url; }
    });
    return { matches, async fetch(url, mode = 'cors') {
        return new Promise(resolve => handlers.fetch({
            request: { url, mode, method: 'GET' }, respondWith: resolve
        }));
    } };
}

test('serves a consistent version and leaves previews outside the root cache', async () => {
    const worker = workerAt('https://siteswaps.passing.zone/');
    assert.equal(await worker.fetch('https://siteswaps.passing.zone/siteswap-lab', 'navigate'), 'cached');
    assert.equal(worker.matches[0], 'https://siteswaps.passing.zone/index.html');
    assert.equal(await worker.fetch('https://siteswaps.passing.zone/_framework/dotnet.js'), 'cached');
    assert.equal(await worker.fetch('https://siteswaps.passing.zone/_content/PassistFrame.html?v=1', 'navigate'), 'cached');
    assert.equal(worker.matches.at(-1), 'https://siteswaps.passing.zone/_content/PassistFrame.html');
    assert.match(await worker.fetch('https://siteswaps.passing.zone/pr-preview/pr-12/', 'navigate'), /^network:/);
    const preview = workerAt('https://siteswaps.passing.zone/pr-preview/pr-12/');
    assert.equal(await preview.fetch('https://siteswaps.passing.zone/pr-preview/pr-12/siteswap-lab', 'navigate'), 'cached');
    assert.equal(preview.matches[0], 'https://siteswaps.passing.zone/pr-preview/pr-12/index.html');
});

test('installs verified HTML copies under their original URLs', async () => {
    const handlers = {};
    const stored = new Map();
    const requests = [];
    const scope = 'https://siteswaps.passing.zone/pr-preview/pr-12/';
    const self = {
        origin: 'https://siteswaps.passing.zone',
        registration: { scope },
        assetsManifest: {
            version: 'v1',
            assets: [
                { url: 'index.html', hash: 'sha256-index' },
                { url: '_content/frame.html', hash: 'sha256-frame' },
                { url: '_framework/runtime.js', hash: 'sha256-runtime' }
            ]
        },
        importScripts() {},
        addEventListener(name, fn) { handlers[name] = fn; }
    };
    class Request {
        constructor(url, options) { this.url = url; Object.assign(this, options); }
    }
    const cache = {
        async addAll(items) { requests.push(...items); },
        async put(url, response) { stored.set(url, response); }
    };
    vm.runInNewContext(read('service-worker.published.js'), {
        self, URL, Request, Headers, Response, console,
        caches: { async open() { return cache; } },
        async fetch(request) {
            requests.push(request);
            return new Response('original HTML', { headers: { 'Content-Type': 'application/octet-stream' } });
        }
    });
    let installation;
    handlers.install({ waitUntil(promise) { installation = promise; } });
    await installation;
    assert.equal(requests[0].url, scope + 'index.html.dat?asset-version=v1');
    assert.equal(requests[0].integrity, 'sha256-index');
    assert.equal(requests[1].url, scope + '_content/frame.html.dat?asset-version=v1');
    assert.equal(requests[2].url, scope + '_framework/runtime.js?asset-version=v1');
    assert.ok(stored.has(scope + '_framework/runtime.js'));
    const index = stored.get(scope + 'index.html');
    assert.equal(index.headers.get('Content-Type'), 'text/html; charset=utf-8');
    assert.equal(await index.text(), 'original HTML');
});
