use leptos::prelude::*;
use leptos_router::hooks::use_query_map;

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
}

#[component]
pub fn DetailsPage() -> impl IntoView {
    let query = use_query_map();
    let analysis = Memo::new(move |_| analyze_pattern(query.get().get("s").unwrap_or_default()));

    view! {
        <section class="details-page" aria-labelledby="details-title">
            <p class="eyebrow">"Pattern analysis"</p>
            <h1 id="details-title">"Siteswap details"</h1>
            {move || match analysis.get() {
                Ok(pattern) => view! {
                    <div class="details-content">
                        <div class="details-summary">
                            <strong class="details-notation">{pattern.notation.clone()}</strong>
                            <span>{format!("{} beats", pattern.beats.len())}</span>
                            <span>{format!("{} objects", format_number(pattern.object_count))}</span>
                        </div>
                        <div class="details-table-wrap">
                            <table class="details-table">
                                <caption>"Throw and landing for each beat"</caption>
                                <thead>
                                    <tr><th scope="col">"Beat"</th><th scope="col">"Throw"</th><th scope="col">"Height"</th><th scope="col">"Lands on beat"</th></tr>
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
                                            <td>{beat.height}</td>
                                            <td>{beat.landing_beat + 1}</td>
                                        </tr>
                                    </For>
                                </tbody>
                            </table>
                        </div>
                        <p class="details-note">"This view analyzes one-person, synchronous numeric siteswaps. Passing notation and animation are not ported yet."</p>
                    </div>
                }.into_any(),
                Err(message) => view! {
                    <p class="details-error" role="status">{message}</p>
                }.into_any(),
            }}
            <a class="primary-link" href="/">"Back to generator"</a>
        </section>
    }
}

fn analyze_pattern(notation: String) -> Result<PatternAnalysis, String> {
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

    Ok(PatternAnalysis {
        notation: trimmed.to_ascii_uppercase(),
        object_count: sum as f64 / period as f64,
        beats,
    })
}

fn format_number(value: f64) -> String {
    if value.fract() == 0.0 {
        format!("{value:.0}")
    } else {
        format!("{value:.2}")
    }
}
