const historyHandlers = new Map();

export function initHistory(historyKey, dotnetHelper, phase) {
  let disposed = false;

  history.replaceState(
    { ...history.state, pzFeeding: { phase } },
    '',
  );

  const onPopState = (event) => {
    if (disposed) return;

    let path = location.pathname.toLowerCase();
    while (path.endsWith('/')) {
      path = path.slice(0, -1);
    }
    if (!path.endsWith('/feeding')) {
      return;
    }

    const state = event.state?.pzFeeding;
    const params = new URLSearchParams(location.search);
    dotnetHelper.invokeMethodAsync(
      'OnBrowserPopState',
      state?.phase ?? 'Setup',
      params.get('state') ?? '',
    ).catch((error) => {
      if (disposed && String(error).includes('There is no tracked object with id')) return;
      throw error;
    });
  };

  window.addEventListener('popstate', onPopState);
  historyHandlers.set(historyKey, {
    handler: onPopState,
    dispose: () => { disposed = true; },
  });
}

export function pushPhaseState(phase, url) {
  history.pushState({ ...history.state, pzFeeding: { phase } }, '');
  if (url) history.replaceState(history.state, '', url);
}

export function replacePhaseState(phase, url) {
  history.replaceState({ ...history.state, pzFeeding: { phase } }, '');
  if (url) history.replaceState(history.state, '', url);
}

export function back() {
  history.back();
}

export function disposeHistory(historyKey) {
  const registration = historyHandlers.get(historyKey);
  if (registration) {
    registration.dispose();
    window.removeEventListener('popstate', registration.handler);
    historyHandlers.delete(historyKey);
  }
}
