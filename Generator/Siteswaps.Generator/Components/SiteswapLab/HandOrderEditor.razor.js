const listeners = new WeakMap();

export function attach(element, reference) {
    let source = null;
    const start = event => {
        if (event.pointerType === "mouse") return;
        const handle = event.target.closest(".hand-drag");
        if (!handle) return;
        source = Number(handle.closest("[data-hand]").dataset.hand);
        handle.setPointerCapture(event.pointerId);
        event.preventDefault();
    };
    const end = event => {
        if (source === null) return;
        const target = document.elementFromPoint(event.clientX, event.clientY)?.closest("[data-hand]");
        if (target && element.contains(target)) {
            void reference.invokeMethodAsync("MoveFromTouch", source, Number(target.dataset.hand));
        }
        source = null;
    };
    const cancel = () => { source = null; };
    element.addEventListener("pointerdown", start);
    element.addEventListener("pointerup", end);
    element.addEventListener("pointercancel", cancel);
    listeners.set(element, { start, end, cancel });
}

export function detach(element) {
    const handlers = listeners.get(element);
    if (!handlers) return;
    element.removeEventListener("pointerdown", handlers.start);
    element.removeEventListener("pointerup", handlers.end);
    element.removeEventListener("pointercancel", handlers.cancel);
    listeners.delete(element);
}
