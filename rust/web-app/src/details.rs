use crate::i18n::{text, use_locale};
use leptos::prelude::*;
use leptos_router::hooks::use_query_map;
use wasm_bindgen::{JsCast, closure::Closure};

#[derive(Clone, Debug, PartialEq)]
struct BeatAnalysis {
    beat: usize,
    throw: char,
    height: u32,
    landing_beat: usize,
}

#[derive(Clone, Debug, PartialEq)]
struct PatternAnalysis {
    notation: String,
    object_count: f64,
    beats: Vec<BeatAnalysis>,
    jugglers: Vec<JugglerAnalysis>,
    number_of_jugglers: usize,
}

#[derive(Clone, Debug, PartialEq)]
struct JugglerAnalysis {
    label: char,
    local_notation: String,
    average_objects: f64,
}

#[component]
pub fn DetailsPage() -> impl IntoView {
    let locale = use_locale();
    let show_throwing_hands = crate::settings::show_throwing_hands();
    let query = use_query_map();
    let analysis = Memo::new(move |_| {
        let query = query.get();
        let number_of_jugglers = query
            .get("n")
            .and_then(|value| value.parse::<usize>().ok())
            .filter(|value| (1..=20).contains(value))
            .unwrap_or(1);
        analyze_pattern_for_jugglers(query.get("s").unwrap_or_default(), number_of_jugglers)
    });

    view! {
        <section class="details-page" aria-labelledby="details-title">
            <p class="eyebrow">{text(locale, "Pattern analysis", "Musteranalyse")}</p>
            <h1 id="details-title">{text(locale, "Siteswap details", "Siteswap-Details")}</h1>
            {move || match analysis.get() {
                Ok(pattern) => view! {
                    <div class="details-content">
                        <div class="details-summary">
                            <strong class="details-notation">{pattern.notation.clone()}</strong>
                            <span>{if locale.is_german() { format!("{} Beats", pattern.beats.len()) } else { format!("{} beats", pattern.beats.len()) }}</span>
                            <span>{if locale.is_german() { format!("{} Objekte", format_number(pattern.object_count)) } else { format!("{} objects", format_number(pattern.object_count)) }}</span>
                        </div>
                        <div class="details-juggler-count" role="group" aria-label=move || if locale.is_german() { "Anzahl der Jongleure" } else { "Number of jugglers" }>
                            <span>{if locale.is_german() { format!("{} Jongleure", pattern.number_of_jugglers) } else { format!("{} jugglers", pattern.number_of_jugglers) }}</span>
                            {if pattern.number_of_jugglers > 1 {
                                view! { <a class="details-juggler-step" aria-label=move || if locale.is_german() { "Weniger Jongleure" } else { "Fewer jugglers" } href=format!("/details?s={}&n={}", pattern.notation, pattern.number_of_jugglers - 1)>"−"</a> }.into_any()
                            } else {
                                view! { <span class="details-juggler-step" aria-disabled="true">"−"</span> }.into_any()
                            }}
                            {if pattern.number_of_jugglers < 20 {
                                view! { <a class="details-juggler-step" aria-label=move || if locale.is_german() { "Mehr Jongleure" } else { "More jugglers" } href=format!("/details?s={}&n={}", pattern.notation, pattern.number_of_jugglers + 1)>"+"</a> }.into_any()
                            } else {
                                view! { <span class="details-juggler-step" aria-disabled="true">"+"</span> }.into_any()
                            }}
                        </div>
                        {(!pattern.jugglers.is_empty()).then(|| view! {
                            <section class="details-jugglers" aria-labelledby="details-jugglers-title">
                                <h2 id="details-jugglers-title">{text(locale, "Local pattern for each juggler", "Lokales Muster je Jongleur")}</h2>
                                <ul>
                                    {pattern.jugglers.iter().map(|juggler| view! {
                                        <li><strong>{format!("{}", juggler.label)}</strong><code>{juggler.local_notation.clone()}</code><span>{if locale.is_german() { format!("{} Objekte im Mittel", format_number(juggler.average_objects)) } else { format!("{} objects on average", format_number(juggler.average_objects)) }}</span></li>
                                    }).collect_view()}
                                </ul>
                            </section>
                        })}
                        <SiteswapAnimation pattern=pattern.clone() locale=locale />
                        <div class="details-table-wrap">
                            <table class="details-table">
                                <caption>{text(locale, "Throw and landing for each beat", "Wurf und Landung für jeden Beat")}</caption>
                                <thead>
                                    <tr><th scope="col">{text(locale, "Beat", "Beat")}</th><th scope="col">{text(locale, "Throw", "Wurf")}</th>{show_throwing_hands.then(|| view! { <th scope="col">{text(locale, "Hand", "Hand")}</th> })}<th scope="col">{text(locale, "Height", "Höhe")}</th><th scope="col">{text(locale, "Lands on beat", "Landet auf Beat")}</th></tr>
                                </thead>
                                <tbody>
                                    <For
                                        each=move || pattern.beats.clone()
                                        key=|beat| beat.beat
                                        let:beat
                                    >
                                        <tr>
                                            <th scope="row">{beat.beat + 1}</th>
                                            <td>{beat.throw.to_string()}</td>
                                            {show_throwing_hands.then(|| view! { <td>{if beat.beat % 2 == 0 { text(locale, "Right", "Rechts") } else { text(locale, "Left", "Links") }}</td> })}
                                            <td>{beat.height}</td>
                                            <td>{beat.landing_beat + 1}</td>
                                        </tr>
                                    </For>
                                </tbody>
                            </table>
                        </div>
                        <p class="details-note">{if pattern.number_of_jugglers > 1 { text(locale, "Local patterns show the throws assigned to each juggler. Passing destinations and Passist animation are not ported yet.", "Lokale Muster zeigen die jedem Jongleur zugeordneten Würfe. Passziele und Passist-Animation sind noch nicht portiert.") } else { text(locale, "This view analyzes one-person, synchronous numeric siteswaps. Passing notation and Passist animation are not ported yet.", "Diese Ansicht analysiert synchrone numerische Siteswaps für eine Person. Passnotation und Passist-Animation sind noch nicht portiert.") }}</p>
                    </div>
                }.into_any(),
                Err(message) => view! {
                    <p class="details-error" role="status">{if locale.is_german() { translate_error(&message) } else { message }}</p>
                }.into_any(),
            }}
            <a class="primary-link" href="/">{text(locale, "Back to generator", "Zurück zum Generator")}</a>
        </section>
    }
}

#[derive(Clone, Debug, PartialEq)]
struct FlightPosition {
    source: usize,
    cycle: usize,
    path: String,
    x: f64,
    y: f64,
    color: String,
}

#[component]
fn SiteswapAnimation(pattern: PatternAnalysis, locale: crate::i18n::Locale) -> impl IntoView {
    let period = pattern.beats.len().max(1);
    let frame_count = period * 4;
    let max_height = pattern
        .beats
        .iter()
        .map(|beat| beat.height)
        .max()
        .unwrap_or_default();
    let baseline = 96.0 + f64::from(max_height) * 1.2;
    let svg_height = baseline + 38.0;
    let (frame, set_frame) = signal(0usize);
    let (playing, set_playing) = signal(false);
    let interval_id = StoredValue::new_local(None::<i32>);
    let interval_callback = StoredValue::new_local(None::<Closure<dyn FnMut()>>);

    let stop = move || {
        set_playing.set(false);
        if let Some(id) = interval_id.try_update_value(Option::take).flatten() {
            if let Some(window) = web_sys::window() {
                window.clear_interval_with_handle(id);
            }
        }
        interval_callback.set_value(None);
    };

    let start = move || {
        if playing.get_untracked() {
            return;
        }
        let advance = move || {
            set_frame.update(|value| *value = (*value + 1) % frame_count);
        };
        let callback = Closure::wrap(Box::new(advance) as Box<dyn FnMut()>);
        let Some(window) = web_sys::window() else {
            return;
        };
        if let Ok(id) = window.set_interval_with_callback_and_timeout_and_arguments_0(
            callback.as_ref().unchecked_ref(),
            420,
        ) {
            interval_id.set_value(Some(id));
            interval_callback.set_value(Some(callback));
            set_playing.set(true);
        }
    };

    let stop_for_cleanup = stop;
    on_cleanup(move || stop_for_cleanup());

    let beats = pattern.beats.clone();
    let flight_beats = beats.clone();
    let positions = (0..period).collect::<Vec<_>>();
    let current_frame = move || frame.get();
    let step_back = move |_| {
        stop();
        set_frame.update(|value| *value = (*value + frame_count - 1) % frame_count);
    };
    let step_forward = move |_| {
        stop();
        set_frame.update(|value| *value = (*value + 1) % frame_count);
    };
    let restart = move |_| {
        stop();
        set_frame.set(0);
    };
    let toggle_playback = move |_| {
        if playing.get_untracked() {
            stop();
        } else {
            start();
        }
    };
    let slider_label = if locale.is_german() {
        "Animationsposition"
    } else {
        "Animation timeline"
    };
    let animation_label = if locale.is_german() {
        format!("Siteswap-Animation für {}", pattern.notation)
    } else {
        format!("Siteswap animation for {}", pattern.notation)
    };

    view! {
        <section class="details-animation" aria-label=move || if locale.is_german() { "Siteswap-Animation" } else { "Siteswap animation" }>
            <div class="details-animation-heading">
                <h2>{text(locale, "Object-flight preview", "Vorschau der Objektbahnen")}</h2>
                <span aria-live="polite">{move || {
                    let beat = frame.get() / 4 + 1;
                    let substep = frame.get() % 4;
                    if locale.is_german() {
                        format!("Beat {beat} · Viertelschritt {} von 4", substep + 1)
                    } else {
                        format!("Beat {beat} · quarter-step {} of 4", substep + 1)
                    }
                }}</span>
            </div>
            <svg
                class="details-animation-svg"
                role="img"
                aria-label=animation_label
                viewBox=move || format!("0 0 360 {}", svg_height)
                preserveAspectRatio="xMidYMid meet"
            >
                <line x1="20" x2="340" y1=baseline.to_string() y2=baseline.to_string() class="details-animation-baseline" />
                <For each=move || positions.clone() key=|beat| *beat let:beat>
                    <line
                        x1=move || beat_x(beat, period).to_string()
                        x2=move || beat_x(beat, period).to_string()
                        y1="16"
                        y2=baseline.to_string()
                        class="details-animation-beat-line"
                    />
                    <text x=move || beat_x(beat, period).to_string() y=move || (baseline + 26.0).to_string() text-anchor="middle" class="details-animation-beat-label">{beat + 1}</text>
                </For>
                <For
                    each=move || flight_positions(&flight_beats, current_frame(), baseline)
                    key=|flight| (flight.source, flight.cycle)
                    let:flight
                >
                    <path d=flight.path.clone() stroke=flight.color.clone() class="details-animation-flight" />
                    <circle cx=flight.x.to_string() cy=flight.y.to_string() r="8" fill=flight.color.clone() class="details-animation-ball" />
                </For>
            </svg>
            <div class="details-animation-controls" role="group" aria-label=move || if locale.is_german() { "Animationssteuerung" } else { "Animation controls" }>
                <button type="button" class="details-animation-button" aria-label=move || if locale.is_german() { "Einen Schritt zurück" } else { "Previous animation step" } on:click=step_back>{text(locale, "Previous", "Zurück")}</button>
                <button type="button" class="details-animation-button" aria-label=move || if playing.get() { if locale.is_german() { "Animation pausieren" } else { "Pause animation" } } else if locale.is_german() { "Animation abspielen" } else { "Play animation" } on:click=toggle_playback>{move || if playing.get() { text(locale, "Pause", "Pause") } else { text(locale, "Play", "Start") }}</button>
                <button type="button" class="details-animation-button" aria-label=move || if locale.is_german() { "Animation neu starten" } else { "Restart animation" } on:click=restart>{text(locale, "Restart", "Neu starten")}</button>
                <button type="button" class="details-animation-button" aria-label=move || if locale.is_german() { "Einen Schritt weiter" } else { "Next animation step" } on:click=step_forward>{text(locale, "Next", "Weiter")}</button>
            </div>
            <label class="details-animation-timeline" for="details-animation-frame">
                <span>{slider_label}</span>
                <input
                    id="details-animation-frame"
                    type="range"
                    min="0"
                    max=(frame_count - 1).to_string()
                    value=move || frame.get().to_string()
                    aria-label=slider_label
                    on:input=move |event| {
                        stop();
                        if let Ok(value) = event_target_value(&event).parse::<usize>() {
                            set_frame.set(value.min(frame_count - 1));
                        }
                    }
                />
            </label>
        </section>
    }
}

fn beat_x(beat: usize, period: usize) -> f64 {
    24.0 + (beat as f64 + 0.5) * 312.0 / period as f64
}

fn flight_positions(beats: &[BeatAnalysis], frame: usize, baseline: f64) -> Vec<FlightPosition> {
    let period = beats.len();
    if period == 0 {
        return Vec::new();
    }
    let time = frame as f64 / 4.0;
    let max_height = beats
        .iter()
        .map(|beat| beat.height)
        .max()
        .unwrap_or_default() as usize;
    let lookback = max_height / period + 1;
    let mut flights = Vec::new();
    for beat in beats {
        if beat.height == 0 {
            continue;
        }
        for cycle in 0..=lookback {
            let launch = beat.beat as isize - (cycle * period) as isize;
            let age = time - launch as f64;
            if age < 0.0 || age >= f64::from(beat.height) {
                continue;
            }
            let progress = age / f64::from(beat.height);
            let x1 = beat_x(beat.beat, period);
            let target = (beat.beat + beat.height as usize) % period;
            let x2 = beat_x(target, period);
            let arc_height = 18.0 + f64::from(beat.height) * 1.5;
            let control_y = baseline - arc_height * 2.0;
            let x = x1 + (x2 - x1) * progress;
            let y = baseline - 4.0 * arc_height * progress * (1.0 - progress);
            let color = format!("hsl({}, 66%, 42%)", (beat.beat * 47 + 264) % 360);
            flights.push(FlightPosition {
                source: beat.beat,
                cycle,
                path: format!(
                    "M{x1:.1},{baseline:.1} Q{:.1},{control_y:.1} {x2:.1},{baseline:.1}",
                    (x1 + x2) / 2.0
                ),
                x,
                y,
                color,
            });
        }
    }
    flights
}

fn translate_error(message: &str) -> String {
    if message.starts_with("Open this page") {
        return "Öffne diese Seite über ein erzeugtes Ergebnis oder gib ein Muster in der URL an."
            .into();
    }
    if let Some(symbol) = message.strip_prefix("Unsupported throw symbol: ") {
        return format!("Nicht unterstütztes Wurfzeichen: {symbol}");
    }
    if let Some((pattern, beat)) =
        message.split_once(" is not a valid siteswap: two throws land on beat ")
    {
        return format!("{pattern} ist kein gültiger Siteswap: Zwei Würfe landen auf Beat {beat}");
    }
    message.to_owned()
}

fn analyze_pattern_for_jugglers(
    notation: String,
    number_of_jugglers: usize,
) -> Result<PatternAnalysis, String> {
    let trimmed = notation.trim();
    if trimmed.is_empty() {
        return Err(
            "Open this page from a generated result or provide a pattern in the URL.".into(),
        );
    }

    let throws = trimmed
        .chars()
        .map(|symbol| {
            symbol
                .to_digit(36)
                .map(|height| (symbol, height))
                .ok_or_else(|| format!("Unsupported throw symbol: {symbol}"))
        })
        .collect::<Result<Vec<_>, _>>()?;
    let period = throws.len();
    let mut landings = vec![false; period];
    let mut beats = Vec::with_capacity(period);
    let mut sum = 0u64;

    for (beat, (symbol, height)) in throws.iter().copied().enumerate() {
        let landing_beat = (beat + height as usize) % period;
        if landings[landing_beat] {
            return Err(format!(
                "{trimmed} is not a valid siteswap: two throws land on beat {}.",
                landing_beat + 1
            ));
        }
        landings[landing_beat] = true;
        sum += height as u64;
        beats.push(BeatAnalysis {
            beat,
            throw: symbol,
            height,
            landing_beat,
        });
    }

    let siteswap =
        siteswaps_domain::Siteswap::try_parse(trimmed).map_err(|error| error.to_string())?;
    let jugglers = if number_of_jugglers > 1 {
        (0..number_of_jugglers)
            .map(|index| {
                let local = siteswap.get_local_siteswap(index as i32, number_of_jugglers as i32);
                JugglerAnalysis {
                    label: char::from(b'A' + index as u8),
                    local_notation: local.local_notation(),
                    average_objects: local.average(),
                }
            })
            .collect()
    } else {
        Vec::new()
    };

    Ok(PatternAnalysis {
        notation: trimmed.to_ascii_uppercase(),
        object_count: sum as f64 / period as f64,
        beats,
        jugglers,
        number_of_jugglers,
    })
}

fn format_number(value: f64) -> String {
    if value.fract() == 0.0 {
        format!("{value:.0}")
    } else {
        format!("{value:.2}")
    }
}

#[cfg(test)]
mod tests {
    use super::{analyze_pattern_for_jugglers, flight_positions};

    #[test]
    fn animation_tracks_the_three_objects_in_a_three_pattern() {
        let pattern = analyze_pattern_for_jugglers("3".into(), 1).unwrap();
        let flights = flight_positions(&pattern.beats, 0, 100.0);

        assert_eq!(flights.len(), 3);
    }

    #[test]
    fn object_moves_along_its_arc_between_beat_boundaries() {
        let pattern = analyze_pattern_for_jugglers("3".into(), 1).unwrap();
        let at_beat = flight_positions(&pattern.beats, 0, 100.0);
        let halfway_to_next_beat = flight_positions(&pattern.beats, 2, 100.0);

        assert!(halfway_to_next_beat[0].y < at_beat[0].y);
        assert_ne!(halfway_to_next_beat[0].path, "");
    }

    #[test]
    fn passing_details_split_global_throws_into_each_juggler_lane() {
        let pattern = super::analyze_pattern_for_jugglers("531".into(), 2).unwrap();

        assert_eq!(pattern.number_of_jugglers, 2);
        assert_eq!(pattern.jugglers.len(), 2);
        assert_eq!(pattern.jugglers[0].label, 'A');
        assert_eq!(pattern.jugglers[0].local_notation, "2.5 0.5 1.5");
        assert_eq!(pattern.jugglers[1].label, 'B');
        assert_eq!(pattern.jugglers[1].local_notation, "1.5 2.5 0.5");
        assert!(
            (pattern
                .jugglers
                .iter()
                .map(|juggler| juggler.average_objects)
                .sum::<f64>()
                - pattern.object_count)
                .abs()
                < 0.001
        );
    }
}
