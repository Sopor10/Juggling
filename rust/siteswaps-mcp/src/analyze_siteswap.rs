use schemars::JsonSchema;
use serde::Serialize;
use siteswaps_domain::{Orbit, Siteswap};

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct SiteswapAnalysis {
    siteswap: String,
    period: i32,
    number_of_objects: f64,
    max_height: i32,
    length: usize,
    is_excited_state: bool,
    current_state: String,
    orbits: Vec<OrbitInfo>,
    all_states: Vec<StateInfo>,
    interface: String,
    number_of_jugglers: i32,
    pass_or_self: Vec<String>,
    interface_pass_or_self: Vec<String>,
    jugglers: Vec<JugglerInfo>,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct JugglerInfo {
    juggler_index: i32,
    local_notation: String,
    global_notation: String,
    average_objects: f64,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct OrbitInfo {
    display_value: String,
    items: Vec<i32>,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct StateInfo {
    state: String,
    siteswaps: Vec<String>,
}

pub(super) fn analyze(notation: &str, number_of_jugglers: i32) -> Result<SiteswapAnalysis, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    if number_of_jugglers < 1 {
        return Err("Number of jugglers must be at least 1.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    let items = siteswap.items().as_slice();
    let number_of_objects =
        items.iter().map(|&height| height as f64).sum::<f64>() / items.len() as f64;
    let is_excited_state = items
        .iter()
        .enumerate()
        .any(|(position, &height)| position as f64 + (height as f64) < number_of_objects);
    let interface = siteswap
        .interface()
        .iter()
        .map(|&height| siteswaps_domain::transform_height(height).map_err(|e| e.to_string()))
        .collect::<Result<String, _>>()?;
    let pass_or_self = items
        .iter()
        .map(|&height| {
            if height % number_of_jugglers == 0 {
                "s"
            } else {
                "p"
            }
            .to_owned()
        })
        .collect();
    let interface_pass_or_self = siteswap
        .interface()
        .iter()
        .map(|&height| {
            if height % number_of_jugglers == 0 {
                "s"
            } else {
                "p"
            }
            .to_owned()
        })
        .collect();
    let jugglers = (0..number_of_jugglers)
        .map(|juggler_index| {
            let local = siteswap.get_local_siteswap(juggler_index, number_of_jugglers);
            JugglerInfo {
                juggler_index,
                local_notation: local.local_notation(),
                global_notation: local.global_notation(),
                average_objects: local.average(),
            }
        })
        .collect();

    // Keep insertion order, matching the .NET dictionary's first-seen state
    // ordering while grouping every rotation that produces that state.
    let mut all_states: Vec<StateInfo> = Vec::new();
    for rotation in 0..siteswap.len() {
        let rotated = siteswap.rotate(rotation as isize);
        let state = rotated.state().to_string();
        let notation = rotated.notation();
        if let Some(entry) = all_states.iter_mut().find(|entry| entry.state == state) {
            entry.siteswaps.push(notation);
        } else {
            all_states.push(StateInfo {
                state,
                siteswaps: vec![notation],
            });
        }
    }

    let orbits = Orbit::create_from(&siteswap)
        .into_iter()
        .filter(|orbit| orbit.has_balls())
        .map(|orbit| OrbitInfo {
            display_value: orbit.display_value(),
            items: orbit.items().to_vec(),
        })
        .collect();

    Ok(SiteswapAnalysis {
        siteswap: siteswap.notation(),
        period: siteswap.period().0,
        number_of_objects,
        max_height: *items.iter().max().expect("validated siteswap is nonempty"),
        length: siteswap.len(),
        is_excited_state,
        current_state: siteswap.state().to_string(),
        orbits,
        all_states,
        interface,
        number_of_jugglers,
        pass_or_self,
        interface_pass_or_self,
        jugglers,
    })
}

#[cfg(test)]
mod tests {
    use super::analyze;

    #[test]
    fn analyzes_531_with_orbits_states_and_juggler_data() {
        let result = analyze("531", 2).unwrap();
        assert_eq!(result.siteswap, "531");
        assert_eq!(result.period, 3);
        assert_eq!(result.number_of_objects, 3.0);
        assert_eq!(result.length, 3);
        assert_eq!(result.interface, "135");
        assert!(!result.is_excited_state);
        assert_eq!(result.orbits.len(), 2);
        assert_eq!(result.all_states.len(), 3);
        assert_eq!(result.pass_or_self, ["p", "p", "p"]);
        assert_eq!(result.jugglers.len(), 2);

        let json = serde_json::to_value(result).unwrap();
        for field in [
            "numberOfObjects",
            "maxHeight",
            "currentState",
            "allStates",
            "passOrSelf",
            "interfacePassOrSelf",
            "numberOfJugglers",
        ] {
            assert!(json.get(field).is_some(), "missing camelCase field {field}");
        }
    }

    #[test]
    fn rejects_blank_invalid_and_nonpositive_juggler_count() {
        assert!(analyze("  ", 2)
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert!(analyze("43", 2)
            .unwrap_err()
            .contains("Invalid siteswap: 43"));
        assert!(analyze("531", 0).unwrap_err().contains("at least 1"));
    }
}
