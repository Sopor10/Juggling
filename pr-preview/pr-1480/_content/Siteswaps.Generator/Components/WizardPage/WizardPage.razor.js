export function scrollIntoView(selector) {
  document.querySelector(selector)?.scrollIntoView({
    behavior: 'smooth',
    block: 'start',
  });
}

const historyHandlers = new Map();
const focusTrapHandlers = new WeakMap();
const touchSwipeHandlers = new WeakMap();
let lastSwipeElement = null;
let previousActiveElement = null;

const SWIPE_DIRECTION_THRESHOLD = 10;
const SWIPE_THRESHOLD = 50;
const SWIPE_DIRECTION_FACTOR = 1.2;
const SWIPE_ANGLE_FACTOR = 1.5;

// Custom drag surfaces must carry data-wizard-no-swipe. Native controls,
// touch-action:none surfaces and horizontal scrollers are protected here too.
function isSwipeBlockedTarget(target, host) {
  if (!(target instanceof Element)) return true;
  for (let element = target; element; element = element.parentElement) {
    if (element.matches(
      '[data-wizard-no-swipe], input, textarea, select, [contenteditable]:not([contenteditable="false"]), [draggable="true"], [role="slider"], [role="scrollbar"]'
    )) return true;
    const style = getComputedStyle(element);
    if (style.touchAction.split(/\s+/).includes('none') ||
        (/(auto|scroll)/.test(style.overflowX) && element.scrollWidth > element.clientWidth)) {
      return true;
    }
    if (element === host) break;
  }
  return false;
}

export function initTouchSwipe(element, dotnetHelper) {
  if (!element) {
    return;
  }

  if (lastSwipeElement && lastSwipeElement !== element) {
    disposeTouchSwipe(lastSwipeElement);
  }

  if (touchSwipeHandlers.has(element)) {
    lastSwipeElement = element;
    return;
  }

  let startX = 0;
  let startY = 0;
  let horizontalSwipe = false;
  let tracking = false;

  const reset = () => {
    startX = 0;
    startY = 0;
    horizontalSwipe = false;
    tracking = false;
    element.classList.remove('wizard-swipe-active');
  };

  const onTouchStart = (event) => {
    if (event.touches.length !== 1 || isSwipeBlockedTarget(event.target, element)) {
      reset();
      return;
    }

    startX = event.touches[0].clientX;
    startY = event.touches[0].clientY;
    horizontalSwipe = false;
    tracking = true;
  };

  const onTouchMove = (event) => {
    if (event.touches.length !== 1) {
      reset();
      return;
    }
    if (!tracking) {
      return;
    }

    const dx = event.touches[0].clientX - startX;
    const dy = event.touches[0].clientY - startY;
    if (
      !horizontalSwipe &&
      Math.abs(dx) > SWIPE_DIRECTION_THRESHOLD &&
      Math.abs(dx) > Math.abs(dy) * SWIPE_DIRECTION_FACTOR
    ) {
      horizontalSwipe = true;
      element.classList.add('wizard-swipe-active');
    }

    if (horizontalSwipe) {
      event.preventDefault();
    }
  };

  const onTouchEnd = (event) => {
    if (!tracking || !horizontalSwipe || event.changedTouches.length !== 1) {
      reset();
      return;
    }

    const touch = event.changedTouches[0];
    const dx = touch.clientX - startX;
    const dy = touch.clientY - startY;
    const isSwipe =
      Math.abs(dx) >= SWIPE_THRESHOLD &&
      Math.abs(dx) > Math.abs(dy) * SWIPE_ANGLE_FACTOR;

    reset();
    if (isSwipe) {
      dotnetHelper.invokeMethodAsync('OnTouchSwipe', dx < 0);
    }
  };

  const onTouchCancel = () => reset();

  element.addEventListener('touchstart', onTouchStart, { passive: true });
  element.addEventListener('touchmove', onTouchMove, { passive: false, capture: true });
  element.addEventListener('touchend', onTouchEnd, { passive: true });
  element.addEventListener('touchcancel', onTouchCancel, { passive: true });

  lastSwipeElement = element;
  touchSwipeHandlers.set(element, () => {
    element.removeEventListener('touchstart', onTouchStart);
    element.removeEventListener('touchmove', onTouchMove, true);
    element.removeEventListener('touchend', onTouchEnd);
    element.removeEventListener('touchcancel', onTouchCancel);
    reset();
  });
}

export function disposeTouchSwipe(element) {
  const cleanup = touchSwipeHandlers.get(element);
  if (cleanup) {
    cleanup();
    touchSwipeHandlers.delete(element);
  }
  if (lastSwipeElement === element) {
    lastSwipeElement = null;
  }
}

const focusableSelector = [
  'a[href]',
  'button:not([disabled])',
  'input:not([disabled])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  '[tabindex]:not([tabindex="-1"])',
].join(',');

function isFocusableCandidate(candidate) {
  return (
    candidate instanceof HTMLElement &&
    candidate.getClientRects().length > 0 &&
    !candidate.closest('[aria-hidden="true"]')
  );
}

function getFocusableWithin(element) {
  return [...element.querySelectorAll(focusableSelector)].filter(isFocusableCandidate);
}

function setWizardBackgroundInert(inert) {
  const selectors = [
    '.wizard-steps',
    '.wizard-nav',
    '.wizard-dots',
    '.wizard-swipe-hint',
  ];

  for (const selector of selectors) {
    document.querySelectorAll(selector).forEach((el) => {
      if (el instanceof HTMLElement) {
        if (inert) {
          el.setAttribute('inert', '');
        } else {
          el.removeAttribute('inert');
        }
      }
    });
  }
}

export function activateFocusTrap(element) {
  if (!element || focusTrapHandlers.has(element)) {
    return;
  }

  const onKeyDown = (event) => {
    if (event.key === 'Escape') {
      const backdrop = element.previousElementSibling;
      if (backdrop instanceof HTMLElement && backdrop.classList.contains('wizard-sheet-backdrop')) {
        backdrop.click();
      }
      return;
    }

    if (event.key !== 'Tab') {
      return;
    }

    const focusable = getFocusableWithin(element);

    if (focusable.length === 0) {
      event.preventDefault();
      element.focus();
      return;
    }

    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;

    if (!(active instanceof Node) || !element.contains(active)) {
      event.preventDefault();
      first.focus();
      return;
    }

    const activeIndex = focusable.indexOf(active);

    if (event.shiftKey) {
      event.preventDefault();
      if (activeIndex <= 0) {
        last.focus();
      } else {
        focusable[activeIndex - 1].focus();
      }
      return;
    }

    event.preventDefault();
    if (activeIndex === -1 || activeIndex >= focusable.length - 1) {
      first.focus();
    } else {
      focusable[activeIndex + 1].focus();
    }
  };

  document.addEventListener('keydown', onKeyDown, true);
  element.addEventListener('keydown', onKeyDown, true);
  setWizardBackgroundInert(true);
  focusTrapHandlers.set(element, () => {
    document.removeEventListener('keydown', onKeyDown, true);
    element.removeEventListener('keydown', onKeyDown, true);
    setWizardBackgroundInert(false);
  });
}

export function deactivateFocusTrap(element) {
  const cleanup = focusTrapHandlers.get(element);
  if (cleanup) {
    cleanup();
    focusTrapHandlers.delete(element);
  }
}

export function captureActiveElement() {
  previousActiveElement = document.activeElement;
}

export function restoreActiveElement() {
  if (previousActiveElement instanceof HTMLElement) {
    previousActiveElement.focus();
  }
  previousActiveElement = null;
}

export function focusElement(id) {
  requestAnimationFrame(() => {
    const element = document.getElementById(id);
    if (element instanceof HTMLElement) {
      element.focus();
    }
  });
}

export function initHistory(historyKey, dotnetHelper, step, isResults = false, url = undefined) {
  let disposed = false;

  history.replaceState(
    { ...history.state, pzWizard: { step, isResults } },
    '',
    url,
  );

  const onPopState = (event) => {
    if (disposed) return;

    let path = location.pathname.toLowerCase();
    while (path.endsWith('/')) {
      path = path.slice(0, -1);
    }
    const isWizardPath =
      path === '' ||
      path === '/' ||
      path === '/wizard' ||
      path.endsWith('/wizard');
    if (!isWizardPath) {
      return;
    }

    const state = event.state?.pzWizard;
    dotnetHelper.invokeMethodAsync(
      'OnBrowserPopState',
      state?.step ?? 0,
      state?.isResults ?? false,
      location.href,
    ).catch((error) => {
      // Navigation can dispose the component after the browser event was
      // queued but before Blazor dispatches the .NET callback.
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

export function pushEditorState(step, url = undefined) {
  history.pushState(
    { ...history.state, pzWizard: { step, isResults: false } },
    '',
    url,
  );
}

export function pushResultsState(step, url = undefined) {
  history.pushState(
    { ...history.state, pzWizard: { step, isResults: true } },
    '',
    url,
  );
}

export function replaceEditorState(step, url = undefined) {
  history.replaceState(
    { ...history.state, pzWizard: { step, isResults: false } },
    '',
    url,
  );
}

export function replaceResultsState(step, url = undefined) {
  history.replaceState(
    { ...history.state, pzWizard: { step, isResults: true } },
    '',
    url,
  );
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
