use crate::{to_siteswap_string, State};

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct Throw {
    pub starting_state: State,
    pub ending_state: State,
    pub value: i32,
}

impl Throw {
    pub const fn new(starting_state: State, ending_state: State, value: i32) -> Self {
        Self {
            starting_state,
            ending_state,
            value,
        }
    }

    pub fn pretty_print(self) -> String {
        let calculated_ending_state = self.starting_state.advance().throw(self.value);
        format!(
            "{} -{}> {} : {}",
            self.starting_state,
            to_siteswap_string(self.value),
            self.ending_state,
            calculated_ending_state
        )
    }
}

#[cfg(test)]
mod tests {
    use crate::{State, Throw};

    #[test]
    fn pretty_print_includes_notation_and_calculated_end_state() {
        let value = Throw::new(State::from_value(0b01), State::from_value(0b10), 4);
        assert_eq!(value.pretty_print(), "1 -4> 01 : 0001");
    }
}
