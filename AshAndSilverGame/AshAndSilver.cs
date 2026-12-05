using AshAndSilver.World;
using RelixEngine;
using RelixEngine.World;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private readonly IGameWindow _window;
  private readonly List<Player> _players = new();
  private const int LocalPlayerId = 1;
  private WorldMap? _currentMap;
  private WorldMapRenderer? _mapRenderer;
  private CollisionChecker? _collisionChecker;

  private TiledJsonMapLoader _mapLoader = new TiledJsonMapLoader();

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _players.Add(new Player(LocalPlayerId, 100, 100, EngineColor.Black));
    _players.Add(new Player(2, 200, 200, EngineColor.White));
  }

  protected override void Initialize()
  {
    _window.BackgroundColor = EngineColor.CornflowerBlue;
    _currentMap = _mapLoader.Load("map1", "maps/test_house.json");
  }

  protected override void Update(float deltaTime)
  {
    base.Update(deltaTime);
    foreach (var player in _players)
    {
      if (player.Id == LocalPlayerId)
      {
        player.Update(deltaTime, _window.Actions);
      }
    }
  }

  protected override void Render()
  {
    base.Render();
    foreach (var player in _players)
    {
      _window.QueueRectangle((int)player.X, (int)player.Y, 64, 64, player.Color);
    }
  }
}