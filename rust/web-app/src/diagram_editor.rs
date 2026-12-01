use crate::i18n::{text, use_locale};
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

#[derive(Clone, Copy)]
struct JifToolSignals {
    notation: ReadSignal<String>,
    juggler_count: ReadSignal<usize>,
    set_juggler_count: WriteSignal<usize>,
    jif_json: ReadSignal<String>,
    set_jif_json: WriteSignal<String>,
    set_notation: WriteSignal<String>,
    set_edit_message: WriteSignal<String>,
    edit_message: ReadSignal<String>,
}

#[derive(Clone, Copy)]
struct DiagramControlSignals {
    notation: ReadSignal<String>,
    set_notation: WriteSignal<String>,
    selected_beat: ReadSignal<usize>,
    set_selected_beat: WriteSignal<usize>,
    direct_height: ReadSignal<String>,
    set_direct_height: WriteSignal<String>,
    edit_message: ReadSignal<String>,
    set_edit_message: WriteSignal<String>,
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
    let jif_signals = JifToolSignals {
        notation,
        juggler_count,
        set_juggler_count,
        jif_json,
        set_jif_json,
        set_notation,
        set_edit_message,
        edit_message,
    };
    let diagram_signals = DiagramControlSignals {
        notation,
        set_notation,
        selected_beat,
        set_selected_beat,
        direct_height,
        set_direct_height,
        edit_message,
        set_edit_message,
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
                <DiagramPresets locale=locale set_notation=set_notation set_edit_message=set_edit_message />
            </div>
            <JifTools locale=locale signals=jif_signals />
            {move || match model.get() {
                Ok(diagram_model) => view! { <DiagramView locale=locale model=diagram_model signals=diagram_signals /> }.into_any(),
                Err(error) => validation_error_view(locale, error),
            }}
            <a class="primary-link" href="/">{text(locale, "Back to generator", "Zurück zum Generator")}</a>
        </section>
    }
}

fn validation_error_view(locale: crate::i18n::Locale, error: String) -> AnyView {
    view! { <p class="diagram-validation diagram-validation-error" role="status">{if locale.is_german() { format!("Ungültiger Siteswap: {error}") } else { format!("Invalid siteswap: {error}") }}</p> }.into_any()
}

#[component]
fn DiagramPresets(
    locale: crate::i18n::Locale,
    set_notation: WriteSignal<String>,
    set_edit_message: WriteSignal<String>,
) -> impl IntoView {
    let load = move |pattern: &'static str| {
        set_notation.set(pattern.into());
        set_edit_message.set(if locale.is_german() {
            format!("{pattern} geladen.")
        } else {
            format!("Loaded {pattern}.")
        });
    };
    view! {
        <div class="diagram-presets" role="group" aria-label=move || if locale.is_german() { "Diagrammmuster laden" } else { "Load diagram pattern" }>
            <button type="button" on:click=move |_| load("531")>{text(locale, "Load 531", "531 laden")}</button>
            <button type="button" on:click=move |_| load("441")>{text(locale, "Load 441", "441 laden")}</button>
        </div>
    }
}

#[component]
fn JifTools(locale: crate::i18n::Locale, signals: JifToolSignals) -> impl IntoView {
    view! {
        <section class="diagram-jif-tools" aria-labelledby="diagram-jif-title">
            <h2 id="diagram-jif-title">{text(locale, "JIF import and export", "JIF-Import und -Export")}</h2>
            <div class="diagram-jif-export">
                <label for="diagram-juggler-count">{text(locale, "Jugglers in exported JIF", "Jongleure im JIF-Export")}</label>
                <select id="diagram-juggler-count" aria-label=move || if locale.is_german() { "Jongleure im JIF-Export" } else { "Jugglers in exported JIF" } prop:value=move || signals.juggler_count.get().to_string() on:change=move |event| {
                    if let Ok(count) = event_target_value(&event).parse::<usize>() { signals.set_juggler_count.set(count.clamp(1, 6)); }
                }>
                    <option value="1">"1"</option><option value="2">"2"</option><option value="3">"3"</option>
                    <option value="4">"4"</option><option value="5">"5"</option><option value="6">"6"</option>
                </select>
                <a class="primary-link" href=move || jif_data_url(&signals.notation.get(), signals.juggler_count.get()).unwrap_or_default() download="siteswap.jif">{text(locale, "Download JIF", "JIF herunterladen")}</a>
            </div>
            <label for="diagram-jif-import">{text(locale, "Paste a vanilla JIF JSON document", "Vanilla-JIF-JSON-Dokument einfügen")}</label>
            <textarea id="diagram-jif-import" rows="5" aria-label=move || if locale.is_german() { "JIF-JSON zum Import" } else { "JIF JSON to import" } prop:value=move || signals.jif_json.get() on:input=move |event| signals.set_jif_json.set(event_target_value(&event))></textarea>
            <button class="diagram-jif-import-button" type="button" on:click=move |_| import_jif(locale, &signals.jif_json.get_untracked(), signals.set_notation, signals.set_edit_message)>{text(locale, "Import vanilla JIF", "Vanilla-JIF importieren")}</button>
            <p class="diagram-edit-message" role="status">{move || signals.edit_message.get()}</p>
        </section>
    }
}

fn import_jif(
    locale: crate::i18n::Locale,
    json: &str,
    set_notation: WriteSignal<String>,
    set_edit_message: WriteSignal<String>,
) {
    match import_vanilla_jif(json) {
        Ok(imported) => {
            set_notation.set(imported.clone());
            set_edit_message.set(if locale.is_german() {
                format!("JIF importiert: {imported}.")
            } else {
                format!("Imported JIF: {imported}.")
            });
        }
        Err(error) => set_edit_message.set(if locale.is_german() {
            format!("JIF konnte nicht importiert werden: {error}")
        } else {
            format!("Could not import JIF: {error}")
        }),
    }
}

#[component]
fn DiagramView(
    locale: crate::i18n::Locale,
    model: DiagramModel,
    signals: DiagramControlSignals,
) -> impl IntoView {
    let change_height = move |beat, delta| {
        change_throw(
            signals.notation,
            signals.set_notation,
            signals.set_edit_message,
            locale,
            beat,
            delta,
        )
    };
    view! {
        <div class="diagram-editor-content">
            <p class="diagram-validation" role="status">{validity_message(locale, &model)}</p>
            <p class="diagram-edit-hint">{text(locale, "Each height step changes a throw by one full pattern period, preserving its landing beat. Direct notation edits are validated before the diagram is updated.", "Jeder Höhenschritt ändert einen Wurf um eine volle Musterperiode und behält so den Landungsbeat bei. Direkte Notationsänderungen werden vor der Diagrammaktualisierung geprüft.")}</p>
            <DirectThrowEditor locale=locale model=model.clone() signals=signals />
            <CausalSvg locale=locale model=model.clone() />
            <BeatControls locale=locale model=model change_height=change_height />
            <p class="diagram-edit-message" role="status">{move || signals.edit_message.get()}</p>
        </div>
    }
}

fn validity_message(locale: crate::i18n::Locale, model: &DiagramModel) -> String {
    if locale.is_german() {
        format!(
            "Gültiger Siteswap · {} Würfe · {} kausale Verbindungen",
            model.notation,
            model.diagram.causal_arrows.len()
        )
    } else {
        format!(
            "Valid siteswap · {} throws · {} causal connections",
            model.notation,
            model.diagram.causal_arrows.len()
        )
    }
}

#[component]
fn DirectThrowEditor(
    locale: crate::i18n::Locale,
    model: DiagramModel,
    signals: DiagramControlSignals,
) -> impl IntoView {
    let update_height = move |beat, height| {
        set_throw_height(
            signals.notation,
            signals.set_notation,
            signals.set_edit_message,
            locale,
            beat,
            height,
        )
    };
    view! {
        <div class="diagram-direct-edit">
            <label for="diagram-selected-beat">{text(locale, "Selected throw", "Ausgewählter Wurf")}</label>
            <select id="diagram-selected-beat" aria-label=move || if locale.is_german() { "Beat zum Bearbeiten auswählen" } else { "Select beat to edit" } prop:value=move || signals.selected_beat.get().min(model.input_period - 1).to_string() on:change=move |event| {
                if let Ok(beat) = event_target_value(&event).parse::<usize>() { signals.set_selected_beat.set(beat.min(model.input_period.saturating_sub(1))); }
            }>
                {(0..model.input_period).map(|beat| view! { <option value=beat.to_string()>{format!("Beat {}", beat + 1)}</option> }).collect_view()}
            </select>
            <label for="diagram-throw-height">{text(locale, "Throw height (0–z)", "Wurfhöhe (0–z)")}</label>
            <form class="diagram-direct-form" on:submit=move |event: web_sys::SubmitEvent| {
                event.prevent_default();
                match parse_height(&signals.direct_height.get_untracked()) {
                    Some(height) => update_height(signals.selected_beat.get_untracked(), height),
                    None => signals.set_edit_message.set(if locale.is_german() { "Gib eine einzelne Höhe von 0 bis z ein." } else { "Enter one throw height from 0 to z." }.into()),
                }
            }>
                <input id="diagram-throw-height" aria-label=move || if locale.is_german() { "Direkte Wurfhöhe" } else { "Direct throw height" } maxlength="1" prop:value=move || signals.direct_height.get() on:input=move |event| signals.set_direct_height.set(event_target_value(&event).to_ascii_lowercase()) />
                <button type="submit" class="diagram-direct-apply">{text(locale, "Apply", "Übernehmen")}</button>
            </form>
        </div>
    }
}

fn parse_height(value: &str) -> Option<i32> {
    if value.len() != 1 {
        return None;
    }
    value
        .chars()
        .next()?
        .to_digit(36)
        .map(|height| height as i32)
}

#[component]
fn CausalSvg(locale: crate::i18n::Locale, model: DiagramModel) -> impl IntoView {
    let edges = model.diagram.causal_arrows.iter().enumerate().map(|(index, edge)| {
        let from_x = diagram_x(edge.from.time, model.diagram.step_count);
        let to_x = diagram_x(edge.to.time, model.diagram.step_count);
        let from_y = hand_y(&edge.from);
        let to_y = hand_y(&edge.to);
        let curve = if from_y == to_y { 26.0 } else { 0.0 };
        let path = format!("M {from_x:.1} {from_y:.1} Q {:.1} {:.1} {to_x:.1} {to_y:.1}", (from_x + to_x) / 2.0, (from_y + to_y) / 2.0 - curve);
        view! { <path class="diagram-causal-edge" data-edge-index=index d=path marker-end="url(#diagram-arrowhead)" /> }
    }).collect_view();
    let nodes = model.diagram.throws.iter().map(|throw| {
        let x = diagram_x(throw.time, model.diagram.step_count);
        let y = hand_y(throw);
        let label = model.diagram.height_of(throw).and_then(|height| siteswaps_domain::transform_height(height).ok()).unwrap_or('?').to_string();
        view! { <g class="diagram-throw-node" data-time=throw.time><circle cx=format!("{x:.1}") cy=format!("{y:.1}") r="19" /><text x=format!("{x:.1}") y=format!("{:.1}", y + 5.0) text-anchor="middle">{label}</text></g> }
    }).collect_view();
    view! {
        <div class="diagram-svg-scroll" role="region" aria-label=move || if locale.is_german() { "Kausaldiagramm, horizontal scrollen, um alle Beats zu sehen" } else { "Causal diagram, scroll horizontally to inspect all beats" } tabindex="0">
            <svg class="causal-diagram-svg" viewBox="0 0 780 240" role="img" aria-label=move || if locale.is_german() { format!("Kausaldiagramm für {}", model.notation) } else { format!("Causal diagram for {}", model.notation) }>
                <defs><marker id="diagram-arrowhead" markerWidth="10" markerHeight="10" refX="8" refY="3" orient="auto"><path d="M0 0 L0 6 L9 3 z" /></marker></defs>
                <text class="diagram-lane-label" x="12" y="99">"R"</text><text class="diagram-lane-label" x="12" y="174">"L"</text>
                <line class="diagram-hand-lane" x1="42" x2="765" y1="94" y2="94" /><line class="diagram-hand-lane" x1="42" x2="765" y1="169" y2="169" />
                {edges}{nodes}
            </svg>
        </div>
    }
}

#[component]
fn BeatControls(
    locale: crate::i18n::Locale,
    model: DiagramModel,
    change_height: impl Fn(usize, i32) + Copy + Send + Sync + 'static,
) -> impl IntoView {
    let cards = model.diagram.throws.iter().take(model.input_period).enumerate().map(|(index, throw)| {
        let height = model.diagram.height_of(throw).unwrap_or(0);
        let decrease = move |_| change_height(index, -1);
        let increase = move |_| change_height(index, 1);
        view! {
            <li class="diagram-beat-card">
                <span class="diagram-beat-label">{if locale.is_german() { format!("Beat {} · {} Hand", index + 1, throw.hand.name) } else { format!("Beat {} · {} hand", index + 1, throw.hand.name) }}</span>
                <strong>{siteswaps_domain::transform_height(height).unwrap_or('?')}</strong>
                <div class="diagram-beat-actions">
                    <button type="button" aria-label=move || if locale.is_german() { format!("Wurf an Beat {} verringern", index + 1) } else { format!("Decrease throw at beat {}", index + 1) } on:click=decrease>"−"</button>
                    <button type="button" aria-label=move || if locale.is_german() { format!("Wurf an Beat {} erhöhen", index + 1) } else { format!("Increase throw at beat {}", index + 1) } on:click=increase>"+"</button>
                </div>
            </li>
        }
    }).collect_view();
    view! { <ol class="diagram-beat-list">{cards}</ol> }
}

fn change_throw(
    notation: ReadSignal<String>,
    set_notation: WriteSignal<String>,
    set_message: WriteSignal<String>,
    locale: crate::i18n::Locale,
    beat: usize,
    delta: i32,
) {
    let Ok(siteswap) = Siteswap::try_parse(&notation.get_untracked()) else {
        set_message.set(
            if locale.is_german() {
                "Gib einen gültigen Siteswap ein, bevor du die Würfe bearbeitest."
            } else {
                "Enter a valid siteswap before editing its throws."
            }
            .into(),
        );
        return;
    };
    let mut heights = siteswap.items().as_slice().to_vec();
    let next_height = heights[beat] + delta * siteswap.len() as i32;
    if next_height < 0 {
        set_message.set(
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
    apply_heights(heights, set_notation, set_message, locale, beat, None);
}

fn set_throw_height(
    notation: ReadSignal<String>,
    set_notation: WriteSignal<String>,
    set_message: WriteSignal<String>,
    locale: crate::i18n::Locale,
    beat: usize,
    height: i32,
) {
    let Ok(siteswap) = Siteswap::try_parse(&notation.get_untracked()) else {
        set_message.set(
            if locale.is_german() {
                "Gib zuerst einen gültigen Siteswap ein."
            } else {
                "Enter a valid siteswap first."
            }
            .into(),
        );
        return;
    };
    let mut heights = siteswap.items().as_slice().to_vec();
    if beat >= heights.len() || height < 0 {
        set_message.set(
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
    apply_heights(
        heights,
        set_notation,
        set_message,
        locale,
        beat,
        Some(height),
    );
}

fn apply_heights(
    heights: Vec<i32>,
    set_notation: WriteSignal<String>,
    set_message: WriteSignal<String>,
    locale: crate::i18n::Locale,
    beat: usize,
    direct_height: Option<i32>,
) {
    match Siteswap::try_new(heights) {
        Ok(next) => {
            set_notation.set(next.notation());
            let message = direct_height.map_or_else(
                || {
                    if locale.is_german() {
                        format!("Beat {} aktualisiert.", beat + 1)
                    } else {
                        format!("Updated beat {}.", beat + 1)
                    }
                },
                |height| {
                    if locale.is_german() {
                        format!(
                            "Beat {} auf {} gesetzt.",
                            beat + 1,
                            siteswaps_domain::transform_height(height).unwrap_or('?')
                        )
                    } else {
                        format!(
                            "Set beat {} to {}.",
                            beat + 1,
                            siteswaps_domain::transform_height(height).unwrap_or('?')
                        )
                    }
                },
            );
            set_message.set(message);
        }
        Err(_) => set_message.set(if locale.is_german() {
            format!(
                "Diese Höhe würde das Muster ungültig machen; Beat {} blieb unverändert.",
                beat + 1
            )
        } else {
            format!(
                "That edit makes the pattern invalid; beat {} was left unchanged.",
                beat + 1
            )
        }),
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
