namespace Comandas.Kitchen.API.Logging;

/// <summary>Console log format, chosen by configuration ("LogFormat"): JSON by default, readable text in Development.</summary>
internal enum LogFormat
{
    /// <summary>One JSON object per event (CLEF): every property stays queryable. Default for containers.</summary>
    Json,

    /// <summary>Human-readable lines, for running the API locally.</summary>
    Text,
}
