using AshAndSilver.World;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using RelixEngine;
using RelixEngine.World;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private readonly IGameWindow _window;
  private readonly List<Entity> _entities = new();
  private readonly TiledJsonMapLoader _mapLoader = new();

  private const int LocalPlayerId = 1;
  private const float RenderScale = 3f;
  private const float PlayerSize = 12f;
  public const float DefaultTileSize = 16f;
  private const string MapPath = "maps/test_house.json";
  private const string TilesetPath = "Assets/Maps/village_tiles.png";
  private const int TilesetColumns = 8;
  private readonly PlayerRenderer _playerRenderer = new();

  private WorldMap? _currentMap;
  private WorldMapRenderer? _mapRenderer;
  private CollisionChecker? _collisionChecker;

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _entities.Add(new Player(LocalPlayerId, 32, 32));
    _entities.Add(new Player(2, 64, 32));
  }

  protected override void Initialize()
  {
    _window.BackgroundColor = EngineColor.Black;

    _currentMap = _mapLoader.Load("map1", MapPath);
    _collisionChecker = new CollisionChecker(_currentMap.Colliders);
    _mapRenderer = new WorldMapRenderer(TilesetPath, TilesetColumns);

    base.Initialize();
  }

  protected override void Update(float deltaTime)
  {
    base.Update(deltaTime);

    foreach (var entity in _entities)
    {
      if (entity is Player player && player.Id == LocalPlayerId)
      {
        float prevX = player.X;
        float prevY = player.Y;

        player.Update(deltaTime, _window.Actions);

        if (_collisionChecker != null)
        {
          float resolvedX = prevX;
          float resolvedY = prevY;
          float deltaX = player.X - prevX;
          float deltaY = player.Y - prevY;

          _collisionChecker.MoveWithSlide(
            ref resolvedX,
            ref resolvedY,
            PlayerSize,
            PlayerSize,
            deltaX,
            deltaY);

          player.X = resolvedX;
          player.Y = resolvedY;
        }
      }

      
    }
  }

  protected override void Render()
  {
    base.Render();

    if (_currentMap != null && _mapRenderer != null)
    {
      _mapRenderer.Draw(_window, _currentMap, RenderScale);
    }

    foreach (var entity in _entities)
    {
      _playerRenderer.Draw(_window, entity, RenderScale, PlayerSize);
    }
  }
}