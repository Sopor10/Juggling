use leptos::prelude::*;
use leptos_router::components::A;

const MAX_THROW: u32 = 35;
const MAX_PERIOD: usize = 16;

#[component]
pub fn SiteswapLabPage() -> impl IntoView {
    let (throws, set_throws) = signal(vec![5u32, 3, 1]);
    let notation = Memo::new(move |_| {
        throws.get().iter().map(|height| digit(*height)).collect::<String>()
    });
    let valid = Memo::new(move |_| is_valid(&throws.get()));

    view! {
        <section class="lab-page" aria-labelledby="lab-title">
            <p class="eyebrow">"Pattern workspace"</p>
            <h1 id="lab-title">"Siteswap Lab"</h1>

            <div class="lab-pattern-summary">
                <span class="lab-notation" aria-live="polite">{move || notation.get()}</span>
                <span class:lab-valid=move || valid.get() class:lab-invalid=move || !valid.get() role="status" aria-live="polite">
                    {move || if valid.get() { "Valid siteswap" } else { "Landing collision" }}
                </span>
                <A class="lab-details-link" href=move || format!("/details?s={}", notation.get())>"Analyze pattern"</A>
            </div>

            <div class="lab-beat-grid" aria-label="Edit throw for each beat">
                <For
                    each=move || throws.get().into_iter().enumerate().collect::<Vec<_>>()
                    key=|(beat, _)| *beat
                    let:item
                >
                    <div class="lab-beat-card">
                        <span class="lab-beat-number">{format!("Beat {}", item.0 + 1)}</span>
                        <strong class="lab-beat-throw">{digit(item.1)}</strong>
                        <div class="lab-beat-actions">
                            <button
                                type="button"
                                aria-label=format!("Decrease throw at beat {}", item.0 + 1)
                                disabled=item.1 == 0
                                on:click=move |_| set_throws.update(|values| values[item.0] = values[item.0].saturating_sub(1))
                            >"−"</button>
                            <button
                                type="button"
                                aria-label=format!("Increase throw at beat {}", item.0 + 1)
                                disabled=item.1 == MAX_THROW
                                on:click=move |_| set_throws.update(|values| values[item.0] = (values[item.0] + 1).min(MAX_THROW))
                            >"+"</button>
                            <button
                                type="button"
                                class="lab-remove-beat"
                                aria-label=format!("Remove beat {}", item.0 + 1)
                                disabled=move || throws.get().len() <= 1
                                on:click=move |_| set_throws.update(|values| { if values.len() > 1 { values.remove(item.0); } })
                            >"Remove"</button>
                        </div>
                    </div>
                </For>
            </div>

            <button
                type="button"
                class="generate-button lab-add-beat"
                disabled=move || throws.get().len() >= MAX_PERIOD
                on:click=move |_| set_throws.update(|values| { if values.len() < MAX_PERIOD { values.push(0); } })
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

fn digit(height: u32) -> char {
    char::from_digit(height, 36).unwrap_or('?').to_ascii_uppercase()
}
