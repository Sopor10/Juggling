use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use siteswaps_domain::{Siteswap, TransitionCalculator};

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct CalculateTransitionsArgs {
    /// Source siteswap string (e.g., '531', '441').
    #[serde(rename = "fromSiteswap")]
    from_siteswap: String,
    /// Target siteswap string (e.g., '531', '441').
    #[serde(rename = "toSiteswap")]
    to_siteswap: String,
    /// Maximum transition length (number of throws in the transition path).
    #[serde(rename = "maxLength")]
    max_length: i32,
    /// Maximum throw height (optional, defaults to max of both siteswaps).
    #[serde(default, rename = "maxHeight")]
    max_height: Option<i32>,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct TransitionInfo {
    from_siteswap: String,
    to_siteswap: String,
    throws: Vec<ThrowInfo>,
    length: usize,
    pretty_print: String,
    is_valid: bool,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct ThrowInfo {
    value: i32,
    starting_state: String,
    ending_state: String,
}

pub(super) fn calculate(args: CalculateTransitionsArgs) -> Result<Vec<TransitionInfo>, String> {
    if args.from_siteswap.trim().is_empty() {
        return Err("Source siteswap cannot be null or empty.".to_owned());
    }
    if args.to_siteswap.trim().is_empty() {
        return Err("Target siteswap cannot be null or empty.".to_owned());
    }
    if args.max_length < 0 {
        return Err("Maximum transition length must be non-negative.".to_owned());
    }
    let from = Siteswap::try_parse(&args.from_siteswap)
        .map_err(|_| format!("Invalid source siteswap: {}", args.from_siteswap))?;
    let to = Siteswap::try_parse(&args.to_siteswap)
        .map_err(|_| format!("Invalid target siteswap: {}", args.to_siteswap))?;
    let from_sum: i64 = from.items().as_slice().iter().map(|&x| i64::from(x)).sum();
    let to_sum: i64 = to.items().as_slice().iter().map(|&x| i64::from(x)).sum();
    if from_sum * to.len() as i64 != to_sum * from.len() as i64 {
        let from_average = from_sum as f64 / from.len() as f64;
        let to_average = to_sum as f64 / to.len() as f64;
        return Err(format!("Source and target must use the same number of objects (from: {from_average}, to: {to_average})."));
    }

    Ok(
        TransitionCalculator::create_transitions(&from, &to, args.max_length, args.max_height)
            .into_iter()
            .map(|transition| TransitionInfo {
                from_siteswap: transition.from.notation(),
                to_siteswap: transition.to.notation(),
                throws: transition
                    .throws
                    .iter()
                    .map(|throw| ThrowInfo {
                        value: throw.value,
                        starting_state: throw.starting_state.to_string(),
                        ending_state: throw.ending_state.to_string(),
                    })
                    .collect(),
                length: transition.throws.len(),
                pretty_print: transition.pretty_print(),
                is_valid: transition.is_valid(),
            })
            .collect(),
    )
}

#[cfg(test)]
mod tests {
    use super::{calculate, CalculateTransitionsArgs};

    fn args(
        from: &str,
        to: &str,
        max_length: i32,
        max_height: Option<i32>,
    ) -> CalculateTransitionsArgs {
        CalculateTransitionsArgs {
            from_siteswap: from.to_owned(),
            to_siteswap: to.to_owned(),
            max_length,
            max_height,
        }
    }

    #[test]
    fn matches_dotnet_transition_snapshots() {
        let equal_state = calculate(args("3", "531", 3, Some(5))).unwrap();
        assert_eq!(equal_state.len(), 1);
        assert_eq!(equal_state[0].pretty_print, "3 --> 531");

        let same = calculate(args("531", "531", 1, None)).unwrap();
        assert_eq!(same.len(), 1);
        assert_eq!(same[0].pretty_print, "531 --> 531");
        assert_eq!(same[0].length, 0);
        assert!(same[0].throws.is_empty());

        let direct = calculate(args("531", "414", 1, None)).unwrap();
        assert_eq!(direct.len(), 1);
        assert_eq!(direct[0].pretty_print, "531 -4-> 414");

        let mut paths = calculate(args("531", "414", 3, None))
            .unwrap()
            .into_iter()
            .map(|path| path.pretty_print)
            .collect::<Vec<_>>();
        paths.sort();
        assert_eq!(paths, ["531 -4-> 414", "531 -52-> 414"]);

        let mut limited = calculate(args("441", "51", 3, Some(5)))
            .unwrap()
            .into_iter()
            .map(|path| path.pretty_print)
            .collect::<Vec<_>>();
        limited.sort();
        assert_eq!(limited, ["441 -4-> 51", "441 -52-> 51"]);
    }

    #[test]
    fn returns_throw_fields_and_camel_case_schema() {
        let result = calculate(args("531", "414", 1, None)).unwrap();
        let throw = &result[0].throws[0];
        assert_eq!(throw.value, 4);
        assert!(!throw.starting_state.is_empty());
        assert!(!throw.ending_state.is_empty());
        let json = serde_json::to_value(&result[0]).unwrap();
        for field in ["fromSiteswap", "toSiteswap", "prettyPrint", "isValid"] {
            assert!(json.get(field).is_some(), "missing field {field}");
        }
        assert!(json["throws"][0].get("startingState").is_some());
    }

    #[test]
    fn validates_inputs_and_optional_height_bound() {
        for (input, message) in [
            (
                args(" ", "531", 1, None),
                "Source siteswap cannot be null or empty",
            ),
            (
                args("531", " ", 1, None),
                "Target siteswap cannot be null or empty",
            ),
            (args("43", "531", 1, None), "Invalid source siteswap: 43"),
            (args("531", "43", 1, None), "Invalid target siteswap: 43"),
            (
                args("531", "441", -1, None),
                "Maximum transition length must be non-negative",
            ),
            (args("3", "4444", 2, None), "same number of objects"),
        ] {
            assert!(calculate(input).unwrap_err().contains(message));
        }
        let transitions = calculate(args("531", "414", 3, Some(4))).unwrap();
        assert!(transitions
            .iter()
            .all(|transition| transition.throws.iter().all(|throw| throw.value <= 4)));
    }
}
