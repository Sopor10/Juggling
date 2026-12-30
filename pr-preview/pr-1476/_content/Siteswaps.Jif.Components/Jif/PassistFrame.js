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


// Each frame owns one renderer. Passist rebuilds its scene on $set without
// disposing the old scene's GPU resources, so replace the frame for edits.
const widgetModule = import('https://passist.org/api/animation-widget-standalone.mjs');
let widget;
let destroyed = false;

window.passistFrame = {
    async mount(props) {
        const { default: AnimationWidget } = await widgetModule;
        if (destroyed) return;
        widget = new AnimationWidget({
            target: document.getElementById('stage'),
            props: { ...props, jif: normalizeForPassist(props.jif) }
        });
    },
    destroy() {
        destroyed = true;
        const canvases = [...document.querySelectorAll('canvas')];
        try {
            widget?.$destroy();
        } finally {
            for (const canvas of canvases) {
                const gl = canvas.getContext('webgl2') || canvas.getContext('webgl');
                gl?.getExtension('WEBGL_lose_context')?.loseContext();
            }
            widget = undefined;
        }
    }
};
