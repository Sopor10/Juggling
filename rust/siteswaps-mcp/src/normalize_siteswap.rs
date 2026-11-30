use schemars::JsonSchema;
use serde::Deserialize;
use siteswaps_domain::Siteswap;

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct NormalizeSiteswapArgs {
    /// Siteswap string (e.g., '531', '441', 'a7242').
    pub(super) siteswap: String,
}

pub(super) fn normalize(notation: String) -> Result<String, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(&notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    Ok(siteswap.unique_representation().notation())
}

#[cfg(test)]
mod tests {
    use super::normalize;

    #[test]
    fn canonicalizes_rotations_using_domain_unique_representation() {
        assert_eq!(normalize("531".to_owned()).unwrap(), "531");
        assert_eq!(normalize("315".to_owned()).unwrap(), "531");
        assert_eq!(normalize("441".to_owned()).unwrap(), "441");
        assert_eq!(normalize("414".to_owned()).unwrap(), "441");
        // Port of the C# unique-representation fixture (13 is `d`).
        assert_eq!(normalize("d8d9364".to_owned()).unwrap(), "d9364d8");
    }

    #[test]
    fn reports_blank_and_invalid_notation_like_dotnet() {
        assert!(normalize("  ".to_owned())
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert_eq!(
            normalize("43".to_owned()).unwrap_err(),
            "Invalid siteswap: 43"
        );
    }
}
