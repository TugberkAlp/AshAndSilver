using AshAndSilver.World;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class GameState : IGameState
{
  private const float InteractDebounceSeconds = 0.30f;

  private bool _wasInteractDown;
  private bool _wasPauseDown;
  private int _lastWindowWidth = 1280;
  private int _lastWindowHeight = 720;
  private int? _localHostDialogueSessionId;
  private float _interactCooldown;
  private DialogueStateMessage? _remoteDialogueState;
  private const float NoticeDurationSeconds = 2.5f;
  private string? _statusNotice;
  private float _noticeTimer;

  public PlaySession PlaySession { get; }
  public DialogueSession DialogueSession { get; }
  public PauseMenuSession PauseMenuSession { get; }
  public CoopSessionCoordinator? Coordinator { get; set; }
  public bool SkipLocalWorldSimulation { get; set; }

  private bool IsClientAuthoritativeDialogue => Coordinator is { Role: NetPeerRole.Client };

  public bool IsAnyDialogueActive => IsClientAuthoritativeDialogue
    ? _remoteDialogueState is { IsActive: true }
    : DialogueSession.IsActive;

  public GameState(
    PlaySession playSession,
    DialogueSession dialogueSession,
    PauseMenuSession pauseMenuSession)
  {
    PlaySession = playSession ?? throw new ArgumentNullException(nameof(playSession));
    DialogueSession = dialogueSession ?? throw new ArgumentNullException(nameof(dialogueSession));
    PauseMenuSession = pauseMenuSession ?? throw new ArgumentNullException(nameof(pauseMenuSession));
  }

  public void ApplyRemoteDialogueState(DialogueStateMessage state)
  {
    _interactCooldown = 0f;

    if (!string.IsNullOrWhiteSpace(state.Notice))
    {
      if (!string.IsNullOrWhiteSpace(state.Notice))
      {
        ShowNotice(state.Notice);
      }
    }

    if (!state.IsActive)
    {
      // Meşgul/reddedilen NPC için gelen Closed mesajı, Client'ın kendi aktif diyaloğunu kapatmasın.
      if (_remoteDialogueState == null || _remoteDialogueState.SessionId == state.SessionId)
      {
        _remoteDialogueState = null;
        DialogueSession.Close();
      }
      return;
    }

    if (state.IsReadOnly)
    {
      _remoteDialogueState = null;
      DialogueSession.Close();
      return;
    }

    _remoteDialogueState = state;
    DialogueSession.ApplyNetworkState(state.SpeakerName, state.Text, state.IsActive);
  }

  public void ShowNotice(string message)
  {
    if (string.IsNullOrWhiteSpace(message))
    {
      return;
    }

    _statusNotice = message;
    _noticeTimer = NoticeDurationSeconds;
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    HandlePauseInput(actions);
    if (_interactCooldown > 0f)
    {
      _interactCooldown = MathF.Max(0f, _interactCooldown - deltaTime);
    }

    if (_noticeTimer > 0f)
    {
      _noticeTimer = MathF.Max(0f, _noticeTimer - deltaTime);
      if (_noticeTimer == 0f)
      {
        _statusNotice = null;
      }
    }

    if (PauseMenuSession.IsOpen)
    {
      PauseMenuSession.Update(deltaTime, input, _lastWindowWidth, _lastWindowHeight);
    }

    if (ShouldPauseWorldSimulation())
    {
      return;
    }

    DialogueSession.Update(deltaTime);
    ReleaseHostDialogueLockIfClosed();

    HandleInteractInput(actions);
    ReleaseHostDialogueLockIfClosed();

    if (SkipLocalWorldSimulation)
    {
      PlaySession.UpdateRemoteClient(deltaTime);
      return;
    }

    if (!DialogueSession.IsActive)
    {
      PlaySession.Update(deltaTime, actions);
    }
  }

  private bool ShouldPauseWorldSimulation()
  {
    bool hasBlockingLocalUi = PauseMenuSession.IsOpen;
    if (!hasBlockingLocalUi)
    {
      return false;
    }

    return PlaySession.ActivePlayerCount <= 1;
  }

  public void Render(
    IGameWindow window,
    WorldMapRenderer? mapRenderer,
    PlayerRenderer playerRenderer,
    DialogueBoxRenderer dialogueBoxRenderer,
    Camera camera,
    float renderScale)
  {
    _lastWindowWidth = window.Width;
    _lastWindowHeight = window.Height;

    PlaySession.Render(window, mapRenderer, playerRenderer, camera, renderScale);
    DialogueSession.Render(window, dialogueBoxRenderer);
    PauseMenuSession.Render(window);
    if (!string.IsNullOrWhiteSpace(_statusNotice))
    {
      int boxX = 14;
      int boxY = _lastWindowHeight - 44;
      window.QueueRectangle(boxX - 6, boxY - 4, _statusNotice.Length * 12 + 12, 28, new EngineColor(20, 16, 18, 220));
      window.QueueText(_statusNotice, boxX, boxY + 2, new EngineColor(255, 210, 120, 255), 2);
    }
  }

  private void HandlePauseInput(IActionInput? actions)
  {
    if (actions == null)
    {
      _wasPauseDown = false;
      return;
    }

    bool isPauseDown = actions.IsActionDown(GameAction.Pause);
    bool pauseJustPressed = isPauseDown && !_wasPauseDown;
    _wasPauseDown = isPauseDown;

    if (pauseJustPressed)
    {
      PauseMenuSession.Toggle();
    }
  }

  private void HandleInteractInput(IActionInput? actions)
  {
    if (actions == null)
    {
      _wasInteractDown = false;
      return;
    }

    bool isInteractDown = actions.IsActionDown(GameAction.Interact);
    bool interactJustPressed = isInteractDown && !_wasInteractDown;
    _wasInteractDown = isInteractDown;

    if (!interactJustPressed)
    {
      return;
    }

    if (IsClientAuthoritativeDialogue)
    {
      if (_interactCooldown > 0f)
      {
        return;
      }

      if (_remoteDialogueState is { IsActive: true })
      {
        if (_remoteDialogueState.IsReadOnly)
        {
          _remoteDialogueState = null;
          DialogueSession.Close();
          return;
        }

        if (!DialogueSession.IsCurrentLineComplete)
        {
          DialogueSession.CompleteCurrentLine();
          return;
        }

        _interactCooldown = InteractDebounceSeconds;
        Coordinator!.SendDialogueAdvance(_remoteDialogueState.SessionId, choiceIndex: -1);
        return;
      }

      _interactCooldown = InteractDebounceSeconds;
      int? targetId = PlaySession.TryFindInteractableNpc(out Npc? targetNpc, out _)
        ? targetNpc?.Id
        : null;

      Coordinator!.SendInteractRequest(
        mapKey: PlaySession.ActiveMapKey,
        targetEntityId: targetId);
      return;
    }

    if (DialogueSession.IsActive)
    {
      DialogueSession.AdvanceOrComplete();
      ReleaseHostDialogueLockIfClosed();
      return;
    }

    if (PlaySession.TryFindInteractableNpc(out Npc? targetNpcLocal, out Player? initiator) &&
        targetNpcLocal != null &&
        initiator != null)
    {
      if (Coordinator is { Role: NetPeerRole.Host })
      {
        string displayName = string.IsNullOrWhiteSpace(targetNpcLocal.Name)
          ? targetNpcLocal.NpcKey
          : targetNpcLocal.Name;

        if (!Coordinator.TryBeginHostLocalDialogue(
              targetNpcLocal.NpcKey,
              PlaySession.ActiveMapKey,
              displayName,
              out int sessionId))
        {
          ShowNotice("Bu NPC şu an başka bir oyuncuyla konuşuyor.");
          return;
        }

        _localHostDialogueSessionId = sessionId;
      }

      DialogueSession.StartWithNpc(targetNpcLocal, initiator);
    }
  }

  private void ReleaseHostDialogueLockIfClosed()
  {
    if (_localHostDialogueSessionId.HasValue && !DialogueSession.IsActive)
    {
      Coordinator?.EndHostLocalDialogue(_localHostDialogueSessionId.Value);
      _localHostDialogueSessionId = null;
    }
  }
}