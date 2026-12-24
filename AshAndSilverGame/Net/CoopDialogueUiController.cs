using AshAndSilverGame.Net;

public sealed class CoopDialogueUiController
{
  private const float InteractDebounceSeconds = 0.30f;

  private readonly CoopSessionCoordinator _coordinator;
  private float _interactCooldownRemaining;
  private DialogueStateMessage? _currentState;

  public bool IsDialogueOpen => _currentState is { IsActive: true };
  public bool IsReadOnly => _currentState?.IsReadOnly ?? false;
  public string? ActiveNotice => _currentState?.Notice;

  public CoopDialogueUiController(CoopSessionCoordinator coordinator)
  {
    _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
    _coordinator.DialogueStateReceived += OnDialogueStateReceived;
  }

  public void Update(float deltaTime)
  {
    if (_interactCooldownRemaining > 0f)
    {
      _interactCooldownRemaining = MathF.Max(0f, _interactCooldownRemaining - deltaTime);
    }
  }

  public void OnInteractKeyPressed(string currentMapKey, int? nearestNpcEntityId = null, int selectedChoiceIndex = -1)
  {
    if (_coordinator.Role != NetPeerRole.Client)
    {
      return;
    }

    // 1. Diyalog zaten açıksa: yeni InteractRequest yerine ilerlet/seçim gönder
    if (_currentState is { IsActive: true })
    {
      if (_currentState.IsReadOnly)
      {
        // Ortak izleme / meşgul modunda ilerletme hakkı yok; istersen yerel uyarıyı gizleyebilirsin
        return;
      }

      if (_interactCooldownRemaining > 0f)
      {
        return;
      }

      _interactCooldownRemaining = InteractDebounceSeconds;
      _coordinator.SendDialogueAdvance(_currentState.SessionId, selectedChoiceIndex);
      return;
    }

    // 2. Diyalog kapalıysa: çift basmayı önleyip Host'tan oturum iste
    if (_interactCooldownRemaining > 0f)
    {
      return;
    }

    _interactCooldownRemaining = InteractDebounceSeconds;
    _coordinator.SendInteractRequest(currentMapKey, nearestNpcEntityId);
  }

  private void OnDialogueStateReceived(DialogueStateMessage state)
  {
    // Host yanıtı geldiğinde bekleme kilidini gevşetebilirsin
    _interactCooldownRemaining = 0f;

    if (!state.IsActive)
    {
      _currentState = null;
      // Burada mevcut DialogueSession / kutu referansını kapat ve temizle
      return;
    }

    _currentState = state;
    // Burada UI'ı aç veya SpeakerName / Text / Choices / IsReadOnly / Notice ile güncelle
  }

  public void Dispose()
  {
    _coordinator.DialogueStateReceived -= OnDialogueStateReceived;
    _currentState = null;
  }
}