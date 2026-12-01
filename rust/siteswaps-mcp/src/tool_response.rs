use rmcp::ErrorData as McpError;
use schemars::JsonSchema;
use serde::Serialize;

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
pub(super) struct ToolResponse<T: JsonSchema> {
    #[serde(skip_serializing_if = "Option::is_none")]
    data: Option<T>,
    #[serde(skip_serializing_if = "Option::is_none")]
    error: Option<ToolError>,
    is_success: bool,
}

#[derive(Debug, Serialize, JsonSchema)]
#[serde(rename_all = "camelCase")]
struct ToolError {
    message: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    detail: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    parameter: Option<String>,
}

impl<T: JsonSchema> ToolResponse<T> {
    pub(super) fn success(data: T) -> Self {
        Self {
            data: Some(data),
            error: None,
            is_success: true,
        }
    }

    pub(super) fn failure(message: impl Into<String>, parameter: Option<&str>) -> Self {
        let mut message = message.into();
        if let Some(parameter) = parameter {
            message.push_str(&format!(" (Parameter '{parameter}')"));
        }
        Self {
            data: None,
            error: Some(ToolError {
                message,
                detail: None,
                parameter: parameter.map(str::to_owned),
            }),
            is_success: false,
        }
    }

    pub(super) fn into_text(self) -> Result<String, McpError>
    where
        T: Serialize,
    {
        serde_json::to_string(&self).map_err(|error| {
            McpError::internal_error(format!("failed to serialize tool response: {error}"), None)
        })
    }
}

#[cfg(test)]
mod tests {
    use super::ToolResponse;
    use serde_json::json;

    #[test]
    fn tool_responses_keep_the_legacy_json_text_shape() {
        let success = ToolResponse::success(true).into_text().unwrap();
        assert_eq!(
            serde_json::from_str::<serde_json::Value>(&success).unwrap(),
            json!({
                "data": true,
                "isSuccess": true
            })
        );

        let failure = ToolResponse::<bool>::failure("invalid", Some("siteswap"))
            .into_text()
            .unwrap();
        assert_eq!(
            serde_json::from_str::<serde_json::Value>(&failure).unwrap(),
            json!({
                "error": {
                    "message": "invalid (Parameter 'siteswap')",
                    "parameter": "siteswap"
                },
                "isSuccess": false
            })
        );
    }
}
