use crate::i18n::{text, use_locale};
use leptos::prelude::*;
use siteswaps_domain::{DiagramSet, DiagramThrow, PassingDiagramBuilder};
use siteswaps_generator::{Config, Filter, Request, generate_request};
use std::collections::HashSet;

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
    let (feed_patterns, set_feed_patterns) = signal(None::<(Vec<i32>, Vec<i32>)>);
    let analysis = Memo::new(move |_| parse_feeder(&notation.get()));

    let load_pattern = move |event: web_sys::SubmitEvent| {
        event.prevent_default();
        let candidate = notation_input.get_untracked().trim().to_ascii_lowercase();
        match parse_feeder(&candidate) {
            Ok(throws) if throws.iter().filter(|throw| throw.height % 2 == 1).count() >= 2 => {
                let pass_count = throws.iter().filter(|throw| throw.height % 2 == 1).count();
                set_assignments.set(vec![None; throws.len()]);
                set_feed_patterns.set(None);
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
    let rotate_pattern = move |steps: isize| {
        let current = notation.get_untracked();
        let Ok(current_throws) = parse_feeder(&current) else {
            return;
        };
        let heights = current_throws
            .iter()
            .map(|throw| throw.height)
            .collect::<Vec<_>>();
        let current_assignments = assignments.get_untracked();
        let rotated_heights = rotate_values(&heights, steps);
        let rotated_assignments = rotate_values(&current_assignments, steps);
        let rotated_notation = rotated_heights
            .iter()
            .copied()
            .map(digit)
            .collect::<String>();
        set_notation_input.set(rotated_notation.clone());
        set_notation.set(rotated_notation);
        set_assignments.set(rotated_assignments);
        set_feed_patterns.set(None);
        set_message.set(if locale.is_german() {
            "Feederwürfe und Passzuweisungen wurden gemeinsam gedreht.".into()
        } else {
            "Feeder throws and pass assignments rotated together.".into()
        });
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
            <div class="feeding-rotation-controls" role="group" aria-label=move || if locale.is_german() { "Feedermuster drehen" } else { "Rotate feeder pattern" }>
                <button type="button" aria-label=move || if locale.is_german() { "Feedermuster einen Beat zurückdrehen" } else { "Rotate feeder back one beat" } on:click=move |_| rotate_pattern(-1)>{text(locale, "Rotate back", "Zurückdrehen")}</button>
                <button type="button" aria-label=move || if locale.is_german() { "Feedermuster einen Beat weiterdrehen" } else { "Rotate feeder forward one beat" } on:click=move |_| rotate_pattern(1)>{text(locale, "Rotate forward", "Weiterdrehen")}</button>
            </div>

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
                                                            <button type="button" class="feeding-role-button" class:selected=move || assignment() == Some(role_value) aria-label=format!("Assign beat {} to {label}", index + 1) aria-pressed=move || if assignment() == Some(role_value) { "true" } else { "false" } on:click=move |_| { set_assignments.update(|values| values[index] = Some(role_value)); set_feed_patterns.set(None); }>{role}</button>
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
                            let assignments_for_generation = selected.clone();
                            let throws_for_generation = throws.clone();
                            let assignments_for_diagram = selected.clone();
                            let throws_for_diagram = throws.clone();
                            view! {
                                <section class="feeding-preview" aria-live="polite" aria-label=move || if locale.is_german() { "Zusammenfassung der Feed-Zuweisung" } else { "Feed assignment summary" }>
                                    <h2>{text(locale, "Feed preview", "Feed-Vorschau")}</h2>
                                    <p>{if locale.is_german() { format!("A passt {} Beat(s) an B1 und {} Beat(s) an B2.", b1, b2) } else { format!("A passes {} beat(s) to B1 and {} beat(s) to B2.", b1, b2) }}</p>
                            {if complete {
                                view! {
                                    <button type="button" class="generate-button" on:click=move |_| {
                                        match generate_feed_patterns(&throws_for_generation, &assignments_for_generation) {
                                            Ok(patterns) => { set_feed_patterns.set(Some(patterns)); set_message.set(String::new()); }
                                            Err(error) => set_message.set(if locale.is_german() { format!("Feedee-Muster konnten nicht erzeugt werden: {error}") } else { format!("Could not generate fedee patterns: {error}") }),
                                        }
                                    }>{text(locale, "Generate fedee patterns", "Feedee-Muster erzeugen")}</button>
                                }.into_any()
                            } else { view! { <span></span> }.into_any() }}
                            {move || feed_patterns.get().map(|(b1_pattern, b2_pattern)| view! {
                                <>
                                    <div class="feeding-preview-row"><span>"B1 (fedee)"</span><span class="feeding-preview-chip">{format_pattern(&b1_pattern)}</span></div>
                                    <div class="feeding-preview-row"><span>"B2 (fedee)"</span><span class="feeding-preview-chip">{format_pattern(&b2_pattern)}</span></div>
                                    <StartingClubSummary
                                        feeder={throws_for_diagram.iter().map(|throw| throw.height as i32).collect::<Vec<_>>()}
                                        b1=b1_pattern.clone()
                                        b2=b2_pattern.clone()
                                        locale=locale
                                    />
                                    <p class="feeding-ready" role="status">{text(locale, "Both fedee patterns satisfy the assigned feeder interface.", "Beide Feedee-Muster erfüllen die zugewiesene Feeder-Schnittstelle.")}</p>
                                    {match build_feed_diagram(&throws_for_diagram, &assignments_for_diagram, &b1_pattern, &b2_pattern) {
                                        Ok(diagram) => view! { <CombinedFeedDiagram diagram=diagram /> }.into_any(),
                                        Err(error) => view! { <p class="feeding-feedback" role="status">{if locale.is_german() { format!("Feed-Diagramm nicht verfügbar: {error}") } else { format!("Feed diagram unavailable: {error}") }}</p> }.into_any(),
                                    }}
                                </>
                            })}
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

#[component]
fn StartingClubSummary(
    feeder: Vec<i32>,
    b1: Vec<i32>,
    b2: Vec<i32>,
    locale: crate::i18n::Locale,
) -> impl IntoView {
    let rows = [
        ("A", starting_clubs_for_juggler(&feeder, 0, 2)),
        ("B1", starting_clubs_for_juggler(&b1, 1, 2)),
        ("B2", starting_clubs_for_juggler(&b2, 1, 2)),
    ];
    view! {
        <section class="feeding-starting-clubs" aria-labelledby="feeding-clubs-title">
            <h3 id="feeding-clubs-title">{text(locale, "Starting clubs (left / right)", "Startkeulen (links / rechts)")}</h3>
            <dl>
                {rows.into_iter().map(|(role, clubs)| view! {
                    <div class="feeding-club-row">
                        <dt>{role}</dt>
                        <dd>{format!("{} / {}", clubs.left, clubs.right)}</dd>
                    </div>
                }).collect_view()}
            </dl>
        </section>
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
struct ClubHands {
    left: i32,
    right: i32,
}

/// Matches the C# StartingClubDistribution.ForJuggler passist simulation.
fn starting_clubs_for_juggler(
    heights: &[i32],
    juggler: usize,
    number_of_jugglers: usize,
) -> ClubHands {
    if heights.is_empty() || number_of_jugglers == 0 || juggler >= number_of_jugglers {
        return ClubHands::default();
    }

    let limb_count = number_of_jugglers * 2;
    let mut start_limbs = vec![0; limb_count];
    let mut scheduled_landings = HashSet::new();
    let mut missing = heights.iter().sum::<i32>() / heights.len() as i32;
    let mut beat = 0usize;
    while missing > 0 {
        let height = heights[beat % heights.len()];
        if height > 0 {
            if !scheduled_landings.contains(&beat) {
                start_limbs[beat % limb_count] += 1;
                missing -= 1;
            }
            scheduled_landings.insert(beat + height as usize);
        }
        beat += 1;
    }

    let mut result = ClubHands::default();
    for (limb, clubs) in start_limbs.into_iter().enumerate() {
        let limb_juggler = limb % number_of_jugglers;
        if limb_juggler != juggler {
            continue;
        }
        let is_right = if number_of_jugglers % 2 == 1 {
            limb % 2 == 0
        } else {
            limb < number_of_jugglers
        };
        if is_right {
            result.right += clubs;
        } else {
            result.left += clubs;
        }
    }
    result
}

#[component]
fn CombinedFeedDiagram(diagram: DiagramSet) -> impl IntoView {
    let locale = use_locale();
    let lane_views = ["A", "B1", "B2"].into_iter().enumerate().map(|(index, role)| {
        let center = 62.0 + index as f64 * 98.0;
        view! {
            <>
                <text class="feeding-diagram-lane-label" x="12" y=format!("{:.1}", center + 4.0)>{role}</text>
                <line class="feeding-diagram-lane" x1="72" x2="772" y1=format!("{:.1}", center - 13.0) y2=format!("{:.1}", center - 13.0) />
                <line class="feeding-diagram-lane" x1="72" x2="772" y1=format!("{:.1}", center + 13.0) y2=format!("{:.1}", center + 13.0) />
            </>
        }
    }).collect_view();
    let edges = diagram.causal_arrows.iter().enumerate().map(|(index, edge)| {
        let from_x = passing_diagram_x(edge.from.time, diagram.step_count);
        let to_x = passing_diagram_x(edge.to.time, diagram.step_count);
        let from_y = passing_diagram_y(&edge.from);
        let to_y = passing_diagram_y(&edge.to);
        let curve = if (from_y - to_y).abs() < 1.0 { 20.0 } else { 0.0 };
        let path = format!(
            "M {from_x:.1} {from_y:.1} Q {:.1} {:.1} {to_x:.1} {to_y:.1}",
            (from_x + to_x) / 2.0,
            (from_y + to_y) / 2.0 - curve
        );
        view! { <path class="feeding-diagram-causal-edge" data-edge-index=index d=path marker-end="url(#feeding-arrowhead)" /> }
    }).collect_view();
    let nodes = diagram.throws.iter().map(|throw| {
        let x = passing_diagram_x(throw.time, diagram.step_count);
        let y = passing_diagram_y(throw);
        let height = diagram.height_of(throw).unwrap_or(0);
        let label = siteswaps_domain::transform_height(height).unwrap_or('?').to_string();
        view! {
            <g class="feeding-diagram-throw-node" data-juggler=throw.hand.person.name.clone() data-time=throw.time>
                <circle cx=format!("{x:.1}") cy=format!("{y:.1}") r="12" />
                <text x=format!("{x:.1}") y=format!("{:.1}", y + 4.0) text-anchor="middle">{label}</text>
            </g>
        }
    }).collect_view();
    view! {
        <section class="feeding-combined-diagram" aria-labelledby="feeding-diagram-title">
            <h3 id="feeding-diagram-title">{text(locale, "Combined passing diagram", "Kombiniertes Passdiagramm")}</h3>
            <p class="field-hint">{text(locale, "Causal connections between feeder A and both fedees.", "Kausale Verbindungen zwischen Feeder A und beiden Fedees.")}</p>
            <div class="diagram-svg-scroll" role="region" tabindex="0" aria-label=move || if locale.is_german() { "Feeddiagramm horizontal scrollen" } else { "Combined feed diagram, scroll horizontally" }>
                <svg class="feeding-diagram-svg" viewBox="0 0 790 320" role="img" aria-label=move || if locale.is_german() { "Kombiniertes Kausaldiagramm mit drei Jongleuren" } else { "Combined causal diagram for three jugglers" }>
                    <defs><marker id="feeding-arrowhead" markerWidth="10" markerHeight="10" refX="8" refY="3" orient="auto"><path d="M0 0 L0 6 L9 3 z" /></marker></defs>
                    {lane_views}
                    {edges}
                    {nodes}
                </svg>
            </div>
        </section>
    }
}

fn build_feed_diagram(
    feeder: &[FeedThrow],
    assignments: &[Option<&str>],
    b1: &[i32],
    b2: &[i32],
) -> Result<DiagramSet, String> {
    if feeder.is_empty()
        || assignments.len() != feeder.len()
        || b1.len() != feeder.len()
        || b2.len() != feeder.len()
    {
        return Err("The feeder and both fedee patterns must have the same period.".into());
    }
    let period = feeder.len();
    let time_zones = [0, 1, 1];
    let local_rows: [Vec<i32>; 3] = [
        (0..period)
            .map(|beat| feeder[(beat * 2) % period].height as i32)
            .collect(),
        (0..period)
            .map(|beat| b1[(1 + beat * 2) % period])
            .collect(),
        (0..period)
            .map(|beat| b2[(1 + beat * 2) % period])
            .collect(),
    ];
    let mut targets = vec![vec![0usize; period]; 3];
    for beat in 0..period {
        let global_beat = (beat * 2) % period;
        let feeder_height = local_rows[0][beat];
        targets[0][beat] = if feeder_height % 2 == 0 {
            0
        } else {
            match assignments[global_beat] {
                Some("B1") => 1,
                Some("B2") => 2,
                _ => {
                    return Err(
                        "Every feeder pass must be assigned before showing the diagram.".into(),
                    );
                }
            }
        };
        for (person, row) in local_rows.iter().enumerate().skip(1) {
            targets[person][beat] = if row[beat] % 2 == 0 { person } else { 0 };
        }
    }
    PassingDiagramBuilder::build(&time_zones, &local_rows, &targets)
        .map_err(|error| error.to_string())
}

fn passing_diagram_x(time: f64, step_count: usize) -> f64 {
    let wrapped = time.rem_euclid(step_count.max(1) as f64);
    80.0 + wrapped / step_count.max(1) as f64 * 690.0
}

fn passing_diagram_y(throw: &DiagramThrow) -> f64 {
    let person_index = match throw.hand.person.name.as_str() {
        "B" => 1,
        "C" => 2,
        _ => 0,
    };
    let center = 62.0 + person_index as f64 * 98.0;
    center + if throw.hand.name == "R" { -13.0 } else { 13.0 }
}

fn generate_feed_patterns(
    feeder: &[FeedThrow],
    assignments: &[Option<&str>],
) -> Result<(Vec<i32>, Vec<i32>), String> {
    if feeder.is_empty() || assignments.len() != feeder.len() {
        return Err(
            "Feeder interface and pass assignments must have the same nonzero period.".into(),
        );
    }
    let pass_beats = feeder
        .iter()
        .enumerate()
        .filter(|(index, throw)| throw.height % 2 == 1 && assignments[*index].is_some())
        .count();
    let has_b1 = feeder
        .iter()
        .enumerate()
        .any(|(index, throw)| throw.height % 2 == 1 && assignments[index] == Some("B1"));
    let has_b2 = feeder
        .iter()
        .enumerate()
        .any(|(index, throw)| throw.height % 2 == 1 && assignments[index] == Some("B2"));
    let expected_passes = feeder.iter().filter(|throw| throw.height % 2 == 1).count();
    if pass_beats != expected_passes || !has_b1 || !has_b2 {
        return Err("Assign every feeder pass to both B1 and B2 first.".into());
    }

    let balls = feeder.iter().map(|throw| throw.height as i32).sum::<i32>() / feeder.len() as i32;
    let mut landing = vec![vec![-1]; feeder.len()];
    for throw in feeder.iter().filter(|throw| throw.height % 2 == 0) {
        landing[throw.landing] = vec![-3];
    }
    let b1 = generate_fedee_role(feeder, assignments, "B1", balls, &landing)?;
    let mut b2_landing = landing;
    for (index, height) in b1
        .iter()
        .enumerate()
        .filter(|(_, height)| **height % 2 != 0)
    {
        let beat = (index + *height as usize) % feeder.len();
        b2_landing[beat] = vec![-3];
    }
    let b2 = generate_fedee_role(feeder, assignments, "B2", balls, &b2_landing)?;
    Ok((b1, b2))
}

fn generate_fedee_role(
    feeder: &[FeedThrow],
    assignments: &[Option<&str>],
    role: &str,
    balls: i32,
    landing: &[Vec<i32>],
) -> Result<Vec<i32>, String> {
    let throws: Vec<Vec<i32>> = feeder
        .iter()
        .enumerate()
        .map(|(index, throw)| {
            if throw.height % 2 == 1 && assignments[index] == Some(role) {
                vec![-2]
            } else {
                vec![-3]
            }
        })
        .collect();
    let nearby_ball_counts = [balls, balls - 1, balls + 1, balls - 2, balls + 2]
        .into_iter()
        .filter(|count| (1..=13).contains(count));
    for candidate_balls in nearby_ball_counts {
        let request = Request {
            config: Config {
                period: feeder.len(),
                balls: candidate_balls,
                min: 0,
                max: 13,
                limit: 1,
                timeout_ms: 300,
            },
            filter: Some(Filter::Interface {
                landing: landing.to_vec(),
                throws: Some(throws.clone()),
                jugglers: 2,
                allow_rotation: false,
            }),
        };
        if let Some(pattern) = generate_request(&request).into_iter().next() {
            return Ok(pattern);
        }
    }
    Err(format!(
        "no valid {role} local patterns match this interface"
    ))
}

fn format_pattern(heights: &[i32]) -> String {
    heights
        .iter()
        .map(|height| char::from_digit(*height as u32, 36).unwrap_or('?'))
        .collect()
}

fn rotate_values<T: Clone>(values: &[T], steps: isize) -> Vec<T> {
    if values.is_empty() {
        return Vec::new();
    }
    let period = values.len() as isize;
    let offset = steps.rem_euclid(period) as usize;
    (0..values.len())
        .map(|index| values[(index + offset) % values.len()].clone())
        .collect()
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
    use super::{
        ClubHands, build_feed_diagram, generate_feed_patterns, parse_feeder, rotate_values,
        starting_clubs_for_juggler,
    };

    #[test]
    fn rotation_matches_csharp_left_rotation_and_keeps_assignments_aligned() {
        let throws = [7, 5, 6];
        let assignments = [Some("B1"), Some("B2"), None];
        assert_eq!(rotate_values(&throws, 1), [5, 6, 7]);
        assert_eq!(
            rotate_values(&assignments, 1),
            [Some("B2"), None, Some("B1")]
        );
        assert_eq!(rotate_values(&rotate_values(&throws, 1), -1), throws);
        assert_eq!(
            rotate_values(&rotate_values(&assignments, 1), -1),
            assignments
        );
    }

    #[test]
    fn starting_club_distribution_matches_csharp_78627_golden() {
        let heights = [7, 8, 6, 2, 7];
        assert_eq!(
            starting_clubs_for_juggler(&heights, 0, 2),
            ClubHands { left: 2, right: 2 }
        );
        assert_eq!(
            starting_clubs_for_juggler(&heights, 1, 2),
            ClubHands { left: 1, right: 1 }
        );
    }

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

    #[test]
    fn builds_three_person_causal_diagram_for_the_assigned_passes() {
        let feeder = parse_feeder("756").unwrap();
        let assignments = [Some("B1"), Some("B2"), None];
        let (b1, b2) = generate_feed_patterns(&feeder, &assignments).unwrap();
        let diagram = build_feed_diagram(&feeder, &assignments, &b1, &b2).unwrap();

        assert_eq!(diagram.jugglers.len(), 3);
        assert!(!diagram.throws.is_empty());
        let feeder_targets = diagram
            .causal_arrows
            .iter()
            .filter(|edge| edge.from.hand.person.name == "A")
            .map(|edge| edge.to.hand.person.name.as_str())
            .collect::<std::collections::HashSet<_>>();
        assert!(feeder_targets.contains("B"));
        assert!(feeder_targets.contains("C"));

        for edge in &diagram.causal_arrows {
            let height = diagram.height_of(&edge.from).unwrap();
            let from = edge.from.hand.person.name.as_str();
            let to = edge.to.hand.person.name.as_str();
            if height % 2 == 1 {
                assert!(match from {
                    "A" => to == "B" || to == "C",
                    "B" | "C" => to == "A",
                    _ => false,
                });
            }
        }
    }

    #[test]
    fn generates_both_fedee_patterns_matching_feeder_assignments() {
        let feeder = parse_feeder("756").unwrap();
        let patterns = generate_feed_patterns(&feeder, &[Some("B1"), Some("B2"), None]).unwrap();
        for (role, pattern) in [("B1", &patterns.0), ("B2", &patterns.1)] {
            assert_eq!(pattern.len(), feeder.len());
            assert!(pattern.iter().enumerate().all(|(index, height)| {
                (height % 2 != 0)
                    == (feeder[index].height % 2 == 1
                        && [Some("B1"), Some("B2"), None][index] == Some(role))
            }));
        }
    }
}
