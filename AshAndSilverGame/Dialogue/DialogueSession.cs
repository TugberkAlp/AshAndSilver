namespace AshAndSilverGame.Dialogue;

public sealed class DialogueSession
{
  private const float DefaultCharsPerSecond = 38f;
  private const float MinCharsPerSecond = 1f;
  private const float ZeroProgress = 0f;

  private readonly IReadOnlyList<DialogueLine> _lines;
  private readonly float _charsPerSecond;

  private int _currentIndex;
  private float _visibleCharFloat;

  public bool IsActive { get; private set; }
  public string SpeakerName => IsActive ? _lines[_currentIndex].SpeakerName : string.Empty;
  public string FullText => IsActive ? _lines[_currentIndex].Text : string.Empty;

  public int VisibleCharCount
  {
    get
    {
      if (!IsActive)
      {
        return 0;
      }

      int count = (int)_visibleCharFloat;
      return Math.Clamp(count, 0, FullText.Length);
    }
  }

  public float CurrentLineProgress
  {
    get
    {
      if (!IsActive || FullText.Length == 0)
      {
        return 1f;
      }

      return Math.Clamp((float)VisibleCharCount / FullText.Length, 0f, 1f);
    }
  }

  public string VisibleText => IsActive ? FullText[..VisibleCharCount] : string.Empty;
  public bool IsCurrentLineComplete => IsActive && VisibleCharCount >= FullText.Length;

  public DialogueSession(float charsPerSecond = DefaultCharsPerSecond)
  {
    _charsPerSecond = charsPerSecond >= MinCharsPerSecond ? charsPerSecond : DefaultCharsPerSecond;
    _lines = Array.Empty<DialogueLine>();
  }

  private DialogueSession(IReadOnlyList<DialogueLine> lines, float charsPerSecond)
  {
    _lines = lines;
    _charsPerSecond = charsPerSecond;
    _currentIndex = 0;
    _visibleCharFloat = ZeroProgress;
    IsActive = _lines.Count > 0;
  }

  public static DialogueSession FromSet(
    DialogueSet? set,
    string fallbackSpeakerName,
    float charsPerSecond = DefaultCharsPerSecond)
  {
    if (set == null || set.LinesById.Count == 0)
    {
      return new DialogueSession(charsPerSecond);
    }

    var ordered = new List<DialogueLine>();
    var visited = new HashSet<string>();
    string? currentId = set.StartLineId;

    while (!string.IsNullOrWhiteSpace(currentId) &&
           visited.Add(currentId) &&
           set.LinesById.TryGetValue(currentId, out DialogueLine? line))
    {
      string speaker = string.IsNullOrWhiteSpace(line.SpeakerName) ? fallbackSpeakerName : line.SpeakerName;
      ordered.Add(line with { SpeakerName = speaker });
      currentId = line.NextLineId;
    }

    return new DialogueSession(ordered, charsPerSecond);
  }

  public void Update(float deltaTime)
  {
    if (!IsActive || IsCurrentLineComplete)
    {
      return;
    }

    _visibleCharFloat = MathF.Min(FullText.Length, _visibleCharFloat + (_charsPerSecond * deltaTime));
  }

  public void AdvanceOrComplete()
  {
    if (!IsActive)
    {
      return;
    }

    if (!IsCurrentLineComplete)
    {
      _visibleCharFloat = FullText.Length;
      return;
    }

    _currentIndex++;
    if (_currentIndex >= _lines.Count)
    {
      IsActive = false;
      _visibleCharFloat = ZeroProgress;
      return;
    }

    _visibleCharFloat = ZeroProgress;
  }
}