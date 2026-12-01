use crate::i18n::{text, use_locale};
use leptos::ev::SubmitEvent;
use leptos::prelude::*;
use siteswaps_domain::{
    DiagramSet, DiagramThrow, JifMapper, JifPattern, Siteswap, SiteswapDiagramBuilder,
};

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
    let (jif_json, set_jif_json) = signal(String::new());
    let (juggler_count, set_juggler_count) = signal(1usize);
    let (selected_beat, set_selected_beat) = signal(0usize);
    let (direct_height, set_direct_height) = signal("5".to_owned());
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

    let set_throw_height = move |beat: usize, height: i32| {
        let current = notation.get_untracked();
        match Siteswap::try_parse(&current) {
            Ok(siteswap) => {
                let mut heights = siteswap.items().as_slice().to_vec();
                if beat >= heights.len() || height < 0 {
                    set_edit_message.set(
                        if locale.is_german() {
                            "Ungültige Beat- oder Wurfhöhe."
                        } else {
                            "Invalid beat or throw height."
                        }
                        .into(),
                    );
                    return;
                }
                heights[beat] = height;
                match Siteswap::try_new(heights) {
                    Ok(next) => {
                        set_notation.set(next.notation());
                        set_edit_message.set(if locale.is_german() { format!("Beat {} auf {} gesetzt.", beat + 1, siteswaps_domain::transform_height(height).unwrap_or('?')) } else { format!("Set beat {} to {}.", beat + 1, siteswaps_domain::transform_height(height).unwrap_or('?')) });
                    }
                    Err(_) => set_edit_message.set(if locale.is_german() { format!("Diese Höhe würde das Muster ungültig machen; Beat {} blieb unverändert.", beat + 1) } else { format!("That height would make the pattern invalid; beat {} was left unchanged.", beat + 1) }),
                }
            }
            Err(_) => set_edit_message.set(
                if locale.is_german() {
                    "Gib zuerst einen gültigen Siteswap ein."
                } else {
                    "Enter a valid siteswap first."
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
            <section class="diagram-jif-tools" aria-labelledby="diagram-jif-title">
                <h2 id="diagram-jif-title">{text(locale, "JIF import and export", "JIF-Import und -Export")}</h2>
                <div class="diagram-jif-export">
                    <label for="diagram-juggler-count">{text(locale, "Jugglers in exported JIF", "Jongleure im JIF-Export")}</label>
                    <select id="diagram-juggler-count" aria-label=move || if locale.is_german() { "Jongleure im JIF-Export" } else { "Jugglers in exported JIF" } prop:value=move || juggler_count.get().to_string() on:change=move |event| {
                        if let Ok(count) = event_target_value(&event).parse::<usize>() {
                            set_juggler_count.set(count.clamp(1, 6));
                        }
                    }>
                        <option value="1">"1"</option>
                        <option value="2">"2"</option>
                        <option value="3">"3"</option>
                        <option value="4">"4"</option>
                        <option value="5">"5"</option>
                        <option value="6">"6"</option>
                    </select>
                    <a class="primary-link" href=move || jif_data_url(&notation.get(), juggler_count.get()).unwrap_or_default() download="siteswap.jif">{text(locale, "Download JIF", "JIF herunterladen")}</a>
                </div>
                <label for="diagram-jif-import">{text(locale, "Paste a vanilla JIF JSON document", "Vanilla-JIF-JSON-Dokument einfügen")}</label>
                <textarea id="diagram-jif-import" rows="5" aria-label=move || if locale.is_german() { "JIF-JSON zum Import" } else { "JIF JSON to import" } prop:value=move || jif_json.get() on:input=move |event| set_jif_json.set(event_target_value(&event))></textarea>
                <button class="diagram-jif-import-button" type="button" on:click=move |_| {
                    match import_vanilla_jif(&jif_json.get_untracked()) {
                        Ok(imported) => {
                            set_notation.set(imported.clone());
                            set_edit_message.set(if locale.is_german() { format!("JIF importiert: {imported}.") } else { format!("Imported JIF: {imported}.") });
                        }
                        Err(error) => set_edit_message.set(if locale.is_german() { format!("JIF konnte nicht importiert werden: {error}") } else { format!("Could not import JIF: {error}") }),
                    }
                }>{text(locale, "Import vanilla JIF", "Vanilla-JIF importieren")}</button>
                <p class="diagram-edit-message" role="status">{move || edit_message.get()}</p>
            </section>
            {move || match model.get() {
                Ok(diagram_model) => {
                    let model = diagram_model;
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
                            <div class="diagram-direct-edit">
                                <label for="diagram-selected-beat">{text(locale, "Selected throw", "Ausgewählter Wurf")}</label>
                                <select id="diagram-selected-beat" aria-label=move || if locale.is_german() { "Beat zum Bearbeiten auswählen" } else { "Select beat to edit" } prop:value=move || selected_beat.get().min(model.input_period - 1).to_string() on:change=move |event| {
                                    if let Ok(beat) = event_target_value(&event).parse::<usize>() { set_selected_beat.set(beat.min(model.input_period.saturating_sub(1))); }
                                }>
                                    {(0..model.input_period).map(|beat| view! { <option value=beat.to_string()>{if locale.is_german() { format!("Beat {}", beat + 1) } else { format!("Beat {}", beat + 1) }}</option> }).collect_view()}
                                </select>
                                <label for="diagram-throw-height">{text(locale, "Throw height (0–z)", "Wurfhöhe (0–z)")}</label>
                <form class="diagram-direct-form" on:submit=move |event: SubmitEvent| {
                    event.prevent_default();
                    if let Some(height) = direct_height.get_untracked().chars().next().filter(|_| direct_height.get_untracked().len() == 1).and_then(|character| character.to_digit(36)).map(|height| height as i32) {
                        set_throw_height(selected_beat.get_untracked(), height);
                    } else {
                        set_edit_message.set(if locale.is_german() { "Gib eine einzelne Höhe von 0 bis z ein." } else { "Enter one throw height from 0 to z." }.into());
                    }
                }>
                <input id="diagram-throw-height" aria-label=move || if locale.is_german() { "Direkte Wurfhöhe" } else { "Direct throw height" } maxlength="1" prop:value=move || direct_height.get() on:input=move |event| set_direct_height.set(event_target_value(&event).to_ascii_lowercase()) />
                <button type="submit" class="diagram-direct-apply">{text(locale, "Apply", "Übernehmen")}</button>
                </form>
                            </div>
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

fn jif_data_url(notation: &str, number_of_jugglers: usize) -> Option<String> {
    let siteswap = Siteswap::try_parse(notation).ok()?;
    let jif = JifMapper::map(&siteswap, number_of_jugglers.clamp(1, 6));
    let json = serde_json::to_string_pretty(&jif).ok()?;
    Some(format!(
        "data:application/json;charset=utf-8,{}",
        encode_uri_component(&json)
    ))
}

fn encode_uri_component(value: &str) -> String {
    let mut encoded = String::with_capacity(value.len());
    for byte in value.bytes() {
        if byte.is_ascii_alphanumeric()
            || matches!(
                byte,
                b'-' | b'_' | b'.' | b'!' | b'~' | b'*' | b'\'' | b'(' | b')'
            )
        {
            encoded.push(byte as char);
        } else {
            encoded.push_str(&format!("%{byte:02X}"));
        }
    }
    encoded
}

fn import_vanilla_jif(json: &str) -> Result<String, String> {
    let pattern: JifPattern = serde_json::from_str(json).map_err(|error| error.to_string())?;
    let description = pattern
        .high_level_description
        .as_ref()
        .filter(|description| description.kind.as_deref() == Some("vanillaSiteswap"))
        .and_then(|description| description.description.as_deref())
        .ok_or_else(|| {
            "only JIF documents with a vanillaSiteswap description are supported".to_owned()
        })?;
    Siteswap::try_parse(description)
        .map(|siteswap| siteswap.notation())
        .map_err(|error| error.to_string())
}

#[cfg(test)]
mod tests {
    use super::{import_vanilla_jif, jif_data_url};
    use siteswaps_domain::{JifMapper, Siteswap};

    #[test]
    fn exports_vanilla_jif_for_multiple_jugglers() {
        let url = jif_data_url("531", 3).unwrap();
        let json = percent_encoding_decode(&url["data:application/json;charset=utf-8,".len()..]);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["jugglers"].as_array().unwrap().len(), 3);
        assert_eq!(value["highLevelDescription"]["description"], "531");
    }

    #[test]
    fn imports_supported_vanilla_jif_description() {
        let jif = JifMapper::map(&Siteswap::try_parse("531").unwrap(), 2);
        let json = serde_json::to_string(&jif).unwrap();
        assert_eq!(import_vanilla_jif(&json).unwrap(), "531");
    }

    #[test]
    fn rejects_non_vanilla_jif_documents() {
        assert!(import_vanilla_jif("{}").is_err());
    }

    fn percent_encoding_decode(value: &str) -> String {
        let mut bytes = Vec::new();
        let mut chars = value.chars();
        while let Some(ch) = chars.next() {
            if ch == '%' {
                let hex = [chars.next().unwrap(), chars.next().unwrap()];
                bytes.push(u8::from_str_radix(&hex.iter().collect::<String>(), 16).unwrap());
            } else {
                bytes.push(ch as u8);
            }
        }
        String::from_utf8(bytes).unwrap()
    }
}
