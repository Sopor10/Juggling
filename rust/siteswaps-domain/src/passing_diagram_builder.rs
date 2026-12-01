use crate::{DiagramArrow, DiagramSet, DiagramThrow, Hand, Person, StartProps};
use std::collections::HashMap;
use std::fmt::{Display, Formatter};

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum PassingDiagramError {
    EmptyJugglers,
    MismatchedJugglerCounts,
    EmptyPeriod,
    UnequalPeriods,
    NegativeTimeZone,
    InvalidTarget(usize),
    NegativeHeight,
    IncompatibleLanding { person: usize, beat: usize },
    NoPositiveThrows,
    InvalidCausalGraph(String),
}
impl Display for PassingDiagramError {
    fn fmt(&self, f: &mut Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::EmptyJugglers => f.write_str("time zones, heights, and targets must describe a non-empty set of jugglers"),
            Self::MismatchedJugglerCounts => f.write_str("time zones, heights, and targets must describe the same set of jugglers"),
            Self::EmptyPeriod => f.write_str("every juggler must have a non-empty number of beats"),
            Self::UnequalPeriods => f.write_str("every juggler must have the same number of beats"),
            Self::NegativeTimeZone => f.write_str("time zones cannot be negative"),
            Self::InvalidTarget(target) => write!(f, "throw target {target} is not a known juggler"),
            Self::NegativeHeight => f.write_str("throw heights cannot be negative"),
            Self::IncompatibleLanding { person, beat } => write!(f, "throw from juggler {person} at beat {beat} cannot land in the selected juggler's time zone"),
            Self::NoPositiveThrows => f.write_str("the pattern must contain at least one positive-height throw"),
            Self::InvalidCausalGraph(message) => f.write_str(message),
        }
    }
}
impl std::error::Error for PassingDiagramError {}

/// Builds the non-editor event model for phased person-to-person passing patterns.
pub struct PassingDiagramBuilder;
impl PassingDiagramBuilder {
    pub fn build(
        time_zones: &[i32],
        heights: &[Vec<i32>],
        targets: &[Vec<usize>],
    ) -> Result<DiagramSet, PassingDiagramError> {
        validate(time_zones, heights, targets)?;
        let count = time_zones.len();
        let mut distinct: Vec<i32> = time_zones.to_vec();
        distinct.sort_unstable();
        distinct.dedup();
        let stretch = distinct.len().max(1);
        let normalized: Vec<usize> = time_zones
            .iter()
            .map(|zone| distinct.binary_search(zone).unwrap())
            .collect();
        let period = heights[0].len();
        let pattern_period = if period.is_multiple_of(2) {
            period
        } else {
            period * 2
        };
        let jugglers: Vec<Person> = (0..count)
            .map(|i| Person::new(((b'A' + i as u8) as char).to_string()))
            .collect();
        let hands: Vec<Hand> = jugglers
            .iter()
            .flat_map(|person| {
                [
                    Hand::new("R", person.clone()),
                    Hand::new("L", person.clone()),
                ]
            })
            .collect();

        let mut entries: Vec<(DiagramThrow, i32)> = Vec::new();
        for person in 0..count {
            for beat in 0..pattern_period {
                let height = heights[person][beat % period];
                if height == 0 {
                    continue;
                }
                let target_person = targets[person][beat % period];
                let zone = normalized[person];
                let landing_zone = (zone + height as usize) % stretch;
                if landing_zone != normalized[target_person] {
                    return Err(PassingDiagramError::IncompatibleLanding { person, beat });
                }
                let landing_local_beat = beat
                    + (zone as i32 + height - normalized[target_person] as i32) as usize / stretch;
                let from_limb = person * 2 + beat % 2;
                let to_limb = target_person * 2 + landing_local_beat % 2;
                let time = (beat * stretch + zone) as f64;
                entries.push((
                    DiagramThrow {
                        hand: hands[from_limb].clone(),
                        time,
                        to_limb: Some(to_limb),
                        orbit_index: -1,
                    },
                    height,
                ));
            }
        }
        if entries.is_empty() {
            return Err(PassingDiagramError::NoPositiveThrows);
        }

        let mut causal_arrows = Vec::with_capacity(entries.len());
        let mut ladder_arrows = Vec::with_capacity(entries.len());
        for (node, height) in &entries {
            let to_limb = node.to_limb.ok_or_else(|| {
                PassingDiagramError::InvalidCausalGraph(
                    "every throw must identify its destination limb".into(),
                )
            })?;
            let to_hand = hands[to_limb].clone();
            let causal_step = *height - 2 * stretch as i32;
            causal_arrows.push(DiagramArrow {
                from: node.clone(),
                to: DiagramThrow {
                    hand: to_hand.clone(),
                    time: node.time + causal_step as f64,
                    to_limb: None,
                    orbit_index: -1,
                },
                step: causal_step,
                to_juggler: to_hand.person.clone(),
                orbit_index: -1,
            });
            ladder_arrows.push(DiagramArrow {
                from: node.clone(),
                to: DiagramThrow {
                    hand: to_hand.clone(),
                    time: node.time + *height as f64,
                    to_limb: None,
                    orbit_index: -1,
                },
                step: *height,
                to_juggler: to_hand.person,
                orbit_index: -1,
            });
        }
        let step_count = pattern_period * stretch;
        let limb_permutation = (0..count * 2)
            .map(|limb| limb / 2 * 2 + (limb % 2 + pattern_period % 2) % 2)
            .collect();
        let durations: HashMap<String, f64> = jugglers
            .iter()
            .map(|p| (p.name.clone(), stretch as f64))
            .collect();
        let mut diagram = DiagramSet {
            hands,
            jugglers,
            throws: entries.into_iter().map(|(node, _)| node).collect(),
            causal_arrows,
            ladder_arrows,
            time_stretch_factor: stretch as f64,
            step_count,
            limb_permutation,
            start_props: HashMap::new(),
            juggler_beat_durations: durations,
        };
        diagram.throws.sort_by(|a, b| a.time.total_cmp(&b.time));
        diagram.start_props = calculate_start_props(&diagram)?;
        Ok(diagram)
    }
}

fn validate(
    zones: &[i32],
    heights: &[Vec<i32>],
    targets: &[Vec<usize>],
) -> Result<(), PassingDiagramError> {
    if zones.is_empty() {
        return Err(PassingDiagramError::EmptyJugglers);
    }
    if heights.len() != zones.len() || targets.len() != zones.len() {
        return Err(PassingDiagramError::MismatchedJugglerCounts);
    }
    let period = heights[0].len();
    if period == 0 {
        return Err(PassingDiagramError::EmptyPeriod);
    }
    if heights.iter().any(|row| row.len() != period)
        || targets.iter().any(|row| row.len() != period)
    {
        return Err(PassingDiagramError::UnequalPeriods);
    }
    if zones.iter().any(|zone| *zone < 0) {
        return Err(PassingDiagramError::NegativeTimeZone);
    }
    if let Some(target) = targets
        .iter()
        .flatten()
        .find(|target| **target >= zones.len())
    {
        return Err(PassingDiagramError::InvalidTarget(*target));
    }
    if heights.iter().flatten().any(|height| *height < 0) {
        return Err(PassingDiagramError::NegativeHeight);
    }
    Ok(())
}

fn node_key(node: &DiagramThrow) -> (u64, String, String) {
    (
        node.time.to_bits(),
        node.hand.person.name.clone(),
        node.hand.name.clone(),
    )
}
fn hand_key(hand: &Hand) -> (String, String) {
    (hand.person.name.clone(), hand.name.clone())
}
fn calculate_start_props(
    diagram: &DiagramSet,
) -> Result<HashMap<String, StartProps>, PassingDiagramError> {
    let mut counts: HashMap<String, StartProps> = diagram
        .jugglers
        .iter()
        .map(|p| (p.name.clone(), StartProps::default()))
        .collect();
    let positive: Vec<&DiagramThrow> = diagram
        .throws
        .iter()
        .filter(|node| diagram.height_of(node).unwrap_or(0) > 0)
        .collect();
    if positive.is_empty() {
        return Ok(counts);
    }
    let period = diagram.step_count as f64;
    let hand_period = 2.0 * diagram.time_stretch_factor;
    let outgoing: HashMap<_, _> = diagram
        .causal_arrows
        .iter()
        .map(|arrow| (node_key(&arrow.from), arrow))
        .collect();
    let mut by_hand: HashMap<(String, String), Vec<(usize, &DiagramThrow)>> = HashMap::new();
    for (i, node) in positive.iter().enumerate() {
        by_hand
            .entry(hand_key(&node.hand))
            .or_default()
            .push((i, node));
    }
    let mut successor = vec![0; positive.len()];
    let mut shifts = vec![0_i64; positive.len()];
    for (i, node) in positive.iter().enumerate() {
        let arrow = outgoing.get(&node_key(node)).ok_or_else(|| {
            PassingDiagramError::InvalidCausalGraph(format!(
                "throw at {} has no causal target",
                node.time
            ))
        })?;
        let candidates = by_hand.get(&hand_key(&arrow.to.hand)).ok_or_else(|| {
            PassingDiagramError::InvalidCausalGraph(format!(
                "no positive throw on landing hand {}/{}",
                arrow.to.hand.person.name, arrow.to.hand.name
            ))
        })?;
        let landing_time = arrow.to.time + hand_period;
        let mut choices: Vec<(usize, i64, f64)> = candidates
            .iter()
            .map(|(index, candidate)| {
                let shift = (((landing_time - candidate.time) / period).ceil() as i64).max(0);
                (*index, shift, candidate.time + shift as f64 * period)
            })
            .collect();
        choices.sort_by(|a, b| a.2.total_cmp(&b.2));
        let next = choices.first().ok_or_else(|| {
            PassingDiagramError::InvalidCausalGraph("missing next throw on target hand".into())
        })?;
        if choices.iter().filter(|choice| choice.2 == next.2).count() != 1 {
            return Err(PassingDiagramError::InvalidCausalGraph(
                "landing has multiple next throws on target hand".into(),
            ));
        }
        successor[i] = next.0;
        shifts[i] = next.1;
    }
    let mut indegree = vec![0; positive.len()];
    for target in &successor {
        indegree[*target] += 1;
    }
    if indegree.iter().any(|degree| *degree != 1) {
        return Err(PassingDiagramError::InvalidCausalGraph(
            "periodic landing relation is not a permutation".into(),
        ));
    }
    let mut visited = vec![false; positive.len()];
    for start in 0..positive.len() {
        if visited[start] {
            continue;
        }
        let mut cycle = Vec::new();
        let mut current = start;
        loop {
            visited[current] = true;
            cycle.push(current);
            current = successor[current];
            if current == start {
                break;
            }
        }
        let windings: i64 = cycle.iter().map(|i| shifts[*i]).sum();
        if windings <= 0 {
            return Err(PassingDiagramError::InvalidCausalGraph(
                "periodic prop path must advance through time".into(),
            ));
        }
        for seed in 0..windings {
            let mut phase = seed;
            let mut first: Option<(usize, f64)> = None;
            for index in &cycle {
                let time = positive[*index].time + phase as f64 * period;
                if first.is_none_or(|(_, best)| time < best) {
                    first = Some((*index, time));
                }
                phase = (phase + shifts[*index]).rem_euclid(windings);
            }
            let index = first.expect("cycle is non-empty").0;
            let hand = &positive[index].hand;
            let count = counts
                .get_mut(&hand.person.name)
                .expect("hand juggler exists");
            if hand.name == "L" {
                count.left += 1;
            } else {
                count.right += 1;
            }
        }
    }
    ensure_prop_count_matches_periodic_height(diagram, &counts, period)?;
    Ok(counts)
}

fn ensure_prop_count_matches_periodic_height(
    diagram: &DiagramSet,
    counts: &HashMap<String, StartProps>,
    period: f64,
) -> Result<(), PassingDiagramError> {
    let prop_count: i32 = counts.values().map(|props| props.left + props.right).sum();
    let total_height: i32 = diagram
        .throws
        .iter()
        .map(|node| diagram.height_of(node).unwrap_or(0))
        .sum();
    if prop_count as f64 != total_height as f64 / period {
        return Err(PassingDiagramError::InvalidCausalGraph(
            "periodic causal paths do not account for the throw-height prop count".into(),
        ));
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn matches_passing_diagram_person_hand_time_zone_permutation_and_target_fixtures() {
        let diagram = PassingDiagramBuilder::build(
            &[0, 1, 1],
            &[
                vec![9, 9, 6, 6, 6],
                vec![6, 6, 3, 6, 6],
                vec![6, 3, 6, 6, 6],
            ],
            &[
                vec![2, 1, 0, 0, 0],
                vec![1, 1, 0, 1, 1],
                vec![2, 0, 2, 2, 2],
            ],
        )
        .unwrap();
        assert_eq!(
            diagram
                .jugglers
                .iter()
                .map(|p| p.name.as_str())
                .collect::<Vec<_>>(),
            ["A", "B", "C"]
        );
        assert_eq!(
            diagram
                .hands
                .iter()
                .map(|h| (h.person.name.as_str(), h.name.as_str()))
                .collect::<Vec<_>>(),
            [
                ("A", "R"),
                ("A", "L"),
                ("B", "R"),
                ("B", "L"),
                ("C", "R"),
                ("C", "L")
            ]
        );
        assert_eq!(diagram.step_count, 20);
        assert_eq!(diagram.time_stretch_factor, 2.0);
        assert_eq!(diagram.limb_permutation, [0, 1, 2, 3, 4, 5]);
        let at_time = |time: f64, from: usize| {
            diagram
                .throws
                .iter()
                .find(|node| {
                    node.time == time
                        && diagram.hands.iter().position(|hand| *hand == node.hand) == Some(from)
                })
                .unwrap()
        };
        let first = at_time(0.0, 0);
        assert_eq!(first.to_limb, Some(4));
        assert_eq!(
            diagram
                .causal_arrows
                .iter()
                .find(|arrow| arrow.from == *first)
                .unwrap()
                .to
                .time,
            5.0
        );
        assert_eq!(
            diagram
                .ladder_arrows
                .iter()
                .find(|arrow| arrow.from == *first)
                .unwrap()
                .to
                .time,
            9.0
        );
        let b_first = at_time(1.0, 2);
        assert_eq!(b_first.to_limb, Some(3));
        assert_eq!(at_time(1.0, 4).to_limb, Some(5));
        assert_eq!(at_time(2.0, 1).time, 2.0);
        assert_eq!(diagram.throws.len(), 30);
        assert_eq!(
            diagram
                .start_props
                .values()
                .map(|props| props.left + props.right)
                .sum::<i32>(),
            9
        );
    }

    #[test]
    fn rejects_bad_landing_zone_and_malformed_inputs() {
        assert!(matches!(
            PassingDiagramBuilder::build(&[], &[], &[]),
            Err(PassingDiagramError::EmptyJugglers)
        ));
        assert!(matches!(
            PassingDiagramBuilder::build(&[0], &[vec![1]], &[vec![1]]),
            Err(PassingDiagramError::InvalidTarget(1))
        ));
        assert!(matches!(
            PassingDiagramBuilder::build(&[0, 1], &[vec![2], vec![2]], &[vec![1], vec![0]]),
            Err(PassingDiagramError::IncompatibleLanding { .. })
        ));
    }
}
