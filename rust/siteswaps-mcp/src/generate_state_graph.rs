use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use siteswaps_domain::Siteswap;

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct GenerateStateGraphArgs {
    /// Siteswap string (e.g., '531', '441', 'a7242').
    pub(super) siteswap: String,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct StateGraphInfo {
    siteswap: String,
    nodes: Vec<String>,
    edges: Vec<StateGraphEdge>,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct StateGraphEdge {
    from_state: String,
    to_state: String,
    throw_value: i32,
}

pub(super) fn generate(notation: String) -> Result<StateGraphInfo, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(&notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    // The .NET graph is populated while walking throws in source order. Keep
    // that first-seen order in its JSON lists, collapsing set duplicates.
    let mut nodes = Vec::new();
    let mut edges: Vec<StateGraphEdge> = Vec::new();
    for index in 0..siteswap.len() {
        let current = siteswap.rotate(index as isize);
        let next = siteswap.rotate((index + 1) as isize);
        let from_state = current.state().to_string();
        let to_state = next.state().to_string();
        for state in [&from_state, &to_state] {
            if !nodes.contains(state) {
                nodes.push(state.clone());
            }
        }
        let edge = StateGraphEdge {
            from_state,
            to_state,
            throw_value: siteswap.get(index),
        };
        if !edges.iter().any(|existing| {
            existing.from_state == edge.from_state
                && existing.to_state == edge.to_state
                && existing.throw_value == edge.throw_value
        }) {
            edges.push(edge);
        }
    }
    Ok(StateGraphInfo {
        siteswap: siteswap.notation(),
        nodes,
        edges,
    })
}

#[cfg(test)]
mod tests {
    use super::generate;

    #[test]
    fn generates_the_expected_531_and_441_state_graphs() {
        let graph = generate("531".to_owned()).unwrap();
        assert_eq!(graph.siteswap, "531");
        assert_eq!(graph.nodes, ["111", "11001", "1011"]);
        assert_eq!(
            graph
                .edges
                .iter()
                .map(|edge| (
                    edge.from_state.as_str(),
                    edge.to_state.as_str(),
                    edge.throw_value
                ))
                .collect::<Vec<_>>(),
            [
                ("111", "11001", 5),
                ("11001", "1011", 3),
                ("1011", "111", 1)
            ]
        );
        assert_eq!(graph.nodes.len(), 3);
        assert_eq!(graph.edges.len(), 3);
        assert!(graph.edges.iter().all(|edge| edge.throw_value > 0));
        assert!(graph
            .edges
            .iter()
            .all(|edge| graph.nodes.contains(&edge.from_state)
                && graph.nodes.contains(&edge.to_state)));

        let graph_441 = generate("441".to_owned()).unwrap();
        assert_eq!(graph_441.nodes.len(), 3);
        assert_eq!(graph_441.edges.len(), 3);
        let json = serde_json::to_value(graph_441).unwrap();
        assert!(json.get("siteswap").is_some());
        assert!(json["edges"][0].get("fromState").is_some());
        assert!(json["edges"][0].get("throwValue").is_some());
    }

    #[test]
    fn rejects_blank_or_invalid_siteswap() {
        assert!(generate(" ".to_owned())
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert_eq!(
            generate("43".to_owned()).unwrap_err(),
            "Invalid siteswap: 43"
        );
    }
}
