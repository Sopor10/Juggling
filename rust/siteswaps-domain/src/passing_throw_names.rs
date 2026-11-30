use std::collections::HashSet;

/// Named passing throws and their global heights for a juggler count.
pub struct PassingThrowNames;

impl PassingThrowNames {
    const CATALOG: [(&'static str, i32); 11] = [
        ("Zip", 2),
        ("Hold", 4),
        ("Zap", 5),
        ("Self", 6),
        ("Single", 7),
        ("Heff", 8),
        ("Double", 9),
        ("Triple S", 10),
        ("Triple", 11),
        ("Quad", 12),
        ("Quad Pass", 13),
    ];

    pub fn heights_for(base_height: i32, number_of_jugglers: i32) -> HashSet<i32> {
        let jugglers = number_of_jugglers.max(1);
        let mut result = HashSet::new();
        if base_height % 2 == 1 {
            let min = base_height - 1;
            let max = base_height + 1;
            for value in (min * jugglers + 1)..(max * jugglers) {
                let height = value / 2;
                if height % jugglers != 0 {
                    result.insert(height);
                }
            }
        } else {
            result.insert(base_height * jugglers / 2);
        }
        result
    }

    pub fn format(height: i32, number_of_jugglers: i32) -> String {
        let jugglers = number_of_jugglers.max(1);
        for (name, base_height) in Self::CATALOG {
            if Self::heights_for(base_height, jugglers).contains(&height) {
                return name.to_owned();
            }
        }
        Self::to_local_display(height, jugglers)
    }

    pub fn to_local_display(height: i32, number_of_jugglers: i32) -> String {
        let jugglers = number_of_jugglers.max(1);
        format_decimal(height as f64 / jugglers as f64)
    }
}

pub(crate) fn format_decimal(value: f64) -> String {
    let mut formatted = format!("{value:.2}");
    while formatted.contains('.') && formatted.ends_with('0') {
        formatted.pop();
    }
    if formatted.ends_with('.') {
        formatted.pop();
    }
    formatted
}

#[cfg(test)]
mod tests {
    use super::PassingThrowNames;
    use std::collections::HashSet;

    #[test]
    fn format_uses_named_throws_scaled_to_juggler_count() {
        let cases = [
            (2, 2, "Zip"),
            (2, 4, "Hold"),
            (2, 6, "Self"),
            (2, 7, "Single"),
            (2, 9, "Double"),
            (3, 3, "Zip"),
            (3, 6, "Hold"),
            (3, 9, "Self"),
            (3, 10, "Single"),
            (3, 11, "Single"),
            (3, 12, "Heff"),
        ];
        for (jugglers, height, expected) in cases {
            assert_eq!(PassingThrowNames::format(height, jugglers), expected);
        }
    }

    #[test]
    fn local_fallback_uses_invariant_compact_decimals() {
        assert_eq!(PassingThrowNames::format(1, 2), "0.5");
        assert_eq!(PassingThrowNames::format(15, 2), "7.5");
        assert_eq!(PassingThrowNames::format(1, 3), "0.33");
        assert_eq!(PassingThrowNames::format(21, 3), "7");
        assert_eq!(PassingThrowNames::format(0, 2), "0");
        assert_eq!(PassingThrowNames::format(3, 2), "1.5");
        assert_eq!(PassingThrowNames::format(6, 4), "1.5");
    }

    #[test]
    fn heights_for_matches_known_scaling_and_roundtrips_catalog() {
        assert_eq!(PassingThrowNames::heights_for(2, 2), HashSet::from([2]));
        assert_eq!(PassingThrowNames::heights_for(2, 3), HashSet::from([3]));
        assert_eq!(
            PassingThrowNames::heights_for(7, 3),
            HashSet::from([10, 11])
        );
        assert_eq!(
            PassingThrowNames::heights_for(5, 5),
            HashSet::from([11, 12, 13, 14])
        );

        for jugglers in 1..=8 {
            for (name, base_height) in SelfCatalog::VALUES {
                for height in PassingThrowNames::heights_for(base_height, jugglers) {
                    assert_eq!(PassingThrowNames::format(height, jugglers), name);
                }
            }
        }
    }

    struct SelfCatalog;
    impl SelfCatalog {
        const VALUES: [(&'static str, i32); 11] = [
            ("Zip", 2),
            ("Hold", 4),
            ("Zap", 5),
            ("Self", 6),
            ("Single", 7),
            ("Heff", 8),
            ("Double", 9),
            ("Triple S", 10),
            ("Triple", 11),
            ("Quad", 12),
            ("Quad Pass", 13),
        ];
    }
}
