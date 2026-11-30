use leptos::prelude::*;
use leptos::task::spawn_local;
use leptos_router::components::A;
use siteswaps_generator::{Config, CountMode, Filter, Request};
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::JsFuture;

const MAX_THROW: i32 = 13;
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

#[component]
pub fn WizardPage() -> impl IntoView {
    let (period, set_period) = signal(5usize);
    let (min_clubs, set_min_clubs) = signal(5i32);
    let (max_clubs, set_max_clubs) = signal(7i32);
    let (allowed_throws, set_allowed_throws) = signal((2..=MAX_THROW).collect::<Vec<_>>());
    let (generating, set_generating) = signal(false);
    let (has_generated, set_has_generated) = signal(false);
    let (results, set_results) = signal(Vec::<GeneratedPattern>::new());
    let (active_request, set_active_request) = signal(None::<String>);

    let submit = move |event: web_sys::SubmitEvent| {
        event.prevent_default();
        let period = period.get_untracked().clamp(1, MAX_PERIOD);
        let min_clubs = min_clubs.get_untracked().clamp(2, MAX_CLUBS);
        let max_clubs = max_clubs.get_untracked().clamp(min_clubs, MAX_CLUBS);
        let allowed = allowed_throws.get_untracked();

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
            match generate_patterns(period, min_clubs, max_clubs, &allowed, &request_id).await {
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
                <p class="eyebrow">"Siteswap tools"</p>
                <div class="wizard-title-row">
                    <h1 id="wizard-title">"Siteswap Generator"</h1>
                    <HelpIcon id="generator-help" label="About the generator" text="Choose a period, club range, and allowed throw heights." />
                </div>
            </header>

            <form class="generator-form" on:submit=submit>
                <div class="generator-fields">
                    <label class="number-field">
                        <span>"Period"</span>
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
                        <span>"Minimum clubs"</span>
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
                        <span>"Maximum clubs"</span>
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
                        "Allowed throw heights"
                        <HelpIcon id="throw-help" label="Help for allowed throw heights" text="Select one or more heights from 0 to 13." />
                    </legend>
                    <div class="throw-grid">
                        {(0..=MAX_THROW).map(|height| {
                            let notation = siteswap_digit(height);
                            view! {
                                <button
                                    type="button"
                                    class="throw-chip"
                                    class:selected=move || allowed_throws.get().contains(&height)
                                    aria-label=format!("Allow throw {notation}")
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

                <button class="generate-button" type="submit" disabled=move || generating.get()>
                    {move || if generating.get() { "Generating…" } else { "Generate siteswaps" }}
                </button>
            </form>

            <section class="generator-results" aria-labelledby="results-title" aria-busy=move || if generating.get() { "true" } else { "false" }>
                <div class="results-header">
                    <h2 id="results-title">"Results"</h2>
                    {move || if has_generated.get() && !generating.get() {
                        view! { <span class="result-count">{format!("{} patterns", results.get().len())}</span> }.into_any()
                    } else {
                        view! { <span class="result-count">"Set your inputs and generate."</span> }.into_any()
                    }}
                </div>
                {move || if generating.get() {
                    view! {
                        <p class="generation-status" role="status" aria-live="polite">"Generating siteswaps…"</p>
                    }.into_any()
                } else if has_generated.get() && results.get().is_empty() {
                    view! {
                        <p class="empty-results" role="status">"No matching patterns. Try more throw heights or a shorter period."</p>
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

#[component]
fn HelpIcon(id: &'static str, label: &'static str, text: &'static str) -> impl IntoView {
    let (expanded, set_expanded) = signal(false);
    view! {
        <span class="inline-help">
            <button
                type="button"
                class="info-icon"
                aria-label=label
                aria-controls=id
                aria-expanded=move || if expanded.get() { "true" } else { "false" }
                on:click=move |_| set_expanded.update(|value| *value = !*value)
            >
                <span aria-hidden="true">"i"</span>
            </button>
            <span id=id class="inline-help-text" hidden=move || !expanded.get()>{text}</span>
        </span>
    }
}

async fn generate_patterns(
    period: usize,
    min_clubs: i32,
    max_clubs: i32,
    allowed_throws: &[i32],
    request_id: &str,
) -> Result<Vec<GeneratedPattern>, JsValue> {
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

    let filter = if excluded_heights.is_empty() {
        None
    } else {
        Some(Filter::All {
            filters: excluded_heights,
        })
    };

    let mut requests = Vec::new();
    for clubs in min_clubs..=max_clubs {
        requests.push(Request {
            config: Config {
                period,
                balls: clubs,
                min: min_throw,
                max: max_throw,
                limit: RESULTS_PER_CLUB_COUNT,
                timeout_ms: 5_000,
            },
            filter: filter.clone(),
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
