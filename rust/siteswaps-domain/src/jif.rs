use crate::{Siteswap, SiteswapDiagramBuilder};
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};

fn is_none<T>(value: &Option<T>) -> bool {
    value.is_none()
}
fn serialize_optional_number<S: serde::Serializer>(
    value: &Option<f64>,
    serializer: S,
) -> Result<S::Ok, S::Error> {
    match value {
        Some(value)
            if value.fract() == 0.0 && *value >= i64::MIN as f64 && *value < i64::MAX as f64 =>
        {
            serializer.serialize_i64(*value as i64)
        }
        Some(value) => serializer.serialize_f64(*value),
        None => serializer.serialize_none(),
    }
}
fn serialize_optional_number_vec<S: serde::Serializer>(
    value: &Option<Vec<f64>>,
    serializer: S,
) -> Result<S::Ok, S::Error> {
    match value {
        Some(values) => {
            use serde::ser::SerializeSeq;
            let mut seq = serializer.serialize_seq(Some(values.len()))?;
            for value in values {
                if value.fract() == 0.0 && *value >= i64::MIN as f64 && *value < i64::MAX as f64 {
                    seq.serialize_element(&(*value as i64))?;
                } else {
                    seq.serialize_element(value)?;
                }
            }
            seq.end()
        }
        None => serializer.serialize_none(),
    }
}

/// Open JIF JSON document. Unknown properties are retained at every modeled level.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifPattern {
    #[serde(rename = "jif", skip_serializing_if = "is_none")]
    pub version: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub meta: Option<JifMeta>,
    #[serde(rename = "highLevelDescription", skip_serializing_if = "is_none")]
    pub high_level_description: Option<JifHighLevelDescription>,
    #[serde(skip_serializing_if = "is_none")]
    pub jugglers: Option<Vec<JifJuggler>>,
    #[serde(skip_serializing_if = "is_none")]
    pub limbs: Option<Vec<JifLimb>>,
    #[serde(skip_serializing_if = "is_none")]
    pub props: Option<Vec<JifObject>>,
    #[serde(skip_serializing_if = "is_none")]
    pub objects: Option<Vec<JifObject>>,
    #[serde(
        rename = "timeStretchFactor",
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number"
    )]
    pub time_stretch_factor: Option<f64>,
    #[serde(skip_serializing_if = "is_none")]
    pub valid: Option<bool>,
    #[serde(skip_serializing_if = "is_none")]
    pub repetition: Option<JifRepetition>,
    #[serde(skip_serializing_if = "is_none")]
    pub throws: Option<Vec<JifThrow>>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifMeta {
    #[serde(skip_serializing_if = "is_none")]
    pub name: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub generator: Option<String>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifHighLevelDescription {
    #[serde(rename = "type", skip_serializing_if = "is_none")]
    pub kind: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub description: Option<String>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifJuggler {
    #[serde(skip_serializing_if = "is_none")]
    pub name: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub label: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub becomes: Option<i32>,
    #[serde(
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number_vec"
    )]
    pub position: Option<Vec<f64>>,
    #[serde(
        rename = "lookAt",
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number_vec"
    )]
    pub look_at: Option<Vec<f64>>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifLimb {
    #[serde(skip_serializing_if = "is_none")]
    pub juggler: Option<usize>,
    #[serde(skip_serializing_if = "is_none")]
    pub label: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub kind: Option<String>,
    #[serde(rename = "type", skip_serializing_if = "is_none")]
    pub limb_type: Option<String>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifObject {
    #[serde(skip_serializing_if = "is_none")]
    pub color: Option<String>,
    #[serde(rename = "type", skip_serializing_if = "is_none")]
    pub object_type: Option<String>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifRepetition {
    #[serde(skip_serializing_if = "is_none")]
    pub period: Option<usize>,
    #[serde(rename = "limbPermutation", skip_serializing_if = "is_none")]
    pub limb_permutation: Option<Vec<usize>>,
    #[serde(rename = "propPermutation", skip_serializing_if = "is_none")]
    pub prop_permutation: Option<Vec<usize>>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct JifThrow {
    #[serde(
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number"
    )]
    pub time: Option<f64>,
    #[serde(
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number"
    )]
    pub duration: Option<f64>,
    #[serde(skip_serializing_if = "is_none")]
    pub from: Option<usize>,
    #[serde(skip_serializing_if = "is_none")]
    pub to: Option<usize>,
    #[serde(skip_serializing_if = "is_none")]
    pub label: Option<String>,
    #[serde(skip_serializing_if = "is_none")]
    pub prop: Option<usize>,
    #[serde(skip_serializing_if = "is_none")]
    pub spins: Option<i32>,
    #[serde(
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number"
    )]
    pub dwell: Option<f64>,
    #[serde(rename = "isManipulated", skip_serializing_if = "is_none")]
    pub is_manipulated: Option<bool>,
    #[serde(
        skip_serializing_if = "is_none",
        serialize_with = "serialize_optional_number_vec"
    )]
    pub axis: Option<Vec<f64>>,
    #[serde(flatten)]
    pub additional_fields: Map<String, Value>,
}

const PROP_COLORS: [&str; 8] = [
    "#c0392b", "#0c0d5d", "#f45d20", "#ed4694", "#6f5499", "#00dc3c", "#ffd700", "#f2f2f2",
];
const ORBIT_COLORS: [&str; 8] = [
    "#0072B2", "#D55E00", "#009E73", "#CC79A7", "#E69F00", "#56B4E9", "#7A5195", "#A05195",
];

pub struct JifMapper;
impl JifMapper {
    /// Maps the vanilla siteswap subset to the Passist-compatible JIF structure.
    pub fn map(siteswap: &Siteswap, number_of_jugglers: usize) -> JifPattern {
        Self::map_with_options(siteswap, number_of_jugglers, "ball", false)
    }

    pub fn map_with_options(
        siteswap: &Siteswap,
        number_of_jugglers: usize,
        prop_type: &str,
        color_orbits: bool,
    ) -> JifPattern {
        assert!(number_of_jugglers > 0, "at least one juggler is required");
        assert!(!prop_type.trim().is_empty(), "prop type cannot be empty");
        let diagram = SiteswapDiagramBuilder::build_for_jugglers(siteswap, number_of_jugglers);
        let hands = &diagram.hands;
        let jugglers = diagram
            .jugglers
            .iter()
            .enumerate()
            .map(|(index, person)| create_juggler(&person.name, index, number_of_jugglers))
            .collect();
        let prop_count = siteswap.items().as_slice().iter().sum::<i32>() as usize / siteswap.len();
        let orbit_colors = if color_orbits {
            orbit_prop_colors(siteswap, &diagram, prop_count)
        } else {
            Vec::new()
        };
        let props = (0..prop_count)
            .map(|i| JifObject {
                color: Some(if color_orbits {
                    orbit_colors[i].clone()
                } else {
                    PROP_COLORS[i % PROP_COLORS.len()].to_owned()
                }),
                object_type: Some(prop_type.to_owned()),
                ..Default::default()
            })
            .collect();
        let limbs = hands
            .iter()
            .map(|hand| JifLimb {
                juggler: diagram
                    .jugglers
                    .iter()
                    .position(|person| person.name == hand.person.name),
                limb_type: Some(
                    if hand.name == "R" {
                        "right hand"
                    } else {
                        "left hand"
                    }
                    .to_owned(),
                ),
                ..Default::default()
            })
            .collect();
        let throws = diagram
            .throws
            .iter()
            .map(|node| {
                let height = diagram.height_of(node).unwrap_or(0);
                let from = hands
                    .iter()
                    .position(|hand| *hand == node.hand)
                    .unwrap_or(0);
                JifThrow {
                    time: Some(node.time),
                    duration: Some(height as f64),
                    from: Some(from),
                    to: Some((from + height as usize) % hands.len()),
                    label: Some(
                        crate::transform_height(height)
                            .expect("valid throw height")
                            .to_string(),
                    ),
                    ..Default::default()
                }
            })
            .collect();
        JifPattern {
            meta: Some(JifMeta {
                name: Some(format!("siteswap {siteswap}")),
                ..Default::default()
            }),
            high_level_description: Some(JifHighLevelDescription {
                kind: Some("vanillaSiteswap".to_owned()),
                description: Some(siteswap.to_string()),
                ..Default::default()
            }),
            jugglers: Some(jugglers),
            limbs: Some(limbs),
            props: Some(props),
            time_stretch_factor: Some(diagram.time_stretch_factor),
            valid: Some(true),
            repetition: Some(JifRepetition {
                period: Some(diagram.throws.len()),
                ..Default::default()
            }),
            throws: Some(throws),
            ..Default::default()
        }
    }
}

fn create_juggler(name: &str, index: usize, count: usize) -> JifJuggler {
    let (position, look_at) = if count == 1 {
        (vec![0.0, 0.0, 0.0], vec![0.0, 0.0, 1.0])
    } else {
        let radius = 1.2 + count as f64 * 0.2;
        let angle = 2.0 * std::f64::consts::PI * index as f64 / count as f64;
        (
            vec![
                round3(radius * angle.cos()),
                0.0,
                round3(radius * angle.sin()),
            ],
            vec![0.0, 0.0, 0.0],
        )
    };
    JifJuggler {
        name: Some(name.to_owned()),
        position: Some(position),
        look_at: Some(look_at),
        ..Default::default()
    }
}
fn round3(value: f64) -> f64 {
    (value * 1000.0).round() / 1000.0
}

fn orbit_prop_colors(
    siteswap: &Siteswap,
    diagram: &crate::DiagramSet,
    count: usize,
) -> Vec<String> {
    let mut orbit_by_beat = vec![-1; siteswap.len()];
    for (orbit, values) in crate::Orbit::create_from(siteswap).iter().enumerate() {
        for (beat, orbit_at_beat) in orbit_by_beat.iter_mut().enumerate() {
            if values.items()[beat] > 0 {
                *orbit_at_beat = orbit as i32;
            }
        }
    }
    let mut assigned = vec![false; diagram.throws.len()];
    let mut colors = Vec::new();
    for beat in 0..diagram.throws.len() {
        if assigned[beat] || diagram.height_of(&diagram.throws[beat]).unwrap_or(0) <= 0 {
            continue;
        }
        colors.push(
            ORBIT_COLORS[(orbit_by_beat[beat % siteswap.len()].unsigned_abs() as usize)
                % ORBIT_COLORS.len()]
            .to_owned(),
        );
        let mut landing = beat;
        while landing < diagram.throws.len() {
            let height = diagram.height_of(&diagram.throws[landing]).unwrap_or(0);
            if height <= 0 {
                break;
            }
            assigned[landing] = true;
            landing += height as usize;
        }
    }
    assert_eq!(
        colors.len(),
        count,
        "siteswap orbit sizes do not match its prop count"
    );
    colors
}
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn maps_531_and_matches_the_dotnet_snapshot_shape() {
        let jif = JifMapper::map(&Siteswap::try_parse("531").unwrap(), 1);
        let json = serde_json::to_value(&jif).unwrap();
        let fixture = include_str!("../../../Siteswaps.Test/Jif/JifMapperTests.Maps_531_To_The_Passist_Example.verified.txt");
        let fixture = fixture.trim_start_matches('\u{feff}');
        let expected: Value = serde_json::from_str(fixture).unwrap();
        assert_eq!(json, expected);
        assert_eq!(json["meta"]["name"], "siteswap 531");
        assert_eq!(json["highLevelDescription"]["type"], "vanillaSiteswap");
        assert_eq!(json["jugglers"][0]["lookAt"][2], 1.0);
        assert_eq!(json["limbs"].as_array().unwrap().len(), 2);
        assert_eq!(json["props"].as_array().unwrap().len(), 3);
        assert_eq!(json["repetition"]["period"], 6);
        assert_eq!(
            json["throws"][0],
            serde_json::json!({"time":0,"duration":5,"from":0,"to":1,"label":"5"})
        );
    }

    #[test]
    fn open_model_preserves_unknown_fields_at_each_level() {
        let input = r#"{"future":42,"meta":{"name":"x","author":{"id":3}},"throws":[{"time":0,"custom":[1,2]}]}"#;
        let parsed: JifPattern = serde_json::from_str(input).unwrap();
        let output = serde_json::to_value(parsed).unwrap();
        assert_eq!(output["future"], 42);
        assert_eq!(output["meta"]["author"]["id"], 3);
        assert_eq!(output["throws"][0]["custom"][1], 2);
    }

    #[test]
    fn maps_the_dotnet_passist_case_matrix() {
        for (notation, jugglers, props) in [
            ("531", 1, 3),
            ("441", 1, 3),
            ("744", 1, 5),
            ("97531", 1, 5),
            ("756", 1, 6),
            ("966", 1, 7),
            ("96686", 2, 7),
            ("97531", 2, 5),
            ("888", 2, 8),
            ("531", 3, 3),
            ("777", 3, 7),
            ("999", 3, 9),
        ] {
            let siteswap = Siteswap::try_parse(notation).unwrap();
            let jif = JifMapper::map(&siteswap, jugglers);
            assert_eq!(jif.jugglers.as_ref().unwrap().len(), jugglers, "{notation}");
            assert_eq!(
                jif.limbs.as_ref().unwrap().len(),
                jugglers * 2,
                "{notation}"
            );
            assert_eq!(jif.props.as_ref().unwrap().len(), props, "{notation}");
            let throws = jif.throws.as_ref().unwrap();
            assert!(!throws.is_empty());
            assert_eq!(jif.repetition.as_ref().unwrap().period, Some(throws.len()));
            assert!(throws.iter().all(|event| event.duration.unwrap() > 0.0
                && event.from.unwrap() < jugglers * 2
                && event.to.unwrap() < jugglers * 2));
        }
    }

    #[test]
    fn orbit_colors_follow_the_dotnet_prop_paths_including_zero_throw_slots() {
        let colored =
            JifMapper::map_with_options(&Siteswap::try_parse("531").unwrap(), 1, "ball", true);
        let colors: Vec<_> = colored
            .props
            .unwrap()
            .into_iter()
            .map(|prop| prop.color.unwrap())
            .collect();
        assert_eq!(colors, ["#0072B2", "#D55E00", "#0072B2"]);

        // The zero slot is not a prop orbit. The one live path proceeds 1 -> 2 -> 4 -> 5.
        let with_zero =
            JifMapper::map_with_options(&Siteswap::try_parse("012").unwrap(), 1, "ball", true);
        assert_eq!(
            with_zero.props.unwrap()[0].color.as_deref(),
            Some("#0072B2")
        );
        assert!(with_zero
            .throws
            .unwrap()
            .iter()
            .any(|event| event.duration == Some(0.0)));
    }
}
