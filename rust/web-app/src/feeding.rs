use leptos::prelude::*;

#[derive(Clone, Debug, PartialEq)]
struct FeedThrow {
    height: u32,
    landing: usize,
}

#[component]
pub fn FeedingPage() -> impl IntoView {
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
                set_message.set(format!(
                    "Loaded {pass_count} passes. Assign each pass to B1 or B2."
                ));
            }
            Ok(_) => {
                set_message.set("A feeder pattern needs at least two odd-height passes.".into())
            }
            Err(error) => set_message.set(error),
        }
    };

    view! {
        <section class="feeding-page" aria-labelledby="feeding-title">
            <p class="eyebrow">"Three-person pattern planning"</p>
            <h1 id="feeding-title">"Feeding"</h1>
            <p class="feeding-lead">"Enter a valid two-person siteswap for feeder A. Odd throws pass to a partner; even throws stay with A. Assign every pass to one of the two fedees to preview the feed."</p>

            <form class="feeding-pattern-form" on:submit=load_pattern>
                <label class="settings-control" for="feeder-pattern">
                    <span>"Feeder siteswap"</span>
                    <input id="feeder-pattern" aria-label="Feeder siteswap" value=move || notation_input.get() on:input=move |event| set_notation_input.set(event_target_value(&event)) />
                </label>
                <button class="generate-button" type="submit">"Load feeder pattern"</button>
            </form>

            {move || if !message.get().is_empty() {
                view! { <p class="feeding-feedback" role="status">{message.get()}</p> }.into_any()
            } else { view! { <p class="feeding-feedback" role="status"></p> }.into_any() }}

            {move || match analysis.get() {
                Ok(throws) => view! {
                    <div class="feeding-pattern-summary">
                        <div class="lab-pattern-summary">
                            <span class="lab-notation">{notation.get()}</span>
                            <span class="lab-status">"Feeder A · valid landing pattern"</span>
                        </div>
                        <h2>"Assign passes"</h2>
                        <p class="field-hint">"Each throw lands on the beat shown. Every pass must be assigned, and both B1 and B2 need at least one pass."</p>
                        <div class="feeding-beat-grid" role="list" aria-label="Feeder throws and pass assignments">
                            {throws.iter().enumerate().map(|(index, throw)| {
                                let pass = throw.height % 2 == 1;
                                let assignment = move || assignments.get().get(index).copied().flatten();
                                view! {
                                    <article class="feeding-beat-card" role="listitem">
                                        <span class="lab-beat-number">{format!("Beat {}", index + 1)}</span>
                                        <strong class="feeding-throw-digit">{digit(throw.height)}</strong>
                                        <span class="feeding-landing">{format!("Lands on beat {}", throw.landing + 1)}</span>
                                        {if pass {
                                            view! {
                                                <div class="feeding-assignments" role="group" aria-label=format!("Pass partner for beat {}", index + 1)>
                                                    {[
                                                        ("B1", "Fedee B1"),
                                                        ("B2", "Fedee B2"),
                                                    ].into_iter().map(|(role, label)| {
                                                        let role_value = role;
                                                        view! {
                                                            <button type="button" class="feeding-role-button" class:selected=move || assignment() == Some(role_value) aria-label=format!("Assign beat {} to {label}", index + 1) aria-pressed=move || if assignment() == Some(role_value) { "true" } else { "false" } on:click=move |_| set_assignments.update(|values| values[index] = Some(role_value))>{role}</button>
                                                        }
                                                    }).collect_view()}
                                                </div>
                                            }.into_any()
                                        } else {
                                            view! { <span class="feeding-self-label">"Self throw"</span> }.into_any()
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
                                <section class="feeding-preview" aria-live="polite" aria-label="Feed assignment summary">
                                    <h2>"Feed preview"</h2>
                                    <p>{format!("A passes {} beat(s) to B1 and {} beat(s) to B2.", b1, b2)}</p>
                                    {if complete {
                                        view! { <p class="feeding-ready" role="status">"Assignments complete: both fedees receive passes."</p> }.into_any()
                                    } else {
                                        view! { <p class="feeding-incomplete" role="status">"Assign every pass to both fedees to complete this feed plan."</p> }.into_any()
                                    }}
                                    <div class="feeding-preview-row">
                                        <span>"A (feeder)"</span>
                                        {throws.iter().enumerate().map(|(index, throw)| {
                                            let role = selected.get(index).copied().flatten();
                                            let text = if throw.height % 2 == 0 { "Self" } else { role.unwrap_or("Unassigned") };
                                            view! { <span class="feeding-preview-chip">{format!("{} → {}", digit(throw.height), text)}</span> }
                                        }).collect_view()}
                                    </div>
                                </section>
                            }
                        }}
                    </div>
                }.into_any(),
                Err(error) => view! { <p class="feeding-feedback" role="alert">{error}</p> }.into_any(),
            }}
        </section>
    }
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
