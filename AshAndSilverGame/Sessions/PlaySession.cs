using System.Collections.Generic;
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
  public const float DefaultPlayerStartX = 32f;
  public const float DefaultPlayerStartY = 32f;
  private const float CenterFactor = 0.5f;
  public const float DefaultMaxInteractDistance = 24f;
  private const float MaxInteractDistance = DefaultMaxInteractDistance;
  private const float PortalCooldownSeconds = 0.35f;
  private const float MinCooldownValue = 0f;
  private int _nextNpcEntityId = 100;
  private int _focusPlayerId;

  public sealed record PlayerSnapshot(
    int PlayerId,
    string MapKey,
    float X,
    float Y,
    FacingDirection Facing,
    bool isMoving);
  public sealed record PlayerInputFrame(
    int PlayerId,
    float MoveX,
    float MoveY,
    uint Sequence);

  private readonly record struct DepthRenderItem(float SortY, int TieBreaker, Action Draw);

  private sealed class WorldInstance
  {
    public required string MapKey { get; init; }
    public required string MapPath { get; init; }
    public required WorldMap Map { get; init; }
    public required CollisionChecker CollisionChecker { get; init; }
    public List<Entity> Entities { get; } = new();
  }

  private sealed class PortalState
  {
    public float Cooldown { get; set; }
    public WorldRect? SuppressedPortalRect { get; set; }
  }

  private readonly IDialogueProvider _dialogueProvider;
  private readonly TiledJsonMapLoader _mapLoader = new();
  private readonly Dictionary<string, WorldInstance> _worlds = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<int, PortalState> _portalStates = new();
  private readonly int _localPlayerId;
  private readonly Storage.CharacterProfileStore _profileStore = new();
  private readonly CharacterAppearanceCatalog _appearanceCatalog = new();
  private readonly Dictionary<int, Models.CharacterProfile> _playerProfiles = new();
  private Models.CharacterProfile _activeProfile;
  private string _activePlayerName = "Gezgin";
  private Models.CharacterSaveData? _activeCharacterSave;

  private string? _activeWorldKey;

  public float? MapWorldWidth => GetActiveWorld() is { } world
    ? world.Map.WidthInTiles * world.Map.TileSize
    : null;

  public float? MapWorldHeight => GetActiveWorld() is { } world
    ? world.Map.HeightInTiles * world.Map.TileSize
    : null;

  public int ActivePlayerCount => _worlds.Values
    .SelectMany(w => w.Entities)
    .OfType<Player>()
    .Count();

  public string ActiveMapKey => GetActiveWorld()?.MapKey ?? string.Empty;

  public PlaySession(IDialogueProvider dialogueProvider, int localPlayerId = DefaultLocalPlayerId)
  {
    _dialogueProvider = dialogueProvider;
    _localPlayerId = localPlayerId;
    _activeProfile = _profileStore.LoadOrCreateDefault("default");
  }

  public void Initialize(string initialMapPath)
  {
    _worlds.Clear();
    _portalStates.Clear();
    _nextNpcEntityId = 100;

    WorldInstance startWorld = GetOrCreateWorld(initialMapPath);
    _activeWorldKey = startWorld.MapKey;

    Player localPlayer = new Player(_localPlayerId, DefaultPlayerStartX, DefaultPlayerStartY);
    startWorld.Entities.Add(localPlayer);
  }

  public void ApplyCharacterSave(Models.CharacterSaveData? save)
  {
    _activeCharacterSave = save;
    if (save == null)
    {
      _activePlayerName = "Gezgin";
      _activeProfile = _profileStore.LoadOrCreateDefault("default");
      _activeProfile.Normalize();
    }
    else
    {
      _activePlayerName = string.IsNullOrWhiteSpace(save.Name) ? "Gezgin" : save.Name.Trim();

      if (save.Appearance != null)
      {
        _activeProfile = new Models.CharacterProfile
        {
          Id = save.Appearance.Id,
          HairStyleId = save.Appearance.HairStyleId,
          HairColorRgb = new Models.RgbColor(
            save.Appearance.HairColorRgb.R,
            save.Appearance.HairColorRgb.G,
            save.Appearance.HairColorRgb.B)
        };
        _activeProfile.Normalize();
      }
      if (save.Position != null)
      {
        FacingDirection savedFacing =
          Enum.TryParse<FacingDirection>(save.Position.Facing, ignoreCase: true, out FacingDirection parsedFacing)
            ? parsedFacing
            : FacingDirection.Down;

        string targetMapKey = !string.IsNullOrWhiteSpace(save.Position.MapKey)
          ? save.Position.MapKey!
          : save.Position.MapId;

        WorldInstance? targetWorld = ResolveOrLoadWorldByKey(targetMapKey) ?? GetActiveWorld();
        Player? localPlayer = FindLocalPlayer();

        if (targetWorld != null && localPlayer != null)
        {
          WorldInstance? currentWorld = FindWorldOfEntity(localPlayer);
          if (currentWorld != null && !ReferenceEquals(currentWorld, targetWorld))
          {
            currentWorld.Entities.Remove(localPlayer);
            targetWorld.Entities.Add(localPlayer);
          }

          bool hasSavedCoordinates = !(save.Position.X == 0f && save.Position.Y == 0f);
          localPlayer.X = hasSavedCoordinates ? save.Position.X : DefaultPlayerStartX;
          localPlayer.Y = hasSavedCoordinates ? save.Position.Y : DefaultPlayerStartY;
          localPlayer.Direction = savedFacing;
          if (string.IsNullOrWhiteSpace(save.Position.Facing))
          {
            localPlayer.Direction = FacingDirection.Down;
          }
          _activeWorldKey = targetWorld.MapKey;
        }
      }
    }
    int activeId = _focusPlayerId > 0 ? _focusPlayerId : _localPlayerId;
    _playerProfiles[_localPlayerId] = _activeProfile;
    _playerProfiles[activeId] = _activeProfile;
  }

  public void Update(float deltaTime, IActionInput? actions)
  {
    UpdateRemoteClient(deltaTime);

    List<(WorldInstance World, Entity Entity)> snapshot = _worlds.Values
      .SelectMany(world => world.Entities.Select(entity => (world, entity)))
      .ToList();

    foreach ((WorldInstance world, Entity entity) in snapshot)
    {
      if (!world.Entities.Contains(entity))
      {
        continue;
      }

      UpdateEntity(world, entity, deltaTime, actions);
      TryPortalEntity(world, entity);
    }

    SyncActiveWorldToLocalPlayer();
  }

  public void Render(
    IGameWindow window,
    WorldMapRenderer? mapRenderer,
    PlayerRenderer playerRenderer,
    Camera camera,
    float renderScale)
  {
    WorldInstance? world = GetActiveWorld();
    if (world == null)
    {
      return;
    }

    int cameraScreenX = (int)(camera.X * renderScale);
    int cameraScreenY = (int)(camera.Y * renderScale);

    if (mapRenderer != null)
    {
      mapRenderer.DrawGroundLayers(window, world.Map, renderScale, cameraScreenX, cameraScreenY);
    }

    var drawItems = new List<DepthRenderItem>();
    int tileSize = world.Map.TileSize;

    foreach (TileLayerData layer in world.Map.Layers)
    {
      if (!layer.DepthSort)
      {
        continue;
      }

      for (int row = 0; row < layer.Height; row++)
      {
        for (int col = 0; col < layer.Width; col++)
        {
          int gid = layer.GetTileId(col, row);
          if (gid <= 0 || !world.Map.ResolvedTiles.TryGetValue(gid, out ResolvedTileDef? tileDef))
          {
            continue;
          }

          float baseY = (row + 1) * tileSize;
          int scaledW = (int)(tileDef.Width * renderScale);
          int scaledH = (int)(tileDef.Height * renderScale);
          int dstX = (int)(col * tileSize * renderScale) - cameraScreenX;
          int dstY = (int)(baseY * renderScale) - scaledH - cameraScreenY;

          drawItems.Add(new DepthRenderItem(
            SortY: baseY,
            TieBreaker: 0,
            Draw: () => window.QueueSprite(
              tileDef.TexturePath,
              tileDef.SrcX,
              tileDef.SrcY,
              tileDef.Width,
              tileDef.Height,
              dstX,
              dstY,
              scaledW,
              scaledH,
              EngineColor.White)));
        }
      }
    }

    foreach (Entity entity in world.Entities)
    {
      if (entity is Player p && p.Id != _localPlayerId && p.Id != _focusPlayerId && FindWorldOfEntity(p) != world)
      {
        continue;
      }

      Models.CharacterProfile? entityProfile = null;
      CharacterAppearanceCatalog? entityCatalog = null;

      if (entity is Player playerEntity)
      {
        if (playerEntity.Id == _localPlayerId || playerEntity.Id == _focusPlayerId)
        {
          entityProfile = _activeProfile;
          entityCatalog = _appearanceCatalog;
        }
        else if (_playerProfiles.TryGetValue(playerEntity.Id, out Models.CharacterProfile? remoteProfile))
        {
          entityProfile = remoteProfile;
          entityCatalog = _appearanceCatalog;
        }
      }

      float sortY = entity.GetCollisionBox().Bottom;
      drawItems.Add(new DepthRenderItem(
        SortY: sortY,
        TieBreaker: 1,
        Draw: () => playerRenderer.Draw(
          window,
          entity,
          renderScale,
          entity.ColliderWidth,
          collisionHeight: entity.ColliderHeight,
          cameraX: camera.X,
          cameraY: camera.Y,
          profile: entityProfile,
          appearanceCatalog: entityCatalog)));
    }

    foreach (DepthRenderItem item in drawItems
      .OrderBy(d => d.SortY)
      .ThenBy(d => d.TieBreaker))
    {
      item.Draw();
    }
  }
  public void SetPlayerProfile(int playerId, Models.CharacterProfile profile)
  {
    profile.Normalize();
    _playerProfiles[playerId] = new Models.CharacterProfile
    {
      Id = profile.Id,
      HairStyleId = profile.HairStyleId,
      HairColorRgb = new Models.RgbColor(
        profile.HairColorRgb.R,
        profile.HairColorRgb.G,
        profile.HairColorRgb.B)
    };
  }

  public bool RemovePlayerProfile(int playerId)
  {
    return _playerProfiles.Remove(playerId);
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

  public bool TryFindInteractableNpc(out Npc? targetNpc, out Player? initiator)
  {
    initiator = FindLocalPlayer();
    WorldInstance? world = initiator != null ? FindWorldOfEntity(initiator) : GetActiveWorld();
    if (initiator == null || world == null)
    {
      targetNpc = null;
      return false;
    }

    targetNpc = FindNearestInteractableNpc(world, initiator);
    return targetNpc != null;
  }

  private void UpdatePortalCooldowns(float deltaTime)
  {
    foreach (PortalState state in _portalStates.Values)
    {
      if (state.Cooldown > MinCooldownValue)
      {
        state.Cooldown = MathF.Max(MinCooldownValue, state.Cooldown - deltaTime);
      }
    }
  }

  public void UpdateRemoteClient(float deltaTime)
  {
    UpdatePortalCooldowns(deltaTime);

    foreach (WorldInstance world in _worlds.Values)
    {
      foreach (Entity entity in world.Entities)
      {
        if (entity is Npc npc)
        {
          npc.Update(deltaTime);
        }
      }
    }
  }

  private void UpdateEntity(WorldInstance world, Entity entity, float deltaTime, IActionInput? actions)
  {
    if (entity is Player player && player.Id == _localPlayerId)
    {
      UpdateLocalPlayer(world, player, deltaTime, actions);
    }
    else if (entity is Npc npc)
    {
      npc.Update(deltaTime);
    }
  }

  private void UpdateLocalPlayer(WorldInstance world, Player player, float deltaTime, IActionInput? actions)
  {
    if (actions == null)
    {
      return;
    }

    float prevX = player.X;
    float prevY = player.Y;

    player.Update(deltaTime, actions);

    float resolvedX = prevX;
    float resolvedY = prevY;
    float deltaX = player.X - prevX;
    float deltaY = player.Y - prevY;

    IEnumerable<WorldRect> obstacles = GetObstacleColliders(world, player);

    world.CollisionChecker.MoveWithSlide(
      ref resolvedX,
      ref resolvedY,
      player.ColliderWidth,
      player.ColliderHeight,
      deltaX,
      deltaY,
      obstacles);

    float maxX = MathF.Max(0f, (world.Map.WidthInTiles * world.Map.TileSize) - player.ColliderWidth);
    float maxY = MathF.Max(0f, (world.Map.HeightInTiles * world.Map.TileSize) - player.ColliderHeight);
    resolvedX = Math.Clamp(resolvedX, 0f, maxX);
    resolvedY = Math.Clamp(resolvedY, 0f, maxY);

    player.X = resolvedX;
    player.Y = resolvedY;
  }

  private bool TryPortalEntity(WorldInstance currentWorld, Entity entity)
  {
    PortalState state = GetOrCreatePortalState(entity.Id);
    WorldRect entityRect = entity.GetCollisionBox();

    if (state.SuppressedPortalRect.HasValue &&
        !state.SuppressedPortalRect.Value.Intersects(entityRect))
    {
      state.SuppressedPortalRect = null;
    }

    if (state.Cooldown > MinCooldownValue)
    {
      return false;
    }

    foreach (MapPortal portal in currentWorld.Map.Portals)
    {
      if (!portal.Bounds.Intersects(entityRect) || string.IsNullOrWhiteSpace(portal.TargetMap))
      {
        continue;
      }

      if (state.SuppressedPortalRect.HasValue &&
          portal.Bounds.Equals(state.SuppressedPortalRect.Value))
      {
        continue;
      }

      WorldInstance? targetWorld = ResolveOrLoadWorldByKey(portal.TargetMap);
      if (targetWorld == null)
      {
        continue;
      }

      state.Cooldown = PortalCooldownSeconds;

      currentWorld.Entities.Remove(entity);
      if (!targetWorld.Entities.Contains(entity))
      {
        targetWorld.Entities.Add(entity);
      }

      entity.X = portal.SpawnX;
      entity.Y = portal.SpawnY;

      WorldRect arrivedRect = entity.GetCollisionBox();
      MapPortal? landedPortal = targetWorld.Map.Portals.FirstOrDefault(p => p.Bounds.Intersects(arrivedRect));
      state.SuppressedPortalRect = landedPortal?.Bounds;

      int activeFocusId = _focusPlayerId > 0 ? _focusPlayerId : _localPlayerId;
      if (entity is Player player && (player.Id == _localPlayerId || player.Id == activeFocusId))
      {
        _activeWorldKey = targetWorld.MapKey;
      }

      return true;
    }

    return false;
  }

  private void SyncActiveWorldToLocalPlayer()
  {
    Player? localPlayer = FindLocalPlayer();
    if (localPlayer == null)
    {
      return;
    }

    if (FindWorldOfEntity(localPlayer) is { } playerWorld)
    {
      _activeWorldKey = playerWorld.MapKey;
    }
  }

  private WorldInstance GetOrCreateWorld(string mapPath)
  {
    string mapKey = NormalizeMapKey(mapPath);
    if (_worlds.TryGetValue(mapKey, out WorldInstance? existing))
    {
      return existing;
    }

    string mapId = Path.GetFileNameWithoutExtension(mapPath);
    WorldMap map = _mapLoader.Load(mapId, mapPath);
    var created = new WorldInstance
    {
      MapKey = mapKey,
      MapPath = mapPath,
      Map = map,
      CollisionChecker = new CollisionChecker(map.Colliders)
    };

    _worlds[mapKey] = created;
    SpawnNpcsForWorld(created);
    return created;
  }

  private void SpawnNpcsForWorld(WorldInstance world)
  {
    foreach (MapNpcSpawn spawn in world.Map.NpcSpawns)
    {
      FacingDirection facing = Enum.TryParse<FacingDirection>(spawn.Facing, ignoreCase: true, out FacingDirection parsedFacing)
        ? parsedFacing
        : FacingDirection.Down;
      ColliderProfile profile = Enum.TryParse<ColliderProfile>(spawn.ColliderProfile, ignoreCase: true, out ColliderProfile parsedProfile)
        ? parsedProfile
        : ColliderProfile.Adult;
      world.Entities.Add(new Npc(
        id: _nextNpcEntityId++,
        npcKey: spawn.NpcKey,
        name: spawn.DisplayName,
        x: spawn.X,
        y: spawn.Y,
        spritePath: spawn.SpritePath,
        dialogueProvider: _dialogueProvider,
        baseSpeed: spawn.Speed,
        initialFacingDirection: facing,
        colliderProfile: profile));
    }
  }

  private PortalState GetOrCreatePortalState(int entityId)
  {
    if (!_portalStates.TryGetValue(entityId, out PortalState? state))
    {
      state = new PortalState();
      _portalStates[entityId] = state;
    }

    return state;
  }

  private WorldInstance? GetActiveWorld()
  {
    if (_activeWorldKey != null && _worlds.TryGetValue(_activeWorldKey, out WorldInstance? world))
    {
      return world;
    }

    return _worlds.Values.FirstOrDefault();
  }

  private WorldInstance? FindWorldOfEntity(Entity entity)
  {
    return _worlds.Values.FirstOrDefault(w => w.Entities.Contains(entity));
  }

  private Player? FindLocalPlayer()
  {
    int targetId = _focusPlayerId > 0 ? _focusPlayerId : _localPlayerId;
    return FindPlayerById(targetId) ?? FindPlayerById(_localPlayerId);
  }

  private static Npc? FindNearestInteractableNpc(WorldInstance world, Player player)
  {
    float playerCenterX = player.X + (player.ColliderWidth * CenterFactor);
    float playerCenterY = player.Y + (player.ColliderHeight * CenterFactor);

    Npc? nearestNpc = null;
    float bestDistanceSquared = MaxInteractDistance * MaxInteractDistance;

    foreach (Entity entity in world.Entities)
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

  public bool TryValidateNpcInteraction(
    int playerId,
    string requestedMapKey,
    int? targetEntityId,
    float maxInteractDistance,
    out string normalizedMapKey,
    out Npc? targetNpc)
  {
    normalizedMapKey = NormalizeMapKey(requestedMapKey);
    targetNpc = null;

    Player? player = FindPlayerById(playerId);
    WorldInstance? playerWorld = player != null ? FindWorldOfEntity(player) : null;
    if (player == null || playerWorld == null)
    {
      return false;
    }

    if (!string.IsNullOrWhiteSpace(normalizedMapKey) &&
        !string.Equals(playerWorld.MapKey, normalizedMapKey, StringComparison.OrdinalIgnoreCase))
    {
      return false;
    }

    normalizedMapKey = playerWorld.MapKey;

    float playerCenterX = player.X + (player.ColliderWidth * CenterFactor);
    float playerCenterY = player.Y + (player.ColliderHeight * CenterFactor);
    float maxDistSq = maxInteractDistance * maxInteractDistance;

    if (targetEntityId.HasValue)
    {
      Npc? explicitNpc = playerWorld.Entities
        .OfType<Npc>()
        .FirstOrDefault(n => n.Id == targetEntityId.Value);

      if (explicitNpc == null)
      {
        return false;
      }

      float dx = (explicitNpc.X + (explicitNpc.ColliderWidth * CenterFactor)) - playerCenterX;
      float dy = (explicitNpc.Y + (explicitNpc.ColliderHeight * CenterFactor)) - playerCenterY;
      if ((dx * dx) + (dy * dy) > maxDistSq)
      {
        return false;
      }

      targetNpc = explicitNpc;
      return true;
    }

    targetNpc = FindNearestInteractableNpc(playerWorld, player);
    return targetNpc != null;
  }

  private static IEnumerable<WorldRect> GetObstacleColliders(WorldInstance world, Entity movingEntity)
  {
    foreach (Entity entity in world.Entities)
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

  private static string NormalizeMapKey(string mapPath)
  {
    string normalized = mapPath.Replace('\\', '/').Trim();
    return Path.ChangeExtension(normalized, null)?.ToLowerInvariant() ?? normalized.ToLowerInvariant();
  }

  public IReadOnlyList<PlayerSnapshot> ExportPlayerSnapshots()
  {
    var snapshots = new List<PlayerSnapshot>();
    foreach (WorldInstance world in _worlds.Values)
    {
      foreach (Player player in world.Entities.OfType<Player>())
      {
        snapshots.Add(new PlayerSnapshot(
          PlayerId: player.Id,
          MapKey: world.MapKey,
          X: player.X,
          Y: player.Y,
          Facing: player.Direction,
          isMoving: player.IsMoving));
      }
    }

    return snapshots;
  }

  public void ApplyRemotePlayerSnapshots(IEnumerable<PlayerSnapshot> snapshots, bool syncActiveWorldToLocal = true, float deltaTime = 0f)
  {
    ArgumentNullException.ThrowIfNull(snapshots);

    var seenPlayerIds = new HashSet<int>();
    string? focusMapKey = null;
    int activeFocusId = _focusPlayerId > 0 ? _focusPlayerId : _localPlayerId;

    foreach (PlayerSnapshot snapshot in snapshots)
    {
      seenPlayerIds.Add(snapshot.PlayerId);
      WorldInstance? targetWorld = ResolveOrLoadWorldByKey(snapshot.MapKey) ?? GetActiveWorld();
      if (targetWorld == null)
      {
        continue;
      }

      if (snapshot.PlayerId == activeFocusId)
      {
        focusMapKey = targetWorld.MapKey;
      }

      Player? existing = FindPlayerById(snapshot.PlayerId);
      WorldInstance? previousWorld = existing != null ? FindWorldOfEntity(existing) : null;
      bool mapChanged = previousWorld != null && !ReferenceEquals(previousWorld, targetWorld);

      Player player = EnsurePlayerInWorld(snapshot.PlayerId, targetWorld, snapshot.X, snapshot.Y);
      player.SetNetworkPose(snapshot.X, snapshot.Y, snapshot.Facing, snapshot.isMoving, deltaTime, snapPosition: mapChanged);
    }

    foreach (WorldInstance world in _worlds.Values)
    {
      world.Entities.RemoveAll(entity =>
        entity is Player player &&
        player.Id != _localPlayerId &&
        player.Id != _focusPlayerId &&
        !seenPlayerIds.Contains(player.Id));
    }

    if (syncActiveWorldToLocal)
    {
      if (focusMapKey != null && _worlds.ContainsKey(focusMapKey))
      {
        _activeWorldKey = focusMapKey;
      }
      else
      {
        SyncActiveWorldToLocalPlayer();
      }
    }
  }

  public void ApplyPlayerInputFrame(PlayerInputFrame frame, float deltaTime)
  {
    Player? player = FindPlayerById(frame.PlayerId);
    WorldInstance? world = player != null ? FindWorldOfEntity(player) : null;
    if (player == null || world == null)
    {
      return;
    }

    float prevX = player.X;
    float prevY = player.Y;

    float length = MathF.Sqrt((frame.MoveX * frame.MoveX) + (frame.MoveY * frame.MoveY));
    float normX = length > 1f ? frame.MoveX / length : frame.MoveX;
    float normY = length > 1f ? frame.MoveY / length : frame.MoveY;

    player.ApplyNetworkMovement(normX, normY, deltaTime);

    float resolvedX = prevX;
    float resolvedY = prevY;
    float deltaX = player.X - prevX;
    float deltaY = player.Y - prevY;

    IEnumerable<WorldRect> obstacles = GetObstacleColliders(world, player);
    world.CollisionChecker.MoveWithSlide(
      ref resolvedX,
      ref resolvedY,
      player.ColliderWidth,
      player.ColliderHeight,
      deltaX,
      deltaY,
      obstacles);

    float maxX = MathF.Max(0f, (world.Map.WidthInTiles * world.Map.TileSize) - player.ColliderWidth);
    float maxY = MathF.Max(0f, (world.Map.HeightInTiles * world.Map.TileSize) - player.ColliderHeight);
    resolvedX = Math.Clamp(resolvedX, 0f, maxX);
    resolvedY = Math.Clamp(resolvedY, 0f, maxY);

    player.X = resolvedX;
    player.Y = resolvedY;
    TryPortalEntity(world, player);
  }

  public bool RemovePlayer(int playerId)
  {
    bool removed = false;
    foreach (WorldInstance world in _worlds.Values)
    {
      removed |= world.Entities.RemoveAll(e => e is Player p && p.Id == playerId) > 0;
    }

    _portalStates.Remove(playerId);
    return removed;
  }

  private Player EnsurePlayerInWorld(int playerId, WorldInstance targetWorld, float x, float y)
  {
    Player? existing = FindPlayerById(playerId);
    if (existing != null)
    {
      WorldInstance? currentWorld = FindWorldOfEntity(existing);
      if (currentWorld != null && !ReferenceEquals(currentWorld, targetWorld))
      {
        currentWorld.Entities.Remove(existing);
        targetWorld.Entities.Add(existing);
      }

      return existing;
    }

    var created = new Player(playerId, x, y);
    targetWorld.Entities.Add(created);
    return created;
  }

  private Player? FindPlayerById(int playerId)
  {
    return _worlds.Values
      .SelectMany(w => w.Entities)
      .OfType<Player>()
      .FirstOrDefault(p => p.Id == playerId);
  }

  private WorldInstance? ResolveOrLoadWorldByKey(string mapKey)
  {
    if (string.IsNullOrWhiteSpace(mapKey))
    {
      return null;
    }

    string normalized = NormalizeMapKey(mapKey);
    if (_worlds.TryGetValue(normalized, out WorldInstance? existing))
    {
      return existing;
    }

    string relativeJson = $"{normalized}.json";
    string[] roots =
    [
      Directory.GetCurrentDirectory(),
      AppContext.BaseDirectory,
      Path.Combine(AppContext.BaseDirectory, "..", "..", ".."),
      Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..")
    ];

    string[] subFolders = ["", "Assets", "Content"];

    foreach (string root in roots)
    {
      foreach (string sub in subFolders)
      {
        string candidate = string.IsNullOrEmpty(sub)
          ? Path.Combine(root, relativeJson)
          : Path.Combine(root, sub, relativeJson);

        string fullPath = Path.GetFullPath(candidate);
        if (!File.Exists(fullPath))
        {
          continue;
        }

        string mapId = Path.GetFileNameWithoutExtension(relativeJson);
        WorldMap map = _mapLoader.Load(mapId, fullPath);
        var created = new WorldInstance
        {
          MapKey = normalized,
          MapPath = fullPath,
          Map = map,
          CollisionChecker = new CollisionChecker(map.Colliders)
        };

        _worlds[normalized] = created;
        SpawnNpcsForWorld(created);
        return created;
      }
    }

    return null;
  }

  public void SpawnOrUpdatePlayer(int playerId, string mapKey, float x, float y)
  {
    WorldInstance? targetWorld = ResolveOrLoadWorldByKey(mapKey) ?? GetActiveWorld();
    if (targetWorld == null)
    {
      return;
    }

    EnsurePlayerInWorld(playerId, targetWorld, x, y);
  }

  public void SetFocusPlayerId(int playerId)
  {
    _focusPlayerId = playerId;
  }

  public bool TryGetLocalPlayerSaveSnapshot(out string mapKey, out float x, out float y, out FacingDirection facing)
  {
    Player? localPlayer = FindLocalPlayer();
    WorldInstance? world = localPlayer != null ? FindWorldOfEntity(localPlayer) : GetActiveWorld();
    if (localPlayer == null || world == null)
    {
      mapKey = string.Empty;
      x = 0f;
      y = 0f;
      facing = FacingDirection.Down;
      return false;
    }

    mapKey = world.MapKey;
    x = localPlayer.X;
    y = localPlayer.Y;
    facing = localPlayer.Direction;
    return true;
  }

  public Models.CharacterSaveData? BuildUpdatedCharacterSave()
  {
    if (_activeCharacterSave == null)
    {
      return null;
    }

    Models.WorldPositionSave position = TryGetLocalPlayerSaveSnapshot(
      out string mapKey,
      out float x,
      out float y,
      out FacingDirection facing)
      ? new Models.WorldPositionSave
      {
        MapId = string.IsNullOrWhiteSpace(mapKey) ? "default" : mapKey,
        MapKey = string.IsNullOrWhiteSpace(mapKey) ? null : mapKey,
        X = x,
        Y = y,
        Facing = facing.ToString()
      }
      : _activeCharacterSave.Position;

    return new Models.CharacterSaveData
    {
      SchemaVersion = _activeCharacterSave.SchemaVersion,
      WorldId = _activeCharacterSave.WorldId,
      OwnerSteamId = _activeCharacterSave.OwnerSteamId,
      Name = _activeCharacterSave.Name,
      Appearance = new Models.CharacterProfile
      {
        Id = _activeCharacterSave.Appearance.Id,
        HairStyleId = _activeCharacterSave.Appearance.HairStyleId,
        HairColorRgb = new Models.RgbColor(
          _activeCharacterSave.Appearance.HairColorRgb.R,
          _activeCharacterSave.Appearance.HairColorRgb.G,
          _activeCharacterSave.Appearance.HairColorRgb.B)
      },
      Position = position,
      InventorySlots = _activeCharacterSave.InventorySlots,
      Skills = _activeCharacterSave.Skills,
      Relationships = _activeCharacterSave.Relationships
    };
  }
}