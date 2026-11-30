use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use siteswaps_domain::{CausalDiagramGenerator, CyclicArray, Hand, Person, Siteswap};

fn default_hands() -> i32 {
    2
}

#[derive(Debug, Deserialize, JsonSchema)]
pub(super) struct GenerateCausalDiagramArgs {
    /// Siteswap string (e.g., '531', '441', 'a7242').
    pub(super) siteswap: String,
    /// Number of hands (default: 2).
    #[serde(default = "default_hands", rename = "numberOfHands")]
    pub(super) number_of_hands: i32,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct CausalDiagramInfo {
    siteswap: String,
    number_of_hands: i32,
    throws: Vec<CausalDiagramThrow>,
    transitions: Vec<CausalDiagramTransition>,
    max_time: f64,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct CausalDiagramThrow {
    hand: String,
    person: String,
    height: i32,
    time: f64,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct CausalDiagramTransition {
    from_hand: String,
    from_person: String,
    from_height: i32,
    from_time: f64,
    to_hand: String,
    to_person: String,
    to_height: i32,
    to_time: f64,
}

pub(super) fn generate(
    notation: String,
    number_of_hands: i32,
) -> Result<CausalDiagramInfo, String> {
    if notation.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    if number_of_hands < 1 {
        return Err("Number of hands must be at least 1.".to_owned());
    }
    let siteswap =
        Siteswap::try_parse(&notation).map_err(|_| format!("Invalid siteswap: {notation}"))?;
    let hands_count = number_of_hands as usize;
    let person = Person::new("A");
    let hands = CyclicArray::new((0..hands_count).map(|index| {
        let name = match index {
            0 => "R".to_owned(),
            1 => "L".to_owned(),
            _ => format!("H{}", index + 1),
        };
        Hand::new(name, person.clone())
    }));
    let diagram = CausalDiagramGenerator::generate(&siteswap, &hands);
    let throws = diagram
        .throws
        .iter()
        .map(|throw| CausalDiagramThrow {
            hand: throw.hand.name.clone(),
            person: throw.hand.person.name.clone(),
            height: throw.height,
            time: throw.time,
        })
        .collect();
    let transitions = diagram
        .transitions
        .iter()
        .map(|transition| CausalDiagramTransition {
            from_hand: transition.start.hand.name.clone(),
            from_person: transition.start.hand.person.name.clone(),
            from_height: transition.start.height,
            from_time: transition.start.time,
            to_hand: transition.end.hand.name.clone(),
            to_person: transition.end.hand.person.name.clone(),
            to_height: transition.end.height,
            to_time: transition.end.time,
        })
        .collect();
    let max_time = diagram
        .max_time()
        .ok_or_else(|| "Causal diagram contains no throws.".to_owned())?;
    Ok(CausalDiagramInfo {
        siteswap: siteswap.notation(),
        number_of_hands,
        throws,
        transitions,
        max_time,
    })
}

#[cfg(test)]
mod tests {
    use super::generate;

    #[test]
    fn matches_causal_diagram_source_data_for_default_and_custom_hands() {
        let diagram = generate("531".to_owned(), 2).unwrap();
        assert_eq!(diagram.siteswap, "531");
        assert_eq!(diagram.number_of_hands, 2);
        assert_eq!(diagram.throws.len(), 6);
        assert_eq!(diagram.transitions.len(), 5);
        assert_eq!(
            diagram
                .throws
                .iter()
                .map(|throw| throw.time)
                .collect::<Vec<_>>(),
            [0.0, 0.5, 1.0, 1.5, 2.0, 2.5]
        );
        assert_eq!(diagram.max_time, 2.5);
        assert_eq!(diagram.throws[0].hand, "R");
        assert_eq!(diagram.throws[1].hand, "L");
        assert_eq!(diagram.throws[0].person, "A");

        let custom = generate("531".to_owned(), 4).unwrap();
        assert_eq!(custom.number_of_hands, 4);
        assert_eq!(custom.throws.len(), 12);
        assert_eq!(custom.transitions.len(), 11);
        assert_eq!(custom.throws[2].hand, "H3");
        assert_eq!(custom.max_time, 2.75);
        let json = serde_json::to_value(custom).unwrap();
        assert!(json.get("numberOfHands").is_some());
        assert!(json.get("maxTime").is_some());
        assert!(json["transitions"][0].get("fromHeight").is_some());
    }

    #[test]
    fn validates_hands_and_siteswap_input() {
        assert!(generate("531".to_owned(), 0)
            .unwrap_err()
            .contains("at least 1"));
        assert!(generate("531".to_owned(), -1)
            .unwrap_err()
            .contains("at least 1"));
        assert!(generate(" ".to_owned(), 2)
            .unwrap_err()
            .contains("cannot be null or empty"));
        assert_eq!(
            generate("43".to_owned(), 2).unwrap_err(),
            "Invalid siteswap: 43"
        );
    }
}
