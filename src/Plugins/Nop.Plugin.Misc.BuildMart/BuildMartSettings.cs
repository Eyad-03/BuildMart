using Nop.Core.Configuration;

namespace Nop.Plugin.Misc.BuildMart;

/// <summary>
/// Settings of the BuildMart AI shopping assistant (editable in Admin > Configuration > Settings > All settings)
/// </summary>
public class BuildMartSettings : ISettings
{
    /// <summary>Gets or sets a value indicating whether the chat widget is shown on the public store</summary>
    public bool ChatEnabled { get; set; } = true;

    /// <summary>Gets or sets the base URL of the local Ollama server</summary>
    public string OllamaUrl { get; set; } = "http://localhost:11434";

    /// <summary>Gets or sets the Ollama model name</summary>
    public string Model { get; set; } = "qwen3.5:9b";

    /// <summary>Gets or sets the model temperature</summary>
    public double Temperature { get; set; } = 0.3;

    /// <summary>Gets or sets the context window (tokens) requested from Ollama</summary>
    public int NumCtx { get; set; } = 8192;

    /// <summary>Gets or sets the maximum number of tokens in an answer</summary>
    public int MaxAnswerTokens { get; set; } = 700;

    /// <summary>Gets or sets how many catalogue products are attached in detail to every question</summary>
    public int MaxContextProducts { get; set; } = 6;

    /// <summary>Gets or sets the request timeout, in seconds</summary>
    public int TimeoutSeconds { get; set; } = 240;

    /// <summary>Gets or sets a value indicating whether the demo catalogue was already created</summary>
    public bool Seeded { get; set; }

    /// <summary>Gets or sets the assistant name</summary>
    public string AssistantName { get; set; } = "BuildBot";
}
