use axum::Router;
use rmcp::{
    handler::server::wrapper::{Json, Parameters},
    model::{
        GetPromptRequestParams, GetPromptResponse, GetPromptResult, Implementation,
        ListPromptsResult, ListResourcesResult, Prompt, PromptArgument, PromptMessage,
        ReadResourceRequestParams, ReadResourceResponse, ReadResourceResult, Resource,
        ResourceContents, Role, ServerCapabilities, ServerConfig,
    },
    schemars, tool, tool_handler, tool_router, ErrorData as McpError, ServerHandler,
};
use serde::{Deserialize, Serialize};
use serde_json::Value;
use siteswaps_domain::Siteswap;
use siteswaps_filter_dsl::{compile, parse, validate, CompileContext};
use siteswaps_generator::{generate_request, Config, Request};
use std::net::SocketAddr;
use tokio::net::TcpListener;
use tracing_subscriber::EnvFilter;

mod analyze_siteswap;
mod calculate_transitions;
mod generate_causal_diagram;
mod generate_state_graph;
mod generate_transition_graph;
mod normalize_siteswap;
mod simulate_throw;
mod swap_positions;
mod tool_response;

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct GenerateSiteswapsArgs {
    /// Period of the siteswap
    period: i32,
    /// Number of objects (balls)
    #[serde(rename = "numberOfObjects")]
    number_of_objects: i32,
    /// Minimum throw height
    #[serde(rename = "minHeight")]
    min_height: i32,
    /// Maximum throw height
    #[serde(rename = "maxHeight")]
    max_height: i32,
    /// Maximum number of results to return
    #[serde(default = "default_max_results", rename = "maxResults")]
    max_results: i32,
    /// Timeout in seconds
    #[serde(default = "default_timeout_seconds", rename = "timeoutSeconds")]
    timeout_seconds: i32,
    /// Filter expression using DSL syntax. Examples: 'minOcc(5,2)', 'ground AND noZeros', '(minOcc(7,2) OR exactOcc(9,1)) AND ground', 'pattern(5,*,1)'. Functions: minOcc(throw,count), maxOcc(throw,count), exactOcc(throw,count), pattern(...), contains(...), passes(count), state(...), height(min,max), maxHeight(max), minHeight(min). Keywords (no args): ground, excited, noZeros, hasZeros. Operators: AND, OR, NOT. Use parentheses for grouping. Wildcards (*) in pattern for 'any throw'.
    #[serde(default)]
    filter: Option<String>,
    /// Number of jugglers (required for pattern/passes functions)
    #[serde(default, rename = "numberOfJugglers")]
    number_of_jugglers: Option<i32>,
}

fn default_max_results() -> i32 {
    100
}

fn default_timeout_seconds() -> i32 {
    30
}

fn build_request(args: &GenerateSiteswapsArgs) -> Result<Request, String> {
    let filter = match args
        .filter
        .as_deref()
        .filter(|value| !value.trim().is_empty())
    {
        Some(source) => {
            let expression =
                parse(source).map_err(|error| format!("Filter-DSL parse error: {error}"))?;
            let validation = validate(&expression);
            if !validation.is_valid {
                return Err(validation
                    .errors
                    .into_iter()
                    .map(|error| error.message)
                    .collect::<Vec<_>>()
                    .join("; "));
            }
            Some(
                compile(
                    &expression,
                    CompileContext {
                        period: usize::try_from(args.period).unwrap_or_default(),
                        balls: args.number_of_objects,
                        min_height: args.min_height,
                        max_height: args.max_height,
                        number_of_jugglers: args
                            .number_of_jugglers
                            .and_then(|value| usize::try_from(value).ok()),
                    },
                )
                .map_err(|error| format!("Filter-DSL compile error: {error}"))?,
            )
        }
        None => None,
    };
    Ok(Request {
        config: Config {
            period: usize::try_from(args.period).unwrap_or_default(),
            balls: args.number_of_objects,
            min: args.min_height,
            max: args.max_height,
            limit: usize::try_from(args.max_results).unwrap_or_default(),
            timeout_ms: u64::try_from(args.timeout_seconds.max(0))
                .unwrap_or_default()
                .saturating_mul(1_000),
        },
        filter,
    })
}

#[derive(Debug, Clone)]
struct SiteswapsServer;

#[derive(Debug, Deserialize)]
struct StaticResource {
    uri: String,
    name: String,
    description: String,
    text: String,
}

fn resources() -> Vec<StaticResource> {
    serde_json::from_str(include_str!("../resources.json"))
        .expect("embedded MCP resources are valid")
}

fn arg<'a>(args: &'a Option<serde_json::Map<String, Value>>, key: &str) -> &'a str {
    args.as_ref()
        .and_then(|a| a.get(key))
        .and_then(Value::as_str)
        .unwrap_or("")
}

fn arg_number(args: &Option<serde_json::Map<String, Value>>, key: &str, default: i64) -> i64 {
    args.as_ref()
        .and_then(|values| values.get(key))
        .and_then(|value| {
            value
                .as_i64()
                .or_else(|| value.as_str().and_then(|text| text.parse().ok()))
        })
        .unwrap_or(default)
}

fn prompt_message(text: String) -> Vec<PromptMessage> {
    vec![PromptMessage::new_text(Role::User, text)]
}

fn prompt_definition(name: &str, description: &str, args: &[(&str, Option<&str>, bool)]) -> Prompt {
    let arguments = args
        .iter()
        .map(|(name, description, required)| {
            let argument = PromptArgument::new(*name).with_required(*required);
            match description {
                Some(description) => argument.with_description(*description),
                None => argument,
            }
        })
        .collect();
    Prompt::new(name, Some(description), Some(arguments))
}

#[derive(Debug, Serialize, schemars::JsonSchema)]
struct ResourceListItem {
    uri: String,
    name: String,
    description: String,
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct ListResourcesArgs {
    #[serde(default)]
    contains: Option<String>,
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct GetResourceArgs {
    uri: String,
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct ValidateSiteswapArgs {
    /// The siteswap string to validate (e.g., '531', '441', 'a7242')
    siteswap: String,
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct GetLocalSiteswapArgs {
    /// Global siteswap string (e.g., '531', 'a7242')
    siteswap: String,
    /// Juggler index (0-based, e.g., 0 for first juggler, 1 for second juggler)
    juggler: i32,
    /// Number of jugglers in the passing pattern
    #[serde(rename = "numberOfJugglers")]
    number_of_jugglers: i32,
}

fn default_number_of_jugglers() -> i32 {
    2
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct AnalyzeSiteswapArgs {
    /// The siteswap string to analyze (e.g., '531', '441', 'a7242')
    siteswap: String,
    /// Number of jugglers (defaults to 2)
    #[serde(default = "default_number_of_jugglers", rename = "numberOfJugglers")]
    number_of_jugglers: i32,
}

#[derive(Debug, Serialize, schemars::JsonSchema)]
#[serde(rename_all = "camelCase")]
struct LocalSiteswapInfo {
    global_siteswap: String,
    juggler: i32,
    number_of_jugglers: i32,
    local_notation: String,
    global_notation: String,
    average_objects_per_juggler: f64,
    is_valid_as_global_siteswap: bool,
}

fn validate_siteswap(siteswap: &str) -> bool {
    !siteswap.trim().is_empty() && Siteswap::try_parse(siteswap).is_ok()
}

fn local_siteswap_info(args: GetLocalSiteswapArgs) -> Result<LocalSiteswapInfo, String> {
    if args.siteswap.trim().is_empty() {
        return Err("Siteswap string cannot be null or empty.".to_owned());
    }
    if args.juggler < 0 {
        return Err("Juggler index must be non-negative.".to_owned());
    }
    if args.number_of_jugglers < 1 {
        return Err("Number of jugglers must be at least 1.".to_owned());
    }
    if args.juggler >= args.number_of_jugglers {
        return Err(format!(
            "Juggler index ({}) must be less than number of jugglers ({}).",
            args.juggler, args.number_of_jugglers
        ));
    }
    let siteswap = Siteswap::try_parse(&args.siteswap)
        .map_err(|_| format!("Invalid siteswap: {}", args.siteswap))?;
    let local = siteswap.get_local_siteswap(args.juggler, args.number_of_jugglers);
    Ok(LocalSiteswapInfo {
        global_siteswap: args.siteswap,
        juggler: args.juggler,
        number_of_jugglers: args.number_of_jugglers,
        local_notation: local.local_notation(),
        global_notation: local.global_notation(),
        average_objects_per_juggler: local.average(),
        is_valid_as_global_siteswap: local.is_valid_as_global_siteswap(),
    })
}

#[tool_router]
impl SiteswapsServer {
    #[tool(
        name = "generate_transition_graph",
        description = "Generates a transition graph for a list of siteswaps showing all possible transitions between them. Returns nodes (siteswaps) and edges (transitions)."
    )]
    async fn generate_transition_graph(
        &self,
        Parameters(args): Parameters<generate_transition_graph::GenerateTransitionGraphArgs>,
    ) -> Result<
        Json<tool_response::ToolResponse<generate_transition_graph::TransitionGraphInfo>>,
        McpError,
    > {
        let response = match generate_transition_graph::generate(args.siteswaps, args.max_length) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Maximum transition length") {
                    "maxLength"
                } else {
                    "siteswaps"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "simulate_throw",
        description = "Simulates a single throw in a siteswap and returns the resulting state and siteswap. Is also commonly referred to as rotating."
    )]
    async fn simulate_throw(
        &self,
        Parameters(args): Parameters<simulate_throw::SimulateThrowArgs>,
    ) -> Result<Json<tool_response::ToolResponse<simulate_throw::ThrowSimulationResult>>, McpError>
    {
        let response = match simulate_throw::simulate(args.siteswap) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => tool_response::ToolResponse::failure(error, Some("siteswap")),
        };
        Ok(Json(response))
    }

    #[tool(
        name = "swap_positions",
        description = "Swaps two positions in a siteswap and adjusts values accordingly. Returns the modified siteswap."
    )]
    async fn swap_positions(
        &self,
        Parameters(args): Parameters<swap_positions::SwapPositionsArgs>,
    ) -> Result<Json<tool_response::ToolResponse<String>>, McpError> {
        let parameter = if args.position1 < 0 {
            "position1"
        } else if args.position2 < 0 {
            "position2"
        } else if args.position1 as usize >= args.siteswap.len() {
            "position1"
        } else if args.position2 as usize >= args.siteswap.len() {
            "position2"
        } else {
            "siteswap"
        };
        let response = match swap_positions::swap(args.siteswap, args.position1, args.position2) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Position indices") {
                    parameter
                } else if error.contains("position1 (") {
                    "position1"
                } else if error.contains("position2 (") {
                    "position2"
                } else {
                    "siteswap"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "generate_state_graph",
        description = "Generates a state graph for a siteswap showing all state transitions. Returns nodes (states) and edges (transitions with throw values) that represent the complete state diagram."
    )]
    async fn generate_state_graph(
        &self,
        Parameters(args): Parameters<generate_state_graph::GenerateStateGraphArgs>,
    ) -> Result<Json<tool_response::ToolResponse<generate_state_graph::StateGraphInfo>>, McpError>
    {
        let response = match generate_state_graph::generate(args.siteswap) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => tool_response::ToolResponse::failure(error, Some("siteswap")),
        };
        Ok(Json(response))
    }

    #[tool(
        name = "generate_causal_diagram",
        description = "Generates a causal diagram representation of a siteswap showing ball movements between hands. Returns nodes (throws) and transitions (ball paths)."
    )]
    async fn generate_causal_diagram(
        &self,
        Parameters(args): Parameters<generate_causal_diagram::GenerateCausalDiagramArgs>,
    ) -> Result<
        Json<tool_response::ToolResponse<generate_causal_diagram::CausalDiagramInfo>>,
        McpError,
    > {
        let response = match generate_causal_diagram::generate(args.siteswap, args.number_of_hands)
        {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Number of hands") {
                    "numberOfHands"
                } else {
                    "siteswap"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "normalize_siteswap",
        description = "Normalizes a siteswap to its unique representation (canonical form). This ensures that different rotations of the same siteswap are represented identically."
    )]
    async fn normalize_siteswap(
        &self,
        Parameters(args): Parameters<normalize_siteswap::NormalizeSiteswapArgs>,
    ) -> Result<Json<tool_response::ToolResponse<String>>, McpError> {
        let response = match normalize_siteswap::normalize(args.siteswap) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => tool_response::ToolResponse::failure(error, Some("siteswap")),
        };
        Ok(Json(response))
    }

    #[tool(
        name = "calculate_transitions",
        description = "Calculates all possible transitions between two siteswaps. Returns a list of transition paths showing how to move from the source siteswap to the target siteswap."
    )]
    async fn calculate_transitions(
        &self,
        Parameters(args): Parameters<calculate_transitions::CalculateTransitionsArgs>,
    ) -> Result<
        Json<tool_response::ToolResponse<Vec<calculate_transitions::TransitionInfo>>>,
        McpError,
    > {
        let response = match calculate_transitions::calculate(args) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Source siteswap") {
                    "fromSiteswap"
                } else if error.contains("Maximum transition length") {
                    "maxLength"
                } else {
                    "toSiteswap"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "analyze_siteswap",
        description = "Analyzes a siteswap and returns detailed information including orbits, states, period, number of objects, and other properties."
    )]
    async fn analyze_siteswap(
        &self,
        Parameters(args): Parameters<AnalyzeSiteswapArgs>,
    ) -> Result<Json<tool_response::ToolResponse<analyze_siteswap::SiteswapAnalysis>>, McpError>
    {
        let response = match analyze_siteswap::analyze(&args.siteswap, args.number_of_jugglers) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Number of jugglers") {
                    "numberOfJugglers"
                } else {
                    "siteswap"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "validate_siteswap",
        description = "Validates whether a siteswap string is valid. Returns true if the siteswap is valid, false otherwise."
    )]
    async fn validate_siteswap(
        &self,
        Parameters(args): Parameters<ValidateSiteswapArgs>,
    ) -> Result<Json<tool_response::ToolResponse<bool>>, McpError> {
        Ok(Json(tool_response::ToolResponse::success(
            validate_siteswap(&args.siteswap),
        )))
    }

    #[tool(
        name = "get_local_siteswap",
        description = "Converts a global siteswap to local notation for a specific juggler in a passing pattern. Returns the local siteswap notation, global notation, average objects per juggler, and validation information."
    )]
    async fn get_local_siteswap(
        &self,
        Parameters(args): Parameters<GetLocalSiteswapArgs>,
    ) -> Result<Json<tool_response::ToolResponse<LocalSiteswapInfo>>, McpError> {
        let response = match local_siteswap_info(args) {
            Ok(data) => tool_response::ToolResponse::success(data),
            Err(error) => {
                let parameter = if error.contains("Juggler index") {
                    "juggler"
                } else if error.contains("Number of jugglers") {
                    "numberOfJugglers"
                } else {
                    "siteswap"
                };
                tool_response::ToolResponse::failure(error, Some(parameter))
            }
        };
        Ok(Json(response))
    }

    #[tool(
        name = "list_all_resources",
        description = "Lists all available MCP resources."
    )]
    async fn list_all_resources(
        &self,
        Parameters(args): Parameters<ListResourcesArgs>,
    ) -> Result<Json<tool_response::ToolResponse<Vec<ResourceListItem>>>, McpError> {
        let query = args.contains.as_deref().filter(|v| !v.trim().is_empty());
        let mut items: Vec<_> = resources()
            .into_iter()
            .filter(|r| query.is_none_or(|q| r.uri.to_lowercase().contains(&q.to_lowercase())))
            .map(|r| ResourceListItem {
                uri: r.uri,
                name: r.name,
                description: r.description,
            })
            .collect();
        items.sort_by(|a, b| a.uri.cmp(&b.uri));
        Ok(Json(tool_response::ToolResponse::success(items)))
    }

    #[tool(
        name = "get_resource",
        description = "Reads the full content of a single MCP resource by its URI."
    )]
    async fn get_resource(
        &self,
        Parameters(args): Parameters<GetResourceArgs>,
    ) -> Result<Json<tool_response::ToolResponse<String>>, McpError> {
        let response = if args.uri.trim().is_empty() {
            tool_response::ToolResponse::failure("URI cannot be empty.", Some("uri"))
        } else {
            resources()
                .into_iter()
                .find(|r| r.uri.eq_ignore_ascii_case(&args.uri))
                .map(|r| tool_response::ToolResponse::success(r.text))
                .unwrap_or_else(|| {
                    tool_response::ToolResponse::failure(
                        format!("Resource with URI '{}' not found.", args.uri),
                        Some("uri"),
                    )
                })
        };
        Ok(Json(response))
    }

    #[tool(
        name = "generate_siteswaps",
        description = "Generates siteswaps based on the specified parameters. Returns a list of siteswap patterns. Use the 'filter' parameter with DSL syntax for powerful filtering. Examples: 'minOcc(5,2) AND ground', 'pattern(5,*,1) OR pattern(7,*,1)', 'NOT hasZeros AND minOcc(7,1)'. Available functions: minOcc, maxOcc, exactOcc, pattern, contains, startsWith, endsWith, passes, state, height, maxHeight, minHeight. Keywords: ground, excited, noZeros, hasZeros. Operators: AND, OR, NOT (with parentheses for grouping).More details can be found in the resources of this MCP server."
    )]
    async fn generate_siteswaps(
        &self,
        Parameters(args): Parameters<GenerateSiteswapsArgs>,
    ) -> Result<Json<Vec<String>>, McpError> {
        if args.period <= 0 {
            return Err(McpError::invalid_params("period must be at least 1", None));
        }
        if args.max_results <= 0 {
            return Err(McpError::invalid_params(
                "maxResults must be at least 1",
                None,
            ));
        }
        if args.min_height < 0 || args.max_height < args.min_height {
            return Err(McpError::invalid_params(
                "minHeight must be non-negative and maxHeight must be at least minHeight",
                None,
            ));
        }
        let request =
            build_request(&args).map_err(|error| McpError::invalid_params(error, None))?;
        let rows = tokio::task::spawn_blocking(move || generate_request(&request))
            .await
            .map_err(|error| {
                McpError::internal_error(format!("generator task failed: {error}"), None)
            })?;

        let patterns = rows
            .into_iter()
            .map(format_siteswap)
            .collect::<Result<Vec<_>, _>>()?;
        Ok(Json(patterns))
    }
}

#[tool_handler(name = "Siteswaps.Mcp.Server", version = "1.0.0")]
impl ServerHandler for SiteswapsServer {
    #[allow(deprecated)] // Preserve the capability advertised by the C# MCP server.
    fn get_info(&self) -> ServerConfig {
        ServerConfig::new(
            ServerCapabilities::builder()
                .enable_tools()
                .enable_resources()
                .enable_prompts()
                .enable_logging()
                .build(),
        )
        .with_server_info(Implementation::new("Siteswaps.Mcp.Server", "1.0.0"))
    }

    async fn list_resources(
        &self,
        _request: Option<rmcp::model::PaginatedRequestParams>,
        _context: rmcp::service::RequestContext<rmcp::RoleServer>,
    ) -> Result<ListResourcesResult, McpError> {
        let items = resources()
            .into_iter()
            .map(|r| {
                Resource::new(r.uri, r.name)
                    .with_description(r.description)
                    .with_mime_type("application/octet-stream")
            })
            .collect();
        Ok(ListResourcesResult::with_all_items(items))
    }

    async fn read_resource(
        &self,
        request: ReadResourceRequestParams,
        _context: rmcp::service::RequestContext<rmcp::RoleServer>,
    ) -> Result<ReadResourceResponse, McpError> {
        let found = resources()
            .into_iter()
            .find(|r| r.uri.eq_ignore_ascii_case(&request.uri))
            .ok_or_else(|| {
                McpError::invalid_params(
                    format!("Resource with URI '{}' not found.", request.uri),
                    None,
                )
            })?;
        Ok(
            ReadResourceResult::new(vec![ResourceContents::text(found.text, found.uri)
                .with_mime_type("application/octet-stream")])
            .into(),
        )
    }

    async fn list_prompts(
        &self,
        _request: Option<rmcp::model::PaginatedRequestParams>,
        _context: rmcp::service::RequestContext<rmcp::RoleServer>,
    ) -> Result<ListPromptsResult, McpError> {
        let prompts = vec![
            prompt_definition("explain_siteswap", "Analyzes and explains a siteswap in detail. Uses the analyze_siteswap tool and relevant resources.", &[("siteswap", Some("The siteswap to explain (e.g., '531', '441', '97531')"), true)]),
            prompt_definition("generate_siteswaps_for_level", "Generates siteswaps based on skill level and preferences.", &[("numberOfObjects", Some("Number of objects (e.g., 3, 4, 5)"), true), ("level", Some("Skill level: 'beginner', 'intermediate', 'advanced'"), true), ("preference", Some("Optional preference"), false)]),
            prompt_definition("find_transitions", "Finds and explains transitions between two siteswaps.", &[("fromSiteswap", None, true), ("toSiteswap", None, true), ("maxLength", None, false)]),
            prompt_definition("learn_concept", "Explains a siteswap concept using the knowledge resources.", &[("concept", None, true)]),
            prompt_definition("create_practice_plan", "Creates a practice plan for learning a specific siteswap.", &[("targetSiteswap", None, true), ("knownPatterns", None, true)]),
            prompt_definition("compare_siteswaps", "Compares multiple siteswaps and shows similarities/differences.", &[("siteswaps", None, true)]),
        ];
        Ok(ListPromptsResult::with_all_items(prompts))
    }

    async fn get_prompt(
        &self,
        request: GetPromptRequestParams,
        _context: rmcp::service::RequestContext<rmcp::RoleServer>,
    ) -> Result<GetPromptResponse, McpError> {
        let args = request.arguments;
        let a = |key| arg(&args, key);
        let message = match request.name.as_str() {
            "explain_siteswap" => format!(
                "Analyze and explain the siteswap \"{}\" in detail.",
                a("siteswap")
            ),
            "generate_siteswaps_for_level" => {
                let level = a("level");
                let details = match level.to_lowercase().as_str() {
                    "beginner" => "short periods (2-3), low throws, ground state patterns",
                    "intermediate" => "medium periods (3-5), moderate throw heights, mixed states",
                    "advanced" => "longer periods (5-7), high throws, excited state patterns",
                    _ => "medium difficulty",
                };
                let preference = args
                    .as_ref()
                    .and_then(|x| x.get("preference"))
                    .and_then(Value::as_str)
                    .map(str::to_owned)
                    .unwrap_or_default();
                format!(
                    "Generate suitable siteswaps for {} objects at {} ({}). Preference: {}",
                    arg_number(&args, "numberOfObjects", 0),
                    level,
                    details,
                    preference
                )
            }
            "find_transitions" => format!(
                "Find transitions from \"{}\" to \"{}\" with maximum length {}.",
                a("fromSiteswap"),
                a("toSiteswap"),
                arg_number(&args, "maxLength", 3)
            ),
            "learn_concept" => {
                let concept = a("concept");
                let resource = match concept.to_lowercase().as_str() {
                    "orbit" | "orbits" => "siteswap:definition:orbit",
                    "state" | "states" => "siteswap:definition:juggling-state",
                    "transition" | "transitions" => "siteswap:definition:transition-throw",
                    "hijacking" | "hijack" => "siteswap:definition:hijacking",
                    "multiplex" => "siteswap:definition:multiplex",
                    "sync" | "synchronous" => "siteswap:definition:synchronous-siteswap",
                    _ => "siteswap:definition:siteswap (basics)",
                };
                format!(
                    "Explain the siteswap concept \"{concept}\". Recommended resource: {resource}."
                )
            }
            "create_practice_plan" => format!(
                "Create a practice plan to learn \"{}\". Known patterns: {}.",
                a("targetSiteswap"),
                a("knownPatterns")
            ),
            "compare_siteswaps" => format!("Compare the following siteswaps: {}.", a("siteswaps")),
            _ => {
                return Err(McpError::invalid_params(
                    format!("Prompt '{}' not found.", request.name),
                    None,
                ))
            }
        };
        Ok(GetPromptResult::new(prompt_message(message)).into())
    }
}

fn format_siteswap(row: Vec<i32>) -> Result<String, McpError> {
    row.into_iter()
        .map(|height| {
            if !(0..=35).contains(&height) {
                return Err(McpError::internal_error(
                    format!("throw height {height} is outside the supported notation range"),
                    None,
                ));
            }
            Ok(if height < 10 {
                char::from(b'0' + height as u8)
            } else {
                char::from(b'a' + (height - 10) as u8)
            })
        })
        .collect()
}

#[tokio::main]
async fn main() -> Result<(), Box<dyn std::error::Error>> {
    tracing_subscriber::fmt()
        .with_env_filter(EnvFilter::try_from_default_env().unwrap_or_else(|_| "info".into()))
        .with_writer(std::io::stderr)
        .init();

    let bind_address: SocketAddr = std::env::var("SITESWAPS_MCP_BIND")
        .unwrap_or_else(|_| "127.0.0.1:8000".to_owned())
        .parse()?;
    let service = rmcp::transport::streamable_http_server::StreamableHttpService::new(
        || Ok(SiteswapsServer),
        rmcp::transport::streamable_http_server::session::never::NeverSessionManager::default()
            .into(),
        rmcp::transport::streamable_http_server::StreamableHttpServerConfig::default()
            .with_legacy_session_mode(false)
            .with_json_response(true),
    );
    let app = Router::new()
        .route_service("/", service.clone())
        .route_service("/mcp", service);
    let listener = TcpListener::bind(bind_address).await?;
    tracing::info!(%bind_address, "siteswaps MCP server listening");
    axum::serve(listener, app)
        .with_graceful_shutdown(async {
            let _ = tokio::signal::ctrl_c().await;
        })
        .await?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use siteswaps_generator::generate;

    #[test]
    fn formats_decimal_and_letter_throw_notation() {
        assert_eq!(format_siteswap(vec![0, 9, 10, 11, 35]).unwrap(), "09abz");
    }

    #[test]
    fn rejects_notation_outside_supported_range() {
        assert!(format_siteswap(vec![36]).is_err());
    }

    #[test]
    fn default_generator_produces_siteswap_strings() {
        let rows = generate(&Config {
            period: 3,
            balls: 3,
            min: 2,
            max: 5,
            limit: 10,
            timeout_ms: 5_000,
        });
        let patterns = rows
            .into_iter()
            .map(|row| format_siteswap(row).unwrap())
            .collect::<Vec<_>>();
        assert!(!patterns.is_empty());
        assert!(patterns.iter().all(|pattern| !pattern.is_empty()));
    }

    #[test]
    fn embeds_all_static_mcp_resources() {
        let all = resources();
        assert_eq!(all.len(), 204);
        assert!(all
            .iter()
            .any(|resource| resource.uri == "resource://mcp/get_basics"));
        assert!(all
            .iter()
            .all(|resource| resource.uri.starts_with("resource://mcp/")));
    }

    fn generator_args(filter: Option<&str>, jugglers: Option<usize>) -> GenerateSiteswapsArgs {
        GenerateSiteswapsArgs {
            period: 3,
            number_of_objects: 3,
            min_height: 2,
            max_height: 5,
            max_results: 100,
            timeout_seconds: 5,
            filter: filter.map(str::to_owned),
            number_of_jugglers: jugglers.map(|value| value as i32),
        }
    }

    #[test]
    fn generator_filter_is_compiled_and_applied() {
        let args = generator_args(Some("minOcc(5,1)"), None);
        let filtered = generate_request(&build_request(&args).unwrap());
        assert!(!filtered.is_empty());
        assert!(filtered.iter().all(|pattern| pattern.contains(&5)));

        let unfiltered = build_request(&generator_args(None, None)).unwrap();
        assert!(unfiltered.filter.is_none());
        assert_eq!(generate_request(&unfiltered), generate(&unfiltered.config));
    }

    #[test]
    fn generator_reports_invalid_and_malformed_filters() {
        let error = build_request(&generator_args(Some("notAFilter"), None)).unwrap_err();
        assert!(error.contains("Unbekannte Funktion"));
        let error = build_request(&generator_args(Some("minOcc("), None)).unwrap_err();
        assert!(error.contains("parse error"));
    }

    #[test]
    fn pattern_and_pass_filters_require_jugglers() {
        for filter in ["pattern(5)", "passes(1)"] {
            let error = build_request(&generator_args(Some(filter), None)).unwrap_err();
            assert!(error.contains("numberOfJugglers"), "{error}");
        }
        assert!(build_request(&generator_args(Some("pattern(5)"), Some(2))).is_ok());
        assert!(build_request(&generator_args(Some("passes(1)"), Some(2))).is_ok());
    }

    #[test]
    fn validate_siteswap_returns_false_for_blank_or_invalid_and_true_for_valid() {
        assert!(!validate_siteswap(""));
        assert!(!validate_siteswap("   "));
        assert!(!validate_siteswap("43"));
        assert!(validate_siteswap("531"));
        assert!(validate_siteswap("a7242"));
    }

    fn local_args(siteswap: &str, juggler: i32, number_of_jugglers: i32) -> GetLocalSiteswapArgs {
        GetLocalSiteswapArgs {
            siteswap: siteswap.to_owned(),
            juggler,
            number_of_jugglers,
        }
    }

    #[test]
    fn get_local_siteswap_returns_compatible_values_and_camel_case_fields() {
        let info = local_siteswap_info(local_args("97531", 1, 2)).unwrap();
        assert_eq!(info.global_siteswap, "97531");
        assert_eq!(info.juggler, 1);
        assert_eq!(info.number_of_jugglers, 2);
        assert_eq!(info.local_notation, "3.5 1.5 4.5 2.5 0.5");
        assert_eq!(info.global_notation, "73951");
        assert_eq!(info.average_objects_per_juggler, 2.5);
        assert!(info.is_valid_as_global_siteswap);
        let value = serde_json::to_value(info).unwrap();
        assert_eq!(value["numberOfJugglers"], 2);
        assert_eq!(value["averageObjectsPerJuggler"], 2.5);
        assert_eq!(value["isValidAsGlobalSiteswap"], true);
    }

    #[test]
    fn get_local_siteswap_checks_notation_and_juggler_bounds() {
        for (args, expected) in [
            (local_args(" ", 0, 1), "cannot be null or empty"),
            (local_args("43", 0, 1), "Invalid siteswap"),
            (local_args("531", -1, 2), "non-negative"),
            (local_args("531", 0, 0), "at least 1"),
            (local_args("531", 2, 2), "must be less than"),
        ] {
            assert!(local_siteswap_info(args).unwrap_err().contains(expected));
        }
    }
}
