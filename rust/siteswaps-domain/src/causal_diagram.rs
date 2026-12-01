use crate::{CyclicArray, Siteswap};

#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct Person {
    pub name: String,
}

impl Person {
    pub fn new(name: impl Into<String>) -> Self {
        Self { name: name.into() }
    }
}

#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct Hand {
    pub name: String,
    pub person: Person,
}

impl Hand {
    pub fn new(name: impl Into<String>, person: Person) -> Self {
        Self {
            name: name.into(),
            person,
        }
    }
}

#[derive(Clone, Debug, PartialEq)]
pub struct Throw {
    pub hand: Hand,
    pub height: i32,
    pub time: f64,
    pub to_limb: Option<usize>,
    pub orbit_index: i32,
}

impl Throw {
    pub fn new(hand: Hand, height: i32, time: f64) -> Self {
        Self {
            hand,
            height,
            time,
            to_limb: None,
            orbit_index: -1,
        }
    }
}

#[derive(Clone, Debug, PartialEq)]
pub struct Transition {
    pub start: Throw,
    pub end: Throw,
}

#[derive(Clone, Debug, PartialEq)]
pub struct CausalDiagram {
    pub throws: Vec<Throw>,
    pub transitions: Vec<Transition>,
}

impl CausalDiagram {
    pub fn max_time(&self) -> Option<f64> {
        self.throws.iter().map(|throw| throw.time).reduce(f64::max)
    }
}

/// Ports the C# `CausalDiagramGenerator.Generate` node/time and causal-edge rules.
pub struct CausalDiagramGenerator;

impl CausalDiagramGenerator {
    pub fn generate(siteswap: &Siteswap, hands: &CyclicArray<Hand>) -> CausalDiagram {
        assert!(
            !hands.is_empty(),
            "causal diagrams require at least one hand"
        );
        let mut throws = Vec::with_capacity(siteswap.len() * hands.len());
        for beat in 0..siteswap.len() {
            for hand_index in 0..hands.len() {
                let position = beat * hands.len() + hand_index;
                throws.push(Throw::new(
                    hands[position].clone(),
                    siteswap.get(position),
                    beat as f64 + (position % hands.len()) as f64 / hands.len() as f64,
                ));
            }
        }

        let mut transitions = Vec::new();
        for (index, node) in throws.iter().enumerate() {
            let target = index as i64 + node.height as i64 - hands.len() as i64;
            if target >= 0 && (target as usize) < throws.len() {
                transitions.push(Transition {
                    start: node.clone(),
                    end: throws[target as usize].clone(),
                });
            }
        }
        CausalDiagram {
            throws,
            transitions,
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn four_hands() -> CyclicArray<Hand> {
        CyclicArray::from([
            Hand::new("R", Person::new("A")),
            Hand::new("R", Person::new("B")),
            Hand::new("L", Person::new("A")),
            Hand::new("L", Person::new("B")),
        ])
    }

    #[test]
    fn generator_matches_csharp_fixture_counts_and_time_positions() {
        let diagram =
            CausalDiagramGenerator::generate(&Siteswap::try_parse("531").unwrap(), &four_hands());
        assert_eq!(diagram.throws.len(), 12);
        assert_eq!(diagram.transitions.len(), 11);
        assert_eq!(
            diagram.throws.iter().map(|n| n.time).collect::<Vec<_>>(),
            [0.0, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75]
        );
        assert_eq!(diagram.max_time(), Some(2.75));
        assert_eq!(diagram.transitions[0].end.hand, four_hands()[1_usize]);
        let edge_positions: Vec<_> = diagram
            .transitions
            .iter()
            .map(|edge| {
                let start = diagram
                    .throws
                    .iter()
                    .position(|node| node == &edge.start)
                    .unwrap();
                let end = diagram
                    .throws
                    .iter()
                    .position(|node| node == &edge.end)
                    .unwrap();
                (start, end)
            })
            .collect();
        assert_eq!(
            edge_positions,
            [
                (0, 1),
                (1, 0),
                (3, 4),
                (4, 3),
                (5, 2),
                (6, 7),
                (7, 6),
                (8, 5),
                (9, 10),
                (10, 9),
                (11, 8)
            ]
        );
    }

    #[test]
    fn generator_supports_two_hand_patterns() {
        let hands = CyclicArray::from([
            Hand::new("R", Person::new("A")),
            Hand::new("L", Person::new("A")),
        ]);
        assert_eq!(
            CausalDiagramGenerator::generate(&Siteswap::try_parse("423").unwrap(), &hands)
                .throws
                .len(),
            6
        );
    }
}
