use crate::LocalPeriod;

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct Period(pub i32);

impl Period {
    pub fn get_local_period(self, number_of_jugglers: i32) -> LocalPeriod {
        assert_ne!(number_of_jugglers, 0, "number of jugglers must not be zero");
        if self.0 % number_of_jugglers == 0 {
            LocalPeriod(self.0 / number_of_jugglers)
        } else {
            LocalPeriod(self.0)
        }
    }
}

#[cfg(test)]
mod tests {
    use crate::Period;

    #[test]
    fn local_period_divides_only_when_evenly_shared() {
        assert_eq!(Period(6).get_local_period(2).0, 3);
        assert_eq!(Period(5).get_local_period(2).0, 5);
        assert_eq!(Period(6).get_local_period(3).0, 2);
    }
}
