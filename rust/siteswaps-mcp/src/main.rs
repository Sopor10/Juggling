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

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct GenerateSiteswapsArgs {
    /// Period of the siteswap.
    period: usize,
    /// Number of objects (balls).
    #[serde(rename = "numberOfObjects")]
    number_of_objects: i32,
    /// Minimum throw height.
    #[serde(rename = "minHeight")]
    min_height: i32,
    /// Maximum throw height.
    #[serde(rename = "maxHeight")]
    max_height: i32,
    /// Maximum number of results to return.
    #[serde(default = "default_max_results", rename = "maxResults")]
    max_results: usize,
    /// Timeout in seconds.
    #[serde(default = "default_timeout_seconds", rename = "timeoutSeconds")]
    timeout_seconds: u64,
    /// Optional siteswap filter in the MCP Filter DSL.
    #[serde(default)]
    filter: Option<String>,
    /// Number of jugglers (used by the filter DSL).
    #[serde(default, rename = "numberOfJugglers")]
    number_of_jugglers: Option<usize>,
}

fn default_max_results() -> usize {
    100
}

fn default_timeout_seconds() -> u64 {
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
                        period: args.period,
                        balls: args.number_of_objects,
                        min_height: args.min_height,
                        max_height: args.max_height,
                        number_of_jugglers: args.number_of_jugglers,
                    },
                )
                .map_err(|error| format!("Filter-DSL compile error: {error}"))?,
            )
        }
        None => None,
    };
    Ok(Request {
        config: Config {
            period: args.period,
            balls: args.number_of_objects,
            min: args.min_height,
            max: args.max_height,
            limit: args.max_results,
            timeout_ms: args.timeout_seconds.saturating_mul(1_000),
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

fn prompt_message(text: String) -> Vec<PromptMessage> {
    vec![PromptMessage::new_text(Role::User, text)]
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
    /// The siteswap string to validate (e.g., '531', '441', 'a7242').
    siteswap: String,
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct GetLocalSiteswapArgs {
    /// Global siteswap string (e.g., '531', 'a7242').
    siteswap: String,
    /// Juggler index (zero based).
    juggler: i32,
    /// Number of jugglers in the passing pattern.
    #[serde(rename = "numberOfJugglers")]
    number_of_jugglers: i32,
}

fn default_number_of_jugglers() -> i32 {
    2
}

#[derive(Debug, Deserialize, schemars::JsonSchema)]
struct AnalyzeSiteswapArgs {
    /// The siteswap string to analyze (e.g., '531', '441', 'a7242').
    siteswap: String,
    /// Number of jugglers (defaults to 2).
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
        name = "GenerateTransitionGraph",
        description = "Generates a transition graph for a list of siteswaps showing all possible transitions between them. Returns nodes (siteswaps) and edges (transitions)."
    )]
    async fn generate_transition_graph(
        &self,
        Parameters(args): Parameters<generate_transition_graph::GenerateTransitionGraphArgs>,
    ) -> Result<Json<generate_transition_graph::TransitionGraphInfo>, McpError> {
        generate_transition_graph::generate(args.siteswaps, args.max_length)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "SimulateThrow",
        description = "Simulates a single throw in a siteswap and returns the resulting state and siteswap. Is also commonly referred to as rotating."
    )]
    async fn simulate_throw(
        &self,
        Parameters(args): Parameters<simulate_throw::SimulateThrowArgs>,
    ) -> Result<Json<simulate_throw::ThrowSimulationResult>, McpError> {
        simulate_throw::simulate(args.siteswap)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "SwapPositions",
        description = "Swaps two positions in a siteswap and adjusts values accordingly. Returns the modified siteswap."
    )]
    async fn swap_positions(
        &self,
        Parameters(args): Parameters<swap_positions::SwapPositionsArgs>,
    ) -> Result<Json<String>, McpError> {
        swap_positions::swap(args.siteswap, args.position1, args.position2)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "GenerateStateGraph",
        description = "Generates a state graph for a siteswap showing all state transitions. Returns nodes (states) and edges (transitions with throw values) that represent the complete state diagram."
    )]
    async fn generate_state_graph(
        &self,
        Parameters(args): Parameters<generate_state_graph::GenerateStateGraphArgs>,
    ) -> Result<Json<generate_state_graph::StateGraphInfo>, McpError> {
        generate_state_graph::generate(args.siteswap)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "GenerateCausalDiagram",
        description = "Generates a causal diagram representation of a siteswap showing ball movements between hands. Returns nodes (throws) and transitions (ball paths)."
    )]
    async fn generate_causal_diagram(
        &self,
        Parameters(args): Parameters<generate_causal_diagram::GenerateCausalDiagramArgs>,
    ) -> Result<Json<generate_causal_diagram::CausalDiagramInfo>, McpError> {
        generate_causal_diagram::generate(args.siteswap, args.number_of_hands)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "NormalizeSiteswap",
        description = "Normalizes a siteswap to its unique representation (canonical form). This ensures that different rotations of the same siteswap are represented identically."
    )]
    async fn normalize_siteswap(
        &self,
        Parameters(args): Parameters<normalize_siteswap::NormalizeSiteswapArgs>,
    ) -> Result<Json<String>, McpError> {
        normalize_siteswap::normalize(args.siteswap)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "CalculateTransitions",
        description = "Calculates all possible transitions between two siteswaps. Returns a list of transition paths showing how to move from the source siteswap to the target siteswap."
    )]
    async fn calculate_transitions(
        &self,
        Parameters(args): Parameters<calculate_transitions::CalculateTransitionsArgs>,
    ) -> Result<Json<Vec<calculate_transitions::TransitionInfo>>, McpError> {
        calculate_transitions::calculate(args)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "AnalyzeSiteswap",
        description = "Analyzes a siteswap and returns detailed information including orbits, states, period, number of objects, and other properties."
    )]
    async fn analyze_siteswap(
        &self,
        Parameters(args): Parameters<AnalyzeSiteswapArgs>,
    ) -> Result<Json<analyze_siteswap::SiteswapAnalysis>, McpError> {
        analyze_siteswap::analyze(&args.siteswap, args.number_of_jugglers)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "ValidateSiteswap",
        description = "Validates whether a siteswap string is valid. Returns true if the siteswap is valid, false otherwise."
    )]
    async fn validate_siteswap(
        &self,
        Parameters(args): Parameters<ValidateSiteswapArgs>,
    ) -> Result<Json<bool>, McpError> {
        Ok(Json(validate_siteswap(&args.siteswap)))
    }

    #[tool(
        name = "GetLocalSiteswap",
        description = "Converts a global siteswap to local notation for a specific juggler in a passing pattern. Returns the local siteswap notation, global notation, average objects per juggler, and validation information."
    )]
    async fn get_local_siteswap(
        &self,
        Parameters(args): Parameters<GetLocalSiteswapArgs>,
    ) -> Result<Json<LocalSiteswapInfo>, McpError> {
        local_siteswap_info(args)
            .map(Json)
            .map_err(|error| McpError::invalid_params(error, None))
    }

    #[tool(
        name = "ListAllResources",
        description = "Lists all available MCP resources."
    )]
    async fn list_all_resources(
        &self,
        Parameters(args): Parameters<ListResourcesArgs>,
    ) -> Result<Json<Vec<ResourceListItem>>, McpError> {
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
        Ok(Json(items))
    }

    #[tool(
        name = "GetResource",
        description = "Reads the full content of a single MCP resource by its URI."
    )]
    async fn get_resource(
        &self,
        Parameters(args): Parameters<GetResourceArgs>,
    ) -> Result<Json<String>, McpError> {
        if args.uri.trim().is_empty() {
            return Err(McpError::invalid_params("URI cannot be empty", None));
        }
        resources()
            .into_iter()
            .find(|r| r.uri.eq_ignore_ascii_case(&args.uri))
            .map(|r| Json(r.text))
            .ok_or_else(|| {
                McpError::invalid_params(
                    format!("Resource with URI '{}' not found.", args.uri),
                    None,
                )
            })
    }

    #[tool(
        name = "GenerateSiteswaps",
        description = "Generates siteswaps from period, object count and throw-height bounds. Returns siteswap strings. Optional Filter DSL supports juggler-dependent pattern and pass filters when numberOfJugglers is provided."
    )]
    async fn generate_siteswaps(
        &self,
        Parameters(args): Parameters<GenerateSiteswapsArgs>,
    ) -> Result<Json<Vec<String>>, McpError> {
        if args.period == 0 {
            return Err(McpError::invalid_params("period must be at least 1", None));
        }
        if args.max_results == 0 {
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
    fn get_info(&self) -> ServerConfig {
        ServerConfig::new(
            ServerCapabilities::builder()
                .enable_tools()
                .enable_resources()
                .enable_prompts()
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
                    .with_mime_type("text/plain")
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
        Ok(ReadResourceResult::new(vec![ResourceContents::text(found.text, found.uri)]).into())
    }

    async fn list_prompts(
        &self,
        _request: Option<rmcp::model::PaginatedRequestParams>,
        _context: rmcp::service::RequestContext<rmcp::RoleServer>,
    ) -> Result<ListPromptsResult, McpError> {
        let definitions = [
            ("ExplainSiteswap", "Analyzes and explains a siteswap in detail. Uses the analyze_siteswap tool and relevant resources.", &["siteswap"][..]),
            ("GenerateSiteswapsForLevel", "Generates siteswaps based on skill level and preferences.", &["numberOfObjects", "level", "preference"][..]),
            ("FindTransitions", "Finds and explains transitions between two siteswaps.", &["fromSiteswap", "toSiteswap", "maxLength"][..]),
            ("LearnConcept", "Explains a siteswap concept using the knowledge resources.", &["concept"][..]),
            ("CreatePracticePlan", "Creates a practice plan for learning a specific siteswap.", &["targetSiteswap", "knownPatterns"][..]),
            ("CompareSiteswaps", "Compares multiple siteswaps and shows similarities/differences.", &["siteswaps"][..]),
        ];
        let prompts = definitions
            .into_iter()
            .map(|(name, desc, args)| {
                Prompt::new(
                    name,
                    Some(desc),
                    Some(
                        args.iter()
                            .map(|a| PromptArgument::new(*a).with_required(*a != "preference"))
                            .collect(),
                    ),
                )
            })
            .collect();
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
            "ExplainSiteswap" => format!(
                "Analyze and explain the siteswap \"{}\" in detail.",
                a("siteswap")
            ),
            "GenerateSiteswapsForLevel" => {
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
                    .unwrap_or_else(|| "null".to_owned());
                format!(
                    "Generate suitable siteswaps for {} objects at {} ({}). Preference: {}",
                    args.as_ref()
                        .and_then(|x| x.get("numberOfObjects"))
                        .and_then(Value::as_i64)
                        .unwrap_or(0),
                    level,
                    details,
                    preference
                )
            }
            "FindTransitions" => format!(
                "Find transitions from \"{}\" to \"{}\" with maximum length {}.",
                a("fromSiteswap"),
                a("toSiteswap"),
                args.as_ref()
                    .and_then(|x| x.get("maxLength"))
                    .and_then(Value::as_i64)
                    .unwrap_or(3)
            ),
            "LearnConcept" => {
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
            "CreatePracticePlan" => format!(
                "Create a practice plan to learn \"{}\". Known patterns: {}.",
                a("targetSiteswap"),
                a("knownPatterns")
            ),
            "CompareSiteswaps" => format!("Compare the following siteswaps: {}.", a("siteswaps")),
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
        rmcp::transport::streamable_http_server::session::local::LocalSessionManager::default()
            .into(),
        rmcp::transport::streamable_http_server::StreamableHttpServerConfig::default()
            .with_json_response(true),
    );
    let app = Router::new().route_service("/mcp", service);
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
            number_of_jugglers: jugglers,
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
