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
}
