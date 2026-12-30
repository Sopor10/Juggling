/* Manifest version: KAYWTk6/ */
// Caution! Be sure you understand the caveats before publishing an application with
// offline support. See https://aka.ms/blazor-offline-considerations

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall(event)));
self.addEventListener('activate', event => event.waitUntil(onActivate(event)));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));
self.addEventListener('message', event => {
    if (event.origin !== self.location.origin) {
        return;
    }

    if (event.data?.type === 'SKIP_WAITING') {
        event.waitUntil(self.skipWaiting());
    }
});

// Production and per-PR previews share this origin. Keep each worker's
// Blazor-managed offline cache isolated to its own scope.
const cacheNamePrefix = `offline-cache-${encodeURIComponent(self.registration.scope)}-`;
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [ /\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff2?$/, /\.(?:ttf|otf|eot)$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.svg$/, /\.webp$/, /\.webmanifest$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.br$/ ];
const offlineAssetsExclude = [ /^service-worker\.js$/ ];

// The app is hosted at the root and under per-PR GitHub Pages paths.
const base = self.registration.scope;
const baseUrl = new URL(base, self.origin);
const cachedAssetUrls = new Set(self.assetsManifest.assets
    .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
    .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
    .map(asset => new URL(asset.url, baseUrl).href));

async function onInstall(event) {
    console.info('Service worker: Install');

    // Fetch and cache all matching items from the assets manifest.
    // Activation waits for user confirmation via SKIP_WAITING.
    const assets = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)));
    const cache = await caches.open(cacheName);
    const html = assets.filter(asset => asset.url.endsWith('.html'));
    const requests = assets.filter(asset => !asset.url.endsWith('.html'))
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));
    await cache.addAll(requests);

    // CDNs may inject scripts into HTML responses. Fetch the published
    // byte-for-byte copies and cache them under their original URLs.
    for (const asset of html) {
        const response = await fetch(new Request(asset.url + '.dat', {
            integrity: asset.hash, cache: 'no-cache'
        }));
        if (!response.ok) throw new Error('Could not install ' + asset.url);
        const headers = new Headers(response.headers);
        headers.set('Content-Type', 'text/html; charset=utf-8');
        await cache.put(new URL(asset.url, baseUrl).href, new Response(response.body, {
            status: response.status, headers
        }));
    }
}

async function onActivate(event) {
    console.info('Service worker: Activate');

    await self.clients.claim();

    // Delete unused caches
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

async function onFetch(event) {
    const request = event.request;
    const url = new URL(request.url);

    // A root worker can receive preview requests before a preview has its own
    // worker. A preview worker must still handle requests within its own scope.
    if (request.method !== 'GET' || url.origin !== baseUrl.origin ||
        !url.href.startsWith(baseUrl.href) ||
        (baseUrl.pathname === '/' && url.pathname.startsWith('/pr-preview/'))) {
        return fetch(request);
    }

    // Serve one complete published version until the replacement worker is
    // activated. Mixing a network index or framework file with this worker's
    // cached assets can start incompatible versions together.
    // HTML documents such as the Passist iframe have their own entry points.
    // Only use the app shell for routes without a published HTML document.
    const documentUrl = new URL(url.pathname, url.origin).href;
    let cacheKey = request.url;
    if (request.mode === 'navigate') {
        const isPublishedDocument = cachedAssetUrls.has(documentUrl) && url.pathname.endsWith('.html');
        cacheKey = isPublishedDocument ? documentUrl : new URL('index.html', baseUrl).href;
    }

    if (request.mode === 'navigate' || cachedAssetUrls.has(cacheKey)) {
        const cache = await caches.open(cacheName);
        const cached = await cache.match(cacheKey);
        if (cached) {
            return cached;
        }
    }

    return fetch(request);
}
