use crate::i18n::{text, use_locale};
use leptos::prelude::*;

#[derive(Clone, Debug, PartialEq)]
struct FeedThrow {
    height: u32,
    landing: usize,
}

#[component]
pub fn FeedingPage() -> impl IntoView {
    let locale = use_locale();
    let (notation_input, set_notation_input) = signal("756".to_string());
    let (notation, set_notation) = signal("756".to_string());
    let (assignments, set_assignments) = signal(vec![Some("B1"), Some("B2"), None]);
    let (message, set_message) = signal(String::new());
    let analysis = Memo::new(move |_| parse_feeder(&notation.get()));

    let load_pattern = move |event: web_sys::SubmitEvent| {
        event.prevent_default();
        let candidate = notation_input.get_untracked().trim().to_ascii_lowercase();
        match parse_feeder(&candidate) {
            Ok(throws) if throws.iter().filter(|throw| throw.height % 2 == 1).count() >= 2 => {
                let pass_count = throws.iter().filter(|throw| throw.height % 2 == 1).count();
                set_assignments.set(vec![None; throws.len()]);
                set_notation.set(candidate);
                set_message.set(if locale.is_german() {
                    format!("{pass_count} Pässe geladen. Weise jeden Pass B1 oder B2 zu.")
                } else {
                    format!("Loaded {pass_count} passes. Assign each pass to B1 or B2.")
                });
            }
            Ok(_) => set_message.set(
                if locale.is_german() {
                    "Ein Feedermuster benötigt mindestens zwei Pässe mit ungerader Höhe."
                } else {
                    "A feeder pattern needs at least two odd-height passes."
                }
                .into(),
            ),
            Err(error) => set_message.set(error),
        }
    };

    view! {
        <section class="feeding-page" aria-labelledby="feeding-title">
            <p class="eyebrow">{text(locale, "Three-person pattern planning", "Dreipersonen-Musterplanung")}</p>
            <h1 id="feeding-title">"Feeding"</h1>
            <p class="feeding-lead">{text(locale, "Enter a valid two-person siteswap for feeder A. Odd throws pass to a partner; even throws stay with A. Assign every pass to one of the two fedees to preview the feed.", "Gib einen gültigen Zweipersonen-Siteswap für Feeder A ein. Ungerade Würfe gehen an einen Partner; gerade Würfe bleiben bei A. Weise jeden Pass einem der beiden Fedees zu, um die Formation vorzuschauen.")}</p>

            <form class="feeding-pattern-form" on:submit=load_pattern>
                <label class="settings-control" for="feeder-pattern">
                    <span>{text(locale, "Feeder siteswap", "Feeder-Siteswap")}</span>
                    <input id="feeder-pattern" aria-label=move || if locale.is_german() { "Feeder-Siteswap" } else { "Feeder siteswap" } value=move || notation_input.get() on:input=move |event| set_notation_input.set(event_target_value(&event)) />
                </label>
                <button class="generate-button" type="submit">{text(locale, "Load feeder pattern", "Feedermuster laden")}</button>
            </form>

            {move || if !message.get().is_empty() {
                view! { <p class="feeding-feedback" role="status">{message.get()}</p> }.into_any()
            } else { view! { <p class="feeding-feedback" role="status"></p> }.into_any() }}

            {move || match analysis.get() {
                Ok(throws) => view! {
                    <div class="feeding-pattern-summary">
                        <div class="lab-pattern-summary">
                            <span class="lab-notation">{notation.get()}</span>
                            <span class="lab-status">{text(locale, "Feeder A · valid landing pattern", "Feeder A · gültiges Landungsmuster")}</span>
                        </div>
                        <h2>{text(locale, "Assign passes", "Pässe zuweisen")}</h2>
                        <p class="field-hint">{text(locale, "Each throw lands on the beat shown. Every pass must be assigned, and both B1 and B2 need at least one pass.", "Jeder Wurf landet auf dem angezeigten Beat. Weise jeden Pass zu; sowohl B1 als auch B2 benötigen mindestens einen Pass.")}</p>
                        <div class="feeding-beat-grid" role="list" aria-label=move || if locale.is_german() { "Feederwürfe und Passzuweisungen" } else { "Feeder throws and pass assignments" }>
                            {throws.iter().enumerate().map(|(index, throw)| {
                                let pass = throw.height % 2 == 1;
                                let assignment = move || assignments.get().get(index).copied().flatten();
                                view! {
                                    <article class="feeding-beat-card" role="listitem">
                                        <span class="lab-beat-number">{format!("Beat {}", index + 1)}</span>
                                        <strong class="feeding-throw-digit">{digit(throw.height)}</strong>
                                        <span class="feeding-landing">{if locale.is_german() { format!("Landet auf Beat {}", throw.landing + 1) } else { format!("Lands on beat {}", throw.landing + 1) }}</span>
                                        {if pass {
                                            view! {
                                                <div class="feeding-assignments" role="group" aria-label=move || if locale.is_german() { format!("Passpartner für Beat {}", index + 1) } else { format!("Pass partner for beat {}", index + 1) }>
                                                    {[
                                                        ("B1", if locale.is_german() { "Fedee B1" } else { "Fedee B1" }),
                                                        ("B2", if locale.is_german() { "Fedee B2" } else { "Fedee B2" }),
                                                    ].into_iter().map(|(role, label)| {
                                                        let role_value = role;
                                                        view! {
                                                            <button type="button" class="feeding-role-button" class:selected=move || assignment() == Some(role_value) aria-label=format!("Assign beat {} to {label}", index + 1) aria-pressed=move || if assignment() == Some(role_value) { "true" } else { "false" } on:click=move |_| set_assignments.update(|values| values[index] = Some(role_value))>{role}</button>
                                                        }
                                                    }).collect_view()}
                                                </div>
                                            }.into_any()
                                        } else {
                                            view! { <span class="feeding-self-label">{text(locale, "Self throw", "Eigenwurf")}</span> }.into_any()
                                        }}
                                    </article>
                                }
                            }).collect_view()}
                        </div>
                        {move || {
                            let selected = assignments.get();
                            let b1 = selected.iter().filter(|role| **role == Some("B1")).count();
                            let b2 = selected.iter().filter(|role| **role == Some("B2")).count();
                            let pass_count = throws.iter().filter(|throw| throw.height % 2 == 1).count();
                            let complete = b1 + b2 == pass_count && b1 > 0 && b2 > 0;
                            view! {
                                <section class="feeding-preview" aria-live="polite" aria-label=move || if locale.is_german() { "Zusammenfassung der Feed-Zuweisung" } else { "Feed assignment summary" }>
                                    <h2>{text(locale, "Feed preview", "Feed-Vorschau")}</h2>
                                    <p>{if locale.is_german() { format!("A passt {} Beat(s) an B1 und {} Beat(s) an B2.", b1, b2) } else { format!("A passes {} beat(s) to B1 and {} beat(s) to B2.", b1, b2) }}</p>
                                    {if complete {
                                        view! { <p class="feeding-ready" role="status">{text(locale, "Assignments complete: both fedees receive passes.", "Zuweisung vollständig: Beide Fedees erhalten Pässe.")}</p> }.into_any()
                                    } else {
                                        view! { <p class="feeding-incomplete" role="status">{text(locale, "Assign every pass to both fedees to complete this feed plan.", "Weise jedem Fedee mindestens einen Pass zu, um den Feedplan abzuschließen.")}</p> }.into_any()
                                    }}
                                    <div class="feeding-preview-row">
                                        <span>{text(locale, "A (feeder)", "A (Feeder)")}</span>
                                        {throws.iter().enumerate().map(|(index, throw)| {
                                            let role = selected.get(index).copied().flatten();
                                            let text = if throw.height % 2 == 0 { if locale.is_german() { "Selbst" } else { "Self" } } else { role.unwrap_or(if locale.is_german() { "Nicht zugewiesen" } else { "Unassigned" }) };
                                            view! { <span class="feeding-preview-chip">{format!("{} → {}", digit(throw.height), text)}</span> }
                                        }).collect_view()}
                                    </div>
                                </section>
                            }
                        }}
                    </div>
                }.into_any(),
                Err(error) => view! { <p class="feeding-feedback" role="alert">{if locale.is_german() { translate_feeding_error(&error) } else { error }}</p> }.into_any(),
            }}
        </section>
    }
}

fn translate_feeding_error(message: &str) -> String {
    if message == "Enter a feeder siteswap." {
        return "Gib einen Feeder-Siteswap ein.".into();
    }
    if message == "Feeder period must be 64 beats or fewer." {
        return "Die Feeder-Periode darf höchstens 64 Beats lang sein.".into();
    }
    if let Some(beat) = message.strip_prefix("This pattern has a landing collision on beat ") {
        return format!("Dieses Muster hat eine Landungskollision auf Beat {beat}");
    }
    if let Some(symbol) = message.strip_prefix("Unsupported throw symbol: ") {
        return format!("Nicht unterstütztes Wurfzeichen: {symbol}");
    }
    message.to_owned()
}

fn parse_feeder(notation: &str) -> Result<Vec<FeedThrow>, String> {
    if notation.is_empty() {
        return Err("Enter a feeder siteswap.".into());
    }
    let heights = notation
        .chars()
        .map(|symbol| {
            if symbol.is_ascii_digit() {
                symbol.to_digit(10)
            } else if symbol.is_ascii_lowercase() {
                Some(symbol as u32 - b'a' as u32 + 10)
            } else {
                None
            }
            .ok_or_else(|| format!("Unsupported throw symbol: {symbol}"))
        })
        .collect::<Result<Vec<_>, _>>()?;
    if heights.len() > 64 {
        return Err("Feeder period must be 64 beats or fewer.".into());
    }
    let period = heights.len();
    let mut landings = vec![false; period];
    let mut throws = Vec::with_capacity(period);
    for (beat, height) in heights.into_iter().enumerate() {
        let landing = (beat + height as usize) % period;
        if landings[landing] {
            return Err(format!(
                "This pattern has a landing collision on beat {}.",
                landing + 1
            ));
        }
        landings[landing] = true;
        throws.push(FeedThrow { height, landing });
    }
    Ok(throws)
}

fn digit(height: u32) -> char {
    char::from_digit(height, 36).unwrap_or('?')
}

#[cfg(test)]
mod tests {
    use super::parse_feeder;

    #[test]
    fn parses_three_person_feed_fixture_and_returns_landings() {
        let throws = parse_feeder("756").unwrap();
        assert_eq!(
            throws.iter().map(|throw| throw.landing).collect::<Vec<_>>(),
            [1, 0, 2]
        );
        assert_eq!(
            throws.iter().filter(|throw| throw.height % 2 == 1).count(),
            2
        );
    }

    #[test]
    fn rejects_feeder_landings_that_collide() {
        assert!(parse_feeder("43").unwrap_err().contains("collision"));
    }
}
