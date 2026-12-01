use serde::{Deserialize, Serialize};
use wasm_bindgen::prelude::*;

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Config {
    pub period: usize,
    pub balls: i32,
    pub min: i32,
    pub max: i32,
    pub limit: usize,
    #[serde(default = "default_timeout")]
    pub timeout_ms: u64,
}

fn default_timeout() -> u64 {
    15_000
}

#[cfg(target_arch = "wasm32")]
fn now_ms() -> f64 {
    js_sys::Date::now()
}

#[cfg(not(target_arch = "wasm32"))]
fn now_ms() -> f64 {
    use std::sync::OnceLock;
    static START: OnceLock<std::time::Instant> = OnceLock::new();
    START
        .get_or_init(std::time::Instant::now)
        .elapsed()
        .as_secs_f64()
        * 1000.0
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(
    tag = "type",
    rename_all = "camelCase",
    rename_all_fields = "camelCase"
)]
pub enum Filter {
    All {
        filters: Vec<Filter>,
    },
    Any {
        filters: Vec<Filter>,
    },
    Not {
        filter: Box<Filter>,
    },
    NumberCount {
        numbers: Vec<i32>,
        amount: usize,
        mode: CountMode,
    },
    PersonalizedNumber {
        numbers: Vec<i32>,
        amount: usize,
        mode: CountMode,
        jugglers: usize,
        from: usize,
    },
    NumberOfPasses {
        amount: usize,
        jugglers: usize,
        max_height: i32,
    },
    Pattern {
        slots: Vec<Vec<i32>>,
        jugglers: usize,
        mode: PatternMode,
        rotation: usize,
        min_height: i32,
        max_height: i32,
    },
    Interface {
        landing: Vec<Vec<i32>>,
        throws: Option<Vec<Vec<i32>>>,
        jugglers: usize,
        allow_rotation: bool,
    },
    State {
        values: Vec<i32>,
        max_height: i32,
    },
    LocallyValid {
        jugglers: usize,
        juggler: i32,
    },
    AcceptAll,
}

#[derive(Clone, Copy, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum CountMode {
    Exact,
    AtLeast,
    AtMost,
}

#[derive(Clone, Copy, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum PatternMode {
    Absolute,
    Global,
    Local,
    Juggler,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Request {
    pub config: Config,
    #[serde(default)]
    pub filter: Option<Filter>,
}

struct SearchState {
    items: Vec<i32>,
    occupied: Vec<bool>,
    nodes: u32,
    results: Vec<Vec<i32>>,
}

pub fn generate(config: &Config) -> Vec<Vec<i32>> {
    generate_request(&Request {
        config: config.clone(),
        filter: None,
    })
}

pub fn generate_request(request: &Request) -> Vec<Vec<i32>> {
    let c = &request.config;
    assert!(c.period > 0 && c.min >= 0 && c.max >= c.min);
    let mut search = SearchState {
        items: vec![-1; c.period],
        occupied: vec![false; c.period],
        nodes: 0,
        results: Vec::new(),
    };
    search.items[0] = c.max;
    search.occupied[c.max as usize % c.period] = true;
    let deadline = now_ms() + c.timeout_ms as f64;
    backtrack(request, &mut search, 0, 0, deadline);
    search.results
}

fn backtrack(
    request: &Request,
    search: &mut SearchState,
    idx: usize,
    unique_max_index: usize,
    deadline: f64,
) {
    let c = &request.config;
    if search.results.len() >= c.limit {
        return;
    }
    let n = c.period;
    let unique_max_index = unique_max_index % n;
    let unique_max = if search.items[unique_max_index] != -1 {
        search.items[unique_max_index]
    } else {
        search.items[(unique_max_index + n - 1) % n]
    };
    let mut min = c.min;
    let mut max = unique_max;
    let previous_value = search.items[idx];
    let partial_sum: i32 = search
        .items
        .iter()
        .enumerate()
        .filter(|(i, v)| *i != idx && **v >= 0)
        .map(|(_, v)| v)
        .sum();
    let rem = n.saturating_sub(idx + 1) as i32;
    if previous_value >= 0 {
        search.occupied[(idx + previous_value as usize) % n] = false;
    }
    if rem > 0 {
        let max_rest = max_sum_to_generate(c, &search.occupied, idx + 1);
        let min_rest = min_sum_to_generate(c, &search.occupied, idx + 1);
        min = min.max(c.balls * n as i32 - partial_sum - max_rest);
        if min_rest < i32::MAX {
            max = max.min(c.balls * n as i32 - partial_sum - min_rest);
        }
    }

    for h in (min..=max).rev() {
        search.nodes = search.nodes.wrapping_add(1);
        if search.nodes & 255 == 0 && now_ms() >= deadline {
            break;
        }
        if search.results.len() >= c.limit {
            break;
        }
        let landing = (idx + h as usize) % n;
        if search.occupied[landing] {
            continue;
        }
        search.items[idx] = h;
        search.occupied[landing] = true;
        let can_still_match = request
            .filter
            .as_ref()
            .is_none_or(|filter| can_fulfill_partial(filter, &search.items, c));
        if !can_still_match {
            search.occupied[landing] = false;
            search.items[idx] = -1;
            continue;
        }
        if idx + 1 == n {
            if search.items.iter().sum::<i32>() == c.balls * n as i32
                && h != unique_max
                && request
                    .filter
                    .as_ref()
                    .is_none_or(|f| accepts(f, &search.items, c))
            {
                search.results.push(search.items.clone());
            }
        } else {
            let next_unique_index = if h == unique_max {
                unique_max_index + 1
            } else {
                0
            };
            backtrack(request, search, idx + 1, next_unique_index, deadline);
        }
        search.occupied[landing] = false;
        search.items[idx] = -1;
    }
    if previous_value >= 0 {
        search.occupied[(idx + previous_value as usize) % n] = true;
    }
}

fn max_sum_to_generate(c: &Config, occupied: &[bool], from: usize) -> i32 {
    let mut sum = 0;
    let mut interface_index = c.period as i32 + c.max - 2;
    for i in (from..c.period).rev() {
        while occupied[interface_index.rem_euclid(c.period as i32) as usize] {
            interface_index -= 1;
            if interface_index < i as i32 {
                return 0;
            }
        }
        sum += interface_index - i as i32;
        interface_index -= 1;
    }
    sum
}

fn min_sum_to_generate(c: &Config, occupied: &[bool], from: usize) -> i32 {
    let mut sum = 0;
    let mut interface_index = from as i32 + c.min;
    for i in from..c.period {
        let upper = i as i32 + c.max;
        while occupied[interface_index.rem_euclid(c.period as i32) as usize] {
            interface_index += 1;
            if interface_index > upper {
                return i32::MAX;
            }
        }
        sum += interface_index - i as i32;
        interface_index += 1;
    }
    sum
}

fn accepts(filter: &Filter, items: &[i32], c: &Config) -> bool {
    match filter {
        Filter::All { filters } if filters.iter().any(is_rotation_aware) => {
            (0..items.len()).any(|r| filters.iter().all(|f| accepts_at_rotation(f, items, c, r)))
        }
        Filter::All { filters } => filters.iter().all(|f| accepts(f, items, c)),
        Filter::Any { filters } if filters.iter().any(is_rotation_aware) => {
            (0..items.len()).any(|r| filters.iter().any(|f| accepts_at_rotation(f, items, c, r)))
        }
        Filter::Any { filters } => filters.iter().any(|f| accepts(f, items, c)),
        Filter::Not { filter } if is_rotation_aware(filter) => {
            (0..items.len()).any(|r| !accepts_at_rotation(filter, items, c, r))
        }
        Filter::Not { filter } => !accepts(filter, items, c),
        Filter::AcceptAll => true,
        Filter::NumberCount {
            numbers,
            amount,
            mode,
        } => count_matches(items, numbers, *amount, *mode),
        Filter::PersonalizedNumber {
            numbers,
            amount,
            mode,
            jugglers,
            from,
        } => {
            if *jugglers == 0 {
                return false;
            }
            let selected: Vec<i32> = items
                .iter()
                .skip(*from)
                .step_by(*jugglers)
                .copied()
                .collect();
            count_matches(&selected, numbers, *amount, *mode)
        }
        Filter::NumberOfPasses {
            amount,
            jugglers,
            max_height,
        } => {
            *jugglers > 0
                && items
                    .iter()
                    .filter(|&&x| x >= 0 && x < *max_height && x as usize % *jugglers != 0)
                    .count()
                    == *amount
        }
        Filter::Pattern {
            slots,
            jugglers,
            mode,
            rotation: _,
            min_height: _,
            max_height: _,
        } => {
            let check = |offset: usize| pattern_matches(items, slots, *jugglers, *mode, offset);
            match mode {
                PatternMode::Absolute => check(0),
                PatternMode::Global | PatternMode::Local => (0..items.len()).any(check),
                PatternMode::Juggler => check(0),
            }
        }
        Filter::Interface {
            landing,
            throws,
            jugglers,
            allow_rotation,
        } => {
            let rotations: Box<dyn Iterator<Item = usize>> = if *allow_rotation {
                Box::new(0..items.len())
            } else {
                Box::new(std::iter::once(0))
            };
            rotations.into_iter().any(|r| {
                (0..items.len()).all(|i| {
                    let value = items[i];
                    let land_index = (i + value as usize) % items.len();
                    slot_accepts(
                        landing
                            .get((land_index + r) % landing.len().max(1))
                            .map(Vec::as_slice)
                            .unwrap_or(&[-1]),
                        value,
                        *jugglers,
                    ) && throws.as_ref().is_none_or(|m| {
                        slot_accepts(
                            m.get((i + r) % m.len().max(1))
                                .map(Vec::as_slice)
                                .unwrap_or(&[-1]),
                            value,
                            *jugglers,
                        )
                    })
                })
            })
        }
        Filter::State { values, max_height } => (0..items.len())
            .any(|rotation| state_matches_at_rotation(items, values, *max_height, rotation)),
        Filter::LocallyValid { jugglers, juggler } => {
            if *jugglers == 0 {
                return false;
            }
            let local_len = if items.len() % *jugglers == 0 {
                items.len() / *jugglers
            } else {
                items.len()
            };
            let mut landings = vec![false; local_len];
            (0..local_len).all(|i| {
                let base = juggler.rem_euclid(items.len() as i32) as usize;
                let index = (base + i * *jugglers) % items.len();
                let landing = (items[index] as usize + i) % local_len;
                if landings[landing] {
                    false
                } else {
                    landings[landing] = true;
                    true
                }
            })
        }
    }
}

fn is_rotation_aware(filter: &Filter) -> bool {
    match filter {
        Filter::All { filters } | Filter::Any { filters } => filters.iter().any(is_rotation_aware),
        Filter::Not { filter } => is_rotation_aware(filter),
        Filter::Pattern {
            mode: PatternMode::Juggler,
            ..
        } => true,
        Filter::State { values, .. } => values.iter().any(|&value| value != 2),
        _ => false,
    }
}

fn accepts_at_rotation(filter: &Filter, items: &[i32], c: &Config, rotation: usize) -> bool {
    match filter {
        Filter::All { filters } => filters.iter().all(|f| {
            if is_rotation_aware(f) {
                accepts_at_rotation(f, items, c, rotation)
            } else {
                accepts(f, items, c)
            }
        }),
        Filter::Any { filters } => filters.iter().any(|f| {
            if is_rotation_aware(f) {
                accepts_at_rotation(f, items, c, rotation)
            } else {
                accepts(f, items, c)
            }
        }),
        Filter::Not { filter } => {
            !(if is_rotation_aware(filter) {
                accepts_at_rotation(filter, items, c, rotation)
            } else {
                accepts(filter, items, c)
            })
        }
        Filter::Pattern {
            slots,
            jugglers,
            mode: PatternMode::Juggler,
            min_height: _,
            max_height: _,
            ..
        } => pattern_matches(items, slots, *jugglers, PatternMode::Juggler, rotation),
        Filter::State { values, max_height } => {
            state_matches_at_rotation(items, values, *max_height, rotation)
        }
        _ => accepts(filter, items, c),
    }
}

fn can_fulfill_partial(filter: &Filter, items: &[i32], c: &Config) -> bool {
    match filter {
        Filter::All { filters } => filters.iter().all(|f| can_fulfill_partial(f, items, c)),
        Filter::Any { filters } => filters.iter().any(|f| can_fulfill_partial(f, items, c)),
        Filter::Not { filter } => items.contains(&-1) || !accepts(filter, items, c),
        Filter::AcceptAll => true,
        Filter::NumberCount {
            numbers,
            amount,
            mode,
        } => count_can_fulfill(items, numbers, *amount, *mode),
        Filter::PersonalizedNumber {
            numbers,
            amount,
            mode,
            jugglers,
            from,
        } => {
            if *jugglers == 0 {
                return false;
            }
            let selected: Vec<i32> = items
                .iter()
                .skip(*from)
                .step_by(*jugglers)
                .copied()
                .collect();
            count_can_fulfill(&selected, numbers, *amount, *mode)
        }
        Filter::NumberOfPasses {
            amount,
            jugglers,
            max_height,
        } => {
            if *jugglers == 0 {
                return false;
            }
            let count = items
                .iter()
                .filter(|&&x| x >= 0 && x < *max_height && x as usize % *jugglers != 0)
                .count();
            count <= *amount
        }
        Filter::Pattern {
            slots,
            jugglers,
            mode,
            rotation,
            min_height: _,
            max_height: _,
        } => {
            let matches = |offset| pattern_matches_partial(items, slots, *jugglers, *mode, offset);
            if matches!(mode, PatternMode::Absolute) {
                matches(*rotation)
            } else {
                (0..items.len()).any(matches)
            }
        }
        Filter::Interface {
            landing,
            throws,
            jugglers,
            allow_rotation,
        } => {
            let rotations: Box<dyn Iterator<Item = usize>> = if *allow_rotation {
                Box::new(0..items.len())
            } else {
                Box::new(std::iter::once(0))
            };
            rotations.into_iter().any(|r| {
                items
                    .iter()
                    .enumerate()
                    .filter(|(_, h)| **h >= 0)
                    .all(|(i, &height)| {
                        let land = (i + height as usize) % items.len();
                        let landing_slot = landing
                            .get((land + r) % landing.len().max(1))
                            .map(Vec::as_slice)
                            .unwrap_or(&[-1]);
                        slot_accepts(landing_slot, height, *jugglers)
                            && throws.as_ref().is_none_or(|m| {
                                slot_accepts(
                                    m.get((i + r) % m.len().max(1))
                                        .map(Vec::as_slice)
                                        .unwrap_or(&[-1]),
                                    height,
                                    *jugglers,
                                )
                            })
                    })
            })
        }
        Filter::State { .. } | Filter::LocallyValid { .. } => true,
    }
}

fn count_can_fulfill(items: &[i32], numbers: &[i32], amount: usize, mode: CountMode) -> bool {
    let exact = items.iter().filter(|x| numbers.contains(x)).count();
    let possible = exact + items.iter().filter(|&&x| x == -1).count();
    match mode {
        CountMode::Exact => exact <= amount && possible >= amount,
        CountMode::AtLeast => possible >= amount,
        CountMode::AtMost => exact <= amount,
    }
}

fn count_matches(items: &[i32], numbers: &[i32], amount: usize, mode: CountMode) -> bool {
    let count = items.iter().filter(|x| numbers.contains(x)).count();
    match mode {
        CountMode::Exact => count == amount,
        CountMode::AtLeast => count >= amount,
        CountMode::AtMost => count <= amount,
    }
}

fn pattern_matches(
    items: &[i32],
    slots: &[Vec<i32>],
    jugglers: usize,
    mode: PatternMode,
    offset: usize,
) -> bool {
    (0..items.len()).all(|i| {
        let slot_index = match mode {
            PatternMode::Absolute => i,
            PatternMode::Global => (i + offset) % items.len(),
            PatternMode::Local => (i + offset * jugglers) % items.len(),
            PatternMode::Juggler => (i + items.len() - offset % items.len()) % items.len(),
        };
        let slot = slots.get(slot_index).map(Vec::as_slice).unwrap_or(&[-1]);
        slot_accepts(slot, items[i], jugglers)
    })
}

fn pattern_matches_partial(
    items: &[i32],
    slots: &[Vec<i32>],
    jugglers: usize,
    mode: PatternMode,
    offset: usize,
) -> bool {
    items.iter().enumerate().all(|(i, &value)| {
        if value == -1 {
            return true;
        }
        let slot_index = match mode {
            PatternMode::Absolute => i,
            PatternMode::Global => (i + offset) % items.len(),
            PatternMode::Local => (i + offset * jugglers) % items.len(),
            PatternMode::Juggler => (i + items.len() - offset % items.len()) % items.len(),
        };
        slot_accepts(
            slots.get(slot_index).map(Vec::as_slice).unwrap_or(&[-1]),
            value,
            jugglers,
        )
    })
}

fn slot_accepts(slot: &[i32], value: i32, jugglers: usize) -> bool {
    slot.iter().any(|&v| match v {
        -1 => true,
        -2 => jugglers > 0 && value % jugglers as i32 != 0,
        -3 => jugglers > 0 && value % jugglers as i32 == 0,
        n => n == value,
    })
}

fn state_matches_at_rotation(
    items: &[i32],
    values: &[i32],
    _max_height: i32,
    rotation: usize,
) -> bool {
    let mut state = 0u32;
    for &throw in items {
        state = (state >> 1) | 1u32.wrapping_shl((throw - 1).rem_euclid(32) as u32);
    }
    let stable = state;
    for shift in (items.len()..32).step_by(items.len()) {
        state |= stable >> shift;
    }
    for &throw in items.iter().take(rotation) {
        state = (state >> 1) | 1u32.wrapping_shl((throw - 1).rem_euclid(32) as u32);
    }
    values.iter().enumerate().all(|(bit, v)| match v {
        2 => true,
        1 => state & (1u32 << (bit % 32)) != 0,
        _ => state & (1u32 << (bit % 32)) == 0,
    })
}

#[wasm_bindgen]
pub fn generate_request_json(request_json: &str) -> String {
    let request: Request =
        serde_json::from_str(request_json).expect("invalid generator request JSON");
    serde_json::to_string(&generate_request(&request)).expect("serialize generated patterns")
}

#[wasm_bindgen]
pub fn generate_json(period: usize, balls: i32, min: i32, max: i32, limit: usize) -> String {
    let config = Config {
        period,
        balls,
        min,
        max,
        limit,
        timeout_ms: default_timeout(),
    };
    serde_json::to_string(&generate(&config)).expect("serialize generated patterns")
}
