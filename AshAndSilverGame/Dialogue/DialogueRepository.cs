using System.Text.Json;
using System.Text.Json.Serialization;

namespace AshAndSilverGame.Dialogue;

public sealed record DialogueLine(
  string Id,
  string? SpeakerName,
  string Text,
  string? NextLineId = null);

public sealed record DialogueSet(
  string NpcKey,
  string StartLineId,
  IReadOnlyDictionary<string, DialogueLine> LinesById);

public interface IDialogueProvider
{
  DialogueSet? GetDialogueForNpc(string npcKey);
  IReadOnlyList<string> GetLinesForNpc(string npcKey);
}

public sealed class JsonDialogueProvider : IDialogueProvider
{
  private readonly IReadOnlyDictionary<string, DialogueSet> _setsByNpcKey;

  public JsonDialogueProvider(string jsonFilePath)
  {
    if (string.IsNullOrWhiteSpace(jsonFilePath))
    {
      throw new ArgumentException("Dialogue JSON path cannot be null or whitespace.", nameof(jsonFilePath));
    }

    string resolvedPath = ResolveFilePath(jsonFilePath);
    if (!File.Exists(resolvedPath))
    {
      throw new FileNotFoundException("Dialogue data file was not found.", jsonFilePath);
    }

    string rawJson = File.ReadAllText(resolvedPath);
    DialogueRootDto? root = JsonSerializer.Deserialize<DialogueRootDto>(rawJson, CreateSerializerOptions());
    _setsByNpcKey = BuildDialogueSets(root);
  }

  private static string ResolveFilePath(string path)
  {
    if (Path.IsPathRooted(path) || File.Exists(path))
    {
      return path;
    }

    string baseDirCandidate = Path.Combine(AppContext.BaseDirectory, path);
    return File.Exists(baseDirCandidate) ? baseDirCandidate : path;
  }

  public DialogueSet? GetDialogueForNpc(string npcKey)
  {
    if (string.IsNullOrWhiteSpace(npcKey))
    {
      throw new ArgumentException("NPC key cannot be null or whitespace.", nameof(npcKey));
    }

    return _setsByNpcKey.GetValueOrDefault(npcKey);
  }

  public IReadOnlyList<string> GetLinesForNpc(string npcKey)
  {
    DialogueSet? set = GetDialogueForNpc(npcKey);
    if (set == null || set.LinesById.Count == 0)
    {
      return Array.Empty<string>();
    }

    var orderedLines = new List<string>();
    var visitedIds = new HashSet<string>();
    string? currentId = set.StartLineId;

    while (!string.IsNullOrWhiteSpace(currentId) &&
           visitedIds.Add(currentId) &&
           set.LinesById.TryGetValue(currentId, out DialogueLine? line))
    {
      orderedLines.Add(line.Text);
      currentId = line.NextLineId;
    }

    return orderedLines;
  }

  private static JsonSerializerOptions CreateSerializerOptions()
  {
    return new JsonSerializerOptions
    {
      PropertyNameCaseInsensitive = true,
      ReadCommentHandling = JsonCommentHandling.Skip,
      AllowTrailingCommas = true
    };
  }

  private static Dictionary<string, DialogueSet> BuildDialogueSets(DialogueRootDto? root)
  {
    var result = new Dictionary<string, DialogueSet>(StringComparer.OrdinalIgnoreCase);
    if (root?.Dialogues == null)
    {
      return result;
    }

    foreach ((string dictKey, DialogueSetDto dto) in root.Dialogues)
    {
      string effectiveKey = !string.IsNullOrWhiteSpace(dto.NpcKey) ? dto.NpcKey : dictKey;
      if (string.IsNullOrWhiteSpace(effectiveKey))
      {
        continue;
      }

      var linesById = new Dictionary<string, DialogueLine>(StringComparer.Ordinal);
      if (dto.Lines != null)
      {
        foreach (DialogueLineDto lineDto in dto.Lines)
        {
          if (string.IsNullOrWhiteSpace(lineDto.Id))
          {
            continue;
          }

          string? normalizedSpeaker = string.IsNullOrWhiteSpace(lineDto.SpeakerName)
            ? null
            : lineDto.SpeakerName.Trim();

          linesById[lineDto.Id] = new DialogueLine(
            Id: lineDto.Id,
            SpeakerName: normalizedSpeaker,
            Text: lineDto.Text ?? string.Empty,
            NextLineId: lineDto.NextLineId);
        }
      }

      string startId = !string.IsNullOrWhiteSpace(dto.StartLineId)
        ? dto.StartLineId
        : linesById.Keys.FirstOrDefault() ?? string.Empty;

      result[effectiveKey] = new DialogueSet(
        NpcKey: effectiveKey,
        StartLineId: startId,
        LinesById: linesById);
    }

    return result;
  }

  private sealed class DialogueRootDto
  {
    [JsonPropertyName("dialogues")]
    public Dictionary<string, DialogueSetDto>? Dialogues { get; set; }
  }

  private sealed class DialogueSetDto
  {
    [JsonPropertyName("npcKey")]
    public string? NpcKey { get; set; }

    [JsonPropertyName("startLineId")]
    public string? StartLineId { get; set; }

    [JsonPropertyName("lines")]
    public List<DialogueLineDto>? Lines { get; set; }
  }

  private sealed class DialogueLineDto
  {
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("speakerName")]
    public string? SpeakerName { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("nextLineId")]
    public string? NextLineId { get; set; }
  }
}