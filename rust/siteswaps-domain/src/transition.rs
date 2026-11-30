use crate::{Siteswap, Throw};
use std::collections::HashSet;

/// A sequence of throws that transforms one siteswap into another.
#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct Transition {
    pub from: Siteswap,
    pub to: Siteswap,
    pub throws: Vec<Throw>,
}

impl Transition {
    pub fn new(from: Siteswap, to: Siteswap, throws: impl Into<Vec<Throw>>) -> Self {
        Self {
            from,
            to,
            throws: throws.into(),
        }
    }

    pub fn pretty_print(&self) -> String {
        let throws = self
            .throws
            .iter()
            .map(|throw| crate::transform_height(throw.value).expect("valid transition throw"))
            .collect::<String>();
        format!("{} -{}-> {}", self.from, throws, self.to)
    }

    pub fn is_valid(&self) -> bool {
        let Some(last) = self.throws.last() else {
            return true;
        };

        let mut states = self
            .throws
            .iter()
            .map(|throw| throw.starting_state)
            .collect::<HashSet<_>>();
        states.insert(last.ending_state);
        states.len() == self.throws.len() + 1
    }
}

#[cfg(test)]
mod tests {
    use crate::{Siteswap, State, Throw, Transition};

    #[test]
    fn pretty_prints_the_transition_throw_sequence() {
        let transition = Transition::new(
            Siteswap::try_parse("531").unwrap(),
            Siteswap::try_parse("414").unwrap(),
            [Throw::new(State::from_value(1), State::from_value(2), 4)],
        );
        assert_eq!(transition.pretty_print(), "531 -4-> 414");
    }

    #[test]
    fn transition_validity_rejects_repeated_intermediate_states() {
        let from = Siteswap::try_parse("531").unwrap();
        let to = Siteswap::try_parse("414").unwrap();
        let valid = Transition::new(
            from.clone(),
            to.clone(),
            [
                Throw::new(State::from_value(1), State::from_value(2), 4),
                Throw::new(State::from_value(2), State::from_value(3), 5),
            ],
        );
        assert!(valid.is_valid());

        let looping = Transition::new(
            from,
            to,
            [
                Throw::new(State::from_value(1), State::from_value(2), 4),
                Throw::new(State::from_value(1), State::from_value(3), 5),
            ],
        );
        assert!(!looping.is_valid());
        assert!(Transition::new(
            Siteswap::try_parse("531").unwrap(),
            Siteswap::try_parse("414").unwrap(),
            []
        )
        .is_valid());
    }
}
