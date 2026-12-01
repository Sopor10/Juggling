let registrationPromise;
let installPrompt;
let updateBanner;
let installButton;

function isGerman() {
  try {
    return JSON.parse(localStorage.getItem('settings') || '{}').culture === 'de';
  } catch {
    return false;
  }
}

function ensureRegistration() {
  if (!('serviceWorker' in navigator)) return Promise.resolve(null);
  if (!registrationPromise) {
    const scriptUrl = new URL('/sw.js', window.location.origin);
    const scope = '/';
    registrationPromise = navigator.serviceWorker.register(scriptUrl.href, { scope });
    registrationPromise.then(registration => {
      const offerUpdate = () => {
        if (!registration.waiting || !navigator.serviceWorker.controller) return;
        if (updateBanner) return;
        updateBanner = document.createElement('div');
        updateBanner.id = 'pwa-update-banner';
        updateBanner.className = 'pwa-banner';
        updateBanner.setAttribute('role', 'status');
        const message = document.createElement('span');
        message.textContent = isGerman() ? 'Eine neue Version ist verfügbar.' : 'A new version is ready.';
        const button = document.createElement('button');
        button.type = 'button';
        button.textContent = isGerman() ? 'App aktualisieren' : 'Update app';
        button.setAttribute('aria-label', button.textContent);
        button.addEventListener('click', () => registration.waiting?.postMessage({ type: 'SKIP_WAITING' }));
        updateBanner.append(message, button);
        document.body.append(updateBanner);
      };
      offerUpdate();
      registration.addEventListener('updatefound', () => {
        registration.installing?.addEventListener('statechange', offerUpdate);
      });
    }).catch(error => console.error('Service worker registration failed:', error));
    navigator.serviceWorker.addEventListener('controllerchange', () => window.location.reload());
  }
  return registrationPromise;
}

export async function checkForUpdates() {
  if (!('serviceWorker' in navigator)) return { status: 'Unsupported' };
  try {
    const registration = await ensureRegistration();
    if (!registration) return { status: 'Unsupported' };
    await registration.update();
    return {
      status: registration.waiting && navigator.serviceWorker.controller
        ? 'UpdateAvailable'
        : 'UpToDate'
    };
  } catch (error) {
    return { status: 'CheckFailed', message: error instanceof Error ? error.message : String(error) };
  }
}

export async function applyUpdate() {
  const registration = await ensureRegistration();
  if (!registration?.waiting || !navigator.serviceWorker.controller) {
    throw new Error('No waiting application update is available.');
  }
  registration.waiting.postMessage({ type: 'SKIP_WAITING' });
}

function showInstallButton() {
  if (!installPrompt || installButton || document.getElementById('pwa-install-button')) return;
  installButton = document.createElement('button');
  installButton.id = 'pwa-install-button';
  installButton.type = 'button';
  installButton.className = 'pwa-install-button';
  installButton.textContent = isGerman() ? 'App installieren' : 'Install app';
  installButton.setAttribute('aria-label', isGerman() ? 'Siteswap Generator installieren' : 'Install Siteswap Generator');
  installButton.addEventListener('click', async () => {
    if (!installPrompt) return;
    await installPrompt.prompt();
    installPrompt = undefined;
    installButton?.remove();
    installButton = undefined;
  });
  document.body.append(installButton);
}

if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    ensureRegistration().catch(error => console.error('Service worker registration failed:', error));
  });
}

window.addEventListener('beforeinstallprompt', event => {
  event.preventDefault();
  installPrompt = event;
  showInstallButton();
});
window.addEventListener('appinstalled', () => {
  installPrompt = undefined;
  document.getElementById('pwa-install-button')?.remove();
  installButton = undefined;
});

window.pwaCheckForUpdates = checkForUpdates;
window.pwaApplyUpdate = applyUpdate;
