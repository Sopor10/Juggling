use crate::{to_siteswap_string, Siteswap};

/// A periodic subset of throws belonging to one object orbit.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Orbit {
    items: Vec<i32>,
}

impl Orbit {
    pub fn new(items: Vec<i32>) -> Self {
        Self { items }
    }

    pub fn items(&self) -> &[i32] {
        &self.items
    }

    pub fn display_value(&self) -> String {
        self.items
            .iter()
            .map(|&height| to_siteswap_string(height))
            .collect()
    }

    pub fn has_balls(&self) -> bool {
        !self.items.is_empty() && self.items.iter().sum::<i32>() > 0
    }

    pub fn create_from(siteswap: &Siteswap) -> Vec<Self> {
        let length = siteswap.len();
        let mut visited = vec![false; length];
        let mut result = Vec::new();

        for start in 0..length {
            if visited[start] {
                continue;
            }

            let mut indices = Vec::new();
            let mut current = start;
            loop {
                visited[current] = true;
                indices.push(current);
                current = (current + siteswap.get(current) as usize) % length;
                if current == start {
                    break;
                }
            }

            let mut values = vec![0; length];
            for index in indices {
                values[index] = siteswap.get(index);
            }
            let orbit = Self::new(values);
            if orbit.has_balls() {
                result.push(orbit);
            }
        }
        result
    }
}

#[cfg(test)]
mod tests {
    use super::Orbit;
    use crate::Siteswap;

    #[test]
    fn groups_siteswap_positions_into_orbits_and_drops_empty_orbits() {
        let siteswap = Siteswap::try_parse("531").unwrap();
        let orbits = Orbit::create_from(&siteswap);
        assert_eq!(orbits.len(), 2);
        assert_eq!(orbits[0].items(), [5, 0, 1]);
        assert_eq!(orbits[1].items(), [0, 3, 0]);
        assert!(orbits.iter().all(Orbit::has_balls));
        assert!(Orbit::create_from(&Siteswap::try_parse("0").unwrap()).is_empty());
    }

    #[test]
    fn display_uses_siteswap_throw_notation() {
        let orbit = Orbit::new(vec![10, 11, 0]);
        assert_eq!(orbit.display_value(), "ab0");
        assert!(orbit.has_balls());
        assert!(!Orbit::new(vec![0, 0]).has_balls());
    }
}
