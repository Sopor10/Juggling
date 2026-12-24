const listeners = new WeakMap();

export function attach(editor) {
    const overview = editor.closest(".lab-passing-overview");
    if (!overview) return;

    const onClick = event => {
        if (!event.target.closest("button") || matchMedia("(prefers-reduced-motion: reduce)").matches) return;

        const previous = overview.querySelector(".feeding-beat.is-landing")?.getBoundingClientRect();
        if (!previous) return;

        requestAnimationFrame(() => requestAnimationFrame(() => {
            const next = overview.querySelector(".feeding-beat.is-landing")?.getBoundingClientRect();
            if (!next || (previous.x === next.x && previous.y === next.y)) return;

            const indicator = document.createElement("span");
            indicator.setAttribute("aria-hidden", "true");
            Object.assign(indicator.style, {
                position: "fixed",
                pointerEvents: "none",
                zIndex: "1000",
                left: next.x + "px",
                top: next.y + "px",
                width: next.width + "px",
                height: next.height + "px",
                border: "2px solid #d88a00",
                borderRadius: "10px",
                background: "#ffd78a33"
            });
            document.body.appendChild(indicator);
            const animation = indicator.animate([
                { transform: `translate(${previous.x - next.x}px, ${previous.y - next.y}px)`, opacity: .9 },
                { transform: "translate(0, 0)", opacity: 0 }
            ], { duration: 240, easing: "ease-out" });
            void animation.finished.then(() => indicator.remove(), () => indicator.remove());
        }));
    };
    editor.addEventListener("click", onClick, true);
    listeners.set(editor, onClick);
}

export function detach(editor) {
    const listener = listeners.get(editor);
    if (listener) editor.removeEventListener("click", listener, true);
    listeners.delete(editor);
}
