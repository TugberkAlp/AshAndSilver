using AshAndSilver.World;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using AshAndSilverGame.Net;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class GameState : IGameState
{
  private bool _wasInteractDown;
  private const float InteractDebounceSeconds = 0.30f;
  private bool _wasPauseDown;
  private int _lastWindowWidth = 1280;
  private int _lastWindowHeight = 720;
  private float _interactCooldown;
  private DialogueStateMessage? _remoteDialogueState;

  public PlaySession PlaySession { get; }
  public DialogueSession DialogueSession { get; }
  public PauseMenuSession PauseMenuSession { get; }
  public CoopSessionCoordinator? Coordinator { get; set; }
  public bool SkipLocalWorldSimulation { get; set; }
  private bool IsClientAuthoritativeDialogue => Coordinator is { Role: NetPeerRole.Client };
  public bool IsAnyDialogueActive => IsClientAuthoritativeDialogue
              ? _remoteDialogueState is { IsActive: true } : DialogueSession.IsActive;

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
    _remoteDialogueState = state.IsActive ? state : null;
    DialogueSession.ApplyNetworkState(state.SpeakerName, state.Text, state.IsActive);
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    HandlePauseInput(actions);
    if (_interactCooldown > 0f)
    {
      _interactCooldown = MathF.Max(0f, _interactCooldown - deltaTime);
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

    HandleInteractInput(actions);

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
        ? targetNpc?.Id : null;

      Coordinator!.SendInteractRequest(
        mapKey: PlaySession.ActiveMapKey,
        targetEntityId: targetId);
      return;
    }

    if (DialogueSession.IsActive)
    {
      DialogueSession.AdvanceOrComplete();
      return;
    }

    if (PlaySession.TryFindInteractableNpc(out Npc? targetNpcLocal, out Player? initiator) &&
        targetNpcLocal != null &&
        initiator != null)
    {
      DialogueSession.StartWithNpc(targetNpcLocal, initiator);
    }
  }
}