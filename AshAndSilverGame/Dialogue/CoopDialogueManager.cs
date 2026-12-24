using System;
using System.Collections.Generic;
using System.Linq;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Net;
using AshAndSilverGame.Sessions;

namespace AshAndSilverGame.Dialogue;

public sealed class CoopDialogueManager
{
  public sealed record DialogueLineNode(
    string SpeakerName,
    string Text,
    IReadOnlyList<string> Choices,
    IReadOnlyList<int>? NextLineIndices = null);

  public interface IDialogueScriptSource
  {
    bool TryGetScript(string npcKey, out IReadOnlyList<DialogueLineNode> lines);
  }

  private sealed class ActiveDialogueSession
  {
    public required int SessionId { get; init; }
    public required string NpcKey { get; init; }
    public required string MapKey { get; init; }
    public required int InitiatorPlayerId { get; init; }
    public required IReadOnlyList<DialogueLineNode> Lines { get; init; }
    public required string DisplaySpeakerName { get; init; }
    public int LineIndex { get; set; }
  }

  private readonly IDialogueScriptSource _scriptSource;
  private readonly Dictionary<string, ActiveDialogueSession> _sessionsByNpcKey = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<int, ActiveDialogueSession> _sessionsById = new();
  private readonly HashSet<int> _lockedPlayerIds = new();
  private int _nextSessionId = 1;

  public CoopDialogueManager(IDialogueScriptSource scriptSource)
  {
    _scriptSource = scriptSource ?? throw new ArgumentNullException(nameof(scriptSource));
  }

  public bool IsPlayerMovementLocked(int playerId) => _lockedPlayerIds.Contains(playerId);

  public IReadOnlyList<DialogueStateMessage> HandleInteractRequest(
    InteractRequestMessage request,
    PlaySession playSession,
    float maxInteractDistance)
  {
    var outputs = new List<DialogueStateMessage>();

    if (!playSession.TryValidateNpcInteraction(
          request.PlayerId,
          request.MapKey,
          request.TargetEntityId,
          maxInteractDistance,
          out string normalizedMapKey,
          out Npc? targetNpc))
    {
      return outputs;
    }

    string npcKey = targetNpc!.NpcKey;
    string npcDisplayName = string.IsNullOrWhiteSpace(targetNpc.Name) ? npcKey : targetNpc.Name;

    if (_sessionsByNpcKey.TryGetValue(npcKey, out ActiveDialogueSession? existing))
    {
      if (existing.InitiatorPlayerId == request.PlayerId)
      {
        outputs.Add(BuildState(existing, isActive: true, isReadOnly: false, notice: null));
        return outputs;
      }

      // Kesin kilit: başka oyuncu aynı NPC ile diyalog/etkileşim kuramaz.
      outputs.Add(DialogueStateMessage.Closed(
        existing.SessionId,
        npcKey,
        request.PlayerId,
        notice: "Bu NPC şu an başka bir oyuncuyla konuşuyor."));
      return outputs;
    }

    if (!_scriptSource.TryGetScript(npcKey, out IReadOnlyList<DialogueLineNode> lines) || lines.Count == 0)
    {
      return outputs;
    }

    var session = new ActiveDialogueSession
    {
      SessionId = _nextSessionId++,
      NpcKey = npcKey,
      MapKey = normalizedMapKey,
      InitiatorPlayerId = request.PlayerId,
      Lines = lines,
      DisplaySpeakerName = npcDisplayName,
      LineIndex = 0
    };

    _sessionsByNpcKey[npcKey] = session;
    _sessionsById[session.SessionId] = session;
    _lockedPlayerIds.Add(request.PlayerId);

    outputs.Add(BuildState(session, isActive: true, isReadOnly: false, notice: null));
    return outputs;
  }

  public DialogueStateMessage? HandleAdvance(DialogueAdvanceMessage advance)
  {
    if (!_sessionsById.TryGetValue(advance.SessionId, out ActiveDialogueSession? session))
    {
      return null;
    }

    // Sadece oturumu başlatan oyuncu ilerletebilir veya seçenek seçebilir
    if (session.InitiatorPlayerId != advance.PlayerId)
    {
      return null;
    }

    DialogueLineNode current = session.Lines[session.LineIndex];
    int nextIndex;

    if (current.Choices.Count > 0)
    {
      if (advance.ChoiceIndex < 0 || advance.ChoiceIndex >= current.Choices.Count)
      {
        return BuildState(session, isActive: true, isReadOnly: false, notice: null);
      }

      nextIndex = current.NextLineIndices is { Count: > 0 } && advance.ChoiceIndex < current.NextLineIndices.Count
        ? current.NextLineIndices[advance.ChoiceIndex]
        : session.LineIndex + 1;
    }
    else
    {
      nextIndex = session.LineIndex + 1;
    }

    if (nextIndex < 0 || nextIndex >= session.Lines.Count)
    {
      return CloseSession(session, notice: null);
    }

    session.LineIndex = nextIndex;
    return BuildState(session, isActive: true, isReadOnly: false, notice: null);
  }

  public IReadOnlyList<DialogueStateMessage> ReleasePlayerSessions(int playerId, string? notice = null)
  {
    var closed = new List<DialogueStateMessage>();
    var toClose = new List<ActiveDialogueSession>();

    foreach (ActiveDialogueSession session in _sessionsById.Values)
    {
      if (session.InitiatorPlayerId == playerId)
      {
        toClose.Add(session);
      }
    }

    foreach (ActiveDialogueSession session in toClose)
    {
      closed.Add(CloseSession(session, notice));
    }

    _lockedPlayerIds.Remove(playerId);
    return closed;
  }

  private DialogueStateMessage CloseSession(ActiveDialogueSession session, string? notice)
  {
    _sessionsByNpcKey.Remove(session.NpcKey);
    _sessionsById.Remove(session.SessionId);
    _lockedPlayerIds.Remove(session.InitiatorPlayerId);

    return DialogueStateMessage.Closed(
      session.SessionId,
      session.NpcKey,
      session.InitiatorPlayerId,
      notice);
  }

  private static DialogueStateMessage BuildState(
    ActiveDialogueSession session,
    bool isActive,
    bool isReadOnly,
    string? notice)
  {
    DialogueLineNode line = session.Lines[session.LineIndex];
    string speaker = string.IsNullOrWhiteSpace(line.SpeakerName) ||
                     string.Equals(line.SpeakerName, session.NpcKey, StringComparison.OrdinalIgnoreCase)
      ? session.DisplaySpeakerName
      : line.SpeakerName;

    return new DialogueStateMessage(
      SessionId: session.SessionId,
      NpcKey: session.NpcKey,
      InitiatorPlayerId: session.InitiatorPlayerId,
      LineIndex: session.LineIndex,
      SpeakerName: speaker,
      Text: line.Text,
      Choices: NetDialogueCodec.NormalizeChoices(line.Choices),
      IsActive: isActive,
      IsReadOnly: isReadOnly,
      Notice: notice);
  }
  public bool TryBeginLocalSession(string npcKey, int localPlayerId, string mapKey, string displaySpeakerName, out int sessionId)
  {
    sessionId = 0;
    if (_sessionsByNpcKey.ContainsKey(npcKey))
    {
      return false;
    }

    if (!_scriptSource.TryGetScript(npcKey, out IReadOnlyList<DialogueLineNode> lines) || lines.Count == 0)
    {
      return false;
    }

    var session = new ActiveDialogueSession
    {
      SessionId = _nextSessionId++,
      NpcKey = npcKey,
      MapKey = mapKey,
      InitiatorPlayerId = localPlayerId,
      Lines = lines,
      DisplaySpeakerName = displaySpeakerName,
      LineIndex = 0
    };

    _sessionsByNpcKey[npcKey] = session;
    _sessionsById[session.SessionId] = session;
    _lockedPlayerIds.Add(localPlayerId);
    sessionId = session.SessionId;
    return true;
  }

  public void EndLocalSession(int sessionId)
  {
    if (!_sessionsById.TryGetValue(sessionId, out ActiveDialogueSession? session))
    {
      return;
    }

    _sessionsByNpcKey.Remove(session.NpcKey);
    _sessionsById.Remove(session.SessionId);
    _lockedPlayerIds.Remove(session.InitiatorPlayerId);
  }
  public bool TryEndLocalSession(int sessionId, out DialogueStateMessage? closedState)
  {
    closedState = null;
    if (!_sessionsById.TryGetValue(sessionId, out ActiveDialogueSession? session))
    {
      return false;
    }

    closedState = CloseSession(session, notice: null);
    return true;
  }
}

public sealed class DialogueProviderScriptSource : CoopDialogueManager.IDialogueScriptSource
{
  private readonly IDialogueProvider _provider;

  public DialogueProviderScriptSource(IDialogueProvider provider)
  {
    _provider = provider ?? throw new ArgumentNullException(nameof(provider));
  }

  public bool TryGetScript(string npcKey, out IReadOnlyList<CoopDialogueManager.DialogueLineNode> lines)
  {
    lines = Array.Empty<CoopDialogueManager.DialogueLineNode>();
    DialogueSet? set = _provider.GetDialogueForNpc(npcKey);
    if (set == null || set.LinesById.Count == 0)
    {
      return false;
    }

    var ordered = new List<CoopDialogueManager.DialogueLineNode>();
    var visited = new HashSet<string>(StringComparer.Ordinal);
    string? currentId = set.StartLineId;

    while (!string.IsNullOrWhiteSpace(currentId) &&
           visited.Add(currentId) &&
           set.LinesById.TryGetValue(currentId, out DialogueLine? line))
    {
      ordered.Add(new CoopDialogueManager.DialogueLineNode(
        SpeakerName: string.IsNullOrWhiteSpace(line.SpeakerName) ? npcKey : line.SpeakerName,
        Text: line.Text,
        Choices: Array.Empty<string>()));

      currentId = line.NextLineId;
    }

    if (ordered.Count == 0)
    {
      ordered.AddRange(set.LinesById.Values.Select(l =>
        new CoopDialogueManager.DialogueLineNode(
          SpeakerName: string.IsNullOrWhiteSpace(l.SpeakerName) ? npcKey : l.SpeakerName,
          Text: l.Text,
          Choices: Array.Empty<string>())));
    }

    lines = ordered;
    return lines.Count > 0;
  }
}