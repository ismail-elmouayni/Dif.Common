using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>A tool offered to an external client: its name, its description, its input schema and its effect level.</summary>
public sealed record McpToolDescriptor(string Name, string Description, JsonObject InputSchema, AiEffectLevel Level);
