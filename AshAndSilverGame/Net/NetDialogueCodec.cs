using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AshAndSilverGame.Net;

public static class NetDialogueCodec
{
  private static readonly JsonSerializerOptions Options = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
  };

  public static string Serialize<T>(T message) =>
    JsonSerializer.Serialize(message, Options);

  public static T? Deserialize<T>(string json) =>
    string.IsNullOrWhiteSpace(json)
      ? default
      : JsonSerializer.Deserialize<T>(json, Options);

  public static IReadOnlyList<string> NormalizeChoices(IReadOnlyList<string>? choices) =>
    choices is { Count: > 0 } ? choices : Array.Empty<string>();
}