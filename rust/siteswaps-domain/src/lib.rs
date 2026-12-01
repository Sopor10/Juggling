mod causal_diagram;
mod cyclic_array;
mod jif;
mod local_period;
mod local_siteswap;
mod orbit;
mod passing_diagram_builder;
mod passing_throw_names;
mod period;
mod siteswap;
mod siteswap_diagram_builder;
mod state;
mod state_graph;
mod throw;
mod transition;
mod transition_calculator;

pub use causal_diagram::{
    CausalDiagram, CausalDiagramGenerator, Hand, Person, Throw as CausalThrow,
    Transition as CausalTransition,
};
pub use cyclic_array::{CyclicArray, CyclicArrayIter};
pub use jif::{
    JifCausalDiagramMapper, JifHighLevelDescription, JifImportError, JifJuggler, JifLimb,
    JifMapper, JifMappingError, JifMeta, JifObject, JifPattern, JifRepetition, JifThrow,
};
pub use local_period::LocalPeriod;
pub use local_siteswap::LocalSiteswap;
pub use orbit::Orbit;
pub use passing_diagram_builder::{PassingDiagramBuilder, PassingDiagramError};
pub use passing_throw_names::PassingThrowNames;
pub use period::Period;
pub use siteswap::{Siteswap, SiteswapError, MAX_PERIOD_LENGTH};
pub use siteswap_diagram_builder::{
    DiagramArrow, DiagramSet, DiagramThrow, PassingHandOrder, SiteswapDiagramBuilder, StartProps,
};
pub use state::State;
pub use state_graph::{
    Edge, Graph, StateFactory, StateGenerator, StateGraph, StateGraphFromSiteswapGenerator,
    StateGraphGenerator, StateGraphGeneratorInput,
};
pub use throw::Throw;
pub use transition::Transition;
pub use transition_calculator::TransitionCalculator;

/// Siteswap alphabet conversion used by the integer extension methods.
/// Values below ten are rendered numerically; larger values use `a` onward.
pub fn to_siteswap_string(value: i32) -> String {
    if value < 10 {
        value.to_string()
    } else {
        char::from_u32((value as u32) + 87)
            .expect("siteswap value does not map to a Unicode scalar")
            .to_string()
    }
}

/// Converts an integer height to standard notation. Unlike [`to_siteswap_string`],
/// negative heights are invalid, matching `Siteswap.Transform`.
pub fn transform_height(value: i32) -> Result<char, SiteswapError> {
    if value < 0 {
        return Err(SiteswapError::NegativeHeight(value));
    }

    char::from_u32((value as u32).saturating_add(87))
        .ok_or(SiteswapError::UnrepresentableHeight(value))
        .and_then(|c| {
            if value < 10 {
                char::from_digit(value as u32, 10)
                    .ok_or(SiteswapError::UnrepresentableHeight(value))
            } else {
                Ok(c)
            }
        })
}

#[cfg(test)]
mod tests {
    use super::{to_siteswap_string, transform_height, CyclicArray};

    #[test]
    fn integer_notation_matches_digit_and_letter_boundaries() {
        assert_eq!(transform_height(0).unwrap(), '0');
        assert_eq!(transform_height(9).unwrap(), '9');
        assert_eq!(transform_height(10).unwrap(), 'a');
        assert_eq!(transform_height(35).unwrap(), 'z');
        assert_eq!(to_siteswap_string(-1), "-1");
        assert!(transform_height(-1).is_err());
    }

    #[test]
    fn cyclic_array_can_collect_from_an_iterator() {
        let cyclic = CyclicArray::from([1, 2, 3]);
        let converted = CyclicArray::from_iter(cyclic.iter().take(3).copied());
        assert_eq!(
            converted.iter().take(3).copied().collect::<Vec<_>>(),
            [1, 2, 3]
        );
    }
}
