use leptos::prelude::*;

const MAX_THROW: u32 = 35;
const MAX_PERIOD: usize = 16;

#[component]
pub fn SiteswapLabPage() -> impl IntoView {
    let (throws, set_throws) = signal(vec![5u32, 3, 1]);
    let notation = Memo::new(move |_| {
        throws
            .get()
            .iter()
            .map(|height| digit(*height))
            .collect::<String>()
    });
    let valid = Memo::new(move |_| is_valid(&throws.get()));
    let at_capacity = Memo::new(move |_| throws.get().len() >= MAX_PERIOD);

    view! {
        <section class="lab-page" aria-labelledby="lab-title">
            <p class="eyebrow">"Pattern workspace"</p>
            <h1 id="lab-title">"Siteswap Lab"</h1>

            <div class="lab-pattern-summary">
                <span class="lab-notation" aria-live="polite">{move || notation.get()}</span>
                <span class="lab-status" role="status" aria-live="polite">
                    {move || if valid.get() { "Valid siteswap" } else { "Landing collision" }}
                </span>
                <a class="lab-details-link" href=move || format!("/details?s={}", notation.get())>"Analyze pattern"</a>
            </div>

            <div class="lab-beat-grid" aria-label="Edit throw for each beat">
                <For
                    each=move || beat_indices(throws.get().len())
                    key=|beat| *beat
                    let:beat
                >
                    <div class="lab-beat-card">
                        <span class="lab-beat-number">{format!("Beat {}", beat + 1)}</span>
                        <strong class="lab-beat-throw">{move || throws.with(|values| digit(values[beat]))}</strong>
                        <div class="lab-beat-actions">
                            <button
                                type="button"
                                aria-label=format!("Decrease throw at beat {}", beat + 1)
                                disabled=move || throws.with(|values| values[beat] == 0)
                                on:click=move |_| set_throws.update(|values| values[beat] = values[beat].saturating_sub(1))
                            >"−"</button>
                            <button
                                type="button"
                                aria-label=format!("Increase throw at beat {}", beat + 1)
                                disabled=move || throws.with(|values| values[beat] == MAX_THROW)
                                on:click=move |_| set_throws.update(|values| values[beat] = (values[beat] + 1).min(MAX_THROW))
                            >"+"</button>
                            <button
                                type="button"
                                class="lab-remove-beat"
                                aria-label=format!("Remove beat {}", beat + 1)
                                disabled=move || throws.get().len() <= 1
                                on:click=move |_| set_throws.update(|values| { if values.len() > 1 { values.remove(beat); } })
                            >"Remove"</button>
                        </div>
                    </div>
                </For>
            </div>

            <button
                type="button"
                class="generate-button lab-add-beat"
                disabled=move || at_capacity.get()
                on:click=move |_| set_throws.update(add_beat)
            >"Add beat"</button>
        </section>
    }
}

fn is_valid(throws: &[u32]) -> bool {
    if throws.is_empty() {
        return false;
    }
    let mut landings = vec![false; throws.len()];
    throws.iter().enumerate().all(|(beat, height)| {
        let landing = (beat + *height as usize) % throws.len();
        if landings[landing] {
            false
        } else {
            landings[landing] = true;
            true
        }
    })
}

fn beat_indices(count: usize) -> Vec<usize> {
    (0..count).collect()
}

fn add_beat(throws: &mut Vec<u32>) {
    if throws.len() < MAX_PERIOD {
        throws.push(0);
    }
}

fn digit(height: u32) -> char {
    char::from_digit(height, 36)
        .unwrap_or('?')
        .to_ascii_uppercase()
}
