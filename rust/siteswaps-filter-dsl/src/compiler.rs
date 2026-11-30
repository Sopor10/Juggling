use crate::{Argument, FilterExpression};
use siteswaps_generator::{CountMode, Filter, PatternMode};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct CompileContext {
    pub period: usize,
    pub balls: i32,
    pub min_height: i32,
    pub max_height: i32,
    pub number_of_jugglers: Option<usize>,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum CompileError {
    MissingJugglers(&'static str),
    UnsupportedFunction(String),
    InvalidArgument(&'static str),
}

impl std::fmt::Display for CompileError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::MissingJugglers(name) => {
                write!(f, "numberOfJugglers ist erforderlich für {name}()")
            }
            Self::UnsupportedFunction(name) => write!(f, "Unbekannte Funktion: {name}"),
            Self::InvalidArgument(message) => f.write_str(message),
        }
    }
}

impl std::error::Error for CompileError {}

pub fn compile(
    expression: &FilterExpression,
    context: CompileContext,
) -> Result<Filter, CompileError> {
    match expression {
        FilterExpression::And(left, right) => Ok(Filter::All {
            filters: vec![compile(left, context)?, compile(right, context)?],
        }),
        FilterExpression::Or(left, right) => Ok(Filter::Any {
            filters: vec![compile(left, context)?, compile(right, context)?],
        }),
        FilterExpression::Not(inner) => Ok(Filter::Not {
            filter: Box::new(compile(inner, context)?),
        }),
        FilterExpression::Identifier(name) => compile_identifier(name, context),
        FilterExpression::FunctionCall { name, args } => compile_call(name, args, context),
    }
}

fn compile_identifier(name: &str, context: CompileContext) -> Result<Filter, CompileError> {
    match name.to_ascii_lowercase().as_str() {
        "ground" => Ok(Filter::State {
            values: vec![1; context.balls.max(0) as usize],
            max_height: context.max_height,
        }),
        "excited" => Ok(Filter::Not {
            filter: Box::new(compile_identifier("ground", context)?),
        }),
        "nozeros" => Ok(number_filter(vec![0], 0, CountMode::AtMost)),
        "haszeros" => Ok(number_filter(vec![0], 1, CountMode::AtLeast)),
        _ => Err(CompileError::UnsupportedFunction(name.to_owned())),
    }
}

fn compile_call(
    name: &str,
    args: &[Argument],
    context: CompileContext,
) -> Result<Filter, CompileError> {
    let lower = name.to_ascii_lowercase();
    match lower.as_str() {
        "minocc" | "maxocc" | "exactocc" => {
            let numbers = get_numbers(args.first())?;
            let amount = get_number(args.get(1))?;
            let mode = match lower.as_str() {
                "minocc" => CountMode::AtLeast,
                "maxocc" => CountMode::AtMost,
                _ => CountMode::Exact,
            };
            Ok(number_filter(numbers, amount, mode))
        }
        "occ" => {
            let numbers = get_numbers(args.first())?;
            Ok(Filter::All {
                filters: vec![
                    number_filter(
                        numbers.clone(),
                        get_number(args.get(1))?,
                        CountMode::AtLeast,
                    ),
                    number_filter(numbers, get_number(args.get(2))?, CountMode::AtMost),
                ],
            })
        }
        "pattern" => {
            let jugglers = context
                .number_of_jugglers
                .ok_or(CompileError::MissingJugglers("pattern"))?;
            if args.len() > context.period {
                return Err(CompileError::InvalidArgument(
                    "Patternlänge darf die Periode nicht überschreiten",
                ));
            }
            let mut slots = vec![vec![-1]; context.period];
            for (index, arg) in args.iter().enumerate() {
                slots[index] = vec![get_pattern_value(arg)?];
            }
            Ok(Filter::Pattern {
                slots,
                jugglers,
                mode: PatternMode::Global,
                rotation: 0,
                min_height: context.min_height,
                max_height: context.max_height,
            })
        }
        "startswith" | "endswith" | "contains" => {
            let filters = args
                .iter()
                .map(|arg| get_pattern_value(arg))
                .filter_map(|v| match v {
                    Ok(value) if value >= 0 => {
                        Some(Ok(number_filter(vec![value], 1, CountMode::AtLeast)))
                    }
                    Ok(_) => None,
                    Err(error) => Some(Err(error)),
                })
                .collect::<Result<Vec<_>, _>>()?;
            Ok(Filter::All { filters })
        }
        "height" => {
            let min = get_number(args.first())?;
            let max = get_number(args.get(1))?;
            let mut filters = Vec::new();
            filters.extend((0..min).map(|height| number_filter(vec![height], 0, CountMode::Exact)));
            filters.extend(
                (max.saturating_add(1)..context.max_height)
                    .map(|height| number_filter(vec![height], 0, CountMode::Exact)),
            );
            Ok(Filter::All { filters })
        }
        "maxheight" => {
            let max = get_number(args.first())?;
            Ok(Filter::All {
                filters: (max.saturating_add(1)..context.max_height)
                    .map(|height| number_filter(vec![height], 0, CountMode::Exact))
                    .collect(),
            })
        }
        "minheight" => {
            let min = get_number(args.first())?;
            Ok(Filter::All {
                filters: (0..min)
                    .map(|height| number_filter(vec![height], 0, CountMode::Exact))
                    .collect(),
            })
        }
        "orbits" => Ok(Filter::AcceptAll),
        "passes" => {
            let jugglers = context
                .number_of_jugglers
                .ok_or(CompileError::MissingJugglers("passes"))?;
            Ok(Filter::NumberOfPasses {
                amount: get_number(args.first())? as usize,
                jugglers,
                max_height: context.max_height,
            })
        }
        "state" => Ok(Filter::State {
            values: args
                .iter()
                .map(|arg| Ok(i32::from(get_number(Some(arg))? == 1)))
                .collect::<Result<Vec<_>, CompileError>>()?,
            max_height: context.max_height,
        }),
        _ => Err(CompileError::UnsupportedFunction(name.to_owned())),
    }
}

fn number_filter(numbers: Vec<i32>, amount: i32, mode: CountMode) -> Filter {
    Filter::NumberCount {
        numbers,
        amount: amount.max(0) as usize,
        mode,
    }
}

fn get_number(arg: Option<&Argument>) -> Result<i32, CompileError> {
    match arg {
        Some(Argument::Number(number)) => Ok(*number),
        Some(Argument::Wildcard) => {
            Err(CompileError::InvalidArgument("Wildcard nicht erlaubt hier"))
        }
        Some(Argument::NumberList(_)) => Err(CompileError::InvalidArgument(
            "NumberList nicht erlaubt hier",
        )),
        Some(Argument::Identifier(_)) => Err(CompileError::InvalidArgument(
            "Identifier nicht erlaubt hier",
        )),
        Some(Argument::Pass) => Err(CompileError::InvalidArgument("Pass nicht erlaubt hier")),
        Some(Argument::SelfThrow) => Err(CompileError::InvalidArgument("Self nicht erlaubt hier")),
        None => Err(CompileError::InvalidArgument("Fehlendes Zahlenargument")),
    }
}

fn get_numbers(arg: Option<&Argument>) -> Result<Vec<i32>, CompileError> {
    match arg {
        Some(Argument::Number(number)) => Ok(vec![*number]),
        Some(Argument::NumberList(numbers)) => Ok(numbers.clone()),
        _ => get_number(arg).map(|number| vec![number]),
    }
}

fn get_pattern_value(arg: &Argument) -> Result<i32, CompileError> {
    match arg {
        Argument::Number(number) => Ok(*number),
        Argument::Wildcard => Ok(-1),
        Argument::Pass => Ok(-2),
        Argument::SelfThrow => Ok(-3),
        Argument::NumberList(_) => Err(CompileError::InvalidArgument(
            "NumberList nicht erlaubt in Pattern",
        )),
        Argument::Identifier(_) => Err(CompileError::InvalidArgument(
            "Identifier nicht erlaubt in Pattern",
        )),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::parse;

    fn context() -> CompileContext {
        CompileContext {
            period: 5,
            balls: 3,
            min_height: 0,
            max_height: 9,
            number_of_jugglers: Some(2),
        }
    }

    #[test]
    fn compiles_count_filters_and_logical_combinations() {
        let compiled = compile(
            &parse("minOcc([5,7],2) AND NOT hasZeros").unwrap(),
            context(),
        )
        .unwrap();
        let Filter::All { filters } = compiled else {
            panic!("expected all")
        };
        assert!(
            matches!(&filters[0], Filter::NumberCount { numbers, amount: 2, mode: CountMode::AtLeast } if numbers == &[5, 7])
        );
        assert!(
            matches!(&filters[1], Filter::Not { filter } if matches!(**filter, Filter::NumberCount { mode: CountMode::AtLeast, .. }))
        );
    }

    #[test]
    fn compiles_pattern_slots_and_requires_jugglers() {
        let pattern = compile(&parse("pattern(5,*,p,s)").unwrap(), context()).unwrap();
        assert!(
            matches!(pattern, Filter::Pattern { slots, jugglers: 2, mode: PatternMode::Global, .. }
            if slots == vec![vec![5], vec![-1], vec![-2], vec![-3], vec![-1]])
        );

        let no_jugglers = CompileContext {
            number_of_jugglers: None,
            ..context()
        };
        assert!(matches!(
            compile(&parse("pattern(5)").unwrap(), no_jugglers),
            Err(CompileError::MissingJugglers("pattern"))
        ));
    }

    #[test]
    fn compiles_state_and_pass_filters() {
        assert!(
            matches!(compile(&parse("state(1,0,1)").unwrap(), context()).unwrap(),
            Filter::State { values, max_height: 9 } if values == vec![1, 0, 1])
        );
        assert!(matches!(
            compile(&parse("passes(2)").unwrap(), context()).unwrap(),
            Filter::NumberOfPasses {
                amount: 2,
                jugglers: 2,
                max_height: 9
            }
        ));
    }

    #[test]
    fn compiles_height_and_existence_filters() {
        assert!(
            matches!(compile(&parse("height(2,7)").unwrap(), context()).unwrap(),
            Filter::All { filters } if filters.len() == 3)
        );
        assert!(matches!(
            compile(&parse("orbits(3)").unwrap(), context()).unwrap(),
            Filter::AcceptAll
        ));
        assert!(
            matches!(compile(&parse("contains(5,*,s)").unwrap(), context()).unwrap(),
            Filter::All { filters } if filters.len() == 1)
        );
    }
}
