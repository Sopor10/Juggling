use crate::i18n::{Locale, text, use_locale};
use leptos::prelude::*;
use siteswaps_domain::{Siteswap, Transition, TransitionCalculator};
use wasm_bindgen::JsValue;

const MAX_SITESWAPS: usize = 16;
const MAX_TRANSITION_LENGTH: i32 = 5;
const MAX_QUERY_LENGTH: usize = 512;

#[derive(Clone, Debug, PartialEq)]
struct GraphEdge {
    from: usize,
    to: usize,
    label: String,
}

#[derive(Clone, Debug, PartialEq)]
struct GeneratedGraph {
    nodes: Vec<String>,
    edges: Vec<GraphEdge>,
}

#[component]
pub fn TransitionGraphPage() -> impl IntoView {
    let locale = use_locale();
    let (notation, set_notation) =
        signal(query_value("siteswaps").unwrap_or_else(|| "441,51,70701".to_owned()));
    let (max_length, set_max_length) =
        signal(query_number("length", 2, 1, MAX_TRANSITION_LENGTH as usize));
    let (graph, set_graph) = signal(None::<GeneratedGraph>);
    let (error, set_error) = signal(String::new());

    let generate =
        move |_| match create_graph(&notation.get_untracked(), max_length.get_untracked()) {
            Ok(value) => {
                update_shareable_url(&notation.get_untracked(), max_length.get_untracked());
                set_graph.set(Some(value));
                set_error.set(String::new());
            }
            Err(message) => {
                set_graph.set(None);
                set_error.set(message);
            }
        };

    view! {
        <section class="transition-graph-page" aria-labelledby="transition-graph-title">
            <p class="eyebrow">{text(locale, "Pattern tools", "Musterwerkzeuge")}</p>
            <h1 id="transition-graph-title">{text(locale, "Transition graph", "Übergangsgraph")}</h1>
            <p>{text(locale, "Enter up to sixteen siteswaps. The graph links patterns that can transition between their states.", "Gib bis zu sechzehn Siteswaps ein. Der Graph verbindet Muster, deren Zustände ineinander übergehen können.")}</p>
            <form class="transition-graph-form" on:submit=move |event: web_sys::SubmitEvent| {
                event.prevent_default();
                generate(());
            }>
                <label class="settings-control">
                    <span>{text(locale, "Siteswaps (comma separated)", "Siteswaps (durch Komma getrennt)")}</span>
                    <input
                        type="text"
                        aria-label=move || if locale.is_german() { "Siteswaps, durch Komma getrennt" } else { "Siteswaps, comma separated" }
                        value=move || notation.get()
                        on:input=move |event| set_notation.set(event_target_value(&event))
                    />
                </label>
                <label class="settings-control">
                    <span>{text(locale, "Maximum transition length", "Maximale Übergangslänge")}</span>
                    <select
                        aria-label=move || if locale.is_german() { "Maximale Übergangslänge" } else { "Maximum transition length" }
                        prop:value=move || max_length.get().to_string()
                        on:change=move |event| {
                            if let Ok(value) = event_target_value(&event).parse::<i32>() {
                                set_max_length.set(value.clamp(1, MAX_TRANSITION_LENGTH));
                            }
                        }
                    >
                        <option value="1">{text(locale, "1 throw", "1 Wurf")}</option>
                        <option value="2">{text(locale, "2 throws", "2 Würfe")}</option>
                        <option value="3">{text(locale, "3 throws", "3 Würfe")}</option>
                        <option value="4">{text(locale, "4 throws", "4 Würfe")}</option>
                        <option value="5">{text(locale, "5 throws", "5 Würfe")}</option>
                    </select>
                </label>
                <button class="generate-button" type="submit">{text(locale, "Generate graph", "Graph erzeugen")}</button>
            </form>
            <p class="details-error" role="status" aria-live="polite">{move || if locale.is_german() { translate_graph_error(&error.get()) } else { error.get() }}</p>
            {move || graph.get().map(|value| view! { <GraphVisualization graph=value locale=locale /> })}
        </section>
    }
}

fn create_graph(input: &str, max_length: i32) -> Result<GeneratedGraph, String> {
    if input.len() > MAX_QUERY_LENGTH {
        return Err("Siteswaps input must be no more than 512 characters.".into());
    }
    let patterns = input
        .split(',')
        .map(str::trim)
        .filter(|value| !value.is_empty())
        .map(|value| Siteswap::try_parse(value).map_err(|error| error.to_string()))
        .collect::<Result<Vec<_>, _>>()?;
    if patterns.is_empty() {
        return Err("Enter at least one valid siteswap.".into());
    }
    if patterns.len() > MAX_SITESWAPS {
        return Err("Enter no more than sixteen siteswaps.".into());
    }
    if !(1..=MAX_TRANSITION_LENGTH).contains(&max_length) {
        return Err("Transition length must be between one and five throws.".into());
    }

    let mut patterns = patterns
        .into_iter()
        .map(|value| value.notation())
        .collect::<Vec<_>>();
    patterns.sort();
    patterns.dedup();
    let parsed = patterns
        .iter()
        .map(|value| Siteswap::try_parse(value).expect("validated above"))
        .collect::<Vec<_>>();
    let mut edges = Vec::new();
    for (from_index, from) in parsed.iter().enumerate() {
        for (to_index, to) in parsed.iter().enumerate() {
            if from_index == to_index {
                continue;
            }
            let transitions = TransitionCalculator::create_transitions(from, to, max_length, None);
            for transition in transitions {
                edges.push(GraphEdge {
                    from: from_index,
                    to: to_index,
                    label: transition_label(&transition),
                });
            }
        }
    }
    edges.sort_by(|left, right| {
        (left.from, left.to, &left.label).cmp(&(right.from, right.to, &right.label))
    });
    edges.dedup();
    Ok(GeneratedGraph {
        nodes: patterns,
        edges,
    })
}

fn transition_label(transition: &Transition) -> String {
    transition
        .throws
        .iter()
        .map(|throw| siteswaps_domain::to_siteswap_string(throw.value))
        .collect()
}

fn translate_graph_error(message: &str) -> String {
    match message {
        "Enter at least one valid siteswap." => {
            "Gib mindestens einen gültigen Siteswap ein.".into()
        }
        "Enter no more than sixteen siteswaps." => "Gib höchstens sechzehn Siteswaps ein.".into(),
        "Siteswaps input must be no more than 512 characters." => {
            "Die Siteswap-Eingabe darf höchstens 512 Zeichen lang sein.".into()
        }
        "Transition length must be between one and five throws." => {
            "Die Übergangslänge muss zwischen einem und fünf Würfen liegen.".into()
        }
        _ if message.contains("not a valid siteswap") => format!("Ungültiger Siteswap: {message}"),
        _ => message.to_owned(),
    }
}

fn query_value(name: &str) -> Option<String> {
    let search = web_sys::window()?.location().search().ok()?;
    search.trim_start_matches('?').split('&').find_map(|pair| {
        let (key, value) = pair.split_once('=')?;
        (key == name).then(|| value.replace('+', " "))
    })
}

fn query_number(name: &str, default: i32, min: usize, max: usize) -> i32 {
    query_value(name)
        .and_then(|value| value.parse::<usize>().ok())
        .unwrap_or(default as usize)
        .clamp(min, max) as i32
}

fn update_shareable_url(notation: &str, max_length: i32) {
    let Some(window) = web_sys::window() else {
        return;
    };
    let Ok(path) = window.location().pathname() else {
        return;
    };
    let Ok(history) = window.history() else {
        return;
    };
    let search = format!(
        "?siteswaps={}&length={max_length}",
        notation.replace(' ', "+")
    );
    let _ = history.replace_state_with_url(&JsValue::NULL, "", Some(&format!("{path}{search}")));
}

#[component]
fn GraphVisualization(graph: GeneratedGraph, locale: Locale) -> impl IntoView {
    let count = graph.nodes.len();
    let points = graph
        .nodes
        .iter()
        .enumerate()
        .map(|(index, _)| {
            let angle = std::f64::consts::TAU * index as f64 / count.max(1) as f64
                - std::f64::consts::FRAC_PI_2;
            (180.0 + angle.cos() * 130.0, 170.0 + angle.sin() * 120.0)
        })
        .collect::<Vec<_>>();

    view! {
        <section class="transition-graph-results" aria-labelledby="transition-results-title">
            <h2 id="transition-results-title">{text(locale, "Generated graph", "Erzeugter Graph")}</h2>
            <p role="status">{if locale.is_german() { format!("{} Siteswaps, {} Übergänge", graph.nodes.len(), graph.edges.len()) } else { format!("{} siteswaps, {} transitions", graph.nodes.len(), graph.edges.len()) }}</p>
            <div class="transition-graph-scroll" role="region" aria-label=move || if locale.is_german() { "Übergangsgraph-Visualisierung" } else { "Transition graph visualization" } tabindex="0">
                <svg viewBox="0 0 360 340" class="transition-graph-svg" role="img" aria-labelledby="graph-svg-title graph-svg-description" style="display:block;width:100%;min-width:360px;height:auto">
                    <title id="graph-svg-title">{text(locale, "Siteswap transition graph", "Siteswap-Übergangsgraph")}</title>
                    <desc id="graph-svg-description">{text(locale, "Nodes are siteswaps; directed arrows are transition throws. A matching transition list follows.", "Knoten zeigen Siteswaps; gerichtete Pfeile zeigen Übergangswürfe. Darunter folgt eine passende Übergangsliste.")}</desc>
                    <defs>
                        <marker id="transition-arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto" markerUnits="strokeWidth">
                            <path d="M0,0 L8,4 L0,8 z" fill="currentColor" />
                        </marker>
                    </defs>
                    {graph.edges.iter().map(|edge| {
                        let (x1, y1) = points[edge.from];
                        let (x2, y2) = points[edge.to];
                        let mx = (x1 + x2) / 2.0;
                        let my = (y1 + y2) / 2.0;
                        let label = edge.label.clone();
                        view! {
                            <g class="transition-edge">
                                <line x1=x1 y1=y1 x2=x2 y2=y2 marker-end="url(#transition-arrow)" style="stroke:#667085;stroke-width:2" />
                                <text x=mx y=my text-anchor="middle" style="font:600 13px system-ui;fill:#182230">{if label.is_empty() { "ε".to_owned() } else { label }}</text>
                            </g>
                        }
                    }).collect_view()}
                    {graph.nodes.iter().enumerate().map(|(index, label)| {
                        let (x, y) = points[index];
                        view! {
                            <g class="transition-node">
                                <circle cx=x cy=y r="25" style="fill:#eff8ff;stroke:#175cd3;stroke-width:2" />
                                <text x=x y=y text-anchor="middle" dominant-baseline="central" style="font:700 14px system-ui;fill:#1849a9">{label.clone()}</text>
                            </g>
                        }
                    }).collect_view()}
                </svg>
            </div>
            <ol class="transition-edge-list" aria-label=move || if locale.is_german() { "Übergänge" } else { "Transitions" }>
                {graph.edges.iter().map(|edge| view! {
                    <li>{format!("{} —{}→ {}", graph.nodes[edge.from], edge.label, graph.nodes[edge.to])}</li>
                }).collect_view()}
            </ol>
        </section>
    }
}

#[cfg(test)]
mod tests {
    use super::{MAX_SITESWAPS, create_graph};

    #[test]
    fn builds_edges_between_distinct_siteswaps() {
        let graph = create_graph("531,414", 2).unwrap();
        assert_eq!(graph.nodes, ["414", "531"]);
        assert_eq!(graph.edges.len(), 4);
        assert!(graph.edges.iter().any(|edge| edge.label == "4"));
        assert!(graph.edges.iter().any(|edge| edge.label == "52"));
    }

    #[test]
    fn validates_input_size_and_notation() {
        assert!(create_graph("", 1).is_err());
        assert!(create_graph("531,531", 0).is_err());
        assert!(create_graph("531,414,441,3,5,6,7,8,9,10,11,12,13,14,15,16,17", 1).is_err());
        assert!(create_graph("43", 1).is_err());
    }

    #[test]
    fn accepts_csharp_parity_limits_of_sixteen_patterns_and_five_throws() {
        let input = std::iter::repeat_n("3", MAX_SITESWAPS)
            .collect::<Vec<_>>()
            .join(",");
        let graph = create_graph(&input, 5).unwrap();
        assert_eq!(graph.nodes, ["3"]);
        assert!(create_graph(&input, 6).is_err());
    }
}
