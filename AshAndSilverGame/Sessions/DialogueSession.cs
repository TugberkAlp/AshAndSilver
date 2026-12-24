using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using RelixEngine;

namespace AshAndSilverGame.Sessions;

public sealed class DialogueSession
{
  private const float DefaultCharsPerSecond = 35f;
  private const float MinCharsPerSecond = 1f;
  private const int StartCharIndex = 0;

  private readonly IDialogueProvider _dialogueProvider;
  private readonly HashSet<string> _visitedLineIds = new(StringComparer.Ordinal);
  private readonly float _charsPerSecond;

  private IReadOnlyDictionary<string, DialogueLine>? _linesById;
  private DialogueLine? _currentLine;
  private string _fallbackSpeakerName = string.Empty;
  private float _revealProgress;
  private string _lastLoggedSnapshot = string.Empty;

  public bool IsActive => _currentLine != null;
  public bool IsCurrentLineComplete { get; private set; }
  public string SpeakerName => string.IsNullOrWhiteSpace(_currentLine?.SpeakerName)
    ? _fallbackSpeakerName
    : _currentLine.SpeakerName;

  public string VisibleText
  {
    get
    {
      if (_currentLine == null)
      {
        return string.Empty;
      }

      if (IsCurrentLineComplete)
      {
        return _currentLine.Text;
      }

      int visibleCount = Math.Clamp(
        (int)_revealProgress,
        StartCharIndex,
        _currentLine.Text.Length);

      return _currentLine.Text[..visibleCount];
    }
  }

  public DialogueSession(
    IDialogueProvider dialogueProvider,
    float charsPerSecond = DefaultCharsPerSecond)
  {
    _dialogueProvider = dialogueProvider ?? throw new ArgumentNullException(nameof(dialogueProvider));
    _charsPerSecond = charsPerSecond >= MinCharsPerSecond ? charsPerSecond : DefaultCharsPerSecond;
  }

  public void StartWithNpc(Npc targetNpc, Player initiator)
  {
    ArgumentNullException.ThrowIfNull(targetNpc);
    ArgumentNullException.ThrowIfNull(initiator);

    targetNpc.FaceTowards(initiator.X, initiator.Y);

    DialogueSet? set = _dialogueProvider.GetDialogueForNpc(targetNpc.NpcKey);
    if (set == null || set.LinesById.Count == 0)
    {
      EndSession();
      return;
    }

    _fallbackSpeakerName = string.IsNullOrWhiteSpace(targetNpc.Name)
      ? targetNpc.NpcKey
      : targetNpc.Name;
    _linesById = set.LinesById;
    _visitedLineIds.Clear();
    _lastLoggedSnapshot = string.Empty;

    string startId = !string.IsNullOrWhiteSpace(set.StartLineId)
      ? set.StartLineId
      : set.LinesById.Keys.First();

    MoveToLine(startId);
  }

  public void AdvanceOrComplete()
  {
    if (_currentLine == null)
    {
      return;
    }

    if (!IsCurrentLineComplete)
    {
      IsCurrentLineComplete = true;
      _revealProgress = _currentLine.Text.Length;
      LogProgressIfChanged();
      return;
    }

    if (!string.IsNullOrWhiteSpace(_currentLine.NextLineId))
    {
      MoveToLine(_currentLine.NextLineId);
    }
    else
    {
      EndSession();
    }
  }

  public void Update(float deltaTime)
  {
    if (_currentLine == null || IsCurrentLineComplete)
    {
      return;
    }

    _revealProgress += _charsPerSecond * deltaTime;
    if (_revealProgress >= _currentLine.Text.Length)
    {
      _revealProgress = _currentLine.Text.Length;
      IsCurrentLineComplete = true;
    }

    LogProgressIfChanged();
  }

  public void Render(IGameWindow window, DialogueBoxRenderer renderer)
  {
    if (!IsActive)
    {
      return;
    }

    renderer.Draw(window, this);
  }

  private void MoveToLine(string lineId)
  {
    if (_linesById == null ||
        string.IsNullOrWhiteSpace(lineId) ||
        !_visitedLineIds.Add(lineId) ||
        !_linesById.TryGetValue(lineId, out DialogueLine? nextLine))
    {
      EndSession();
      return;
    }

    _currentLine = nextLine;
    _revealProgress = StartCharIndex;
    IsCurrentLineComplete = string.IsNullOrEmpty(nextLine.Text);
    LogProgressIfChanged();
  }

  private void EndSession()
  {
    _currentLine = null;
    _linesById = null;
    _fallbackSpeakerName = string.Empty;
    _visitedLineIds.Clear();
    _revealProgress = StartCharIndex;
    IsCurrentLineComplete = false;
    _lastLoggedSnapshot = string.Empty;
  }

  public void Close()
  {
    EndSession();
  }

  public void ApplyNetworkState(string speakerName, string text, bool isActive)
  {
    if (!isActive)
    {
      EndSession();
      return;
    }

    bool isSameLine = _currentLine != null &&
                      string.Equals(_currentLine.Text, text, StringComparison.Ordinal) &&
                      string.Equals(_fallbackSpeakerName, speakerName, StringComparison.Ordinal);

    _linesById = null;
    _visitedLineIds.Clear();
    _fallbackSpeakerName = speakerName;
    _currentLine = new DialogueLine(Id: "net", SpeakerName: speakerName, Text: text, NextLineId: null);

    if (!isSameLine)
    {
      _revealProgress = StartCharIndex;
      IsCurrentLineComplete = string.IsNullOrEmpty(text);
    }

    LogProgressIfChanged();
  }

  private void LogProgressIfChanged()
  {
    if (!IsActive)
    {
      _lastLoggedSnapshot = string.Empty;
      return;
    }

    string snapshot = $"{SpeakerName}: {VisibleText}";
    if (snapshot != _lastLoggedSnapshot)
    {
      _lastLoggedSnapshot = snapshot;
      Console.WriteLine($"[{SpeakerName}] {VisibleText}");
    }
  }
  public void CompleteCurrentLine()
  {
    if (_currentLine == null || IsCurrentLineComplete)
    {
      return;
    }

    IsCurrentLineComplete = true;
    _revealProgress = _currentLine.Text.Length;
    LogProgressIfChanged();
  }
}