//! Parser and syntax tree for the Siteswaps MCP filter language.
//!
//! This crate deliberately keeps syntax separate from generator/domain
//! semantics so the MCP server and command-line clients can share it.

mod compiler;
pub use compiler::{CompileContext, CompileError, compile};

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Argument {
    Number(i32),
    Wildcard,
    NumberList(Vec<i32>),
    Identifier(String),
    Pass,
    SelfThrow,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum FilterExpression {
    And(Box<Self>, Box<Self>),
    Or(Box<Self>, Box<Self>),
    Not(Box<Self>),
    FunctionCall { name: String, args: Vec<Argument> },
    Identifier(String),
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct ParseError {
    pub offset: usize,
    pub expected: &'static str,
}

impl std::fmt::Display for ParseError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(f, "expected {} at character {}", self.expected, self.offset)
    }
}

impl std::error::Error for ParseError {}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ParameterType {
    Number,
    NumberOrList,
    NumberOrWildcard,
    Any,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct ParameterDefinition {
    pub name: &'static str,
    pub parameter_type: ParameterType,
    pub optional: bool,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct FunctionDefinition {
    pub name: &'static str,
    pub parameters: Vec<ParameterDefinition>,
    pub allows_variable_args: bool,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ValidationErrorType {
    UnknownFunction,
    InvalidArgumentCount,
    InvalidArgumentType,
    ReservedKeyword,
    WildcardNotAllowed,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct ValidationError {
    pub error_type: ValidationErrorType,
    pub message: String,
    pub function_name: Option<String>,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct ValidationResult {
    pub is_valid: bool,
    pub errors: Vec<ValidationError>,
}

impl ValidationResult {
    fn success() -> Self {
        Self {
            is_valid: true,
            errors: vec![],
        }
    }

    fn failure(error: ValidationError) -> Self {
        Self {
            is_valid: false,
            errors: vec![error],
        }
    }

    fn merge(mut self, other: Self) -> Self {
        self.errors.extend(other.errors);
        self.is_valid = self.errors.is_empty();
        self
    }
}

pub fn function_definition(name: &str) -> Option<FunctionDefinition> {
    let number = |name| ParameterDefinition {
        name,
        parameter_type: ParameterType::Number,
        optional: false,
    };
    let number_or_list = |name| ParameterDefinition {
        name,
        parameter_type: ParameterType::NumberOrList,
        optional: false,
    };
    let function = match name.to_ascii_lowercase().as_str() {
        "minocc" => (
            "minOcc",
            vec![number_or_list("throw"), number("count")],
            false,
        ),
        "maxocc" => (
            "maxOcc",
            vec![number_or_list("throw"), number("count")],
            false,
        ),
        "exactocc" => (
            "exactOcc",
            vec![number_or_list("throw"), number("count")],
            false,
        ),
        "occ" => (
            "occ",
            vec![number_or_list("throw"), number("min"), number("max")],
            false,
        ),
        "pattern" => ("pattern", vec![], true),
        "startswith" => ("startsWith", vec![], true),
        "endswith" => ("endsWith", vec![], true),
        "contains" => ("contains", vec![], true),
        "height" => ("height", vec![number("min"), number("max")], false),
        "maxheight" => ("maxHeight", vec![number("max")], false),
        "minheight" => ("minHeight", vec![number("min")], false),
        "orbits" => ("orbits", vec![number("count")], false),
        "passes" => ("passes", vec![number("count")], false),
        "passratio" => ("passRatio", vec![number("min"), number("max")], false),
        "state" => ("state", vec![], true),
        "ground" => ("ground", vec![], false),
        "excited" => ("excited", vec![], false),
        "nozeros" => ("noZeros", vec![], false),
        "haszeros" => ("hasZeros", vec![], false),
        _ => return None,
    };
    Some(FunctionDefinition {
        name: function.0,
        parameters: function.1,
        allows_variable_args: function.2,
    })
}

pub fn is_reserved_keyword(name: &str) -> bool {
    matches!(name.to_ascii_uppercase().as_str(), "AND" | "OR" | "NOT")
}

pub fn registered_functions() -> Vec<FunctionDefinition> {
    [
        "minOcc",
        "maxOcc",
        "exactOcc",
        "occ",
        "pattern",
        "startsWith",
        "endsWith",
        "contains",
        "height",
        "maxHeight",
        "minHeight",
        "orbits",
        "passes",
        "passRatio",
        "state",
        "ground",
        "excited",
        "noZeros",
        "hasZeros",
    ]
    .into_iter()
    .filter_map(function_definition)
    .collect()
}

pub fn registered_keywords() -> Vec<String> {
    registered_functions()
        .into_iter()
        .filter(|f| f.parameters.is_empty() && !f.allows_variable_args)
        .map(|f| f.name.to_owned())
        .collect()
}

pub fn validate(expression: &FilterExpression) -> ValidationResult {
    match expression {
        FilterExpression::And(left, right) | FilterExpression::Or(left, right) => {
            validate(left).merge(validate(right))
        }
        FilterExpression::Not(inner) => validate(inner),
        FilterExpression::Identifier(name) => validate_name(name, &[], true),
        FilterExpression::FunctionCall { name, args } => validate_name(name, args, false),
    }
}

fn validate_name(name: &str, args: &[Argument], identifier: bool) -> ValidationResult {
    if is_reserved_keyword(name) {
        let label = if identifier {
            "Funktionsname"
        } else {
            "Funktionsname"
        };
        return ValidationResult::failure(ValidationError {
            error_type: ValidationErrorType::ReservedKeyword,
            message: format!(
                "'{name}' ist ein reserviertes Keyword und kann nicht als {label} verwendet werden."
            ),
            function_name: Some(name.to_owned()),
        });
    }
    let Some(function) = function_definition(name) else {
        let message = if identifier {
            format!("Unbekannte Funktion: '{name}'")
        } else {
            format!("Unbekannte Funktion: '{name}'")
        };
        return ValidationResult::failure(ValidationError {
            error_type: ValidationErrorType::UnknownFunction,
            message,
            function_name: Some(name.to_owned()),
        });
    };
    if !identifier && !function.allows_variable_args {
        let required = function.parameters.iter().filter(|p| !p.optional).count();
        let max = function.parameters.len();
        if args.len() < required || args.len() > max {
            let expectation = if args.len() < required {
                "mindestens"
            } else {
                "maximal"
            };
            let count = if args.len() < required { required } else { max };
            return ValidationResult::failure(ValidationError {
                error_type: ValidationErrorType::InvalidArgumentCount,
                message: format!(
                    "Funktion '{name}' erwartet {expectation} {count} Argument(e), aber {} wurden übergeben.",
                    args.len()
                ),
                function_name: Some(name.to_owned()),
            });
        }
    }
    let errors = args
        .iter()
        .zip(function.parameters.iter())
        .filter_map(|(arg, param)| {
            let detail = match arg {
                Argument::Wildcard => "Wildcard (*)",
                Argument::NumberList(_) => "Nummernliste",
                Argument::Pass => "Pass (p)",
                Argument::SelfThrow => "Self (s)",
                Argument::Number(_) | Argument::Identifier(_) => "Argument",
            };
            let error_type = match arg {
                Argument::Number(_) | Argument::Identifier(_) => None,
                Argument::NumberList(_)
                    if matches!(
                        param.parameter_type,
                        ParameterType::NumberOrList | ParameterType::Any
                    ) =>
                {
                    None
                }
                Argument::Wildcard
                    if matches!(
                        param.parameter_type,
                        ParameterType::NumberOrWildcard | ParameterType::Any
                    ) =>
                {
                    None
                }
                Argument::Pass | Argument::SelfThrow
                    if matches!(
                        param.parameter_type,
                        ParameterType::NumberOrWildcard | ParameterType::Any
                    ) =>
                {
                    None
                }
                Argument::Wildcard => Some(ValidationErrorType::WildcardNotAllowed),
                Argument::NumberList(_) | Argument::Pass | Argument::SelfThrow => {
                    Some(ValidationErrorType::InvalidArgumentType)
                }
            }?;
            let reason = match error_type {
                ValidationErrorType::WildcardNotAllowed => format!(
                    "Wildcard (*) ist für Parameter '{}' in Funktion '{name}' nicht erlaubt.",
                    param.name
                ),
                _ => format!(
                    "{detail} ist für Parameter '{}' in Funktion '{name}' nicht erlaubt.",
                    param.name
                ),
            };
            Some(ValidationError {
                error_type,
                message: reason,
                function_name: Some(name.to_owned()),
            })
        })
        .collect::<Vec<_>>();
    if errors.is_empty() {
        ValidationResult::success()
    } else {
        ValidationResult {
            is_valid: false,
            errors,
        }
    }
}

struct Parser<'a> {
    chars: Vec<char>,
    pos: usize,
    input: &'a str,
}

impl<'a> Parser<'a> {
    fn new(input: &'a str) -> Self {
        Self {
            chars: input.chars().collect(),
            pos: 0,
            input,
        }
    }

    fn error(&self, expected: &'static str) -> ParseError {
        ParseError {
            offset: self.pos,
            expected,
        }
    }

    fn peek(&self) -> Option<char> {
        self.chars.get(self.pos).copied()
    }

    fn skip_whitespace(&mut self) {
        while self.peek().is_some_and(char::is_whitespace) {
            self.pos += 1;
        }
    }

    fn consume(&mut self, c: char) -> bool {
        if self.peek() == Some(c) {
            self.pos += 1;
            true
        } else {
            false
        }
    }

    fn consume_keyword(&mut self, keyword: &str) -> bool {
        let word: Vec<char> = keyword.chars().collect();
        if self.pos + word.len() > self.chars.len() {
            return false;
        }
        if !self.chars[self.pos..self.pos + word.len()]
            .iter()
            .zip(word.iter())
            .all(|(a, b)| a.eq_ignore_ascii_case(b))
        {
            return false;
        }
        let next = self.chars.get(self.pos + word.len()).copied();
        if !matches!(next, Some(c) if c.is_whitespace() || c == '(') {
            return false;
        }
        self.pos += word.len();
        true
    }

    fn parse_identifier(&mut self) -> Result<String, ParseError> {
        let Some(first) = self.peek().filter(|c| c.is_alphabetic()) else {
            return Err(self.error("identifier"));
        };
        self.pos += 1;
        let mut result = String::new();
        result.push(first);
        while let Some(c) = self.peek().filter(|c| c.is_alphanumeric() || *c == '_') {
            result.push(c);
            self.pos += 1;
        }
        Ok(result)
    }

    fn parse_number(&mut self) -> Result<i32, ParseError> {
        let start = self.pos;
        while self.peek().is_some_and(|c| c.is_ascii_digit()) {
            self.pos += 1;
        }
        if start == self.pos {
            return Err(self.error("number"));
        }
        self.chars[start..self.pos]
            .iter()
            .collect::<String>()
            .parse()
            .map_err(|_| ParseError {
                offset: start,
                expected: "32-bit number",
            })
    }

    fn parse_argument(&mut self) -> Result<Argument, ParseError> {
        self.skip_whitespace();
        let arg = match self.peek() {
            Some('*') => {
                self.pos += 1;
                Argument::Wildcard
            }
            Some('p') => {
                self.pos += 1;
                Argument::Pass
            }
            Some('s') => {
                self.pos += 1;
                Argument::SelfThrow
            }
            Some('[') => {
                self.pos += 1;
                self.skip_whitespace();
                let mut numbers = Vec::new();
                if self.consume(']') {
                    Argument::NumberList(numbers)
                } else {
                    loop {
                        self.skip_whitespace();
                        numbers.push(self.parse_number()?);
                        self.skip_whitespace();
                        if self.consume(']') {
                            break;
                        }
                        if !self.consume(',') {
                            return Err(self.error("',' or ']'"));
                        }
                    }
                    Argument::NumberList(numbers)
                }
            }
            _ => Argument::Number(self.parse_number()?),
        };
        self.skip_whitespace();
        Ok(arg)
    }

    fn parse_arguments(&mut self) -> Result<Vec<Argument>, ParseError> {
        let mut args = Vec::new();
        self.skip_whitespace();
        if self.consume(')') {
            return Ok(args);
        }
        loop {
            args.push(self.parse_argument()?);
            if self.consume(')') {
                return Ok(args);
            }
            if !self.consume(',') {
                return Err(self.error("',' or ')'"));
            }
        }
    }

    fn parse_atom(&mut self) -> Result<FilterExpression, ParseError> {
        self.skip_whitespace();
        if self.consume('(') {
            let expression = self.parse_or()?;
            self.skip_whitespace();
            if !self.consume(')') {
                return Err(self.error("')'"));
            }
            return Ok(expression);
        }

        let name = self.parse_identifier()?;
        let after_name = self.pos;
        self.skip_whitespace();
        if self.consume('(') {
            let args = self.parse_arguments()?;
            Ok(FilterExpression::FunctionCall { name, args })
        } else {
            self.pos = after_name;
            Ok(FilterExpression::Identifier(name))
        }
    }

    fn parse_unary(&mut self) -> Result<FilterExpression, ParseError> {
        self.skip_whitespace();
        let saved = self.pos;
        if self.consume_keyword("NOT") {
            return Ok(FilterExpression::Not(Box::new(self.parse_unary()?)));
        }
        self.pos = saved;
        self.parse_atom()
    }

    fn parse_and(&mut self) -> Result<FilterExpression, ParseError> {
        let mut left = self.parse_unary()?;
        loop {
            let saved = self.pos;
            let before = self.pos;
            self.skip_whitespace();
            if self.pos == before || !self.consume_keyword("AND") {
                self.pos = saved;
                break;
            }
            let right = self.parse_unary()?;
            left = FilterExpression::And(Box::new(left), Box::new(right));
        }
        Ok(left)
    }

    fn parse_or(&mut self) -> Result<FilterExpression, ParseError> {
        let mut left = self.parse_and()?;
        loop {
            let saved = self.pos;
            let before = self.pos;
            self.skip_whitespace();
            if self.pos == before || !self.consume_keyword("OR") {
                self.pos = saved;
                break;
            }
            let right = self.parse_and()?;
            left = FilterExpression::Or(Box::new(left), Box::new(right));
        }
        Ok(left)
    }

    fn parse_expression(mut self) -> Result<FilterExpression, ParseError> {
        if self.input.trim().is_empty() {
            return Err(self.error("expression"));
        }
        self.skip_whitespace();
        let expression = self.parse_or()?;
        self.skip_whitespace();
        if self.peek().is_some() {
            return Err(self.error("end of input"));
        }
        Ok(expression)
    }
}

pub fn parse(input: &str) -> Result<FilterExpression, ParseError> {
    Parser::new(input).parse_expression()
}

pub fn parse_number(input: &str) -> Result<i32, ParseError> {
    let mut parser = Parser::new(input);
    let result = parser.parse_number()?;
    if parser.peek().is_some() {
        return Err(parser.error("end of input"));
    }
    Ok(result)
}

pub fn parse_identifier(input: &str) -> Result<String, ParseError> {
    let mut parser = Parser::new(input);
    let result = parser.parse_identifier()?;
    if parser.peek().is_some() {
        return Err(parser.error("end of input"));
    }
    Ok(result)
}

pub fn parse_argument(input: &str) -> Result<Argument, ParseError> {
    let mut parser = Parser::new(input);
    let result = parser.parse_argument()?;
    if parser.peek().is_some() {
        return Err(parser.error("end of input"));
    }
    Ok(result)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_primitives_and_lists() {
        assert_eq!(parse_number("42"), Ok(42));
        assert_eq!(parse_identifier("noZeros").as_deref(), Ok("noZeros"));
        assert_eq!(parse_argument("*").unwrap(), Argument::Wildcard);
        assert_eq!(parse_argument("p").unwrap(), Argument::Pass);
        assert_eq!(parse_argument("s").unwrap(), Argument::SelfThrow);
        assert_eq!(
            parse_argument("[ 5, 7,9 ]").unwrap(),
            Argument::NumberList(vec![5, 7, 9])
        );
    }

    #[test]
    fn supports_empty_call_arguments_like_the_dotnet_parser() {
        assert_eq!(
            parse("minOcc()"),
            Ok(FilterExpression::FunctionCall {
                name: "minOcc".into(),
                args: vec![]
            })
        );
    }

    #[test]
    fn parses_precedence_and_associativity() {
        let result = parse("ground OR noZeros AND NOT excited").unwrap();
        assert!(
            matches!(result, FilterExpression::Or(_, ref right) if matches!(**right, FilterExpression::And(_, _)))
        );
        let chained = parse("ground AND noZeros And hasZeros").unwrap();
        assert!(
            matches!(chained, FilterExpression::And(ref left, _) if matches!(**left, FilterExpression::And(_, _)))
        );
    }

    #[test]
    fn parentheses_whitespace_and_case_are_supported() {
        let result = parse("  (ground OR excited) aNd minOcc( 5, [7, 9] )  ").unwrap();
        assert!(
            matches!(result, FilterExpression::And(ref left, _) if matches!(**left, FilterExpression::Or(_, _)))
        );
        assert!(parse("NOT (ground OR excited)").is_ok());
    }

    #[test]
    fn rejects_incomplete_expressions_and_trailing_input() {
        for input in [
            "",
            "()",
            "ground AND",
            "(ground",
            "ground xyz",
            "minOcc(1,,2)",
        ] {
            assert!(parse(input).is_err(), "accepted {input:?}");
        }
        assert_eq!(
            parse("AND").unwrap(),
            FilterExpression::Identifier("AND".into())
        );
    }

    #[test]
    fn validates_registry_case_insensitively() {
        assert_eq!(function_definition("minocc").unwrap().name, "minOcc");
        assert_eq!(function_definition("MINOCC").unwrap().parameters.len(), 2);
        assert!(function_definition("notAFunction").is_none());
        assert!(is_reserved_keyword("and"));
        assert!(!is_reserved_keyword("ground"));
        assert!(registered_keywords().contains(&"ground".to_owned()));
    }

    #[test]
    fn validates_argument_counts_types_and_reserved_names() {
        let valid = parse("minOcc([5,7],2) AND pattern(5,*,p,s)").unwrap();
        assert!(validate(&valid).is_valid);

        assert_eq!(
            validate(&parse("minOcc(5)").unwrap()).errors[0].error_type,
            ValidationErrorType::InvalidArgumentCount
        );
        assert_eq!(
            validate(&parse("minOcc(*,2)").unwrap()).errors[0].error_type,
            ValidationErrorType::WildcardNotAllowed
        );
        assert_eq!(
            validate(&FilterExpression::Identifier("AND".into())).errors[0].error_type,
            ValidationErrorType::ReservedKeyword
        );
    }

    #[test]
    fn validation_collects_errors_from_both_sides() {
        let expression = FilterExpression::And(
            Box::new(FilterExpression::Identifier("unknownLeft".into())),
            Box::new(FilterExpression::Identifier("unknownRight".into())),
        );
        let result = validate(&expression);
        assert!(!result.is_valid);
        assert_eq!(result.errors.len(), 2);
        assert!(
            result
                .errors
                .iter()
                .all(|e| e.error_type == ValidationErrorType::UnknownFunction)
        );
    }
}
