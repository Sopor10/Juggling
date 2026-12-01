use crate::i18n::{Locale, text, use_locale};
use leptos::prelude::*;
use leptos::task::spawn_local;
use leptos_router::components::A;
use siteswaps_filter_dsl::{CompileContext, compile, parse, validate};
use siteswaps_generator::{Config, CountMode, Filter, Request};
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::JsFuture;

const MAX_PERIOD: usize = 30;
const MAX_CLUBS: i32 = 30;
const RESULTS_PER_CLUB_COUNT: usize = 100;

#[wasm_bindgen(module = "/public/rust/rustBridge.js")]
extern "C" {
    #[wasm_bindgen(catch, js_name = generateJson)]
    fn run_generator_worker(
        request_json: &str,
        request_id: &str,
    ) -> Result<js_sys::Promise, JsValue>;

    #[wasm_bindgen(js_name = cancelJson)]
    fn cancel_generator_worker(request_id: &str);
}

#[derive(Clone, Debug, PartialEq)]
struct GeneratedPattern {
    notation: String,
    clubs: i32,
}

struct GenerationOptions {
    period: usize,
    jugglers: usize,
    min_clubs: i32,
    max_clubs: i32,
    allowed_throws: Vec<i32>,
    required_throw: i32,
    required_count: usize,
    advanced_filter: String,
}

struct ShareableUrlOptions<'a> {
    period: usize,
    jugglers: usize,
    min_clubs: i32,
    max_clubs: i32,
    allowed_throws: &'a [i32],
    required_throw: i32,
    required_count: usize,
    advanced_filter: &'a str,
}

#[component]
pub fn WizardPage() -> impl IntoView {
    let locale = use_locale();
    let (period, set_period) = signal(query_number("period", 5, 1, MAX_PERIOD));
    let (jugglers, set_jugglers) = signal(query_number("jugglers", 2, 2, 20));
    let (min_clubs, set_min_clubs) =
        signal(query_number("minClubs", 5, 2, MAX_CLUBS as usize) as i32);
    let (max_clubs, set_max_clubs) =
        signal(query_number("maxClubs", 7, 2, MAX_CLUBS as usize) as i32);
    let max_throw = crate::settings::max_throw_height();
    let url_throws = query_value("throws").and_then(|value| {
        let parsed = value
            .split(',')
            .filter_map(|part| part.parse::<i32>().ok())
            .filter(|height| (0..=max_throw).contains(height))
            .collect::<Vec<_>>();
        (!parsed.is_empty()).then_some(parsed)
    });
    let (allowed_throws, set_allowed_throws) =
        signal(url_throws.unwrap_or_else(|| (2..=max_throw).collect::<Vec<_>>()));
    let (required_throw, set_required_throw) =
        signal(query_number("requiredThrow", 0, 0, max_throw as usize) as i32);
    let (required_count, set_required_count) =
        signal(query_number("requiredCount", 0, 0, MAX_PERIOD));
    let (advanced_filter, set_advanced_filter) = signal(query_value("filter").unwrap_or_default());
    let (filter_error, set_filter_error) = signal(String::new());
    let (generating, set_generating) = signal(false);
    let (has_generated, set_has_generated) = signal(false);
    let (results, set_results) = signal(Vec::<GeneratedPattern>::new());
    let (active_request, set_active_request) = signal(None::<String>);

    let submit = move |event: web_sys::SubmitEvent| {
        event.prevent_default();
        let period = period.get_untracked().clamp(1, MAX_PERIOD);
        let jugglers = jugglers.get_untracked().clamp(2, 20);
        let min_clubs = min_clubs.get_untracked().clamp(2, MAX_CLUBS);
        let max_clubs = max_clubs.get_untracked().clamp(min_clubs, MAX_CLUBS);
        let allowed = allowed_throws.get_untracked();
        let required_throw = required_throw.get_untracked();
        let required_count = required_count.get_untracked();
        let advanced_filter = advanced_filter.get_untracked();

        if let Err(error) = compile_advanced_filter(
            &advanced_filter,
            period,
            min_clubs,
            min_throw_height(&allowed),
            max_throw_height(&allowed),
            jugglers,
        ) {
            set_filter_error.set(error);
            return;
        }
        set_filter_error.set(String::new());

        update_shareable_url(ShareableUrlOptions {
            period,
            jugglers,
            min_clubs,
            max_clubs,
            allowed_throws: &allowed,
            required_throw,
            required_count,
            advanced_filter: &advanced_filter,
        });

        if allowed.is_empty() {
            set_results.set(Vec::new());
            set_has_generated.set(true);
            return;
        }

        if let Some(previous_id) = active_request.get_untracked() {
            cancel_generator_worker(&previous_id);
        }
        let request_id = create_request_id();
        set_active_request.set(Some(request_id.clone()));
        set_generating.set(true);
        set_has_generated.set(false);
        set_results.set(Vec::new());

        spawn_local(async move {
            match generate_patterns(
                GenerationOptions {
                    period,
                    jugglers,
                    min_clubs,
                    max_clubs,
                    allowed_throws: allowed,
                    required_throw,
                    required_count,
                    advanced_filter,
                },
                &request_id,
            )
            .await
            {
                Ok(generated) => {
                    set_results.set(generated);
                    set_has_generated.set(true);
                }
                Err(error) => {
                    web_sys::console::error_1(&error);
                    set_results.set(Vec::new());
                    set_has_generated.set(true);
                }
            }
            if active_request.get_untracked().as_deref() == Some(request_id.as_str()) {
                set_active_request.set(None);
                set_generating.set(false);
            }
        });
    };

    view! {
        <section class="wizard-page-content" aria-labelledby="wizard-title">
            <header class="wizard-intro">
                <p class="eyebrow">{text(locale, "Siteswap tools", "Siteswap-Werkzeuge")}</p>
                <div class="wizard-title-row">
                    <h1 id="wizard-title">{text(locale, "Siteswap Generator", "Siteswap-Generator")}</h1>
                    <HelpIcon id="generator-help" locale=locale label_en="About the generator" label_de="Hilfe zum Generator" text_en="Choose a period, club range, and allowed throw heights." text_de="Wähle die Periode, den Keulenbereich und die erlaubten Wurfhöhen." />
                </div>
            </header>

            <form class="generator-form" on:submit=submit>
                <div class="generator-fields">
                    <label class="number-field">
                        <span>{text(locale, "Jugglers", "Jongleure")}</span>
                        <input
                            type="number"
                            min="2"
                            max="20"
                            step="1"
                            inputmode="numeric"
                            aria-label=move || if locale.is_german() { "Anzahl der Jongleure" } else { "Number of jugglers" }
                            prop:value=move || jugglers.get()
                            on:change=move |event| {
                                if let Ok(value) = event_target_value(&event).parse::<usize>() {
                                    set_jugglers.set(value.clamp(2, 20));
                                }
                            }
                        />
                    </label>
                    <label class="number-field">
                        <span>{text(locale, "Period", "Periode")}</span>
                        <input
                            type="number"
                            min="1"
                            max=MAX_PERIOD
                            step="1"
                            inputmode="numeric"
                            prop:value=move || period.get()
                            on:input=move |event| {
                                if let Ok(value) = event_target_value(&event).parse::<usize>() {
                                    set_period.set(value.clamp(1, MAX_PERIOD));
                                }
                            }
                        />
                    </label>
                    <label class="number-field">
                        <span>{text(locale, "Minimum clubs", "Minimale Keulenanzahl")}</span>
                        <input
                            type="number"
                            min="2"
                            max=MAX_CLUBS
                            step="1"
                            inputmode="numeric"
                            prop:value=move || min_clubs.get()
                            on:change=move |event| {
                                if let Ok(value) = event_target_value(&event).parse::<i32>() {
                                    let value = value.clamp(2, MAX_CLUBS);
                                    set_min_clubs.set(value);
                                    if max_clubs.get_untracked() < value {
                                        set_max_clubs.set(value);
                                    }
                                }
                            }
                        />
                    </label>
                    <label class="number-field">
                        <span>{text(locale, "Maximum clubs", "Maximale Keulenanzahl")}</span>
                        <input
                            type="number"
                            min="2"
                            max=MAX_CLUBS
                            step="1"
                            inputmode="numeric"
                            prop:value=move || max_clubs.get()
                            on:change=move |event| {
                                if let Ok(value) = event_target_value(&event).parse::<i32>() {
                                    set_max_clubs.set(value.clamp(min_clubs.get_untracked(), MAX_CLUBS));
                                }
                            }
                        />
                    </label>
                </div>

                <fieldset class="throw-fieldset">
                    <legend class="throw-legend">
                        {text(locale, "Allowed throw heights", "Erlaubte Wurfhöhen")}
                        <HelpIcon id="throw-help" locale=locale label_en="Help for allowed throw heights" label_de="Hilfe zu erlaubten Wurfhöhen" text_en="Select one or more heights from 0 to 13." text_de="Wähle eine oder mehrere Wurfhöhen von 0 bis 13." />
                    </legend>
                    <div class="throw-grid">
                        {(0..=max_throw).map(|height| {
                            let notation = siteswap_digit(height);
                            view! {
                                <button
                                    type="button"
                                    class="throw-chip"
                                    class:selected=move || allowed_throws.get().contains(&height)
                                    aria-label=move || if locale.is_german() { format!("Wurf {notation} erlauben") } else { format!("Allow throw {notation}") }
                                    aria-pressed=move || if allowed_throws.get().contains(&height) { "true" } else { "false" }
                                    on:click=move |_| {
                                        set_allowed_throws.update(|allowed| {
                                            if let Some(position) = allowed.iter().position(|item| *item == height) {
                                                allowed.remove(position);
                                            } else {
                                                allowed.push(height);
                                                allowed.sort_unstable();
                                            }
                                        });
                                    }
                                >
                                    {notation}
                                </button>
                            }
                        }).collect_view()}
                    </div>
                </fieldset>

                <fieldset class="throw-fieldset advanced-filter-fieldset">
                    <legend class="throw-legend">
                        {text(locale, "Nested filter expression", "Verschachtelter Filterausdruck")}
                        <HelpIcon id="filter-expression-help" locale=locale label_en="Help for nested filters" label_de="Hilfe zu verschachtelten Filtern" text_en="Combine filters with AND, OR, NOT and parentheses. Example: minOcc([5,7],1) AND NOT hasZeros." text_de="Kombiniere Filter mit AND, OR, NOT und Klammern. Beispiel: minOcc([5,7],1) AND NOT hasZeros." />
                    </legend>
                    <FilterBuilder locale=locale on_expression=Callback::new(move |expression| {
                        set_advanced_filter.set(expression);
                        set_filter_error.set(String::new());
                    }) />
                    <label class="number-field" for="nested-filter-expression">
                        <span>{text(locale, "Filter expression (optional)", "Filterausdruck (optional)")}</span>
                        <textarea
                            id="nested-filter-expression"
                            rows="3"
                            maxlength="1000"
                            aria-label=move || if locale.is_german() { "Verschachtelter Filterausdruck" } else { "Nested filter expression" }
                            prop:value=move || advanced_filter.get()
                            on:input=move |event| {
                                set_advanced_filter.set(event_target_value(&event));
                                set_filter_error.set(String::new());
                            }
                        ></textarea>
                    </label>
                    {move || if !filter_error.get().is_empty() {
                        view! { <p class="filter-expression-error" role="alert">{filter_error.get()}</p> }.into_any()
                    } else { view! { <span></span> }.into_any() }}
                </fieldset>

                <fieldset class="throw-fieldset">
                    <legend class="throw-legend">{text(locale, "Throw occurrence filter", "Filter für Wurfhäufigkeit")}</legend>
                    <div class="generator-fields">
                        <label class="number-field">
                            <span>{text(locale, "Throw height", "Wurfhöhe")}</span>
                            <select aria-label=move || if locale.is_german() { "Erforderliche Wurfhöhe" } else { "Required throw height" } prop:value=move || required_throw.get()
                                on:change=move |event| {
                                    if let Ok(value) = event_target_value(&event).parse::<i32>() {
                                        set_required_throw.set(value);
                                    }
                                }>
                                <option value="0">{text(locale, "None", "Keine")}</option>
                                {(1..=max_throw).map(|height| view! { <option value=height>{siteswap_digit(height).to_string()}</option> }).collect_view()}
                            </select>
                        </label>
                        <label class="number-field">
                            <span>{text(locale, "At least this many", "Mindestens so oft")}</span>
                            <input type="number" min="0" max=MAX_PERIOD step="1" inputmode="numeric" aria-label=move || if locale.is_german() { "Mindestanzahl der Würfe" } else { "Minimum throw occurrences" }
                                prop:value=move || required_count.get()
                                on:change=move |event| {
                                    if let Ok(value) = event_target_value(&event).parse::<usize>() {
                                        set_required_count.set(value.min(MAX_PERIOD));
                                    }
                                } />
                        </label>
                    </div>
                    <p class="field-hint">{text(locale, "Patterns must also be locally valid for the selected number of jugglers.", "Muster müssen außerdem für die gewählte Jongleurzahl lokal gültig sein.")}</p>
                </fieldset>

                <button class="generate-button" type="submit" disabled=move || generating.get()>
                    {move || if generating.get() { if locale.is_german() { "Wird berechnet…" } else { "Generating…" } } else if locale.is_german() { "Siteswaps erzeugen" } else { "Generate siteswaps" }}
                </button>
            </form>

            <section class="generator-results" aria-labelledby="results-title" aria-busy=move || if generating.get() { "true" } else { "false" }>
                <div class="results-header">
                    <h2 id="results-title">{text(locale, "Results", "Ergebnisse")}</h2>
                    {move || if has_generated.get() && !generating.get() {
                        view! { <span class="result-count">{if locale.is_german() { format!("{} Muster", results.get().len()) } else { format!("{} patterns", results.get().len()) }}</span> }.into_any()
                    } else {
                        view! { <span class="result-count">{text(locale, "Set your inputs and generate.", "Lege die Werte fest und starte die Berechnung.")}</span> }.into_any()
                    }}
                </div>
                {move || if generating.get() {
                    view! {
                        <p class="generation-status" role="status" aria-live="polite">{text(locale, "Generating siteswaps…", "Siteswaps werden berechnet…")}</p>
                    }.into_any()
                } else if has_generated.get() && results.get().is_empty() {
                    view! {
                        <p class="empty-results" role="status">{text(locale, "No matching patterns. Try more throw heights or a shorter period.", "Keine passenden Muster. Probiere weitere Wurfhöhen oder eine kürzere Periode.")}</p>
                    }.into_any()
                } else {
                    view! {
                        <div class="pattern-list" role="list">
                            <For
                                each=move || results.get()
                                key=|pattern| (pattern.clubs, pattern.notation.clone())
                                let:pattern
                            >
                                <PatternRow pattern=pattern />
                            </For>
                        </div>
                    }.into_any()
                }}
            </section>
        </section>
    }
}

/// A recursive visual composer for boolean filter expressions. The generated
/// DSL remains visible/editable below, so expressions can always be refined.
#[component]
fn FilterBuilder(locale: Locale, on_expression: Callback<String>) -> impl IntoView {
    let root = root_filter_group();
    let root_for_update = root.clone();
    let update = Callback::new(move |_: ()| {
        on_expression.run(serialize_filter_node(&root_for_update));
    });
    view! {
        <div class="filter-builder" aria-label=move || if locale.is_german() { "Visueller Filter-Generator" } else { "Visual filter builder" }>
            <p class="filter-builder-hint">{text(locale, "Add predicates and nested groups. The editable DSL below stays in sync.", "Füge Bedingungen und verschachtelte Gruppen hinzu. Der bearbeitbare DSL-Ausdruck unten bleibt synchron.")}</p>
            {render_filter_node(root, locale, update, true)}
        </div>
    }
}

#[derive(Clone)]
enum FilterBuilderNode {
    Predicate {
        function: RwSignal<String>,
        arguments: RwSignal<String>,
        negated: RwSignal<bool>,
    },
    Group {
        operator: RwSignal<String>,
        negated: RwSignal<bool>,
        children: RwSignal<Vec<FilterBuilderNode>>,
    },
}

fn root_filter_group() -> FilterBuilderNode {
    group_filter_node()
}

fn predicate_filter_node() -> FilterBuilderNode {
    FilterBuilderNode::Predicate {
        function: RwSignal::new("hasZeros".to_string()),
        arguments: RwSignal::new(String::new()),
        negated: RwSignal::new(false),
    }
}

fn group_filter_node() -> FilterBuilderNode {
    FilterBuilderNode::Group {
        operator: RwSignal::new("AND".to_string()),
        negated: RwSignal::new(false),
        children: RwSignal::new(vec![predicate_filter_node()]),
    }
}

fn serialize_filter_node(node: &FilterBuilderNode) -> String {
    match node {
        FilterBuilderNode::Predicate {
            function,
            arguments,
            negated,
        } => format!(
            "{}{}{}",
            if negated.get_untracked() { "NOT " } else { "" },
            function.get_untracked(),
            format_builder_args(&arguments.get_untracked())
        ),
        FilterBuilderNode::Group {
            operator,
            negated,
            children,
        } => {
            let body = children
                .get_untracked()
                .iter()
                .map(serialize_filter_node)
                .collect::<Vec<_>>()
                .join(&format!(" {} ", operator.get_untracked()));
            let expression = if children.get_untracked().len() > 1 {
                format!("({body})")
            } else {
                body
            };
            if negated.get_untracked() {
                format!("NOT ({expression})")
            } else {
                expression
            }
        }
    }
}

fn render_filter_node(
    node: FilterBuilderNode,
    locale: Locale,
    on_change: Callback<()>,
    is_root: bool,
) -> impl IntoView {
    match node {
        FilterBuilderNode::Predicate { function, arguments, negated } => view! {
            <div class="filter-builder-row filter-builder-predicate">
                <label class="number-field"><span>{text(locale, "Predicate", "Bedingung")}</span>
                    <select aria-label=move || if locale.is_german() { "Filterbedingung" } else { "Filter predicate" }
                        prop:value=move || function.get()
                        on:change=move |ev| { function.set(event_target_value(&ev)); on_change.run(()); }>
                        {filter_functions().into_iter().map(|name| view! { <option value=name>{name}</option> }).collect_view()}
                    </select>
                </label>
                <label class="number-field"><span>{text(locale, "Arguments (DSL syntax)", "Argumente (DSL-Syntax)")}</span>
                    <input type="text" aria-label=move || if locale.is_german() { "Filterargumente" } else { "Filter arguments" } placeholder="(3,1) or ([5,7],1)"
                        prop:value=move || arguments.get()
                        on:input=move |ev| { arguments.set(event_target_value(&ev)); on_change.run(()); } />
                </label>
                <label class="filter-builder-check"><input type="checkbox" aria-label=move || if locale.is_german() { "Bedingung negieren" } else { "Negate predicate" }
                    prop:checked=move || negated.get()
                    on:change=move |ev| { negated.set(event_target_checked(&ev)); on_change.run(()); } />{text(locale, "NOT", "NICHT")}</label>
            </div>
        }.into_any(),
        FilterBuilderNode::Group { operator, negated, children } => {
            let add_predicate = move |_| { children.update(|items| items.push(predicate_filter_node())); on_change.run(()); };
            let add_group = move |_| { children.update(|items| items.push(group_filter_node())); on_change.run(()); };
            view! {
                <div class=if is_root { "filter-builder-group filter-builder-root" } else { "filter-builder-group" }>
                    <div class="filter-builder-group-controls">
                        <label class="number-field"><span>{text(locale, "Group operator", "Gruppenoperator")}</span>
                            <select aria-label=move || if locale.is_german() { "Gruppenoperator" } else { "Group operator" }
                                prop:value=move || operator.get()
                                on:change=move |ev| { operator.set(event_target_value(&ev)); on_change.run(()); }>
                                <option value="AND">AND</option><option value="OR">OR</option>
                            </select>
                        </label>
                        <label class="filter-builder-check"><input type="checkbox" aria-label=move || if locale.is_german() { "Gruppe negieren" } else { "Negate group" }
                            prop:checked=move || negated.get()
                            on:change=move |ev| { negated.set(event_target_checked(&ev)); on_change.run(()); } />{text(locale, "NOT group", "Gruppe NICHT")}</label>
                    </div>
                    <div class="filter-builder-children">
                        {move || children.get().into_iter().enumerate().map(|(index, child)| {
                            let child_view = render_filter_node(child, locale, on_change, false);
                            let siblings = children;
                            let on_change = on_change;
                            view! { <div class="filter-builder-child">
                                {child_view}
                                <button type="button" class="filter-builder-delete" aria-label=move || if locale.is_german() { format!("Bedingung {} entfernen", index + 1) } else { format!("Remove condition {}", index + 1) }
                                    on:click=move |_| { siblings.update(|items| { if items.len() > 1 { items.remove(index); } }); on_change.run(()); }>{text(locale, "Remove", "Entfernen")}</button>
                            </div> }
                        }).collect_view()}
                    </div>
                    <div class="filter-builder-actions">
                        <button type="button" on:click=add_predicate>{text(locale, "Add predicate", "Bedingung hinzufügen")}</button>
                        <button type="button" on:click=add_group>{text(locale, "Add nested group", "Untergruppe hinzufügen")}</button>
                    </div>
                </div>
            }.into_any()
        }
    }
}

fn filter_functions() -> [&'static str; 18] {
    [
        "hasZeros",
        "noZeros",
        "ground",
        "excited",
        "passes",
        "minOcc",
        "maxOcc",
        "exactOcc",
        "height",
        "maxHeight",
        "minHeight",
        "orbits",
        "passRatio",
        "pattern",
        "startsWith",
        "endsWith",
        "contains",
        "state",
    ]
}

fn format_builder_args(args: &str) -> String {
    let args = args.trim();
    if args.is_empty() {
        String::new()
    } else if args.starts_with('(') && args.ends_with(')') {
        args.to_string()
    } else {
        format!("({args})")
    }
}

#[component]
fn HelpIcon(
    id: &'static str,
    locale: Locale,
    label_en: &'static str,
    label_de: &'static str,
    text_en: &'static str,
    text_de: &'static str,
) -> impl IntoView {
    let (expanded, set_expanded) = signal(false);
    view! {
        <span class="inline-help">
            <button
                type="button"
                class="info-icon"
                aria-label=move || if locale.is_german() { label_de } else { label_en }
                aria-controls=id
                aria-expanded=move || if expanded.get() { "true" } else { "false" }
                on:click=move |_| set_expanded.update(|value| *value = !*value)
            >
                <span aria-hidden="true">"i"</span>
            </button>
            <span id=id class="inline-help-text" hidden=move || !expanded.get()>{text(locale, text_en, text_de)}</span>
        </span>
    }
}

async fn generate_patterns(
    options: GenerationOptions,
    request_id: &str,
) -> Result<Vec<GeneratedPattern>, JsValue> {
    let GenerationOptions {
        period,
        jugglers,
        min_clubs,
        max_clubs,
        allowed_throws,
        required_throw,
        required_count,
        advanced_filter,
    } = options;
    let Some(min_throw) = allowed_throws.iter().min().copied() else {
        return Ok(Vec::new());
    };
    let Some(max_throw) = allowed_throws.iter().max().copied() else {
        return Ok(Vec::new());
    };
    let excluded_heights = (min_throw..=max_throw)
        .filter(|height| !allowed_throws.contains(height))
        .map(|height| Filter::NumberCount {
            numbers: vec![height],
            amount: 0,
            mode: CountMode::Exact,
        })
        .collect::<Vec<_>>();

    let mut base_filters = excluded_heights;
    if required_throw > 0 && required_count > 0 {
        base_filters.push(Filter::NumberCount {
            numbers: vec![required_throw],
            amount: required_count,
            mode: CountMode::AtLeast,
        });
    }
    if jugglers > 1 {
        base_filters.extend((0..jugglers).map(|juggler| Filter::LocallyValid {
            jugglers,
            juggler: juggler as i32,
        }));
    }
    let mut requests = Vec::new();
    for clubs in min_clubs..=max_clubs {
        let mut filters = base_filters.clone();
        if let Some(filter) = compile_advanced_filter(
            &advanced_filter,
            period,
            clubs,
            min_throw,
            max_throw,
            jugglers,
        )
        .map_err(|error| JsValue::from_str(&error))?
        {
            filters.push(filter);
        }
        requests.push(Request {
            config: Config {
                period,
                balls: clubs,
                min: min_throw,
                max: max_throw,
                limit: RESULTS_PER_CLUB_COUNT,
                timeout_ms: 5_000,
            },
            filter: (!filters.is_empty()).then_some(Filter::All { filters }),
        });
    }
    let request_json =
        serde_json::to_string(&requests).map_err(|error| JsValue::from_str(&error.to_string()))?;
    let promise = run_generator_worker(&request_json, request_id)?;
    let value = JsFuture::from(promise).await?;
    let rows: Vec<Vec<Vec<i32>>> = serde_wasm_bindgen::from_value(value)?;
    Ok(rows
        .into_iter()
        .zip(min_clubs..=max_clubs)
        .flat_map(|(club_rows, clubs)| {
            club_rows.into_iter().map(move |row| GeneratedPattern {
                notation: row.into_iter().map(siteswap_digit).collect(),
                clubs,
            })
        })
        .collect())
}

fn create_request_id() -> String {
    let mut bytes = [0u8; 16];
    if let Some(crypto) = web_sys::window().and_then(|window| window.crypto().ok()) {
        let _ = crypto.get_random_values_with_u8_array(&mut bytes);
    }
    bytes.iter().map(|byte| format!("{byte:02x}")).collect()
}

fn query_value(name: &str) -> Option<String> {
    let search = web_sys::window()?.location().search().ok()?;
    search.trim_start_matches('?').split('&').find_map(|pair| {
        let (key, value) = pair.split_once('=')?;
        if key == name {
            js_sys::decode_uri_component(&value.replace('+', " "))
                .ok()
                .and_then(|decoded| decoded.as_string())
        } else {
            None
        }
    })
}

fn query_number(name: &str, default: usize, min: usize, max: usize) -> usize {
    query_value(name)
        .and_then(|value| value.parse::<usize>().ok())
        .unwrap_or(default)
        .clamp(min, max)
}

fn update_shareable_url(options: ShareableUrlOptions<'_>) {
    let ShareableUrlOptions {
        period,
        jugglers,
        min_clubs,
        max_clubs,
        allowed_throws,
        required_throw,
        required_count,
        advanced_filter,
    } = options;
    let Some(window) = web_sys::window() else {
        return;
    };
    let Ok(path) = window.location().pathname() else {
        return;
    };
    let throws = allowed_throws
        .iter()
        .map(i32::to_string)
        .collect::<Vec<_>>()
        .join(",");
    let encoded_filter = js_sys::encode_uri_component(advanced_filter)
        .as_string()
        .unwrap_or_default();
    let filter_parameter = if encoded_filter.is_empty() {
        String::new()
    } else {
        format!("&filter={encoded_filter}")
    };
    let search = format!(
        "?period={period}&jugglers={jugglers}&minClubs={min_clubs}&maxClubs={max_clubs}&throws={throws}&requiredThrow={required_throw}&requiredCount={required_count}{filter_parameter}"
    );
    let Ok(history) = window.history() else {
        return;
    };
    let _ = history.replace_state_with_url(&JsValue::NULL, "", Some(&format!("{path}{search}")));
}

fn min_throw_height(allowed: &[i32]) -> i32 {
    allowed.iter().min().copied().unwrap_or(0)
}

fn max_throw_height(allowed: &[i32]) -> i32 {
    allowed.iter().max().copied().unwrap_or(0)
}

fn compile_advanced_filter(
    expression: &str,
    period: usize,
    clubs: i32,
    min_height: i32,
    max_height: i32,
    jugglers: usize,
) -> Result<Option<Filter>, String> {
    let expression = expression.trim();
    if expression.is_empty() {
        return Ok(None);
    }
    if expression.len() > 1000 {
        return Err("Filter expressions must be 1,000 characters or fewer.".into());
    }
    let parsed = parse(expression).map_err(|error| error.to_string())?;
    let validation = validate(&parsed);
    if !validation.is_valid {
        return Err(validation
            .errors
            .into_iter()
            .map(|error| error.message)
            .collect::<Vec<_>>()
            .join(" "));
    }
    compile(
        &parsed,
        CompileContext {
            period,
            balls: clubs,
            min_height,
            max_height,
            number_of_jugglers: Some(jugglers),
        },
    )
    .map(Some)
    .map_err(|error| error.to_string())
}

fn siteswap_digit(height: i32) -> char {
    char::from_digit(height as u32, 36).unwrap_or('?')
}

#[component]
fn PatternRow(pattern: GeneratedPattern) -> impl IntoView {
    let detail_href = format!("/details?s={}&n=1", pattern.notation);
    view! {
        <article class="pattern-card" role="listitem">
            <A href=detail_href>{pattern.notation}</A>
            <span>{format!("{} clubs", pattern.clubs)}</span>
        </article>
    }
}

#[cfg(test)]
mod tests {
    use super::{
        FilterBuilderNode, compile_advanced_filter, format_builder_args, group_filter_node,
        serialize_filter_node,
    };
    use leptos::prelude::*;
    use siteswaps_generator::{Config, Filter, Request, generate_request};

    #[test]
    fn compiles_nested_advanced_filters() {
        let filter = compile_advanced_filter(
            "minOcc([5,7],1) AND NOT hasZeros OR passes(2)",
            5,
            3,
            0,
            13,
            2,
        )
        .unwrap()
        .unwrap();
        assert!(
            matches!(filter, Filter::Any { filters } if matches!(filters[0], Filter::All { .. }) && matches!(filters[1], Filter::NumberOfPasses { amount: 2, jugglers: 2, .. }))
        );
    }

    #[test]
    fn rejects_invalid_advanced_filter_expressions() {
        let error = compile_advanced_filter("unknownFilter(2)", 5, 3, 0, 13, 2).unwrap_err();
        assert!(error.contains("Unknown function") || error.contains("Unbekannte Funktion"));
    }

    #[test]
    fn generated_results_obey_nested_advanced_filters() {
        let filter = compile_advanced_filter("exactOcc(3,1) AND NOT hasZeros", 5, 5, 2, 7, 2)
            .unwrap()
            .unwrap();
        let rows = generate_request(&Request {
            config: Config {
                period: 5,
                balls: 5,
                min: 2,
                max: 7,
                limit: 100,
                timeout_ms: 2_000,
            },
            filter: Some(filter),
        });
        assert!(!rows.is_empty(), "the filter fixture should have results");
        assert!(rows.iter().all(|row| {
            row.iter().filter(|height| **height == 3).count() == 1 && !row.contains(&0)
        }));
    }

    #[test]
    fn visual_builder_arguments_preserve_dsl_lists_and_parentheses() {
        assert_eq!(format_builder_args("3,1"), "(3,1)");
        assert_eq!(format_builder_args("([5,7],1)"), "([5,7],1)");
        assert_eq!(format_builder_args(" "), "");
        compile_advanced_filter(
            &format!("exactOcc{} AND NOT hasZeros", format_builder_args("3,1")),
            5,
            5,
            2,
            7,
            2,
        )
        .expect("builder output must be accepted by the DSL validator");
    }

    #[test]
    fn visual_builder_serializes_arbitrary_nested_groups() {
        let root = group_filter_node();
        let FilterBuilderNode::Group {
            children: root_children,
            ..
        } = &root
        else {
            unreachable!()
        };
        root_children.update(|items| {
            let FilterBuilderNode::Predicate {
                function,
                arguments,
                ..
            } = &items[0]
            else {
                unreachable!()
            };
            function.set("exactOcc".into());
            arguments.set("3,1".into());
            let nested = group_filter_node();
            let FilterBuilderNode::Group {
                operator, children, ..
            } = &nested
            else {
                unreachable!()
            };
            operator.set("OR".into());
            let FilterBuilderNode::Predicate {
                function, negated, ..
            } = &children.get_untracked()[0]
            else {
                unreachable!()
            };
            function.set("hasZeros".into());
            negated.set(true);
            let deeper = group_filter_node();
            let FilterBuilderNode::Group {
                negated,
                children: deeper_children,
                ..
            } = &deeper
            else {
                unreachable!()
            };
            negated.set(true);
            let FilterBuilderNode::Predicate { function, .. } = &deeper_children.get_untracked()[0]
            else {
                unreachable!()
            };
            function.set("hasZeros".into());
            children.update(|items| items.push(deeper));
            items.push(nested);
        });
        let expression = serialize_filter_node(&root);
        assert_eq!(
            expression,
            "(exactOcc(3,1) AND (NOT hasZeros OR NOT (hasZeros)))"
        );
        assert!(compile_advanced_filter(&expression, 5, 5, 2, 7, 2).is_ok());
    }
}
