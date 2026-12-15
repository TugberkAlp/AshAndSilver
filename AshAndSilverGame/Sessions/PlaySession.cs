using System.IO;
using System.Linq;
using AshAndSilver.World;
using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Entities;
using AshAndSilverGame.Rendering;
using RelixEngine;
using RelixEngine.World;

namespace AshAndSilverGame.Sessions;

public sealed class PlaySession
{
  private const int DefaultLocalPlayerId = 1;
  private const float DefaultPlayerStartX = 32f;
  private const float DefaultPlayerStartY = 32f;
  private const float DefaultNpcId = 2;
  private const float DefaultNpcStartX = 80f;
  private const float DefaultNpcStartY = 48f;
  private const float CenterFactor = 0.5f;
  private const float MaxInteractDistance = 24f;
  private const float PortalCooldownSeconds = 0.35f;
  private const float MinCooldownValue = 0f;
  private const string DefaultNpcKey = "mom";
  private const string DefaultNpcName = "Anne";
  private const string DefaultNpcSpritePath = "Assets/Sprites/Npc/mom.png";

  private readonly IDialogueProvider _dialogueProvider;
  private readonly TiledJsonMapLoader _mapLoader = new();
  private readonly List<Entity> _entities = new();
  private readonly int _localPlayerId;

  private WorldMap? _currentMap;
  private CollisionChecker? _collisionChecker;
  private DialogueSession _dialogueSession = new();

  private bool _wasInteractDown;
  private string _lastLoggedPreview = string.Empty;
  private float _portalCooldown;
  private WorldRect? _suppressedPortalRect;

  public float? MapWorldWidth => _currentMap != null
    ? _currentMap.WidthInTiles * _currentMap.TileSize
    : null;

  public float? MapWorldHeight => _currentMap != null
    ? _currentMap.HeightInTiles * _currentMap.TileSize
    : null;

  public PlaySession(IDialogueProvider dialogueProvider, int localPlayerId = DefaultLocalPlayerId)
  {
    _dialogueProvider = dialogueProvider;
    _localPlayerId = localPlayerId;
  }

  public void Initialize(string initialMapPath)
  {
    _entities.Clear();

    Player localPlayer = new Player(_localPlayerId, DefaultPlayerStartX, DefaultPlayerStartY);
    _entities.Add(localPlayer);

    _entities.Add(new Npc(
      id: (int)DefaultNpcId,
      npcKey: DefaultNpcKey,
      name: DefaultNpcName,
      x: DefaultNpcStartX,
      y: DefaultNpcStartY,
      spritePath: DefaultNpcSpritePath,
      dialogueProvider: _dialogueProvider));

    LoadMap(initialMapPath, spawnX: null, spawnY: null);
  }

  public void Update(float deltaTime, IActionInput? actions)
  {
    if (_portalCooldown > MinCooldownValue)
    {
      _portalCooldown = MathF.Max(MinCooldownValue, _portalCooldown - deltaTime);
    }

    _dialogueSession.Update(deltaTime);
    LogDialogueProgressIfChanged();

    HandlePlayerInteraction(actions);

    if (!_dialogueSession.IsActive)
    {
      UpdateEntities(deltaTime, actions);
      CheckPortalTransitions();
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
    int cameraScreenX = (int)(camera.X * renderScale);
    int cameraScreenY = (int)(camera.Y * renderScale);

    if (_currentMap != null && mapRenderer != null)
    {
      mapRenderer.Draw(window, _currentMap, renderScale, cameraScreenX, cameraScreenY);
    }

    foreach (Entity entity in _entities.OrderBy(e => e.Y))
    {
      playerRenderer.Draw(
        window,
        entity,
        renderScale,
        entity.ColliderWidth,
        collisionHeight: entity.ColliderHeight,
        cameraX: camera.X,
        cameraY: camera.Y);
    }

    dialogueBoxRenderer.Draw(window, _dialogueSession);
  }

  public bool TryGetLocalPlayerFocusPoint(out float focusX, out float focusY)
  {
    Player? localPlayer = FindLocalPlayer();
    if (localPlayer == null)
    {
      focusX = 0f;
      focusY = 0f;
      return false;
    }

    focusX = localPlayer.X + (localPlayer.ColliderWidth * CenterFactor);
    focusY = localPlayer.Y + (localPlayer.ColliderHeight * CenterFactor);
    return true;
  }

  private void UpdateEntities(float deltaTime, IActionInput? actions)
  {
    foreach (Entity entity in _entities)
    {
      if (entity is Player player && player.Id == _localPlayerId)
      {
        UpdateLocalPlayer(player, deltaTime, actions);
      }
      else if (entity is Npc npc)
      {
        npc.Update(deltaTime);
      }
    }
  }

  private void UpdateLocalPlayer(Player player, float deltaTime, IActionInput? actions)
  {
    if (actions == null)
    {
      return;
    }

    float prevX = player.X;
    float prevY = player.Y;

    player.Update(deltaTime, actions);

    if (_collisionChecker == null)
    {
      return;
    }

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

  private void CheckPortalTransitions()
  {
    Player? localPlayer = FindLocalPlayer();
    if (_currentMap == null || localPlayer == null)
    {
      return;
    }

    WorldRect playerRect = localPlayer.GetCollisionBox();

    if (_suppressedPortalRect.HasValue && !_suppressedPortalRect.Value.Intersects(playerRect))
    {
      _suppressedPortalRect = null;
    }

    if (_portalCooldown > MinCooldownValue)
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

      WorldRect arrivedRect = localPlayer.GetCollisionBox();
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

    Player? localPlayer = FindLocalPlayer();
    if (localPlayer != null)
    {
      if (spawnX.HasValue)
      {
        localPlayer.X = spawnX.Value;
      }

      if (spawnY.HasValue)
      {
        localPlayer.Y = spawnY.Value;
      }
    }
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

    Player? localPlayer = FindLocalPlayer();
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

    foreach (Entity entity in _entities)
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

  private Player? FindLocalPlayer()
  {
    return _entities.OfType<Player>().FirstOrDefault(p => p.Id == _localPlayerId);
  }

  private IEnumerable<WorldRect> GetObstacleColliders(Entity movingEntity)
  {
    foreach (Entity entity in _entities)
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
}