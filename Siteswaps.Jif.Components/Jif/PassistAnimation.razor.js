import AnimationWidget from 'https://passist.org/api/animation-widget-standalone.mjs';

const widgets = new WeakMap();

export function render(target, jifJson, animationSpeed, teaser = false, enableSettings = true) {
    const jif = normalizeForPassist(JSON.parse(jifJson));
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

function normalizeForPassist(jif) {
    // jif-web calls these objects; Passist's renderer calls them props.
    if (!jif.props && jif.objects) {
        jif.props = jif.objects;
    }

    const jugglers = jif.jugglers ?? [];
    for (const [index, juggler] of jugglers.entries()) {
        juggler.name ??= juggler.label ?? String.fromCodePoint(65 + index);

        if (!juggler.position) {
            if (jugglers.length === 1) {
                juggler.position = [0, 0, 0];
            } else {
                const radius = 1.2 + jugglers.length * 0.2;
                const angle = Math.PI * 2 * index / jugglers.length;
                const round = value => Math.round(value * 1000) / 1000;
                juggler.position = [round(radius * Math.cos(angle)), 0, round(radius * Math.sin(angle))];
            }
        }

        juggler.lookAt ??= jugglers.length === 1 ? [0, 0, 1] : [0, 0, 0];
    }

    for (const limb of jif.limbs ?? []) {
        if (!limb.type && limb.kind) {
            limb.type = ({
                right_hand: 'right hand',
                left_hand: 'left hand',
                other: 'other',
            })[limb.kind] ?? limb.kind.replaceAll('_', ' ');
        }
    }

    return jif;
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
