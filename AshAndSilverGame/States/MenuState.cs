using AshAndSilver.World;
using AshAndSilverGame.Rendering;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class MenuState : IGameState
{
  private readonly Action _onStartGame;
  private bool _wasConfirmDown;

  public MenuState(Action onStartGame)
  {
    _onStartGame = onStartGame ?? throw new ArgumentNullException(nameof(onStartGame));
  }

  public void Update(float deltaTime, IActionInput? actions)
  {
    if (actions == null)
    {
      _wasConfirmDown = false;
      return;
    }

    bool isConfirmDown = actions.IsActionDown(GameAction.Interact);
    bool confirmJustPressed = isConfirmDown && !_wasConfirmDown;
    _wasConfirmDown = isConfirmDown;

    if (confirmJustPressed)
    {
      _onStartGame.Invoke();
    }
  }

  public void Render(IGameWindow window, WorldMapRenderer? mapRenderer, PlayerRenderer playerRenderer, DialogueBoxRenderer dialogueBoxRenderer, Camera camera, float renderScale)
  {
    // Menü çizimi (menü ekranı adımında görsel/UI detaylarını ekleyeceğiz)
  }
}