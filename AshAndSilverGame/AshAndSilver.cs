using System.IO;
using System.Linq;
using AshAndSilver.World;
using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using RelixEngine;
using RelixEngine.World;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private const int LocalPlayerId = 1;
  private const float RenderScale = 3f;
  private const float CenterFactor = 0.5f;
  private const float MaxInteractDistance = 24f;
  private const float PortalCooldownSeconds = 0.35f;
  public const float DefaultTileSize = 16f;

  private const string InitialMapPath = "maps/test_house.json";
  private const string DialogueDataPath = "Assets/Data/dialogues.json";

  private readonly IGameWindow _window;
  private readonly List<Entity> _entities = new();
  private readonly TiledJsonMapLoader _mapLoader = new();
  private readonly PlayerRenderer _playerRenderer = new();
  private readonly DialogueBoxRenderer _dialogueBoxRenderer = new();
  private readonly Camera _camera = new();
  private readonly IDialogueProvider _dialogueProvider;

  private WorldMap? _currentMap;
  private WorldMapRenderer? _mapRenderer;
  private CollisionChecker? _collisionChecker;
  private DialogueSession _dialogueSession = new();
  private Player? _localPlayer;

  private bool _wasInteractDown;
  private string _lastLoggedPreview = string.Empty;
  private float _portalCooldown;
  private WorldRect? _suppressedPortalRect;

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _dialogueProvider = new JsonDialogueProvider(DialogueDataPath);

    _localPlayer = new Player(LocalPlayerId, 32, 32);
    _entities.Add(_localPlayer);
    _entities.Add(new Npc(
      id: 2,
      npcKey: "mom",
      name: "Anne",
      x: 80,
      y: 48,
      spritePath: "Assets/Sprites/Npc/mom.png",
      dialogueProvider: _dialogueProvider));
  }

  protected override void Initialize()
  {
    _window.BackgroundColor = EngineColor.Black;
    _mapRenderer = new WorldMapRenderer();

    LoadMap(InitialMapPath, spawnX: null, spawnY: null);

    base.Initialize();
  }

  protected override void Update(float deltaTime)
  {
    base.Update(deltaTime);

    if (_portalCooldown > 0f)
    {
      _portalCooldown = MathF.Max(0f, _portalCooldown - deltaTime);
    }

    _dialogueSession.Update(deltaTime);
    LogDialogueProgressIfChanged();

    HandlePlayerInteraction(_window.Actions);

    if (!_dialogueSession.IsActive)
    {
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

            IEnumerable<WorldRect> obstacles = GetObstacleColliders(player);

            _collisionChecker.MoveWithSlide(
              ref resolvedX,
              ref resolvedY,
              player.ColliderWidth,
              player.ColliderHeight,
              deltaX,
              deltaY,
              obstacles);

            player.X = resolvedX;
            player.Y = resolvedY;
          }
        }
        if (entity is Npc npc)
        {
          npc.Update(deltaTime);
        }
      }

      CheckPortalTransitions();
    }

    UpdateCameraToLocalPlayer();
  }

  private void CheckPortalTransitions()
  {
    if (_currentMap == null || _localPlayer == null)
    {
      return;
    }

    WorldRect playerRect = _localPlayer.GetCollisionBox();

    if (_suppressedPortalRect.HasValue && !_suppressedPortalRect.Value.Intersects(playerRect))
    {
      _suppressedPortalRect = null;
    }

    if (_portalCooldown > 0f)
    {
      return;
    }

    foreach (MapPortal portal in _currentMap.Portals)
    {
      if (!portal.Bounds.Intersects(playerRect))
      {
        continue;
      }

      if (string.IsNullOrWhiteSpace(portal.TargetMap))
      {
        continue;
      }

      _portalCooldown = PortalCooldownSeconds;
      LoadMap(portal.TargetMap, portal.SpawnX, portal.SpawnY);

      WorldRect arrivedRect = _localPlayer.GetCollisionBox();
      MapPortal? landedPortal = _currentMap.Portals.FirstOrDefault(p => p.Bounds.Intersects(arrivedRect));
      _suppressedPortalRect = landedPortal?.Bounds;
      break;
    }
  }

  private void LoadMap(string mapPath, float? spawnX, float? spawnY)
  {
    string mapId = Path.GetFileNameWithoutExtension(mapPath);
    _currentMap = _mapLoader.Load(mapId, mapPath);
    _collisionChecker = new CollisionChecker(_currentMap.Colliders);

    if (_localPlayer != null)
    {
      if (spawnX.HasValue)
      {
        _localPlayer.X = spawnX.Value;
      }

      if (spawnY.HasValue)
      {
        _localPlayer.Y = spawnY.Value;
      }
    }

    UpdateCameraToLocalPlayer();
  }

  private void HandlePlayerInteraction(IActionInput? actions)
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

    if (_dialogueSession.IsActive)
    {
      _dialogueSession.AdvanceOrComplete();
      LogDialogueProgressIfChanged();
      return;
    }

    Player? localPlayer = _entities.OfType<Player>().FirstOrDefault(p => p.Id == LocalPlayerId);
    if (localPlayer == null)
    {
      return;
    }

    Npc? targetNpc = FindNearestInteractableNpc(localPlayer);
    if (targetNpc == null)
    {
      return;
    }

    targetNpc.FaceTowards(localPlayer.X, localPlayer.Y);
    DialogueSet? set = _dialogueProvider.GetDialogueForNpc(targetNpc.NpcKey);
    _dialogueSession = DialogueSession.FromSet(set, targetNpc.Name);
    _lastLoggedPreview = string.Empty;
    LogDialogueProgressIfChanged();
  }

  private void LogDialogueProgressIfChanged()
  {
    if (!_dialogueSession.IsActive)
    {
      _lastLoggedPreview = string.Empty;
      return;
    }

    string snapshot = $"{_dialogueSession.SpeakerName}: {_dialogueSession.VisibleText}";
    if (snapshot != _lastLoggedPreview)
    {
      _lastLoggedPreview = snapshot;
      Console.WriteLine($"[{_dialogueSession.SpeakerName}] {_dialogueSession.VisibleText}");
    }
  }

  private Npc? FindNearestInteractableNpc(Player player)
  {
    float playerCenterX = player.X + (player.ColliderWidth * CenterFactor);
    float playerCenterY = player.Y + (player.ColliderHeight * CenterFactor);

    Npc? nearestNpc = null;
    float bestDistanceSquared = MaxInteractDistance * MaxInteractDistance;

    foreach (var entity in _entities)
    {
      if (entity is not Npc npc)
      {
        continue;
      }

      float npcCenterX = npc.X + (npc.ColliderWidth * CenterFactor);
      float npcCenterY = npc.Y + (npc.ColliderHeight * CenterFactor);

      float dx = npcCenterX - playerCenterX;
      float dy = npcCenterY - playerCenterY;
      float distSquared = (dx * dx) + (dy * dy);

      if (distSquared <= bestDistanceSquared)
      {
        bestDistanceSquared = distSquared;
        nearestNpc = npc;
      }
    }

    return nearestNpc;
  }

  private void UpdateCameraToLocalPlayer()
  {
    if (_currentMap == null)
    {
      return;
    }

    foreach (var entity in _entities)
    {
      if (entity is Player player && player.Id == LocalPlayerId)
      {
        float targetX = player.X + (player.ColliderWidth * CenterFactor);
        float targetY = player.Y + (player.ColliderHeight * CenterFactor);
        float mapWorldWidth = _currentMap.WidthInTiles * _currentMap.TileSize;
        float mapWorldHeight = _currentMap.HeightInTiles * _currentMap.TileSize;

        _camera.Follow(
          targetX,
          targetY,
          _window.Width,
          _window.Height,
          mapWorldWidth,
          mapWorldHeight,
          RenderScale);
        break;
      }
    }
  }

  private IEnumerable<WorldRect> GetObstacleColliders(Entity movingEntity)
  {
    foreach (var entity in _entities)
    {
      if (ReferenceEquals(entity, movingEntity))
      {
        continue;
      }

      if (entity.BlocksMovement)
      {
        yield return entity.GetCollisionBox();
      }
    }
  }

  protected override void Render()
  {
    base.Render();

    int cameraScreenX = (int)(_camera.X * RenderScale);
    int cameraScreenY = (int)(_camera.Y * RenderScale);

    if (_currentMap != null && _mapRenderer != null)
    {
      _mapRenderer.Draw(_window, _currentMap, RenderScale,
       cameraScreenX, cameraScreenY);
    }

    foreach (var entity in _entities.OrderBy(e => e.Y))
    {
      _playerRenderer.Draw(
        _window,
        entity,
        RenderScale,
        entity.ColliderWidth,
        collisionHeight: entity.ColliderHeight,
        cameraX: _camera.X,
        cameraY: _camera.Y);
    }

    _dialogueBoxRenderer.Draw(_window, _dialogueSession);
  }
}