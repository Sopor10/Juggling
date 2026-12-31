// Keep drag previews in the browser. Blazor receives the final change on release.
const cleanups = new WeakMap();
const THUMB_RADIUS = 20;

function pointerValue(container, clientX, lowerBound, upperBound) {
  const rect = container.getBoundingClientRect();
  const width = rect.width - 2 * THUMB_RADIUS;
  const fraction = width <= 0 ? 0 : (clientX - rect.left - THUMB_RADIUS) / width;
  return Math.round(lowerBound + Math.min(1, Math.max(0, fraction)) * (upperBound - lowerBound));
}

export function initTrackTap(container, a, b, lowerBound, upperBound) {
  if (!(container instanceof HTMLElement) || !(a instanceof HTMLInputElement) ||
      !(b instanceof HTMLInputElement) || !container.isConnected) return;

  dispose(container);
  const echo = container.parentElement.querySelector('.wizard-dualrange-echo');
  const fill = container.querySelector('.wizard-dualrange-fill');

  const preview = () => {
    const av = Number(a.value);
    const bv = Number(b.value);
    const low = Math.min(av, bv);
    const high = Math.max(av, bv);
    if (echo) {
      echo.firstElementChild.textContent = String(low);
      echo.lastElementChild.textContent = String(high);
    }
    const slots = upperBound - lowerBound + 1;
    if (fill && slots > 0) {
      const percent = value => Number(value.toFixed(2));
      fill.style.left = `${percent(100 * (low - lowerBound) / slots)}%`;
      fill.style.width = `${percent(100 * (high - low + 1) / slots)}%`;
    }
    for (const [input, isLow] of [[a, av <= bv], [b, bv < av]]) {
      input.classList.toggle('is-low', isLow);
      input.classList.toggle('is-high', !isLow);
    }
  };

  const onPointerDown = ev => {
    if (ev.target === a || ev.target === b || ev.button !== 0) return;
    const value = pointerValue(container, ev.clientX, lowerBound, upperBound);
    const target = Math.abs(value - Number(a.value)) <= Math.abs(value - Number(b.value)) ? a : b;
    if (Number(target.value) === value) return;
    target.value = String(value);
    preview();
    target.dispatchEvent(new Event('change', { bubbles: true }));
  };

  container.addEventListener('pointerdown', onPointerDown);
  container.addEventListener('input', preview);
  cleanups.set(container, () => {
    container.removeEventListener('pointerdown', onPointerDown);
    container.removeEventListener('input', preview);
  });
}

export function dispose(container) {
  cleanups.get(container)?.();
  cleanups.delete(container);
}
