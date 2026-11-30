use crate::{CyclicArray, LocalSiteswap, Period, State, StateGenerator};
use std::collections::HashSet;
use std::fmt::{Display, Formatter};
use std::hash::{Hash, Hasher};

pub const MAX_PERIOD_LENGTH: usize = 64;

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum SiteswapError {
    Empty,
    PeriodTooLong(usize),
    InvalidPattern,
    NegativeHeight(i32),
    UnrepresentableHeight(i32),
}

impl Display for SiteswapError {
    fn fmt(&self, formatter: &mut Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Empty => formatter.write_str("siteswap must contain at least one throw"),
            Self::PeriodTooLong(length) => write!(
                formatter,
                "period length {length} exceeds {MAX_PERIOD_LENGTH}"
            ),
            Self::InvalidPattern => formatter.write_str("throw sequence is not a valid siteswap"),
            Self::NegativeHeight(value) => {
                write!(formatter, "negative throw height {value} is not allowed")
            }
            Self::UnrepresentableHeight(value) => {
                write!(formatter, "throw height {value} cannot be represented")
            }
        }
    }
}

impl std::error::Error for SiteswapError {}

/// Validated siteswap value with cyclically indexed heights.
#[derive(Clone, Debug)]
pub struct Siteswap {
    items: CyclicArray<i32>,
}

impl Siteswap {
    pub fn try_new(items: impl IntoIterator<Item = i32>) -> Result<Self, SiteswapError> {
        let items = CyclicArray::new(items);
        Self::validate_items(&items)?;
        Ok(Self { items })
    }

    pub fn try_parse(notation: &str) -> Result<Self, SiteswapError> {
        if notation.is_empty() {
            return Err(SiteswapError::Empty);
        }
        if notation.chars().count() > MAX_PERIOD_LENGTH {
            return Err(SiteswapError::PeriodTooLong(notation.chars().count()));
        }
        let items = notation
            .chars()
            .map(|character| {
                character
                    .to_digit(10)
                    .filter(|_| character.is_ascii_digit())
                    .map(|digit| digit as i32)
                    .unwrap_or(character as i32 - 87)
            })
            .collect::<Vec<_>>();
        Self::try_new(items)
    }

    fn validate_items(items: &CyclicArray<i32>) -> Result<(), SiteswapError> {
        if items.is_empty() {
            return Err(SiteswapError::Empty);
        }
        if items.len() > MAX_PERIOD_LENGTH {
            return Err(SiteswapError::PeriodTooLong(items.len()));
        }
        let length = items.len() as i32;
        let landings = items
            .enumerate(1)
            .map(|(position, value)| value.wrapping_add(position as i32) % length)
            .collect::<HashSet<_>>();
        if landings.len() != items.len() {
            return Err(SiteswapError::InvalidPattern);
        }
        Ok(())
    }

    pub fn items(&self) -> &CyclicArray<i32> {
        &self.items
    }

    pub fn len(&self) -> usize {
        self.items.len()
    }

    pub fn is_empty(&self) -> bool {
        false
    }

    pub fn get(&self, index: usize) -> i32 {
        self.items[index]
    }

    pub fn period(&self) -> Period {
        Period(self.len() as i32)
    }

    pub fn notation(&self) -> String {
        self.try_notation()
            .expect("siteswap contains an unrepresentable height")
    }

    pub fn try_notation(&self) -> Result<String, SiteswapError> {
        self.items
            .as_slice()
            .iter()
            .map(|height| crate::transform_height(*height))
            .collect::<Result<String, _>>()
    }

    pub fn state(&self) -> State {
        StateGenerator::calculate_state(self.items.as_slice())
    }

    pub fn interface(&self) -> Vec<i32> {
        let mut result = vec![0; self.len()];
        for (position, value) in self.items.as_slice().iter().copied().enumerate() {
            result[(position + value as usize) % self.len()] = value;
        }
        result
    }

    pub fn rotate(&self, steps: isize) -> Self {
        if self.len() <= 1 {
            return self.clone();
        }
        let period = self.len() as isize;
        let normalized = ((steps % period) + period) % period;
        if normalized == 0 {
            return self.clone();
        }
        let values = (0..self.len())
            .map(|index| self.items[index + normalized as usize])
            .collect::<Vec<_>>();
        Self::try_new(values).expect("rotation preserves siteswap validity")
    }

    /// Returns the lexicographically greatest rotation, matching the canonical
    /// representation used by the .NET Siteswap domain API.
    pub fn unique_representation(&self) -> Self {
        (1..self.len())
            .map(|steps| self.rotate(steps as isize))
            .fold(self.clone(), |best, candidate| {
                if candidate.items.as_slice() > best.items.as_slice() {
                    candidate
                } else {
                    best
                }
            })
    }

    pub fn get_local_siteswap(&self, juggler: i32, number_of_jugglers: i32) -> LocalSiteswap {
        LocalSiteswap::new(self.clone(), juggler, number_of_jugglers)
    }
}

impl TryFrom<&str> for Siteswap {
    type Error = SiteswapError;

    fn try_from(notation: &str) -> Result<Self, Self::Error> {
        Self::try_parse(notation)
    }
}

impl PartialEq for Siteswap {
    fn eq(&self, other: &Self) -> bool {
        self.notation() == other.notation()
    }
}

impl Eq for Siteswap {}

impl Hash for Siteswap {
    fn hash<H: Hasher>(&self, state: &mut H) {
        self.notation().hash(state);
    }
}

impl Display for Siteswap {
    fn fmt(&self, formatter: &mut Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.notation())
    }
}

#[cfg(test)]
mod tests {
    use super::{Siteswap, SiteswapError, MAX_PERIOD_LENGTH};
    use std::collections::HashSet;

    #[test]
    fn parses_and_formats_digit_and_letter_notation() {
        for notation in ["441", "531", "1", "97531", "7566", "aaa00"] {
            assert_eq!(Siteswap::try_parse(notation).unwrap().to_string(), notation);
        }
        assert_eq!(Siteswap::try_parse("a").unwrap().get(0), 10);
        assert_eq!(Siteswap::try_parse("z").unwrap().get(0), 35);
        assert_eq!(
            Siteswap::try_parse(&"3".repeat(MAX_PERIOD_LENGTH))
                .unwrap()
                .len(),
            MAX_PERIOD_LENGTH
        );
    }

    #[test]
    fn rejects_invalid_patterns_and_bad_or_oversized_input() {
        assert_eq!(Siteswap::try_parse("").unwrap_err(), SiteswapError::Empty);
        assert!(Siteswap::try_parse("43").is_err());
        assert!(Siteswap::try_parse("21").is_err());
        assert!(Siteswap::try_new([4, 3]).is_err());
        let negative = Siteswap::try_new([-1]).unwrap();
        assert!(negative.try_notation().is_err());
        assert!(Siteswap::try_new([1000]).is_ok());
        assert!(Siteswap::try_parse("A").is_ok());
        assert_eq!(
            Siteswap::try_parse(&"3".repeat(MAX_PERIOD_LENGTH + 1)).unwrap_err(),
            SiteswapError::PeriodTooLong(MAX_PERIOD_LENGTH + 1)
        );
    }

    #[test]
    fn rotation_normalizes_positive_and_negative_offsets() {
        let value = Siteswap::try_parse("531").unwrap();
        assert_eq!(value.rotate(1).to_string(), "315");
        assert_eq!(value.rotate(-1).to_string(), "153");
        assert_eq!(value.rotate(4), value.rotate(1));
        assert_eq!(value.rotate(0), value);
        assert_eq!(
            Siteswap::try_parse("3").unwrap().rotate(-5).to_string(),
            "3"
        );
    }

    #[test]
    fn unique_representation_is_the_greatest_rotation() {
        for (input, expected) in [("441", "441"), ("414", "441"), ("315", "531")] {
            assert_eq!(
                Siteswap::try_parse(input)
                    .unwrap()
                    .unique_representation()
                    .to_string(),
                expected
            );
        }

        let left = Siteswap::try_parse("d8d9364")
            .unwrap()
            .unique_representation();
        let right = Siteswap::try_parse("d9364d8")
            .unwrap()
            .unique_representation();
        assert_eq!(left, right);
        assert_eq!(left.to_string(), "d9364d8");
    }

    #[test]
    fn equality_and_hashing_follow_display_notation() {
        let left = Siteswap::try_parse("531").unwrap();
        let right = Siteswap::try_new([5, 3, 1]).unwrap();
        assert_eq!(left, right);
        assert_eq!(HashSet::from([left, right]).len(), 1);
    }

    #[test]
    fn interface_of_53_is_35() {
        assert_eq!(Siteswap::try_parse("53").unwrap().interface(), [3, 5]);
    }

    #[test]
    fn state_of_030_is_01() {
        assert_eq!(
            Siteswap::try_new([0, 3, 0]).unwrap().state().to_string(),
            "01"
        );
    }
}
