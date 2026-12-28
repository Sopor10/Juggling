import AnimationWidget from 'https://passist.org/api/animation-widget-standalone.mjs';

const widgets = new WeakMap();

export function render(target, jifJson, animationSpeed, teaser = false, enableSettings = true) {
    const jif = JSON.parse(jifJson);
    const props = { jif, animationSpeed, teaser, enableSettings };
    const widget = widgets.get(target);
    if (widget) {
        // Keep the Svelte component mounted while the graph changes. Replacing
        // it for every edit can race its async onMount import and leave the
        // external renderer initializing against a destroyed canvas.
        widget.$set(props);
        return;
    }

    target.replaceChildren();
    widgets.set(target, new AnimationWidget({ target, props }));
}

export function update(target, animationSpeed) {
    widgets.get(target)?.$set({ animationSpeed });
}

export async function destroy(target) {
    const widget = widgets.get(target);
    if (!widget) return;

    // Let Passist's deferred mount-time layout measurements finish while the
    // stage is still connected to the document.
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    if (widgets.get(target) !== widget) return;

    widget.$destroy?.();
    widgets.delete(target);
}
