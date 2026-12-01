use crate::i18n::{text, use_locale};
use leptos::prelude::*;
use siteswaps_domain::PassingDiagramBuilder;

const MAX_THROW: u32 = 35;
const MAX_PERIOD: usize = 16;

#[component]
pub fn SiteswapLabPage() -> impl IntoView {
    let locale = use_locale();
    let (throws, set_throws) = signal(vec![5u32, 3, 1]);
    let (passing_mode, set_passing_mode) = signal(false);
    let (passing_throws, set_passing_throws) = signal(vec![vec![3u32; 3], vec![3u32; 3]]);
    let (passing_targets, set_passing_targets) = signal(vec![vec![1usize; 3], vec![0usize; 3]]);
    let notation = Memo::new(move |_| {
        throws
            .get()
            .iter()
            .map(|height| digit(*height))
            .collect::<String>()
    });
    let valid = Memo::new(move |_| is_valid(&throws.get()));
    let at_capacity = Memo::new(move |_| throws.get().len() >= MAX_PERIOD);
    let passing_analysis =
        Memo::new(move |_| validate_passing_pattern(&passing_throws.get(), &passing_targets.get()));

    view! {
        <section class="lab-page" aria-labelledby="lab-title">
            <p class="eyebrow">{text(locale, "Pattern workspace", "Musterwerkstatt")}</p>
            <h1 id="lab-title">{text(locale, "Siteswap Lab", "Siteswap-Labor")}</h1>

            <div class="lab-config" aria-label=move || if locale.is_german() { "Editor-Modus" } else { "Editor mode" }>
                <button type="button" class="wizard-chip" aria-pressed=move || if !passing_mode.get() { "true" } else { "false" } on:click=move |_| set_passing_mode.set(false)>{text(locale, "Vanilla", "Vanilla")}</button>
                <button type="button" class="wizard-chip" aria-pressed=move || if passing_mode.get() { "true" } else { "false" } on:click=move |_| set_passing_mode.set(true)>{text(locale, "Two-person passing", "Zweipersonen-Passing")}</button>
            </div>

            {move || if passing_mode.get() {
                view! {
                    <section class="lab-passing-editor" aria-label=move || if locale.is_german() { "Zweipersonen-Passing-Muster bearbeiten" } else { "Edit two-person passing pattern" }>
                        <p class="field-hint">{text(locale, "Edit each juggler's throws and choose who catches each throw. The Rust passing-domain builder checks landing compatibility and reports the club counts.", "Bearbeite die Würfe jedes Jongleurs und wähle, wer sie fängt. Der Rust-Passing-Builder prüft Landungen und zeigt die Keulenzahlen an.")}</p>
                        <For each=move || beat_indices(passing_throws.get().len()) key=|person| *person let:person>
                            <section class="lab-passing-person" aria-label=move || if locale.is_german() { format!("Jongleur {}", person_name(person)) } else { format!("Juggler {}", person_name(person)) }>
                                <h2>{person_name(person)}</h2>
                                <div class="lab-beat-grid" aria-label=move || if locale.is_german() { format!("Würfe von Jongleur {}", person_name(person)) } else { format!("Juggler {} throws", person_name(person)) }>
                                    <For each=move || beat_indices(passing_throws.with(|rows| rows[person].len())) key=|beat| *beat let:beat>
                                        <article class="lab-beat-card">
                                            <span class="lab-beat-number">{if locale.is_german() { format!("Beat {}", beat + 1) } else { format!("Beat {}", beat + 1) }}</span>
                                            <strong class="lab-beat-throw">{move || passing_throws.with(|rows| digit(rows[person][beat]))}</strong>
                                            <div class="lab-beat-actions">
                                                <button type="button" aria-label=move || if locale.is_german() { format!("Wurf von {} an Beat {} verringern", person_name(person), beat + 1) } else { format!("Decrease {} throw at beat {}", person_name(person), beat + 1) } disabled=move || passing_throws.with(|rows| rows[person][beat] == 0) on:click=move |_| set_passing_throws.update(|rows| rows[person][beat] = rows[person][beat].saturating_sub(1))>"−"</button>
                                                <button type="button" aria-label=move || if locale.is_german() { format!("Wurf von {} an Beat {} erhöhen", person_name(person), beat + 1) } else { format!("Increase {} throw at beat {}", person_name(person), beat + 1) } disabled=move || passing_throws.with(|rows| rows[person][beat] == MAX_THROW) on:click=move |_| set_passing_throws.update(|rows| rows[person][beat] = (rows[person][beat] + 1).min(MAX_THROW))>"+"</button>
                                                <label class="settings-control">
                                                    <span>{text(locale, "Target", "Ziel")}</span>
                                                    <select prop:value=move || passing_targets.with(|rows| rows[person][beat].to_string()) on:change=move |event| {
                                                        if let Ok(target) = event_target_value(&event).parse::<usize>() {
                                                            set_passing_targets.update(|rows| rows[person][beat] = target.min(1));
                                                        }
                                                    }>
                                                        <option value="0">"A"</option>
                                                        <option value="1">"B"</option>
                                                    </select>
                                                </label>
                                                <span class="lab-landing-label">{move || passing_throws.with(|rows| if locale.is_german() { format!("Landet auf Beat {} bei {}", (beat + rows[person][beat] as usize) % rows[person].len() + 1, person_name(passing_targets.get()[person][beat])) } else { format!("Lands on beat {} with {}", (beat + rows[person][beat] as usize) % rows[person].len() + 1, person_name(passing_targets.get()[person][beat])) })}</span>
                                            </div>
                                        </article>
                                    </For>
                                </div>
                            </section>
                        </For>
                        <div class="lab-beat-actions">
                            <button type="button" class="generate-button" disabled=move || passing_throws.with(|rows| rows[0].len() >= MAX_PERIOD) on:click=move |_| {
                                set_passing_throws.update(|rows| rows.iter_mut().for_each(|row| row.push(3)));
                                set_passing_targets.update(|rows| { rows[0].push(1); rows[1].push(0); });
                            }>{text(locale, "Add beat", "Beat hinzufügen")}</button>
                            <button type="button" class="wizard-chip" disabled=move || passing_throws.with(|rows| rows[0].len() <= 1) on:click=move |_| {
                                set_passing_throws.update(|rows| rows.iter_mut().for_each(|row| { row.pop(); }));
                                set_passing_targets.update(|rows| rows.iter_mut().for_each(|row| { row.pop(); }));
                            }>{text(locale, "Remove last beat", "Letzten Beat entfernen")}</button>
                        </div>
                        {move || match passing_analysis.get() {
                            Ok(club_counts) => view! {
                                <p class="lab-status" role="status" aria-live="polite">{if locale.is_german() { format!("Gültiges Passing-Muster · {} Keulen bei A · {} Keulen bei B", club_counts[0], club_counts[1]) } else { format!("Valid passing pattern · {} clubs with A · {} clubs with B", club_counts[0], club_counts[1]) }}</p>
                            }.into_any(),
                            Err(error) => view! { <p class="lab-status" role="alert">{translate_passing_error(&error, locale.is_german())}</p> }.into_any(),
                        }}
                    </section>
                }.into_any()
            } else {
                view! {
                    <>

            <div class="lab-pattern-summary">
                <span class="lab-notation" aria-live="polite">{move || notation.get()}</span>
                <span class="lab-status" role="status" aria-live="polite">
                    {move || if valid.get() { if locale.is_german() { "Gültiger Siteswap" } else { "Valid siteswap" } } else if locale.is_german() { "Landungskollision" } else { "Landing collision" }}
                </span>
                <a class="lab-details-link" href=move || format!("/details?s={}", notation.get())>{text(locale, "Analyze pattern", "Muster analysieren")}</a>
            </div>

            <div class="lab-beat-grid" aria-label=move || if locale.is_german() { "Wurf für jeden Beat bearbeiten" } else { "Edit throw for each beat" }>
                <For
                    each=move || beat_indices(throws.get().len())
                    key=|beat| *beat
                    let:beat
                >
                    <div class="lab-beat-card">
                        <span class="lab-beat-number">{if locale.is_german() { format!("Beat {}", beat + 1) } else { format!("Beat {}", beat + 1) }}</span>
                        <strong class="lab-beat-throw">{move || throws.with(|values| digit(values[beat]))}</strong>
                        <div class="lab-beat-actions">
                            <button
                                type="button"
                                aria-label=move || if locale.is_german() { format!("Wurf an Beat {} verringern", beat + 1) } else { format!("Decrease throw at beat {}", beat + 1) }
                                disabled=move || throws.with(|values| values[beat] == 0)
                                on:click=move |_| set_throws.update(|values| values[beat] = values[beat].saturating_sub(1))
                            >"−"</button>
                            <button
                                type="button"
                                aria-label=move || if locale.is_german() { format!("Wurf an Beat {} erhöhen", beat + 1) } else { format!("Increase throw at beat {}", beat + 1) }
                                disabled=move || throws.with(|values| values[beat] == MAX_THROW)
                                on:click=move |_| set_throws.update(|values| values[beat] = (values[beat] + 1).min(MAX_THROW))
                            >"+"</button>
                            <button
                                type="button"
                                class="lab-remove-beat"
                                aria-label=move || if locale.is_german() { format!("Beat {} entfernen", beat + 1) } else { format!("Remove beat {}", beat + 1) }
                                disabled=move || throws.get().len() <= 1
                                on:click=move |_| set_throws.update(|values| { if values.len() > 1 { values.remove(beat); } })
                            >{text(locale, "Remove", "Entfernen")}</button>
                        </div>
                    </div>
                </For>
            </div>

            <button
                type="button"
                class="generate-button lab-add-beat"
                disabled=move || at_capacity.get()
                on:click=move |_| set_throws.update(add_beat)
            >{text(locale, "Add beat", "Beat hinzufügen")}</button>
                    </>
                }.into_any()
            }}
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

fn person_name(person: usize) -> char {
    char::from(b'A' + person as u8)
}

fn validate_passing_pattern(
    throws: &[Vec<u32>],
    targets: &[Vec<usize>],
) -> Result<Vec<i32>, String> {
    let heights: Vec<Vec<i32>> = throws
        .iter()
        .map(|row| row.iter().map(|height| *height as i32).collect())
        .collect();
    let zones = vec![0; heights.len()];
    PassingDiagramBuilder::build(&zones, &heights, targets)
        .map(|diagram| {
            ["A", "B"]
                .iter()
                .map(|name| {
                    diagram
                        .start_props
                        .get(*name)
                        .map(|props| props.left + props.right)
                        .unwrap_or_default()
                })
                .collect()
        })
        .map_err(|error| error.to_string())
}

fn translate_passing_error(error: &str, german: bool) -> String {
    if error.contains("not a permutation") {
        if german {
            "Landungskollision: Jeder Beat muss genau einen ankommenden Wurf haben.".into()
        } else {
            "Landing collision: every beat must have exactly one incoming throw.".into()
        }
    } else {
        error.to_string()
    }
}

#[cfg(test)]
mod passing_tests {
    use super::validate_passing_pattern;

    #[test]
    fn validates_two_person_passing_editor_pattern_with_rust_domain() {
        let clubs = validate_passing_pattern(
            &[vec![3, 3, 3], vec![3, 3, 3]],
            &[vec![1, 1, 1], vec![0, 0, 0]],
        )
        .unwrap();
        assert_eq!(clubs.len(), 2);
        assert_eq!(clubs.iter().sum::<i32>(), 6);
    }

    #[test]
    fn reports_invalid_passing_landings_from_domain_builder() {
        let error =
            validate_passing_pattern(&[vec![3, 3], vec![3, 3, 3]], &[vec![1, 1], vec![0, 0, 0]])
                .unwrap_err();
        assert!(!error.is_empty());
    }
}
