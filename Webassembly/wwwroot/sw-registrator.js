(function () {
    'use strict';

    const listeners = new Set();
    let registration = null;
    let updateAvailable = false;
    let reloadPending = false;

    function notifyListeners() {
        for (const listener of listeners) {
            listener.invokeMethodAsync('OnUpdateAvailable').catch(() => { });
        }
    }

    function setUpdateAvailable(value) {
        if (updateAvailable === value) {
            return;
        }

        updateAvailable = value;
        if (value) {
            notifyListeners();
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

    function trackWorker(reg, worker) {
        if (!worker) {
            return;
        }

        worker.addEventListener('statechange', () => {
            if (worker.state === 'installed' && navigator.serviceWorker.controller) {
                setUpdateAvailable(true);
            }
        });
    }

    function handleRegistration(reg) {
        registration = reg;

        if (reg.waiting) {
            setUpdateAvailable(true);
        }

        trackWorker(reg, reg.installing);

        reg.addEventListener('updatefound', () => {
            trackWorker(reg, reg.installing);
        });
    }

    async function initServiceWorker() {
        if (!isServiceWorkerSupported() || !shouldRegisterServiceWorker()) {
            return null;
        }

        const workerUrl = new URL('service-worker.js', getBaseHref()).href;
        const reg = await navigator.serviceWorker.register(workerUrl, { updateViaCache: 'none' });
        handleRegistration(reg);

        setInterval(() => {
            reg.update().catch(() => { });
        }, 60_000);

        navigator.serviceWorker.addEventListener('controllerchange', () => {
            if (reloadPending) {
                window.location.reload();
            }
        });

        return reg;
    }

    async function getRegistration() {
        if (registration) {
            return registration;
        }

        return initServiceWorker();
    }

    window.appUpdate = {
        async checkForUpdates() {
            if (!shouldRegisterServiceWorker() || !isServiceWorkerSupported()) {
                return { status: 'Unsupported' };
            }

            const reg = await getRegistration();
            if (!reg) {
                return { status: 'Unsupported' };
            }

            await reg.update().catch(() => { });
            await new Promise(resolve => setTimeout(resolve, 750));

            if (reg.waiting) {
                setUpdateAvailable(true);
                return { status: 'UpdateAvailable' };
            }

            return { status: reg.waiting ? 'UpdateAvailable' : 'UpToDate' };
        },

        async applyUpdate() {
            reloadPending = true;

            const reg = await getRegistration();
            if (reg?.waiting) {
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

    window.updateAvailable = getRegistration().then(reg => !!reg?.waiting);

    window.registerForUpdateAvailableNotification = (caller, methodName) => {
        const wrapper = {
            invokeMethodAsync: (name) => {
                if (name === methodName) {
                    return caller.invokeMethodAsync(methodName);
                }

                return Promise.resolve();
            }
        };

        window.appUpdate.subscribe(wrapper);
    };

    void initServiceWorker().catch(error => {
        console.error('Service worker initialization failed.', error);
    });
})();
