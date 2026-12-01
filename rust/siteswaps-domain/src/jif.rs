use crate::{
    DiagramArrow, DiagramSet, DiagramThrow, Hand, Person, Siteswap, SiteswapDiagramBuilder,
};
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};
use std::cmp::Reverse;
use std::collections::{BinaryHeap, HashMap, VecDeque};
use std::fmt::{Display, Formatter};

/// Imports the drawable causal-diagram subset of a JIF document.
///
/// Supports JIFs with jugglers, limbs, and positive whole-number throw durations.
/// Animation props, spins, dwell, and fractional throw durations are not interpreted.
pub struct JifCausalDiagramMapper;

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct JifImportError(pub String);

impl Display for JifImportError {
    fn fmt(&self, formatter: &mut Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.0)
    }
}
impl std::error::Error for JifImportError {}

impl JifCausalDiagramMapper {
    pub fn map(pattern: &JifPattern) -> Result<DiagramSet, JifImportError> {
        let jugglers = pattern.jugglers.as_deref().unwrap_or_default();
        let limbs = pattern.limbs.as_deref().unwrap_or_default();
        let throws = pattern.throws.as_deref().unwrap_or_default();
        let stretch = pattern.time_stretch_factor.unwrap_or(1.0);
        if jugglers.is_empty() || limbs.is_empty() {
            return Err(JifImportError(
                "The JIF needs jugglers and limbs to draw a causal diagram.".into(),
            ));
        }
        if !stretch.is_finite() || stretch <= 0.0 {
            return Err(JifImportError(
                "The JIF time stretch factor must be positive.".into(),
            ));
        }

        let people: Vec<Person> = jugglers
            .iter()
            .enumerate()
            .map(|(index, juggler)| {
                Person::new(
                    juggler
                        .name
                        .clone()
                        .or_else(|| juggler.label.clone())
                        .unwrap_or_else(|| ((b'A' + (index % 26) as u8) as char).to_string()),
                )
            })
            .collect();
        let hands: Vec<Hand> = limbs
            .iter()
            .map(|limb| {
                let juggler = limb
                    .juggler
                    .filter(|index| *index < people.len())
                    .ok_or_else(|| {
                        JifImportError("Every JIF limb must reference an existing juggler.".into())
                    })?;
                let left = limb
                    .limb_type
                    .as_deref()
                    .is_some_and(|kind| kind.to_ascii_lowercase().contains("left"))
                    || limb
                        .label
                        .as_deref()
                        .is_some_and(|label| label.eq_ignore_ascii_case("L"));
                Ok(Hand::new(
                    if left { "L" } else { "R" },
                    people[juggler].clone(),
                ))
            })
            .collect::<Result<_, JifImportError>>()?;
        let valid_sources: Vec<_> = throws
            .iter()
            .filter(|throw| {
                throw.duration.is_some_and(|duration| duration > 0.0)
                    && throw.from.is_some_and(|from| from < hands.len())
            })
            .collect();
        let mut counts = HashMap::<String, usize>::new();
        for throw in &valid_sources {
            let from = throw.from.expect("filtered source limb exists");
            *counts.entry(hands[from].person.name.clone()).or_default() += 1;
        }
        let period = pattern
            .repetition
            .as_ref()
            .and_then(|repetition| repetition.period)
            .filter(|period| *period > 0)
            .or_else(|| {
                throws
                    .iter()
                    .filter_map(|throw| throw.time)
                    .reduce(f64::max)
                    .map(|time| (time + 1.0).ceil() as usize)
            })
            .unwrap_or(1);
        let mut nodes = Vec::new();
        let mut arrows = Vec::new();
        for event in throws {
            let duration = event.duration.unwrap_or(0.0);
            if duration <= 0.0 {
                continue;
            }
            if !duration.is_finite() || duration.fract() != 0.0 {
                return Err(JifImportError(
                    "Causal diagrams currently require whole-number throw durations.".into(),
                ));
            }
            let from = event
                .from
                .filter(|index| *index < hands.len())
                .ok_or_else(|| {
                    JifImportError("Every JIF throw must reference existing limbs.".into())
                })?;
            let to = event
                .to
                .filter(|index| *index < hands.len())
                .ok_or_else(|| {
                    JifImportError("Every JIF throw must reference existing limbs.".into())
                })?;
            let time = event.time.unwrap_or(0.0);
            if !time.is_finite() {
                return Err(JifImportError("JIF throw times must be finite.".into()));
            }
            let node = DiagramThrow {
                hand: hands[from].clone(),
                time,
                to_limb: Some(to),
                orbit_index: -1,
            };
            nodes.push(node.clone());
            let target = &hands[to];
            let target_count = counts.get(&target.person.name).copied().ok_or_else(|| {
                JifImportError(
                    "Every JIF target juggler must have throws in the repetition period.".into(),
                )
            })?;
            let target_beat = period as f64 / target_count as f64;
            let causal_step = duration - 2.0 * target_beat;
            if causal_step.fract() != 0.0 {
                return Err(JifImportError(
                    "The JIF time scale does not align with whole beat steps.".into(),
                ));
            }
            arrows.push(DiagramArrow {
                from: node,
                to: DiagramThrow {
                    hand: target.clone(),
                    time: time + causal_step,
                    to_limb: Some(to),
                    orbit_index: -1,
                },
                step: causal_step as i32,
                to_juggler: target.person.clone(),
                orbit_index: -1,
            });
        }
        if nodes.is_empty() {
            return Err(JifImportError(
                "The JIF has no positive-height throws to draw.".into(),
            ));
        }
        let juggler_beat_durations = people
            .iter()
            .map(|person| (person.name.clone(), stretch))
            .collect();
        Ok(DiagramSet {
            hands,
            jugglers: people,
            throws: nodes,
            causal_arrows: arrows,
            ladder_arrows: Vec::new(),
            time_stretch_factor: stretch,
            step_count: period.max(1),
            limb_permutation: (0..limbs.len()).collect(),
            start_props: HashMap::new(),
            juggler_beat_durations,
        })
    }
}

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

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum JifMappingError {
    InvalidDiagram(&'static str),
    NoPositiveThrows,
    InconsistentPropAssignment,
    AssignmentDidNotRepeat,
    ExpansionTooLarge,
    InvalidPermutation,
}
impl Display for JifMappingError {
    fn fmt(&self, formatter: &mut Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::InvalidDiagram(message) => formatter.write_str(message),
            Self::NoPositiveThrows => {
                formatter.write_str("the causal diagram contains no positive-height throws")
            }
            Self::InconsistentPropAssignment => formatter.write_str(
                "the passing pattern does not have a consistent periodic prop assignment",
            ),
            Self::AssignmentDidNotRepeat => formatter
                .write_str("could not find a repeating prop assignment within 512 pattern periods"),
            Self::ExpansionTooLarge => {
                formatter.write_str("Passist needs an expansion larger than this pattern supports")
            }
            Self::InvalidPermutation => {
                formatter.write_str("diagram permutations must be valid bijections")
            }
        }
    }
}
impl std::error::Error for JifMappingError {}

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

    /// Maps an already-built causal event model, including Passist's periodic prop assignment.
    pub fn map_diagram(
        diagram: &DiagramSet,
        prop_type: &str,
        pattern_type: &str,
        name: Option<&str>,
        description: Option<&str>,
        color_orbits: bool,
    ) -> Result<JifPattern, JifMappingError> {
        if diagram.hands.is_empty() || diagram.jugglers.is_empty() || diagram.step_count == 0 {
            return Err(JifMappingError::InvalidDiagram(
                "causal diagram needs jugglers, limbs, and a positive period",
            ));
        }
        if diagram.limb_permutation.len() != diagram.hands.len() {
            return Err(JifMappingError::InvalidDiagram(
                "limb permutation must match the diagram limbs",
            ));
        }
        if prop_type.trim().is_empty() || pattern_type.trim().is_empty() {
            return Err(JifMappingError::InvalidDiagram(
                "prop and pattern types cannot be empty",
            ));
        }
        validate_permutation(&diagram.limb_permutation)?;

        let mut ordered: Vec<_> = diagram.throws.iter().collect();
        ordered.sort_by(|left, right| left.time.total_cmp(&right.time));
        let mut jif_throws = Vec::new();
        for node in ordered {
            let Some(height) = diagram.height_of(node) else {
                continue;
            };
            let from = diagram
                .hands
                .iter()
                .position(|hand| *hand == node.hand)
                .ok_or(JifMappingError::InvalidDiagram(
                    "throw starts at a limb outside the diagram",
                ))?;
            let to = node.to_limb.filter(|to| *to < diagram.hands.len()).ok_or(
                JifMappingError::InvalidDiagram("throw does not identify a valid destination limb"),
            )?;
            jif_throws.push(JifThrow {
                time: Some(node.time),
                duration: Some(height as f64),
                from: Some(from),
                to: Some(to),
                label: Some(
                    crate::transform_height(height)
                        .map_err(|_| {
                            JifMappingError::InvalidDiagram("throw height cannot be represented")
                        })?
                        .to_string(),
                ),
                ..Default::default()
            });
        }
        if jif_throws.is_empty() {
            return Err(JifMappingError::NoPositiveThrows);
        }

        let (first_period_props, prop_permutation, prop_count) = assign_prop_permutation(
            &jif_throws,
            &diagram.limb_permutation,
            diagram.step_count,
            diagram.hands.len(),
        )?;
        validate_permutation(&prop_permutation)?;
        let orbit_by_prop = permutation_orbits(&prop_permutation);
        let expansion_count = lcm(
            permutation_order(&diagram.limb_permutation)?,
            permutation_order(&prop_permutation)?,
        );
        if expansion_count > 512 || jif_throws.len().saturating_mul(expansion_count) > 30_000 {
            return Err(JifMappingError::ExpansionTooLarge);
        }
        let expanded = expand_jif_throws(
            &jif_throws,
            &first_period_props,
            &diagram.limb_permutation,
            &prop_permutation,
            expansion_count,
            diagram.step_count,
        );
        let jugglers = diagram
            .jugglers
            .iter()
            .enumerate()
            .map(|(i, person)| create_juggler(&person.name, i, diagram.jugglers.len()))
            .collect();
        let limbs = diagram
            .hands
            .iter()
            .map(|hand| JifLimb {
                juggler: diagram
                    .jugglers
                    .iter()
                    .position(|person| person == &hand.person),
                limb_type: Some(
                    if hand.name == "L" {
                        "left hand"
                    } else {
                        "right hand"
                    }
                    .to_owned(),
                ),
                ..Default::default()
            })
            .collect();
        let props = (0..prop_count)
            .map(|index| JifObject {
                color: Some(if color_orbits {
                    ORBIT_COLORS[orbit_by_prop[index] % ORBIT_COLORS.len()].to_owned()
                } else {
                    PROP_COLORS[index % PROP_COLORS.len()].to_owned()
                }),
                object_type: Some(prop_type.to_owned()),
                ..Default::default()
            })
            .collect();
        Ok(JifPattern {
            meta: Some(JifMeta {
                name: Some(name.unwrap_or("Causal diagram pattern").to_owned()),
                generator: Some("Siteswap Generator".to_owned()),
                ..Default::default()
            }),
            high_level_description: Some(JifHighLevelDescription {
                kind: Some(pattern_type.to_owned()),
                description: Some(description.map(str::to_owned).unwrap_or_else(|| {
                    format!(
                        "{} jugglers, period {}",
                        diagram.jugglers.len(),
                        diagram.step_count
                    )
                })),
                ..Default::default()
            }),
            jugglers: Some(jugglers),
            limbs: Some(limbs),
            props: Some(props),
            time_stretch_factor: Some(diagram.time_stretch_factor),
            valid: Some(true),
            repetition: Some(JifRepetition {
                period: Some(diagram.step_count * expansion_count),
                limb_permutation: Some((0..diagram.hands.len()).collect()),
                prop_permutation: Some((0..prop_count).collect()),
                ..Default::default()
            }),
            throws: Some(expanded),
            ..Default::default()
        })
    }
}

fn validate_permutation(permutation: &[usize]) -> Result<(), JifMappingError> {
    let mut seen = vec![false; permutation.len()];
    for &value in permutation {
        if value >= permutation.len() || seen[value] {
            return Err(JifMappingError::InvalidPermutation);
        }
        seen[value] = true;
    }
    Ok(())
}
fn permutation_order(permutation: &[usize]) -> Result<usize, JifMappingError> {
    validate_permutation(permutation)?;
    let mut visited = vec![false; permutation.len()];
    let mut order = 1;
    for start in 0..permutation.len() {
        if visited[start] {
            continue;
        }
        let mut current = start;
        let mut length = 0;
        while !visited[current] {
            visited[current] = true;
            length += 1;
            current = permutation[current];
        }
        order = lcm(order, length);
    }
    Ok(order)
}
fn permutation_orbits(permutation: &[usize]) -> Vec<usize> {
    let mut result = vec![usize::MAX; permutation.len()];
    let mut orbit = 0;
    for start in 0..permutation.len() {
        if result[start] != usize::MAX {
            continue;
        }
        let mut current = start;
        while result[current] == usize::MAX {
            result[current] = orbit;
            current = permutation[current];
        }
        orbit += 1;
    }
    result
}
fn gcd(mut left: usize, mut right: usize) -> usize {
    while right != 0 {
        (left, right) = (right, left % right);
    }
    left
}
fn lcm(left: usize, right: usize) -> usize {
    left / gcd(left, right) * right
}

#[derive(Clone, Copy, Debug)]
struct OrderedTime(f64);
impl PartialEq for OrderedTime {
    fn eq(&self, other: &Self) -> bool {
        self.0.total_cmp(&other.0).is_eq()
    }
}
impl Eq for OrderedTime {}
impl PartialOrd for OrderedTime {
    fn partial_cmp(&self, other: &Self) -> Option<std::cmp::Ordering> {
        Some(self.cmp(other))
    }
}
impl Ord for OrderedTime {
    fn cmp(&self, other: &Self) -> std::cmp::Ordering {
        self.0.total_cmp(&other.0)
    }
}

fn assign_prop_permutation(
    throws: &[JifThrow],
    limb_permutation: &[usize],
    period: usize,
    limb_count: usize,
) -> Result<(Vec<usize>, Vec<usize>, usize), JifMappingError> {
    let mut first_period_props = vec![0; throws.len()];
    let mut holdings: Vec<VecDeque<usize>> = (0..limb_count).map(|_| VecDeque::new()).collect();
    let mut catches: BinaryHeap<Reverse<(OrderedTime, u64, usize, usize)>> = BinaryHeap::new();
    let mut prop_order = Vec::new();
    let mut prop_mappings = HashMap::new();
    let mut prop_count = 0usize;
    let mut unassigned_count = 1usize;
    let mut event_order = 0u64;
    let mut limb_map: Vec<usize> = (0..limb_count).collect();

    for iteration in 0..512usize {
        if iteration > 0 && unassigned_count == 0 && prop_mappings.len() == prop_count {
            let permutation: Vec<usize> = (0..prop_count)
                .map(|index| {
                    prop_mappings
                        .get(&index)
                        .copied()
                        .ok_or(JifMappingError::InconsistentPropAssignment)
                })
                .collect::<Result<_, _>>()?;
            return Ok((first_period_props, permutation, prop_count));
        }
        unassigned_count = 0;
        for (throw_index, throw_event) in throws.iter().enumerate() {
            let time = throw_event
                .time
                .ok_or(JifMappingError::InvalidDiagram("throw time is missing"))?
                + iteration as f64 * period as f64;
            while catches
                .peek()
                .is_some_and(|Reverse((landed, _, _, _))| landed.0 <= time)
            {
                let Reverse((_, _, limb, prop)) = catches.pop().unwrap();
                holdings[limb].push_back(prop);
            }
            let from = limb_map[throw_event.from.ok_or(JifMappingError::InvalidDiagram(
                "throw source limb is missing",
            ))?];
            let to = limb_map[throw_event.to.ok_or(JifMappingError::InvalidDiagram(
                "throw destination limb is missing",
            ))?];
            let prop = if let Some(prop) = holdings[from].pop_front() {
                prop
            } else {
                unassigned_count += 1;
                let prop = prop_count;
                prop_count += 1;
                prop
            };
            if iteration == 0 {
                first_period_props[throw_index] = prop;
            } else {
                let prior = *prop_order
                    .get(prop_order.len() - throws.len())
                    .ok_or(JifMappingError::InconsistentPropAssignment)?;
                if let Some(mapped) = prop_mappings.get(&prior) {
                    if *mapped != prop {
                        return Err(JifMappingError::InconsistentPropAssignment);
                    }
                } else {
                    prop_mappings.insert(prior, prop);
                }
            }
            prop_order.push(prop);
            let duration = throw_event
                .duration
                .ok_or(JifMappingError::InvalidDiagram("throw duration is missing"))?;
            catches.push(Reverse((
                OrderedTime(time + duration),
                event_order,
                to,
                prop,
            )));
            event_order += 1;
        }
        limb_map = limb_map
            .iter()
            .map(|index| limb_permutation[*index])
            .collect();
    }
    Err(JifMappingError::AssignmentDidNotRepeat)
}

fn expand_jif_throws(
    throws: &[JifThrow],
    first_period_props: &[usize],
    limb_permutation: &[usize],
    prop_permutation: &[usize],
    expansion_count: usize,
    step_count: usize,
) -> Vec<JifThrow> {
    let mut result = Vec::with_capacity(throws.len() * expansion_count);
    let mut limb_map: Vec<usize> = (0..limb_permutation.len()).collect();
    let mut prop_map: Vec<usize> = (0..prop_permutation.len()).collect();
    for repetition in 0..expansion_count {
        for (index, throw_event) in throws.iter().enumerate() {
            let mut expanded = throw_event.clone();
            expanded.time = throw_event
                .time
                .map(|time| time + repetition as f64 * step_count as f64);
            expanded.from = throw_event.from.map(|from| limb_map[from]);
            expanded.to = throw_event.to.map(|to| limb_map[to]);
            expanded.prop = Some(prop_map[first_period_props[index]]);
            result.push(expanded);
        }
        limb_map = limb_map
            .iter()
            .map(|index| limb_permutation[*index])
            .collect();
        prop_map = prop_map
            .iter()
            .map(|index| prop_permutation[*index])
            .collect();
    }
    result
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
    use crate::PassingDiagramBuilder;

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
    fn imports_dotnet_531_fixture_as_causal_diagram() {
        let fixture = include_str!("../../../Siteswaps.Test/Jif/JifMapperTests.Maps_531_To_The_Passist_Example.verified.txt");
        let pattern: JifPattern =
            serde_json::from_str(fixture.trim_start_matches('\u{feff}')).unwrap();
        let diagram = JifCausalDiagramMapper::map(&pattern).unwrap();
        assert_eq!(diagram.jugglers.len(), 1);
        assert_eq!(diagram.hands.len(), 2);
        assert_eq!(diagram.throws.len(), 6);
        assert_eq!(diagram.causal_arrows.len(), 6);
        assert_eq!(diagram.step_count, 6);
    }

    #[test]
    fn imports_dotnet_three_person_passing_fixture_as_causal_diagram() {
        let fixture = include_str!("../../../Siteswaps.Test/Jif/JifMapperTests.Maps_Siteswap_Lab_Three_Person_Pattern_To_Jif.verified.txt");
        let pattern: JifPattern =
            serde_json::from_str(fixture.trim_start_matches('\u{feff}')).unwrap();
        let diagram = JifCausalDiagramMapper::map(&pattern).unwrap();
        assert_eq!(diagram.jugglers.len(), 3);
        assert_eq!(diagram.throws.len(), 270);
        assert_eq!(diagram.step_count, 180);
        assert_eq!(diagram.causal_arrows.len(), 270);
        let first = &diagram.causal_arrows[0];
        assert_eq!(first.from.time, 0.0);
        assert_eq!(first.from.hand.name, "R");
        assert_eq!(first.to.hand.person.name, "C");
        assert_eq!(diagram.height_of(&first.from), Some(9));
    }

    #[test]
    fn rejects_fractional_throw_durations_for_diagram_import() {
        let mut pattern = JifMapper::map(&Siteswap::try_parse("531").unwrap(), 1);
        pattern.throws.as_mut().unwrap()[0].duration = Some(2.5);
        let error = JifCausalDiagramMapper::map(&pattern).unwrap_err();
        assert!(error.to_string().contains("whole-number throw durations"));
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

    fn siteswap_lab_passing_diagram() -> DiagramSet {
        PassingDiagramBuilder::build(
            &[0, 1, 1],
            &[
                vec![9, 9, 6, 6, 6],
                vec![6, 6, 3, 6, 6],
                vec![6, 3, 6, 6, 6],
            ],
            &[
                vec![2, 1, 0, 0, 0],
                vec![1, 1, 0, 1, 1],
                vec![2, 0, 2, 2, 2],
            ],
        )
        .unwrap()
    }

    #[test]
    fn maps_siteswap_lab_passing_fixture_with_periodic_props_and_permutations() {
        let diagram = siteswap_lab_passing_diagram();
        let jif = JifMapper::map_diagram(
            &diagram,
            "club",
            "passingSiteswap",
            Some("Siteswap Lab passing pattern"),
            Some("3 jugglers, period 5"),
            false,
        )
        .unwrap();
        let actual = serde_json::to_value(jif).unwrap();
        let fixture = include_str!("../../../Siteswaps.Test/Jif/JifMapperTests.Maps_Siteswap_Lab_Three_Person_Pattern_To_Jif.verified.txt").trim_start_matches('\u{feff}');
        let expected: Value = serde_json::from_str(fixture).unwrap();
        assert_eq!(actual, expected);
        assert_eq!(actual["throws"].as_array().unwrap().len(), 270);
        assert_eq!(actual["repetition"]["period"], 180);
        assert_eq!(
            actual["repetition"]["propPermutation"]
                .as_array()
                .unwrap()
                .len(),
            9
        );
        assert_eq!(actual["throws"][0]["prop"], 0);
        assert_eq!(actual["throws"][1]["prop"], 1);
    }

    #[test]
    fn maps_high_height_siteswap_with_two_jugglers() {
        let siteswap = Siteswap::try_parse("96686").unwrap();
        let diagram = SiteswapDiagramBuilder::build_for_jugglers(&siteswap, 2);
        let jif =
            JifMapper::map_diagram(&diagram, "club", "passingSiteswap", None, None, false).unwrap();
        assert_eq!(jif.jugglers.as_ref().unwrap().len(), 2);
        assert_eq!(jif.limbs.as_ref().unwrap().len(), 4);
        assert!(
            jif.throws.as_ref().unwrap().len()
                >= diagram
                    .throws
                    .iter()
                    .filter(|node| diagram.height_of(node).is_some())
                    .count()
        );
        assert!(jif.repetition.as_ref().unwrap().period.unwrap() >= diagram.step_count);
        assert!(jif
            .throws
            .as_ref()
            .unwrap()
            .iter()
            .all(|event| event.prop.is_some()));
    }
}
