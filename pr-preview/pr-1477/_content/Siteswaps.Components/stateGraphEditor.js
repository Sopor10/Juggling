import { DataSet, Network } from "./vendor/vis-network/vis-network.min.js";

const graphs = new WeakMap();

function nodeStyle(node, tokens) {
    return {
        id: node.id,
        label: node.label,
        shape: "circle",
        mass: 1,
        borderWidth: node.current ? 4 : 2,
        color: {
            background: node.visited ? tokens.actionPrimary : tokens.borderSubtle,
            border: node.visited ? tokens.brandStrong : tokens.brandAccent,
            highlight: { background: tokens.white, border: tokens.actionPrimary },
            hover: { background: tokens.white, border: tokens.brandStrong }
        },
        font: { color: tokens.textStrong, face: tokens.fontBody, size: 14 }
    };
}

function edgeStyle(edge, tokens) {
    return {
        id: edge.id,
        from: edge.from,
        to: edge.to,
        label: edge.label,
        arrows: { to: { enabled: true } },
        color: {
            color: edge.chosen ? tokens.actionPrimary : tokens.brandStrong,
            highlight: tokens.actionPrimary,
            hover: tokens.actionPrimary
        },
        font: { color: tokens.textStrong, face: tokens.fontBody, size: 12, strokeWidth: 3, strokeColor: tokens.white },
        width: edge.chosen ? 3 : 2
    };
}

function finishAppearance(graph) {
    if (graph.frame) cancelAnimationFrame(graph.frame);
    graph.frame = 0;
    for (const id of graph.appearingNodes)
        if (graph.nodes.get(id)) graph.nodes.update({ id, opacity: 1 });
    for (const id of graph.appearingEdges)
        if (graph.edges.get(id)) {
            const edge = graph.edges.get(id);
            graph.edges.update({ id, color: { ...edge.color, opacity: 1 } });
        }
    graph.appearingNodes = [];
    graph.appearingEdges = [];
}

function animateAppearance(graph) {
    const start = performance.now();
    const tick = now => {
        const progress = Math.min(1, (now - start) / 350);
        for (const id of graph.appearingNodes)
            graph.nodes.update({ id, opacity: progress });
        for (const id of graph.appearingEdges) {
            const edge = graph.edges.get(id);
            graph.edges.update({ id, color: { ...edge.color, opacity: progress } });
        }
        if (progress < 1) graph.frame = requestAnimationFrame(tick);
        else finishAppearance(graph);
    };
    graph.frame = requestAnimationFrame(tick);
}

function focusCurrent(graph, id, animate) {
    graph.network.focus(id, {
        locked: true,
        scale: graph.network.getScale(),
        animation: animate && !matchMedia("(prefers-reduced-motion: reduce)").matches
            ? { duration: 450, easingFunction: "easeInOutQuad" } : false
    });
}

function installTouchPan(element, graph) {
    let gesture = null;
    const measure = touches => {
        const a = touches[0], b = touches[1];
        return b ? {
            x: (a.clientX + b.clientX) / 2,
            y: (a.clientY + b.clientY) / 2,
            distance: Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY)
        } : { x: a.clientX, y: a.clientY, distance: 0 };
    };
    const start = event => {
        const bounds = element.getBoundingClientRect();
        const touch = event.touches[0];
        if (!gesture && graph.network.getNodeAt({ x: touch.clientX - bounds.left, y: touch.clientY - bounds.top }) != null)
            return;
        event.preventDefault();
        event.stopImmediatePropagation();
        graph.interruptFocus();
        gesture = { ...measure(event.touches), position: graph.network.getViewPosition(), scale: graph.network.getScale() };
    };
    const move = event => {
        if (!gesture) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        const point = measure(event.touches);
        const scale = gesture.distance && point.distance
            ? Math.max(.1, Math.min(4, gesture.scale * point.distance / gesture.distance))
            : gesture.scale;
        graph.network.moveTo({
            position: {
                x: gesture.position.x - (point.x - gesture.x) / scale,
                y: gesture.position.y - (point.y - gesture.y) / scale
            },
            scale, animation: false
        });
    };
    const end = event => {
        if (!gesture) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (event.touches.length)
            gesture = { ...measure(event.touches), position: graph.network.getViewPosition(), scale: graph.network.getScale() };
        else gesture = null;
    };
    const handlers = { touchstart: start, touchmove: move, touchend: end, touchcancel: end };
    for (const [name, handler] of Object.entries(handlers))
        element.addEventListener(name, handler, { capture: true, passive: false });
    return () => {
        for (const [name, handler] of Object.entries(handlers))
            element.removeEventListener(name, handler, true);
    };
}

export function create(element, dataJson, tokensJson, callback) {
    const data = JSON.parse(dataJson);
    const tokens = JSON.parse(tokensJson);
    const nodes = new DataSet(data.nodes.map(node => nodeStyle(node, tokens)));
    const edges = new DataSet(data.edges.map(edge => edgeStyle(edge, tokens)));
    const network = new Network(element, { nodes, edges }, {
        nodes: { shape: "circle", borderWidth: 2 },
        edges: { width: 2, selectionWidth: 3 },
        interaction: { dragNodes: true, dragView: true, zoomView: true }
    });
    const graph = { network, nodes, edges, tokens, callback, outgoing: new Map(), current: data.current, frame: 0, appearingNodes: [], appearingEdges: [] };
    graph.interruptFocus = () => {
        network.releaseNode();
        network.moveTo({ position: network.getViewPosition(), scale: network.getScale(), animation: false });
    };
    element.addEventListener("pointerdown", graph.interruptFocus, true);
    graph.removeTouchPan = installTouchPan(element, graph);
    graphs.set(element, graph);
    element.dataset.ready = "true";
    network.on("click", event => {
        const target = event.nodes[0];
        if (graph.outgoing.has(target)) {
            network.unselectAll();
            callback.invokeMethodAsync("SelectGraphThrow", graph.outgoing.get(target));
        }
    });
    network.on("dragStart", () => {
        network.releaseNode();
    });
    graph.outgoing = new Map(data.outgoing.map(edge => [edge.to, edge.value]));
    focusCurrent(graph, data.current, false);
}

export function update(element, dataJson) {
    const data = JSON.parse(dataJson);
    const graph = graphs.get(element);
    if (!graph) return;
    finishAppearance(graph);
    const { network, nodes, edges, tokens } = graph;
    const animate = !matchMedia("(prefers-reduced-motion: reduce)").matches;
    const previousCurrent = graph.current;
    const origin = previousCurrent && nodes.get(previousCurrent)
        ? network.getPosition(previousCurrent) : network.getPosition(data.current);
    const wantedNodes = new Set(data.nodes.map(node => node.id));
    const wantedEdges = new Set(data.edges.map(edge => edge.id));
    edges.remove(edges.getIds().filter(id => !wantedEdges.has(id)));
    nodes.remove(nodes.getIds().filter(id => !wantedNodes.has(id)));
    let index = 0;
    for (const node of data.nodes) {
        const style = nodeStyle(node, tokens);
        if (!nodes.get(node.id)) {
            const angle = index++ * Math.PI * 2 / Math.max(data.nodes.length, 3);
            // Seed new nodes beside the previous state. Physics moves them into place.
            style.x = origin.x + Math.cos(angle) * 55;
            style.y = origin.y + Math.sin(angle) * 55;
            if (animate) {
                graph.appearingNodes.push(node.id);
                style.opacity = 0;
            }
        }
        nodes.update(style);
    }
    edges.update(data.edges.map(edge => {
        const style = edgeStyle(edge, tokens);
        if (animate && !edges.get(edge.id)) {
            graph.appearingEdges.push(edge.id);
            style.color.opacity = 0;
        }
        return style;
    }));
    if (graph.appearingNodes.length || graph.appearingEdges.length)
        animateAppearance(graph);
    graph.outgoing = new Map(data.outgoing.map(edge => [edge.to, edge.value]));
    graph.current = data.current;
    if (previousCurrent !== data.current)
        focusCurrent(graph, data.current, true);
}

export function destroy(element) {
    const graph = graphs.get(element);
    if (!graph) return;
    element.removeEventListener("pointerdown", graph.interruptFocus, true);
    graph.removeTouchPan();
    finishAppearance(graph);
    graph.network.destroy();
    delete element.dataset.ready;
    graphs.delete(element);
}

export function getViewport(element) {
    const graph = graphs.get(element);
    if (!graph) return null;
    return { position: graph.network.getViewPosition(), scale: graph.network.getScale() };
}

export function getNodePosition(element, id) {
    const graph = graphs.get(element);
    if (!graph) return null;
    return graph.network.canvasToDOM(graph.network.getPosition(id));
}
