use crate::{CyclicArray, Hand, Orbit, Person, Siteswap};
use std::collections::{BTreeMap, HashMap};

pub struct PassingHandOrder;
impl PassingHandOrder {
    pub fn create(number_of_jugglers: usize) -> CyclicArray<Hand> {
        assert!(number_of_jugglers > 0, "at least one juggler is required");
        CyclicArray::new((0..number_of_jugglers * 2).map(|i| {
            let juggler = i % number_of_jugglers;
            let right = if number_of_jugglers % 2 == 1 {
                i % 2 == 0
            } else {
                i < number_of_jugglers
            };
            Hand::new(
                if right { "R" } else { "L" },
                Person::new(((b'A' + juggler as u8) as char).to_string()),
            )
        }))
    }
}

#[derive(Clone, Debug, PartialEq)]
pub struct DiagramThrow {
    pub hand: Hand,
    pub time: f64,
    pub to_limb: Option<usize>,
    pub orbit_index: i32,
}
#[derive(Clone, Debug, PartialEq)]
pub struct DiagramArrow {
    pub from: DiagramThrow,
    pub to: DiagramThrow,
    pub step: i32,
    pub to_juggler: Person,
    pub orbit_index: i32,
}
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct StartProps {
    pub left: i32,
    pub right: i32,
}

#[derive(Clone, Debug, PartialEq)]
pub struct DiagramSet {
    pub hands: Vec<Hand>,
    pub jugglers: Vec<Person>,
    pub throws: Vec<DiagramThrow>,
    pub causal_arrows: Vec<DiagramArrow>,
    pub ladder_arrows: Vec<DiagramArrow>,
    pub time_stretch_factor: f64,
    pub step_count: usize,
    pub limb_permutation: Vec<usize>,
    pub start_props: HashMap<String, StartProps>,
    pub juggler_beat_durations: HashMap<String, f64>,
}
impl DiagramSet {
    pub fn height_of(&self, source: &DiagramThrow) -> Option<i32> {
        let mut matches = self
            .causal_arrows
            .iter()
            .filter(|arrow| arrow.from == *source);
        let arrow = matches.next()?;
        assert!(
            matches.next().is_none(),
            "a completed causal throw must have exactly one causal arrow"
        );
        let duration = self
            .juggler_beat_durations
            .get(&arrow.to_juggler.name)
            .copied()
            .unwrap_or(self.time_stretch_factor);
        let height = arrow.step as f64 + 2.0 * duration;
        assert!(
            height > 0.0 && height.fract() == 0.0 && height <= i32::MAX as f64,
            "causal arrow does not define positive integral height"
        );
        Some(height as i32)
    }
}

pub struct SiteswapDiagramBuilder;
impl SiteswapDiagramBuilder {
    pub fn build_for_jugglers(siteswap: &Siteswap, number_of_jugglers: usize) -> DiagramSet {
        let hands = PassingHandOrder::create(number_of_jugglers);
        let steps = Self::compute_steps(siteswap, hands.len());
        Self::build(siteswap, &hands, steps)
    }

    pub fn build(siteswap: &Siteswap, hands: &CyclicArray<Hand>, steps: usize) -> DiagramSet {
        assert!(steps > 0, "steps must be positive");
        assert!(!hands.is_empty(), "at least one hand is required");
        let hand_count = hands.len();
        let stretch = hand_count as f64 / 2.0;
        let orbit_indices = orbit_indices(siteswap);
        let nodes: Vec<_> = (0..steps)
            .map(|beat| DiagramThrow {
                hand: hands[beat].clone(),
                time: beat as f64,
                to_limb: Some((beat + siteswap.get(beat) as usize) % hand_count),
                orbit_index: orbit_indices[beat % siteswap.len()],
            })
            .collect();
        let mut causal_arrows = Vec::new();
        let mut ladder_arrows = Vec::new();
        for beat in 0..steps {
            let height = siteswap.get(beat);
            let land_limb = (beat as i64 + height as i64).rem_euclid(hand_count as i64) as usize;
            let target_juggler = hands[land_limb].person.clone();
            if height > 0 {
                let causal_time = beat as i64 + height as i64 - hand_count as i64;
                let ladder_time = beat as i64 + height as i64;
                let causal_node = nodes[causal_time.rem_euclid(steps as i64) as usize].clone();
                let ladder_node = nodes[ladder_time.rem_euclid(steps as i64) as usize].clone();
                let orbit_index = orbit_indices[beat % siteswap.len()];
                causal_arrows.push(DiagramArrow {
                    from: nodes[beat].clone(),
                    to: DiagramThrow {
                        time: causal_time as f64,
                        ..causal_node
                    },
                    step: height - hand_count as i32,
                    to_juggler: target_juggler.clone(),
                    orbit_index,
                });
                ladder_arrows.push(DiagramArrow {
                    from: nodes[beat].clone(),
                    to: DiagramThrow {
                        time: ladder_time as f64,
                        ..ladder_node
                    },
                    step: height,
                    to_juggler: target_juggler,
                    orbit_index,
                });
            }
        }
        let mut jugglers_map = BTreeMap::<String, Person>::new();
        for index in 0..hand_count {
            jugglers_map
                .entry(hands[index].person.name.clone())
                .or_insert_with(|| hands[index].person.clone());
        }
        let jugglers: Vec<Person> = jugglers_map.into_values().collect();
        let start_props = compute_start_props(siteswap, hands, &jugglers);
        let durations = jugglers
            .iter()
            .map(|person| (person.name.clone(), stretch))
            .collect();
        DiagramSet {
            hands: (0..hand_count).map(|i| hands[i].clone()).collect(),
            jugglers,
            throws: nodes,
            causal_arrows,
            ladder_arrows,
            time_stretch_factor: stretch,
            step_count: steps,
            limb_permutation: (0..hand_count).collect(),
            start_props,
            juggler_beat_durations: durations,
        }
    }

    pub fn compute_steps(siteswap: &Siteswap, number_of_hands: usize) -> usize {
        assert!(number_of_hands > 0, "at least one hand is required");
        Orbit::create_from(siteswap)
            .iter()
            .map(|orbit| orbit.items().iter().sum::<i32>() as usize)
            .filter(|sum| *sum > 0)
            .chain(std::iter::once(number_of_hands))
            .fold(1, lcm)
    }
}

fn orbit_indices(siteswap: &Siteswap) -> Vec<i32> {
    let mut indices = vec![-1; siteswap.len().min(crate::MAX_PERIOD_LENGTH)];
    for (orbit_index, orbit) in Orbit::create_from(siteswap).iter().enumerate() {
        for (beat, index) in indices.iter_mut().enumerate() {
            if orbit.items()[beat] > 0 {
                *index = orbit_index as i32;
            }
        }
    }
    indices
}
fn lcm(a: usize, b: usize) -> usize {
    a / gcd(a, b) * b
}
fn gcd(mut a: usize, mut b: usize) -> usize {
    while b != 0 {
        (a, b) = (b, a % b);
    }
    a
}
fn compute_start_props(
    siteswap: &Siteswap,
    hands: &CyclicArray<Hand>,
    jugglers: &[Person],
) -> HashMap<String, StartProps> {
    let mut counts: HashMap<String, StartProps> = jugglers
        .iter()
        .map(|p| (p.name.clone(), StartProps::default()))
        .collect();
    let mut start_limbs = vec![0_i32; hands.len()];
    let mut occupied = vec![
        false;
        siteswap.len()
            + siteswap
                .items()
                .as_slice()
                .iter()
                .copied()
                .max()
                .unwrap_or(0)
                .max(0) as usize
            + 1
    ];
    let objects = siteswap.items().as_slice().iter().sum::<i32>() / siteswap.len() as i32;
    let mut missing = objects;
    let mut index = 0;
    while missing > 0 {
        let height = siteswap.get(index);
        if height > 0 && !occupied[index] {
            start_limbs[index % hands.len()] += 1;
            missing -= 1;
        }
        if height > 0 {
            let target = index + height as usize;
            if target >= occupied.len() {
                occupied.resize(target + 1, false);
            }
            occupied[target] = true;
        }
        index += 1;
        if index > occupied.len() + siteswap.len() * (objects.max(1) as usize) {
            break;
        }
    }
    for (index, count) in start_limbs.into_iter().enumerate() {
        let person = &hands[index].person.name;
        let props = counts.get_mut(person).expect("hand has known juggler");
        if hands[index].name == "L" {
            props.left += count;
        } else {
            props.right += count;
        }
    }
    counts
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn passing_order_matches_two_juggler_csharp_test() {
        let hands = PassingHandOrder::create(2);
        assert_eq!(hands.len(), 4);
        assert_eq!(hands[0_usize], Hand::new("R", Person::new("A")));
        assert_eq!(hands[1_usize], Hand::new("R", Person::new("B")));
        assert_eq!(hands[2_usize], Hand::new("L", Person::new("A")));
        assert_eq!(hands[3_usize], Hand::new("L", Person::new("B")));
    }
    #[test]
    fn builds_757245_with_causal_and_ladder_durations() {
        let siteswap = Siteswap::try_parse("757245").unwrap();
        let diagram = SiteswapDiagramBuilder::build_for_jugglers(&siteswap, 2);
        assert_eq!(diagram.throws.len(), 36);
        assert_eq!(diagram.time_stretch_factor, 2.0);
        assert_eq!(diagram.height_of(&diagram.causal_arrows[0].from), Some(7));
        assert_eq!(diagram.causal_arrows[0].step, 3);
        assert_eq!(diagram.causal_arrows[0].to.time, 3.0);
        assert_eq!(diagram.ladder_arrows[0].step, 7);
        assert_eq!(diagram.ladder_arrows[0].to.time, 7.0);
    }
    #[test]
    fn computes_steps_from_orbit_periods_and_hand_count() {
        assert_eq!(
            SiteswapDiagramBuilder::compute_steps(&Siteswap::try_parse("757245").unwrap(), 4),
            36
        );
    }
}
