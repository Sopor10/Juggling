if ('serviceWorker' in navigator) {
  window.addEventListener('load', async () => {
    try {
      const registration = await navigator.serviceWorker.register('../sw.js', { scope: '../' });
      const offerUpdate = () => {
        if (!registration.waiting || !navigator.serviceWorker.controller) return;
        let banner = document.getElementById('pwa-update-banner');
        if (!banner) {
          banner = document.createElement('div');
          banner.id = 'pwa-update-banner';
          banner.className = 'pwa-banner';
          banner.setAttribute('role', 'status');
          banner.innerHTML = '<span>A new version is ready.</span><button type="button">Update app</button>';
          banner.querySelector('button').addEventListener('click', () => {
            registration.waiting?.postMessage({ type: 'SKIP_WAITING' });
          });
          document.body.append(banner);
        }
      };
      offerUpdate();
      registration.addEventListener('updatefound', () => {
        registration.installing?.addEventListener('statechange', offerUpdate);
      });
      navigator.serviceWorker.addEventListener('controllerchange', () => window.location.reload());

      let installPrompt;
      window.addEventListener('beforeinstallprompt', event => {
        event.preventDefault();
        installPrompt = event;
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'pwa-install-button';
        button.textContent = 'Install app';
        button.setAttribute('aria-label', 'Install Siteswap Generator');
        button.addEventListener('click', async () => {
          if (!installPrompt) return;
          await installPrompt.prompt();
          installPrompt = undefined;
          button.remove();
        }, { once: true });
        document.body.append(button);
      });
    } catch (error) {
      console.error('Service worker registration failed:', error);
    }
  });
}
