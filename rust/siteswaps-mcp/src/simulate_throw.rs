use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use siteswaps_domain::{Siteswap, Throw};

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct SimulateThrowArgs {
    /// Siteswap string (e.g., '531', '441', 'a7242').
    pub(super) siteswap: String,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct ThrowSimulationResult {
    original_siteswap: String,
    new_siteswap: String,
    throw_value: i32,
    starting_state: String,
    ending_state: String,
    pretty_print: String,
}

pub(super) fn simulate(notation: String) -> Result<ThrowSimulationResult, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(&notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    let rotated = siteswap.rotate(1);
    let throw = Throw::new(siteswap.state(), rotated.state(), siteswap.get(0));
    Ok(ThrowSimulationResult {
        original_siteswap: siteswap.notation(),
        new_siteswap: rotated.notation(),
        throw_value: throw.value,
        starting_state: throw.starting_state.to_string(),
        ending_state: throw.ending_state.to_string(),
        pretty_print: throw.pretty_print(),
    })
}

#[cfg(test)]
mod tests {
    use super::simulate;

    #[test]
    fn simulates_531_throw_with_dotnet_rotation_and_state_output() {
        let result = simulate("531".into()).unwrap();
        assert_eq!(result.original_siteswap, "531");
        assert_eq!(result.new_siteswap, "315");
        assert_eq!(result.throw_value, 5);
        assert_eq!(result.starting_state, "111");
        assert_eq!(result.ending_state, "11001");
        assert_eq!(result.pretty_print, "111 -5> 11001 : 11001");
        let json = serde_json::to_value(result).unwrap();
        for field in [
            "originalSiteswap",
            "newSiteswap",
            "throwValue",
            "startingState",
            "endingState",
            "prettyPrint",
        ] {
            assert!(json.get(field).is_some(), "missing field {field}");
        }
    }

    #[test]
    fn rejects_blank_or_invalid_siteswap() {
        assert!(simulate(" ".into())
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert_eq!(simulate("43".into()).unwrap_err(), "Invalid siteswap: 43");
    }
}
