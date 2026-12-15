using AshAndSilver.World;
using AshAndSilverGame.Rendering;
using RelixEngine;

namespace AshAndSilverGame.States;

public interface IGameState
{
  void Update(float deltaTime, IActionInput? actions);
  void Render(
    IGameWindow window,
    WorldMapRenderer? mapRenderer,
    PlayerRenderer playerRenderer,
    DialogueBoxRenderer dialogueBoxRenderer,
    Camera camera,
    float renderScale);
}
