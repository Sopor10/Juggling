use crate::{Siteswap, State, Throw, Transition};

pub struct TransitionCalculator;

impl TransitionCalculator {
    /// Generates simple state paths from `from` to `to` using at most `length` throws.
    /// The default height bound is the larger maximum throw in either siteswap.
    pub fn create_transitions(
        from: &Siteswap,
        to: &Siteswap,
        length: i32,
        max_height: Option<i32>,
    ) -> Vec<Transition> {
        let max_height = max_height.unwrap_or_else(|| {
            from.items()
                .as_slice()
                .iter()
                .chain(to.items().as_slice())
                .copied()
                .max()
                .expect("validated siteswaps are non-empty")
        });
        let from_state = from.state();
        let to_state = to.state();

        if from_state == to_state {
            return vec![Transition::new(
                from.clone(),
                to.clone(),
                Vec::<Throw>::new(),
            )];
        }
        if length < 1 {
            return Vec::new();
        }

        let mut result = Vec::new();
        recurse(
            from,
            to,
            from_state,
            to_state,
            Vec::new(),
            length,
            max_height,
            &mut result,
        );
        result
    }
}

impl Siteswap {
    pub fn possible_transitions(&self, to: &Siteswap, length: i32) -> Vec<Transition> {
        TransitionCalculator::create_transitions(self, to, length, None)
    }

    pub fn possible_transitions_with_max_height(
        &self,
        to: &Siteswap,
        length: i32,
        max_height: i32,
    ) -> Vec<Transition> {
        TransitionCalculator::create_transitions(self, to, length, Some(max_height))
    }
}

// The recursive search carries its immutable query plus the current path state.
#[allow(clippy::too_many_arguments)]
fn recurse(
    from: &Siteswap,
    to: &Siteswap,
    from_state: State,
    to_state: State,
    mut transition_so_far: Vec<Throw>,
    length: i32,
    max_height: i32,
    results: &mut Vec<Transition>,
) {
    for edge in from_state.transitions(max_height) {
        let throw = Throw::new(edge.n1, edge.n2, edge.data);
        transition_so_far.push(throw);

        if to_state == edge.n2 {
            let transition = Transition::new(from.clone(), to.clone(), transition_so_far.clone());
            if transition.is_valid() {
                results.push(transition);
            }
        }

        if length > 1 {
            recurse(
                from,
                to,
                edge.n2,
                to_state,
                transition_so_far.clone(),
                length - 1,
                max_height,
                results,
            );
        }
        transition_so_far.pop();
    }
}

#[cfg(test)]
mod tests {
    use super::TransitionCalculator;
    use crate::{Siteswap, State};

    fn formatted(transition: &crate::Transition) -> String {
        transition.pretty_print()
    }

    #[test]
    fn same_state_returns_the_empty_transition_before_length_validation() {
        let from = Siteswap::try_parse("3").unwrap();
        let to = Siteswap::try_parse("531").unwrap();
        let transitions = TransitionCalculator::create_transitions(&from, &to, 0, Some(5));
        assert_eq!(transitions.len(), 1);
        assert_eq!(formatted(&transitions[0]), "3 --> 531");
        assert!(transitions[0].throws.is_empty());
    }

    #[test]
    fn length_one_finds_the_direct_transition() {
        let from = Siteswap::try_parse("531").unwrap();
        let to = Siteswap::try_parse("414").unwrap();
        let transitions = from.possible_transitions(&to, 1);
        assert_eq!(transitions.len(), 1);
        assert_eq!(formatted(&transitions[0]), "531 -4-> 414");
    }

    #[test]
    fn longer_bound_finds_all_simple_paths_and_filters_loops() {
        let from = Siteswap::try_parse("531").unwrap();
        let to = Siteswap::try_parse("414").unwrap();
        let mut results = from
            .possible_transitions(&to, 3)
            .iter()
            .map(formatted)
            .collect::<Vec<_>>();
        results.sort();
        assert_eq!(results, ["531 -4-> 414", "531 -52-> 414"]);
        assert!(from.possible_transitions(&to, 0).is_empty());
    }

    #[test]
    fn supplied_height_bound_matches_real_transition_snapshots() {
        let from = Siteswap::try_parse("441").unwrap();
        let to = Siteswap::try_parse("51").unwrap();
        let mut results = from
            .possible_transitions_with_max_height(&to, 3, 5)
            .iter()
            .map(formatted)
            .collect::<Vec<_>>();
        results.sort();
        assert_eq!(results, ["441 -4-> 51", "441 -52-> 51"]);

        let high_from = Siteswap::try_parse("855").unwrap();
        let high_to = Siteswap::try_parse("858258").unwrap();
        let high = high_from.possible_transitions(&high_to, 1);
        assert_eq!(high.len(), 1);
        assert_eq!(formatted(&high[0]), "855 -8-> 858258");
    }

    #[test]
    fn default_height_bound_uses_both_siteswaps() {
        let from = Siteswap::try_parse("855").unwrap();
        let to = Siteswap::try_parse("885825").unwrap();
        let transitions = from.possible_transitions(&to, 1);
        assert_eq!(transitions.len(), 1);
        assert_eq!(formatted(&transitions[0]), "855 --> 885825");
    }

    #[test]
    fn transition_sequences_are_rejected_when_they_revisit_a_state() {
        let from = Siteswap::try_parse("531").unwrap();
        let to = Siteswap::try_parse("414").unwrap();
        let results = from.possible_transitions_with_max_height(&to, 8, 8);
        assert!(results.iter().all(|transition| transition.is_valid()));
        assert_eq!(from.state(), State::ground_state(3));
    }
}
