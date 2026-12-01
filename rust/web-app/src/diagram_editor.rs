use crate::i18n::{text, use_locale};
use leptos::prelude::*;
use siteswaps_domain::{DiagramSet, DiagramThrow, Siteswap, SiteswapDiagramBuilder};

#[derive(Clone, PartialEq)]
struct DiagramModel {
    notation: String,
    input_period: usize,
    diagram: DiagramSet,
}

#[component]
pub fn DiagramEditorPage() -> impl IntoView {
    let locale = use_locale();
    let (notation, set_notation) = signal("531".to_owned());
    let (edit_message, set_edit_message) = signal(String::new());
    let model = Memo::new(move |_| create_model(&notation.get()));

    let change_throw = move |beat: usize, delta: i32| {
        let current = notation.get_untracked();
        match Siteswap::try_parse(&current) {
            Ok(siteswap) => {
                let mut heights = siteswap.items().as_slice().to_vec();
                let next_height = heights[beat] + delta * siteswap.len() as i32;
                if next_height < 0 {
                    set_edit_message.set(
                        if locale.is_german() {
                            "Wurfhöhen dürfen nicht negativ sein."
                        } else {
                            "Throw heights cannot be negative."
                        }
                        .into(),
                    );
                    return;
                }
                heights[beat] = next_height;
                match Siteswap::try_new(heights) {
                    Ok(next) => {
                        set_notation.set(next.notation());
                        set_edit_message.set(if locale.is_german() { format!("Beat {} aktualisiert.", beat + 1) } else { format!("Updated beat {}.", beat + 1) });
                    }
                    Err(_) => set_edit_message.set(if locale.is_german() {
                        format!("Durch diese Änderung wäre das Muster ungültig; Beat {} blieb unverändert.", beat + 1)
                    } else {
                        format!("That edit makes the pattern invalid; beat {} was left unchanged.", beat + 1)
                    }),
                }
            }
            Err(_) => set_edit_message.set(
                if locale.is_german() {
                    "Gib einen gültigen Siteswap ein, bevor du die Würfe bearbeitest."
                } else {
                    "Enter a valid siteswap before editing its throws."
                }
                .into(),
            ),
        }
    };

    view! {
        <section class="diagram-editor-page" aria-labelledby="diagram-editor-title">
            <p class="eyebrow">{text(locale, "Causal diagram", "Kausaldiagramm")}</p>
            <h1 id="diagram-editor-title">{text(locale, "Causal diagram editor", "Kausaldiagramm-Editor")}</h1>
            <p class="diagram-editor-intro">{text(locale, "Inspect the causal throw and landing edges. Edit a valid asynchronous pattern with the controls or enter siteswap notation directly.", "Untersuche die kausalen Wurf- und Landungskanten. Bearbeite ein gültiges asynchrones Muster mit den Steuerelementen oder gib die Siteswap-Notation direkt ein.")}</p>
            <div class="diagram-editor-controls">
                <label for="diagram-siteswap">{text(locale, "Siteswap pattern", "Siteswap-Muster")}</label>
                <input id="diagram-siteswap" aria-label=move || if locale.is_german() { "Siteswap-Muster" } else { "Siteswap pattern" } maxlength="64" value=move || notation.get() on:input=move |event| {
                    set_notation.set(event_target_value(&event).to_ascii_lowercase());
                    set_edit_message.set(String::new());
                } />
                <div class="diagram-presets" role="group" aria-label=move || if locale.is_german() { "Diagrammmuster laden" } else { "Load diagram pattern" }>
                    <button type="button" on:click=move |_| { set_notation.set("531".into()); set_edit_message.set(if locale.is_german() { "531 geladen." } else { "Loaded 531." }.into()); }>{text(locale, "Load 531", "531 laden")}</button>
                    <button type="button" on:click=move |_| { set_notation.set("441".into()); set_edit_message.set(if locale.is_german() { "441 geladen." } else { "Loaded 441." }.into()); }>{text(locale, "Load 441", "441 laden")}</button>
                </div>
            </div>
            {move || match model.get() {
                Ok(model) => {
                    let beat_controls = model.diagram.throws.iter().take(model.input_period).enumerate().map(|(index, throw)| {
                        let height = model.diagram.height_of(throw).unwrap_or(0);
                        let decrease = move |_| change_throw(index, -1);
                        let increase = move |_| change_throw(index, 1);
                        view! {
                            <li class="diagram-beat-card">
                                <span class="diagram-beat-label">{if locale.is_german() { format!("Beat {} · {} Hand", index + 1, throw.hand.name) } else { format!("Beat {} · {} hand", index + 1, throw.hand.name) }}</span>
                                <strong>{format!("{}", siteswaps_domain::transform_height(height).unwrap_or('?'))}</strong>
                                <div class="diagram-beat-actions">
                                    <button type="button" aria-label=move || if locale.is_german() { format!("Wurf an Beat {} verringern", index + 1) } else { format!("Decrease throw at beat {}", index + 1) } on:click=decrease>"−"</button>
                                    <button type="button" aria-label=move || if locale.is_german() { format!("Wurf an Beat {} erhöhen", index + 1) } else { format!("Increase throw at beat {}", index + 1) } on:click=increase>"+"</button>
                                </div>
                            </li>
                        }
                    }).collect_view();
                    let edge_views = model.diagram.causal_arrows.iter().enumerate().map(|(index, edge)| {
                        let from_x = diagram_x(edge.from.time, model.diagram.step_count);
                        let to_x = diagram_x(edge.to.time, model.diagram.step_count);
                        let from_y = hand_y(&edge.from);
                        let to_y = hand_y(&edge.to);
                        let curve = if from_y == to_y { 26.0 } else { 0.0 };
                        let path = format!("M {from_x:.1} {from_y:.1} Q {:.1} {:.1} {to_x:.1} {to_y:.1}", (from_x + to_x) / 2.0, (from_y + to_y) / 2.0 - curve);
                        view! { <path class="diagram-causal-edge" data-edge-index=index d=path marker-end="url(#diagram-arrowhead)" /> }
                    }).collect_view();
                    let node_views = model.diagram.throws.iter().map(|throw| {
                        let x = diagram_x(throw.time, model.diagram.step_count);
                        let y = hand_y(throw);
                        let height = model.diagram.height_of(throw).unwrap_or(0);
                        let label = siteswaps_domain::transform_height(height).unwrap_or('?').to_string();
                        view! {
                            <g class="diagram-throw-node" data-time=throw.time>
                                <circle cx=format!("{x:.1}") cy=format!("{y:.1}") r="19" />
                                <text x=format!("{x:.1}") y=format!("{:.1}", y + 5.0) text-anchor="middle">{label}</text>
                            </g>
                        }
                    }).collect_view();
                    view! {
                        <div class="diagram-editor-content">
                            <p class="diagram-validation" role="status">{if locale.is_german() { format!("Gültiger Siteswap · {} Würfe · {} kausale Verbindungen", model.notation, model.diagram.causal_arrows.len()) } else { format!("Valid siteswap · {} throws · {} causal connections", model.notation, model.diagram.causal_arrows.len()) }}</p>
                            <p class="diagram-edit-hint">{text(locale, "Each height step changes a throw by one full pattern period, preserving its landing beat. Direct notation edits are validated before the diagram is updated.", "Jeder Höhenschritt ändert einen Wurf um eine volle Musterperiode und behält so den Landungsbeat bei. Direkte Notationsänderungen werden vor der Diagrammaktualisierung geprüft.")}</p>
                            <div class="diagram-svg-scroll" role="region" aria-label=move || if locale.is_german() { "Kausaldiagramm, horizontal scrollen, um alle Beats zu sehen" } else { "Causal diagram, scroll horizontally to inspect all beats" } tabindex="0">
                                <svg class="causal-diagram-svg" viewBox="0 0 780 240" role="img" aria-label=move || if locale.is_german() { format!("Kausaldiagramm für {}", model.notation) } else { format!("Causal diagram for {}", model.notation) }>
                                    <defs><marker id="diagram-arrowhead" markerWidth="10" markerHeight="10" refX="8" refY="3" orient="auto"><path d="M0 0 L0 6 L9 3 z" /></marker></defs>
                                    <text class="diagram-lane-label" x="12" y="99">"R"</text>
                                    <text class="diagram-lane-label" x="12" y="174">"L"</text>
                                    <line class="diagram-hand-lane" x1="42" x2="765" y1="94" y2="94" />
                                    <line class="diagram-hand-lane" x1="42" x2="765" y1="169" y2="169" />
                                    {edge_views}
                                    {node_views}
                                </svg>
                            </div>
                            <ol class="diagram-beat-list">{beat_controls}</ol>
                            <p class="diagram-edit-message" role="status">{move || edit_message.get()}</p>
                        </div>
                    }.into_any()
                }
                Err(error) => view! {
                    <p class="diagram-validation diagram-validation-error" role="status">{if locale.is_german() { format!("Ungültiger Siteswap: {error}") } else { format!("Invalid siteswap: {error}") }}</p>
                }.into_any(),
            }}
            <a class="primary-link" href="/">{text(locale, "Back to generator", "Zurück zum Generator")}</a>
        </section>
    }
}

fn create_model(notation: &str) -> Result<DiagramModel, String> {
    let siteswap = Siteswap::try_parse(notation).map_err(|error| error.to_string())?;
    if siteswap.len() > 16 {
        return Err("The diagram editor currently supports patterns up to 16 beats.".into());
    }
    let diagram = SiteswapDiagramBuilder::build_for_jugglers(&siteswap, 1);
    if diagram.throws.len() > 128 {
        return Err("The expanded diagram is too large to display.".into());
    }
    Ok(DiagramModel {
        notation: siteswap.notation(),
        input_period: siteswap.len(),
        diagram,
    })
}

fn diagram_x(time: f64, step_count: usize) -> f64 {
    let width_per_step = 710.0 / (step_count as f64 + 2.0);
    (42.0 + (time + 1.0) * width_per_step).clamp(44.0, 756.0)
}

fn hand_y(throw: &DiagramThrow) -> f64 {
    if throw.hand.name == "L" { 169.0 } else { 94.0 }
}
