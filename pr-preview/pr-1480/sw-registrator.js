(function () {
    'use strict';

    const listeners = new Set();
    const checkInterval = 60_000;
    const eventCheckInterval = 30_000;
    let registration = null;
    let registrationPromise = null;
    let checkPromise = null;
    let lastCheck = -Infinity;
    let updateAvailable = false;
    let reloadPending = false;
    const trackedWorkers = new WeakSet();

    function setUpdateAvailable(value) {
        if (updateAvailable === value) {
            return;
        }

        updateAvailable = value;
        if (value) {
            for (const listener of listeners) {
                listener.invokeMethodAsync('OnUpdateAvailable').catch(() => { });
            }
        }
    }

    function isServiceWorkerSupported() {
        return 'serviceWorker' in navigator;
    }

    function shouldRegisterServiceWorker() {
        const host = window.location.hostname;
        const isLocalHost = host === 'localhost' || host === '127.0.0.1' || host === '[::1]';
        const isTailscaleHost = host.endsWith('.ts.net');
        const isEmbeddedIdeBrowser = /Electron|Cursor\//i.test(navigator.userAgent || '');
        return !isLocalHost && !isTailscaleHost && !isEmbeddedIdeBrowser;
    }

    function getBaseHref() {
        const href = document.querySelector('base')?.href || `${window.location.origin}/`;
        return href.endsWith('/') ? href : `${href}/`;
    }

    function trackWorker(worker) {
        if (!worker || trackedWorkers.has(worker)) {
            return;
        }

        trackedWorkers.add(worker);
        function onStateChange() {
            if (worker.state === 'installed' && navigator.serviceWorker.controller) {
                setUpdateAvailable(true);
            }
            if (worker.state === 'activated' || worker.state === 'redundant') {
                setUpdateAvailable(!!registration?.waiting);
            }
        }

        worker.addEventListener('statechange', onStateChange);
        onStateChange();
    }

    function checkRegistration(reg) {
        if (reg.waiting && navigator.serviceWorker.controller) {
            setUpdateAvailable(true);
        }
        trackWorker(reg.installing);
    }

    function getRegistration() {
        if (!isServiceWorkerSupported() || !shouldRegisterServiceWorker()) {
            return Promise.resolve(null);
        }
        if (!registrationPromise) {
            const workerUrl = new URL('service-worker.js', getBaseHref()).href;
            registrationPromise = navigator.serviceWorker.register(workerUrl, { updateViaCache: 'none' })
                .then(reg => {
                    registration = reg;
                    reg.addEventListener('updatefound', () => trackWorker(reg.installing));
                    checkRegistration(reg);
                    return reg;
                })
                .catch(error => {
                    registrationPromise = null;
                    throw error;
                });
        }
        return registrationPromise;
    }

    // update() can finish before the new worker finishes downloading its assets.
    function waitForInstallation(worker) {
        if (!worker || worker.state === 'installed' || worker.state === 'activated') {
            return Promise.resolve();
        }
        if (worker.state === 'redundant') {
            return Promise.reject(new Error('Service worker installation failed.'));
        }
        return new Promise((resolve, reject) => {
            const timeout = setTimeout(() => finish(new Error('Service worker installation timed out.')), 120_000);
            function finish(error) {
                clearTimeout(timeout);
                worker.removeEventListener('statechange', onStateChange);
                if (error) {
                    reject(error);
                } else {
                    resolve();
                }
            }
            function onStateChange() {
                if (worker.state === 'installed' || worker.state === 'activated') {
                    finish();
                } else if (worker.state === 'redundant') {
                    finish(new Error('Service worker installation failed.'));
                }
            }
            worker.addEventListener('statechange', onStateChange);
            onStateChange();
        });
    }

    function checkForUpdates(reg) {
        if (!checkPromise) {
            lastCheck = Date.now();
            checkPromise = (async () => {
                await reg.update();
                checkRegistration(reg);
                await waitForInstallation(reg.installing);
                checkRegistration(reg);
                return { status: reg.waiting && navigator.serviceWorker.controller ? 'UpdateAvailable' : 'UpToDate' };
            })().finally(() => { checkPromise = null; });
        }
        return checkPromise;
    }

    function checkInBackground(force = false) {
        if (document.visibilityState === 'hidden' || (!force && Date.now() - lastCheck < eventCheckInterval)) {
            return;
        }
        void getRegistration().then(reg => reg && checkForUpdates(reg)).catch(error => {
            console.warn('Service worker update check failed.', error);
        });
    }

    window.appUpdate = {
        async checkForUpdates() {
            const reg = await getRegistration();
            return reg ? checkForUpdates(reg) : { status: 'Unsupported' };
        },

        async applyUpdate() {
            const reg = await getRegistration();
            if (reg?.waiting) {
                reloadPending = true;
                reg.waiting.postMessage({ type: 'SKIP_WAITING' });
                return;
            }
            window.location.reload();
        },

        subscribe(dotNetRef) {
            listeners.add(dotNetRef);
            if (updateAvailable) {
                dotNetRef.invokeMethodAsync('OnUpdateAvailable').catch(() => { });
            }
        },

        unsubscribe(dotNetRef) {
            listeners.delete(dotNetRef);
        }
    };

    window.updateAvailable = getRegistration().then(reg => !!reg?.waiting).catch(() => false);

    window.registerForUpdateAvailableNotification = (caller, methodName) => {
        window.appUpdate.subscribe({
            invokeMethodAsync: () => caller.invokeMethodAsync(methodName)
        });
    };

    if (isServiceWorkerSupported() && shouldRegisterServiceWorker()) {
        navigator.serviceWorker.addEventListener('controllerchange', () => {
            setUpdateAvailable(false);
            if (reloadPending) {
                reloadPending = false;
                window.location.reload();
            }
        });
        document.addEventListener('visibilitychange', () => {
            if (document.visibilityState === 'visible') {
                checkInBackground();
            }
        });
        window.addEventListener('focus', () => checkInBackground());
        window.addEventListener('online', () => checkInBackground(true));
        setInterval(() => checkInBackground(), checkInterval);
        checkInBackground(true);
    }
})();
