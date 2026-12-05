using AshAndSilver.World;
using RelixEngine;
using RelixEngine.World;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private readonly IGameWindow _window;
  private readonly List<Player> _players = new();
  private readonly TiledJsonMapLoader _mapLoader = new();

  private const int LocalPlayerId = 1;
  private const float RenderScale = 3f;
  private const float PlayerSize = 12f;
  public const float DefaultTileSize = 16f;
  private const string MapPath = "maps/test_house.json";
  private const string TilesetPath = "Assets/Maps/village_tiles.png";
  private const int TilesetColumns = 8;

  private const string PlayerSpritePath = "Assets/Sprites/Player/player_walk.png";
  private const int SpriteFrameSize = 32;
  private const int InitialFrameIndex = 0;

  private WorldMap? _currentMap;
  private WorldMapRenderer? _mapRenderer;
  private CollisionChecker? _collisionChecker;

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _players.Add(new Player(LocalPlayerId, 32, 32, EngineColor.Black));
    _players.Add(new Player(2, 64, 32, EngineColor.White));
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

    foreach (var player in _players)
    {
      if (player.Id != LocalPlayerId)
      {
        continue;
      }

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

  protected override void Render()
  {
    base.Render();

    if (_currentMap != null && _mapRenderer != null)
    {
      _mapRenderer.Draw(_window, _currentMap, RenderScale);
    }

    foreach (var player in _players)
    {
      int srcX = InitialFrameIndex * SpriteFrameSize;
      int srcY = 0;

      int dstWidth = (int)(SpriteFrameSize * RenderScale);
      int dstHeight = (int)(SpriteFrameSize * RenderScale);

      // Çarpışma kutusu (PlayerSize x PlayerSize) merkezini sprite altına/ortasına hizala
      float collisionOffsetWorld = (SpriteFrameSize - PlayerSize) * 0.5f;
      int dstX = (int)((player.X - collisionOffsetWorld) * RenderScale);
      int dstY = (int)((player.Y - (SpriteFrameSize - PlayerSize)) * RenderScale);

      _window.QueueSprite(
        PlayerSpritePath,
        srcX,
        srcY,
        SpriteFrameSize,
        SpriteFrameSize,
        dstX,
        dstY,
        dstWidth,
        dstHeight);
    }
  }
}