using AshAndSilver.World;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class GameState : IGameState
{
  private bool _wasInteractDown;
  private bool _wasPauseDown;
  private int _lastWindowWidth = 1280;
  private int _lastWindowHeight = 720;

  public PlaySession PlaySession { get; }
  public DialogueSession DialogueSession { get; }
  public PauseMenuSession PauseMenuSession { get; }
  public bool SkipLocalWorldSimulation{ get; set; }

  public GameState(
    PlaySession playSession,
    DialogueSession dialogueSession,
    PauseMenuSession pauseMenuSession)
  {
    PlaySession = playSession ?? throw new ArgumentNullException(nameof(playSession));
    DialogueSession = dialogueSession ?? throw new ArgumentNullException(nameof(dialogueSession));
    PauseMenuSession = pauseMenuSession ?? throw new ArgumentNullException(nameof(pauseMenuSession));
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    HandlePauseInput(actions);

    if (PauseMenuSession.IsOpen)
    {
      PauseMenuSession.Update(deltaTime, input, _lastWindowWidth, _lastWindowHeight);
    }
    if(ShouldPauseWorldSimulation())
    {
      return;
    }

    DialogueSession.Update(deltaTime);
    HandleInteractInput(actions);

    if (!DialogueSession.IsActive)
    {
      if (SkipLocalWorldSimulation)
      {
        PlaySession.UpdateRemoteClient(deltaTime);
      }
      else
      {
        PlaySession.Update(deltaTime, actions);
      }
    }
  }

  private bool ShouldPauseWorldSimulation()
  {
    bool hasBlockingLocalUi = PauseMenuSession.IsOpen;
    if(!hasBlockingLocalUi)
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

    if (DialogueSession.IsActive)
    {
      DialogueSession.AdvanceOrComplete();
      return;
    }

    if (PlaySession.TryFindInteractableNpc(out Npc? targetNpc, out Player? initiator) &&
        targetNpc != null &&
        initiator != null)
    {
      DialogueSession.StartWithNpc(targetNpc, initiator);
    }
  }
}