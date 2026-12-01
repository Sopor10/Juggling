use crate::{passing_throw_names::format_decimal, Siteswap};

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct LocalSiteswap {
    siteswap: Siteswap,
    juggler: i32,
    number_of_jugglers: i32,
}

impl LocalSiteswap {
    pub fn new(siteswap: Siteswap, juggler: i32, number_of_jugglers: i32) -> Self {
        assert_ne!(number_of_jugglers, 0, "number of jugglers must not be zero");
        Self {
            siteswap,
            juggler,
            number_of_jugglers,
        }
    }

    pub fn global_notation(&self) -> String {
        self.to_string()
    }

    pub fn local_notation(&self) -> String {
        self.local_siteswap_real()
            .into_iter()
            .map(|height| format_decimal(height as f64 / self.number_of_jugglers as f64))
            .collect::<Vec<_>>()
            .join(" ")
    }

    fn local_siteswap_real(&self) -> Vec<i32> {
        let length = self
            .siteswap
            .period()
            .get_local_period(self.number_of_jugglers)
            .0;
        (0..length)
            .map(|index| {
                let position = self.juggler + index * self.number_of_jugglers;
                self.siteswap.items()[usize::try_from(position).expect("negative local index")]
            })
            .collect()
    }

    pub fn average(&self) -> f64 {
        let values = self.local_siteswap_real();
        values.iter().map(|value| *value as f64).sum::<f64>()
            / values.len() as f64
            / self.number_of_jugglers as f64
    }

    pub fn is_valid_as_global_siteswap(&self) -> bool {
        let items = self.local_siteswap_real();
        items
            .iter()
            .enumerate()
            .map(|(index, value)| (value + index as i32) % items.len() as i32)
            .collect::<std::collections::HashSet<_>>()
            .len()
            == items.len()
    }

    fn format_real(values: &[i32]) -> String {
        values
            .iter()
            .map(|value| crate::to_siteswap_string(*value))
            .collect()
    }
}

impl std::fmt::Display for LocalSiteswap {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&Self::format_real(&self.local_siteswap_real()))
    }
}

#[cfg(test)]
mod tests {
    use crate::Siteswap;

    #[test]
    fn local_siteswap_selects_the_juggler_lane_and_formats_height_names() {
        let siteswap = Siteswap::try_parse("97531").unwrap();
        let lane = siteswap.get_local_siteswap(1, 2);
        assert_eq!(lane.global_notation(), "73951");
        assert_eq!(lane.local_notation(), "3.5 1.5 4.5 2.5 0.5");
        assert_eq!(lane.average(), 2.5);
    }

    #[test]
    fn local_period_uses_full_period_if_not_evenly_divisible() {
        let siteswap = Siteswap::try_parse("97531").unwrap();
        let lane = siteswap.get_local_siteswap(0, 2);
        assert_eq!(lane.global_notation(), "95173");
        assert_eq!(lane.local_notation(), "4.5 2.5 0.5 3.5 1.5");
    }

    #[test]
    fn local_period_is_divided_when_period_is_a_multiple_of_jugglers() {
        let siteswap = Siteswap::try_parse("531").unwrap();
        let lane = siteswap.get_local_siteswap(1, 3);
        assert_eq!(lane.global_notation(), "3");
        assert_eq!(lane.local_notation(), "1");
    }

    #[test]
    fn local_siteswap_global_validity_checks_distinct_landings() {
        let valid = Siteswap::try_parse("97531")
            .unwrap()
            .get_local_siteswap(0, 1);
        assert!(valid.is_valid_as_global_siteswap());
        let invalid = Siteswap::try_parse("531").unwrap().get_local_siteswap(0, 2);
        assert!(!invalid.is_valid_as_global_siteswap());
    }
}
