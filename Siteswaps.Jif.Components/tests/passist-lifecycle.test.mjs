import test from 'node:test';
import assert from 'node:assert/strict';
import { render, update, destroy } from '../Jif/PassistAnimation.razor.js';
import { startMove, stop } from '../Jif/JugglerLayoutEditor.razor.js';

const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

test('edits replace the frame once and disposal cancels pending edits', async () => {
    const frames = [];
    globalThis.document = {
        createElement() {
            const frame = {
                contentWindow: { passistFrame: { destroy() { frame.released = true; } } },
                addEventListener(type, handler) { frame.load = handler; },
                remove() { frame.removed = true; }
            };
            frames.push(frame);
            return frame;
        }
    };
    const target = { replaceChildren() {}, appendChild() {} };
    render(target, '{"version":0}', 1);
    assert.equal(frames.length, 1);
    render(target, '{"version":1}', 1);
    render(target, '{"version":2}', 1);
    update(target, 2);
    await wait(300);
    assert.equal(frames.length, 2);
    assert.equal(frames[0].released, true);
    assert.equal(frames[0].removed, true);
    let props;
    frames[1].contentWindow.passistFrame.mount = async value => { props = value; };
    await frames[1].load();
    assert.equal(props.jif.version, 2);
    assert.equal(props.animationSpeed, 2);
    render(target, '{"version":3}', 1);
    destroy(target);
    await wait(300);
    assert.equal(frames.length, 2);
    assert.equal(frames[1].released, true);
    delete globalThis.document;
});

test('drag coalesces moves and commits the last position after interop completes', async () => {
    const handlers = new Map();
    const frames = new Map();
    let nextFrame = 0;
    globalThis.document = {
        addEventListener(name, fn) { handlers.set(name, fn); },
        removeEventListener(name) { handlers.delete(name); }
    };
    globalThis.requestAnimationFrame = fn => { frames.set(++nextFrame, fn); return nextFrame; };
    globalThis.cancelAnimationFrame = id => frames.delete(id);
    const svg = {
        createSVGPoint() {
            return { matrixTransform() { return { x: this.x, y: this.y }; } };
        },
        getScreenCTM() { return { inverse() {} }; }
    };
    let release;
    const calls = [];
    const dotnet = {
        invokeMethodAsync(name, ...args) {
            calls.push([name, ...args]);
            if (calls.length === 1) return new Promise(resolve => { release = resolve; });
            return Promise.resolve();
        }
    };
    startMove(svg, dotnet, 0, 7);
    const move = x => handlers.get('pointermove')({ pointerId: 7, clientX: x, clientY: 120, preventDefault() {} });
    move(180);
    const [id, send] = frames.entries().next().value;
    frames.delete(id);
    send();
    move(200);
    move(325);
    const finished = handlers.get('pointerup')({ pointerId: 7 });
    assert.equal(calls.length, 1);
    release();
    await finished;
    assert.deepEqual(calls.map(call => call[0]), ['MovePerson', 'MovePerson', 'FinishDrag']);
    assert.equal(calls[1][2], 1);
    assert.equal(handlers.size, 0);
    stop();
    delete globalThis.document;
    delete globalThis.requestAnimationFrame;
    delete globalThis.cancelAnimationFrame;
});
