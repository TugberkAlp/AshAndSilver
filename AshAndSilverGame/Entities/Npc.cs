namespace AshAndSilverGame.Entities;

public class Npc : Entity
{
  private const float DefaultNpcSpeed = 0f;
  private const int FirstLineIndex = 0;

  private readonly IReadOnlyList<string> _dialogueLines;
  private int _currentLineIndex;

  public string NpcKey { get; }
  public string Name { get; }
  public string SpritePath { get; }
  public IReadOnlyList<string> DialogueLines => _dialogueLines;
  public Npc(int id, string npcKey, string name, float x, float y, string spritePath, IEnumerable<string>? dialogueLines = null,
  float baseSpeed = DefaultNpcSpeed, FacingDirection initialFacingDirection = FacingDirection.Down,
  ColliderProfile colliderProfile = ColliderProfile.Adult,
  float? customColliderWidth = null, float? customColliderHeight = null) 
  : base(id, x, y, baseSpeed, colliderProfile: colliderProfile, customColliderWidth: customColliderWidth, customColliderHeight: customColliderHeight)
  {
    NpcKey = npcKey;
    Name = name;
    SpritePath = spritePath;
    Direction = initialFacingDirection;
    _dialogueLines = dialogueLines?.ToList() ?? new List<string>();
    _currentLineIndex = FirstLineIndex;
  }
  public string? Interact(float interactorX, float interactorY)
  {
    FaceTowards(interactorX, interactorY);

    if (_dialogueLines.Count == 0)
    {
      return null;
    }

    string line = _dialogueLines[_currentLineIndex];
    _currentLineIndex = (_currentLineIndex + 1) % _dialogueLines.Count;
    return line;
  }

  public void FaceTowards(float targetX, float targetY)
  {
    float deltaX = targetX - X;
    float deltaY = targetY - Y;
    UpdateFacingDirection(deltaX, deltaY);
  }
}