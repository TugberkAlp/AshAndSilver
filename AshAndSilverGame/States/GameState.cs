using AshAndSilver.World;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class GameState : IGameState
{
  private bool _wasInteractDown;

  public PlaySession PlaySession { get; }
  public DialogueSession DialogueSession { get; }

  public GameState(PlaySession playSession, DialogueSession dialogueSession)
  {
    PlaySession = playSession ?? throw new ArgumentNullException(nameof(playSession));
    DialogueSession = dialogueSession ?? throw new ArgumentNullException(nameof(dialogueSession));
  }

  public void Update(float deltaTime, IActionInput? actions)
  {
    DialogueSession.Update(deltaTime);
    HandleInteractInput(actions);

    if (!DialogueSession.IsActive)
    {
      PlaySession.Update(deltaTime, actions);
    }
  }

  public void Render(
    IGameWindow window,
    WorldMapRenderer? mapRenderer,
    PlayerRenderer playerRenderer,
    DialogueBoxRenderer dialogueBoxRenderer,
    Camera camera,
    float renderScale)
  {
    PlaySession.Render(window, mapRenderer, playerRenderer, camera, renderScale);
    DialogueSession.Render(window, dialogueBoxRenderer);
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