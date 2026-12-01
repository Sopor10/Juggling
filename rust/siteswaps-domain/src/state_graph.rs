use crate::{Siteswap, State};
use std::collections::HashSet;
use std::fmt::{Display, Formatter};
use std::hash::Hash;

#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct Edge<TNode, TData> {
    pub n1: TNode,
    pub n2: TNode,
    pub data: TData,
}

impl<TNode, TData> Edge<TNode, TData> {
    pub fn new(n1: TNode, n2: TNode, data: TData) -> Self {
        Self { n1, n2, data }
    }
}

impl<TNode: Display, TData: Display> Display for Edge<TNode, TData> {
    fn fmt(&self, formatter: &mut Formatter<'_>) -> std::fmt::Result {
        write!(formatter, "{} - {} : {}", self.n1, self.n2, self.data)
    }
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Graph<TNode: Eq + Hash, TData: Eq + Hash> {
    pub nodes: HashSet<TNode>,
    pub edges: HashSet<Edge<TNode, TData>>,
}

impl<TNode, TData> Graph<TNode, TData>
where
    TNode: Eq + Hash,
    TData: Eq + Hash,
{
    pub fn new(
        nodes: impl IntoIterator<Item = TNode>,
        edges: impl IntoIterator<Item = Edge<TNode, TData>>,
    ) -> Self {
        Self {
            nodes: nodes.into_iter().collect(),
            edges: edges.into_iter().collect(),
        }
    }

    pub fn combine(&self, other: &Self) -> Self
    where
        TNode: Clone,
        TData: Clone,
    {
        Self {
            nodes: self.nodes.union(&other.nodes).cloned().collect(),
            edges: self.edges.union(&other.edges).cloned().collect(),
        }
    }
}

impl State {
    /// Generates all legal one-beat edges from this state up to `max_height`.
    pub fn transitions(&self, max_height: i32) -> Vec<Edge<State, i32>> {
        let is_occupied = self.value() & 1 != 0;
        if !is_occupied {
            return vec![Edge::new(*self, self.advance(), 0)];
        }

        (1..=max_height.max(0))
            .filter(|height| {
                let bit = 1_u32.wrapping_shl((*height as u32) & 31);
                self.value() & bit == 0
            })
            .map(|height| Edge::new(*self, self.advance().throw(height), height))
            .collect()
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct StateGraphGeneratorInput {
    pub number_of_objects: i32,
    pub period: i32,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct StateGraph {
    pub graph: Graph<State, i32>,
}

impl StateGraph {
    pub fn new(graph: Graph<State, i32>) -> Self {
        Self { graph }
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct StateFactory;

impl StateFactory {
    /// Selects `number_of_objects` occupied slots from the first `max_height` positions.
    pub fn create(&self, number_of_objects: i32, max_height: i32) -> Vec<State> {
        if number_of_objects < 0 || max_height < 0 {
            return Vec::new();
        }
        let slots = (0..max_height).collect::<Vec<_>>();
        let mut selections = Vec::new();
        select_items(
            &slots,
            number_of_objects as usize,
            0,
            &mut Vec::new(),
            &mut selections,
        );

        selections
            .into_iter()
            .map(|selection| {
                let mut values = vec![false; max_height as usize + 1];
                for position in selection {
                    values[position as usize] = true;
                }
                State::from_bools(values)
            })
            .collect()
    }
}

fn select_items(
    slots: &[i32],
    remaining: usize,
    first: usize,
    selection: &mut Vec<i32>,
    results: &mut Vec<Vec<i32>>,
) {
    if remaining == 0 {
        results.push(selection.clone());
        return;
    }
    for index in first..slots.len() {
        if slots.len() - index < remaining {
            break;
        }
        selection.push(slots[index]);
        select_items(slots, remaining - 1, index + 1, selection, results);
        selection.pop();
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct StateGraphGenerator;

impl StateGraphGenerator {
    pub fn generate(&self, input: StateGraphGeneratorInput) -> StateGraph {
        let states = StateFactory
            .create(input.number_of_objects, input.period)
            .into_iter()
            .collect::<HashSet<_>>();
        let edges = states
            .iter()
            .flat_map(|state| state.transitions(input.period))
            .collect::<HashSet<_>>();
        StateGraph::new(Graph::new(states, edges))
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct StateGraphFromSiteswapGenerator;

impl StateGraphFromSiteswapGenerator {
    pub fn calculate_graph(siteswap: &Siteswap) -> StateGraph {
        let mut current = siteswap.clone();
        let mut nodes = HashSet::new();
        let mut edges = HashSet::new();
        for _ in 0..siteswap.len() {
            let value = current.get(0);
            let starting_state = current.state();
            current = current.rotate(1);
            let ending_state = current.state();
            nodes.insert(starting_state);
            nodes.insert(ending_state);
            edges.insert(Edge::new(starting_state, ending_state, value));
        }
        StateGraph::new(Graph::new(nodes, edges))
    }
}

pub struct StateGenerator;

impl StateGenerator {
    pub fn calculate_state(siteswap: &[i32]) -> State {
        let mut state = State::empty();
        loop {
            let previous = state;
            for value in siteswap {
                state = state.advance().throw(*value);
            }
            if state == previous {
                return state;
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::{
        Edge, Graph, StateFactory, StateGenerator, StateGraphFromSiteswapGenerator,
        StateGraphGenerator, StateGraphGeneratorInput,
    };
    use crate::{Siteswap, State};
    use std::collections::HashSet;

    #[test]
    fn state_transitions_match_occupied_and_empty_cases() {
        let state = State::from_values([1, 0, 1, 1, 0]);
        let transitions = state.transitions(5).into_iter().collect::<HashSet<_>>();
        assert_eq!(
            transitions,
            HashSet::from([
                Edge::new(state, State::from_values([1, 1, 1, 0, 0]), 1),
                Edge::new(state, State::from_values([0, 1, 1, 1, 0]), 4),
                Edge::new(state, State::from_values([0, 1, 1, 0, 1]), 5),
            ])
        );

        let empty_slot = State::from_values([0, 0, 1, 1, 0]);
        assert_eq!(
            empty_slot.transitions(5),
            [Edge::new(
                empty_slot,
                State::from_values([0, 1, 1, 0, 0]),
                0
            )]
        );
    }

    #[test]
    fn state_factory_generates_combinations() {
        assert_eq!(StateFactory.create(2, 3).len(), 3);
        assert_eq!(StateFactory.create(3, 5).len(), 10);
        assert_eq!(StateFactory.create(4, 3).len(), 0);
    }

    #[test]
    fn generated_state_graph_contains_factory_states_and_transitions() {
        let graph = StateGraphGenerator.generate(StateGraphGeneratorInput {
            number_of_objects: 2,
            period: 3,
        });
        assert_eq!(graph.graph.nodes.len(), 3);
        assert!(!graph.graph.edges.is_empty());
    }

    #[test]
    fn siteswap_state_graph_tracks_rotating_throw_states() {
        let siteswap = Siteswap::try_parse("531").unwrap();
        let graph = StateGraphFromSiteswapGenerator::calculate_graph(&siteswap);
        assert_eq!(graph.graph.nodes.len(), 3);
        assert_eq!(graph.graph.edges.len(), 3);
    }

    #[test]
    fn graph_combine_unions_nodes_and_edges() {
        let first = Graph::new([1, 2], [Edge::new(1, 2, "a")]);
        let second = Graph::new([2, 3], [Edge::new(2, 3, "b")]);
        let combined = first.combine(&second);
        assert_eq!(combined.nodes, HashSet::from([1, 2, 3]));
        assert_eq!(combined.edges.len(), 2);
    }

    #[test]
    fn state_generator_calculates_ground_and_excited_states() {
        assert_eq!(
            StateGenerator::calculate_state(&[5, 3, 1]),
            State::ground_state(3)
        );
        assert_eq!(
            StateGenerator::calculate_state(&[4, 1, 4]).to_string(),
            "1101"
        );
    }
}
