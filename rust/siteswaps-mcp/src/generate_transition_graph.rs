use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use siteswaps_domain::{Siteswap, TransitionCalculator};

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct GenerateTransitionGraphArgs {
    /// Comma-separated list of siteswaps (e.g., '531,441,423').
    pub(super) siteswaps: String,
    /// Maximum transition length (number of throws in transition paths).
    #[serde(rename = "maxLength")]
    pub(super) max_length: i32,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct TransitionGraphInfo {
    siteswaps: String,
    max_length: i32,
    nodes: Vec<String>,
    edges: Vec<TransitionGraphEdge>,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct TransitionGraphEdge {
    from_siteswap: String,
    to_siteswap: String,
    transition: String,
}

pub(super) fn generate(input: String, max_length: i32) -> Result<TransitionGraphInfo, String> {
    if input.trim().is_empty() {
        return Err("Siteswaps string cannot be null or empty.".to_owned());
    }
    if max_length < 1 {
        return Err("Maximum transition length must be at least 1.".to_owned());
    }
    let names = input
        .split(',')
        .map(str::trim)
        .filter(|value| !value.is_empty())
        .collect::<Vec<_>>();
    if names.is_empty() {
        return Err("At least one siteswap must be provided.".to_owned());
    }
    let mut siteswaps = Vec::new();
    for notation in names {
        let siteswap =
            Siteswap::try_parse(notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
        if !siteswaps.contains(&siteswap) {
            siteswaps.push(siteswap);
        }
    }

    let mut nodes = Vec::new();
    let mut edges = Vec::new();
    for length in 1..=max_length {
        for from in &siteswaps {
            for to in siteswaps.iter().filter(|to| *to != from) {
                let from_name = from.notation();
                let to_name = to.notation();
                if !nodes.contains(&from_name) {
                    nodes.push(from_name.clone());
                }
                if !nodes.contains(&to_name) {
                    nodes.push(to_name.clone());
                }
                for transition in TransitionCalculator::create_transitions(from, to, length, None) {
                    let description = transition.pretty_print();
                    if !edges.iter().any(|edge: &TransitionGraphEdge| {
                        edge.from_siteswap == from_name
                            && edge.to_siteswap == to_name
                            && edge.transition == description
                    }) {
                        edges.push(TransitionGraphEdge {
                            from_siteswap: from_name.clone(),
                            to_siteswap: to_name.clone(),
                            transition: description,
                        });
                    }
                }
            }
        }
    }
    Ok(TransitionGraphInfo {
        siteswaps: input,
        max_length,
        nodes,
        edges,
    })
}

#[cfg(test)]
mod tests {
    use super::generate;

    #[test]
    fn generates_transition_graph_from_dotnet_transition_snapshots() {
        let graph = generate("531,441".to_owned(), 2).unwrap();
        assert_eq!(graph.siteswaps, "531,441");
        assert_eq!(graph.max_length, 2);
        assert_eq!(graph.nodes, ["531", "441"]);
        assert!(graph
            .edges
            .iter()
            .any(|edge| edge.transition == "531 --> 441"));
        assert!(graph
            .edges
            .iter()
            .any(|edge| edge.transition == "441 --> 531"));
        let json = serde_json::to_value(graph).unwrap();
        assert!(json.get("maxLength").is_some());
        assert!(json["edges"][0].get("fromSiteswap").is_some());
    }

    #[test]
    fn validates_comma_separated_inputs_and_length() {
        assert_eq!(
            generate(" , ,".into(), 1).unwrap_err(),
            "At least one siteswap must be provided."
        );
        assert!(generate(" ".into(), 1)
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert!(generate("531".into(), 0)
            .unwrap_err()
            .contains("at least 1"));
        assert_eq!(
            generate("43".into(), 1).unwrap_err(),
            "Invalid siteswap: 43"
        );
        assert_eq!(
            generate("531".into(), 1).unwrap().nodes,
            Vec::<String>::new()
        );
    }
}
