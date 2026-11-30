/// A juggling state represented as a bit mask. Bit zero denotes the next landing slot.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct State {
    value: u32,
}

impl State {
    pub const fn from_value(value: u32) -> Self {
        Self { value }
    }

    pub fn from_values(values: impl IntoIterator<Item = i32>) -> Self {
        let value = values
            .into_iter()
            .enumerate()
            .filter(|(_, item)| *item != 0)
            .fold(0_u32, |mask, (index, _)| {
                if index < u32::BITS as usize {
                    mask | (1_u32 << index)
                } else {
                    mask
                }
            });
        Self { value }
    }

    pub fn from_bools(values: impl IntoIterator<Item = bool>) -> Self {
        let value = values
            .into_iter()
            .enumerate()
            .filter(|(_, occupied)| *occupied)
            .fold(0_u32, |mask, (index, _)| {
                if index < u32::BITS as usize {
                    mask | (1_u32 << index)
                } else {
                    mask
                }
            });
        Self { value }
    }

    pub const fn value(self) -> u32 {
        self.value
    }

    pub fn empty() -> Self {
        Self::from_value(0)
    }

    pub fn ground_state(number_of_balls: i32) -> Self {
        let shift = 32_i32.wrapping_sub(number_of_balls) as u32 & 31;
        Self::from_value(u32::MAX.wrapping_shr(shift))
    }

    /// Returns the least-significant-bit-first state representation.
    pub fn representation(self) -> String {
        if self.value == 0 {
            return "0".to_owned();
        }
        (0..u32::BITS)
            .take_while(|position| self.value >> position != 0)
            .map(|position| {
                if self.value & (1 << position) == 0 {
                    '0'
                } else {
                    '1'
                }
            })
            .collect()
    }

    pub const fn advance(self) -> Self {
        Self::from_value(self.value >> 1)
    }

    /// Schedules an object to land after `height` beats. Height zero leaves the state as-is.
    pub fn throw(self, height: i32) -> Self {
        if height == 0 {
            return self;
        }
        let shift = (height - 1) as u32 & 31;
        Self::from_value(self.value | 1_u32.wrapping_shl(shift))
    }
}

impl std::fmt::Display for State {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.representation())
    }
}

#[cfg(test)]
mod tests {
    use super::State;

    #[test]
    fn state_construction_and_representation_are_lsb_first() {
        assert_eq!(State::from_value(0).to_string(), "0");
        assert_eq!(State::from_value(0b101).to_string(), "101");
        assert_eq!(State::from_values([1, 0, 2]).value(), 0b101);
        assert_eq!(State::from_bools([true, false, true]).value(), 0b101);
        assert_eq!(State::ground_state(3).value(), 0b111);
        assert_eq!(State::ground_state(32).value(), u32::MAX);
        assert_eq!(State::ground_state(0).value(), u32::MAX);
    }

    #[test]
    fn advance_and_throw_follow_bitmask_rules() {
        let state = State::from_value(0b1011);
        assert_eq!(state.advance().value(), 0b0101);
        assert_eq!(state.throw(0), state);
        assert_eq!(State::empty().throw(3).value(), 0b100);
    }
}
