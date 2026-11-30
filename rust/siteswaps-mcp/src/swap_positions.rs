use schemars::JsonSchema;
use serde::Deserialize;
use siteswaps_domain::{transform_height, Siteswap};

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct SwapPositionsArgs {
    /// Siteswap string (e.g., '531', '441', 'a7242').
    pub(super) siteswap: String,
    /// First position index (zero-based).
    pub(super) position1: i32,
    /// Second position index (zero-based).
    pub(super) position2: i32,
}

pub(super) fn swap(notation: String, position1: i32, position2: i32) -> Result<String, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(&notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    if position1 < 0 || position2 < 0 {
        return Err("Position indices must be non-negative.".to_owned());
    }
    if position1 as usize >= siteswap.len() {
        return Err(format!(
            "position1 ({position1}) is out of range for siteswap length {}.",
            siteswap.len()
        ));
    }
    if position2 as usize >= siteswap.len() {
        return Err(format!(
            "position2 ({position2}) is out of range for siteswap length {}.",
            siteswap.len()
        ));
    }
    // Match Siteswap.Swap: exchange the landing sites by adjusting each throw
    // by the positional distance. This intentionally does not revalidate the
    // resulting pattern, matching the C# constructor behavior.
    let mut items = siteswap.items().as_slice().to_vec();
    let x = position1 as usize;
    let y = position2 as usize;
    let delta = position2 - position1;
    (items[x], items[y]) = (items[y] + delta, items[x] - delta);
    items
        .into_iter()
        .map(|height| {
            transform_height(height).map_err(|_| "Negative values are not allowed".to_owned())
        })
        .collect()
}

#[cfg(test)]
mod tests {
    use super::swap;

    #[test]
    fn swaps_positions_according_to_dotnet_site_swap_rule() {
        assert_eq!(swap("531".into(), 0, 1).unwrap(), "441");
        assert_eq!(swap("531".into(), 1, 1).unwrap(), "531");
        assert_eq!(swap("a7242".into(), 0, 1).unwrap(), "89242");
    }

    #[test]
    fn validates_notation_and_position_bounds() {
        assert!(swap(" ".into(), 0, 1)
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert_eq!(swap("43".into(), 0, 1).unwrap_err(), "Invalid siteswap: 43");
        assert!(swap("531".into(), -1, 1)
            .unwrap_err()
            .contains("non-negative"));
        assert!(swap("531".into(), 0, 99)
            .unwrap_err()
            .contains("position2 (99) is out of range"));
    }
}
