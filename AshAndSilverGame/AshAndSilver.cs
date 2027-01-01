using AshAndSilver.World;
using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Models;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using AshAndSilverGame.States;
using AshAndSilverGame.Storage;
using Microsoft.Xna.Framework;
using RelixEngine;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private const int LocalPlayerId = 1;
  private const float RenderScale = 3f;
  public const float DefaultTileSize = 16f;

  private const string InitialMapPath = "maps/test_house.json";
  private const string DialogueDataPath = "Assets/Data/dialogues.json";
  private const string SettingsFileName = "settings.json";
  private bool _wasEscapeDown;

  private readonly IGameWindow _window;
  private readonly WorldMapRenderer _mapRenderer = new();
  private readonly PlayerRenderer _playerRenderer = new();
  private readonly DialogueBoxRenderer _dialogueBoxRenderer = new();
  private readonly Camera _camera = new();
  private readonly IDialogueProvider _dialogueProvider;
  private readonly PlaySession _playSession;
  private readonly DialogueSession _dialogueSession;
  private readonly PauseMenuSession _pauseMenuSession;
  private readonly GameState _gameState;
  private readonly MenuState _menuState;
  private readonly CharacterProfileStore _profileStore = new();
  private readonly CharacterAppearanceCatalog _appearanceCatalog = new();
  private readonly WorldCharacterStore _worldCharacterStore = new();
  private readonly CharacterSelectState _characterSelectState;
  private readonly CharacterCreationState _characterCreationState;
  private readonly string _settingsPath;
  private readonly GameSettings _settings;
  private CoopSessionCoordinator? _coopCoordinator;
  private Action<int>? _onAssignedLocalPlayerId;
  private GameStartMode _startMode = GameStartMode.SinglePlayer;
  private CharacterSaveData? _selectedCharacter;

  private IGameState _currentState;

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _settingsPath = Path.Combine(AppContext.BaseDirectory, SettingsFileName);
    _settings = GameSettings.Load(_settingsPath);

    _dialogueProvider = new JsonDialogueProvider(DialogueDataPath);
    _playSession = new PlaySession(_dialogueProvider, LocalPlayerId);
    _dialogueSession = new DialogueSession(_dialogueProvider);
    _pauseMenuSession = new PauseMenuSession(_settings, ApplyFullscreenSetting, SaveSettings);
    _gameState = new GameState(_playSession, _dialogueSession, _pauseMenuSession);

    var menuState = new MenuState(OpenCharacterCreation, _window.Input, OpenSettingsFromMenu);
    _menuState = menuState;

    _characterSelectState = new CharacterSelectState(
      _worldCharacterStore,
      _appearanceCatalog,
      onStartWithCharacter: (character, mode) =>
      {
        _selectedCharacter = character;
        StartGame(mode);
      },
      onOpenCreateCharacter: (worldId, worldName, steamId, mode, existing) =>
      {
        _characterCreationState!.Begin(mode, worldId, steamId, existing, isEditingExisting: false);
        _currentState = _characterCreationState!;
      },
      onBack: () => _currentState = _menuState);

    _characterCreationState = new CharacterCreationState(
      _profileStore,
      _appearanceCatalog,
      _worldCharacterStore,
      onConfirmSave: (savedCharacter, mode) =>
      {
        _selectedCharacter = savedCharacter;
        StartGame(mode);
      },
      onCancel: () => _currentState = _characterSelectState);

    _currentState = _menuState;
  }

  protected override void Initialize()
  {
    EnsureSteamInitialized();
    _window.BackgroundColor = EngineColor.Black;
    ApplyFullscreenSetting(_settings.Fullscreen);
    _playSession.Initialize(InitialMapPath);
    UpdateCamera();

    base.Initialize();
  }

  private void EnsureSteamInitialized()
  {
    if (Steamworks.SteamClient.IsValid)
    {
      return;
    }
    try
    {
      Steamworks.SteamClient.Init(480, asyncCallbacks: false);
    }
    catch (Exception ex)
    {
      Console.WriteLine($"Failed to initialize Steamworks: {ex.Message}");
    }
  }

  protected override void Update(float deltaTime)
  {
    if (Steamworks.SteamClient.IsValid)
    {
      Steamworks.SteamClient.RunCallbacks();
    }
    base.Update(deltaTime);

    bool isEscapeDown = _window.Input?.IsKeyDown(EngineKey.Escape) ?? false;
    bool escapeJustPressed = isEscapeDown && !_wasEscapeDown;
    _wasEscapeDown = isEscapeDown;

    if (_pauseMenuSession.IsOpen)
    {
      if (escapeJustPressed)
      {
        _pauseMenuSession.Close();
        return;
      }
      _pauseMenuSession.Update(deltaTime, _window.Input, _window.Width, _window.Height);
      _coopCoordinator?.Update(deltaTime);
      return;
    }

    _currentState.Update(deltaTime, _window.Actions, _window.Input);
    _coopCoordinator?.Update(deltaTime);
    if (ReferenceEquals(_currentState, _gameState) &&
        _startMode == GameStartMode.ClientCoop &&
        _coopCoordinator?.AssignedLocalPlayerId is int clientPlayerId)
    {
      _playSession.SetFocusPlayerId(clientPlayerId);

      (float moveX, float moveY) = ReadMovementVector(_window.Actions, _window.Input);
      _coopCoordinator.SendLocalInput(moveX, moveY, hostPeerId: 1);
    }

    if (ReferenceEquals(_currentState, _gameState))
    {
      if (_pauseMenuSession.ShouldExitToMenu)
      {
        SaveCurrentCharacterProgress();
        DisposeCoopSession();
        _startMode = GameStartMode.SinglePlayer;
        _pauseMenuSession.ResetExitRequest();
        _currentState = _menuState;
        return;
      }
      UpdateCamera();
    }
  }

  private void SaveCurrentCharacterProgress()
  {
    CharacterSaveData? updated = _playSession.BuildUpdatedCharacterSave();
    if (updated == null || updated.OwnerSteamId == 0)
    {
      return;
    }

    _selectedCharacter = updated;
    _worldCharacterStore.SaveCharacter(updated);
  }

  private void ApplyFullscreenSetting(bool enabled)
  {
    _window.SetFullscreen(enabled);
  }
  private void SaveSettings()
  {
    _settings.Save(_settingsPath);
  }

  private void StartGame()
  {
    StartGame(GameStartMode.SinglePlayer);
  }

  private void StartGame(GameStartMode mode)
  {
    DisposeCoopSession();

    _startMode = mode;
    _gameState.SkipLocalWorldSimulation = mode == GameStartMode.ClientCoop;
    _playSession.Initialize(InitialMapPath);
    _playSession.ApplyCharacterSave(_selectedCharacter);

    if (mode != GameStartMode.SinglePlayer)
    {
      NetPeerRole role = mode == GameStartMode.HostCoop ? NetPeerRole.Host : NetPeerRole.Client;

      var scriptSource = new DialogueProviderScriptSource(_dialogueProvider);
      var dialogueManager = new CoopDialogueManager(scriptSource);

      Steamworks.SteamId? targetHostSteamId = null;
      if (role == NetPeerRole.Client)
      {
        if (!TryResolveHostSteamId(out Steamworks.SteamId resolvedHostId))
        {
          _menuState.SetStatusMessage("HOST STEAM ID BULUNAMADI");
          _currentState = _menuState;
          return;
        }
        targetHostSteamId = resolvedHostId;
      }

      INetTransport transport = new SteamNetTransport(role, targetHostSteamId);
      _coopCoordinator = new CoopSessionCoordinator(transport, _playSession, dialogueManager);
      _coopCoordinator.DialogueStateReceived += _gameState.ApplyRemoteDialogueState;

      _onAssignedLocalPlayerId = _ => SendSelectedAppearanceToCoordinator();
      _coopCoordinator.LocalPlayerIdAssigned += _onAssignedLocalPlayerId;

      _gameState.Coordinator = _coopCoordinator;
      _coopCoordinator.Start(role == NetPeerRole.Host ? "Host" : "Client", hostPeerId: 1);

      if (role == NetPeerRole.Host)
      {
        SendSelectedAppearanceToCoordinator();
      }
    }

    UpdateCamera();
    _currentState = _gameState;
    _menuState.SetStatusMessage(null);
  }

  private void SendSelectedAppearanceToCoordinator()
  {
    if (_coopCoordinator == null)
    {
      return;
    }

    CharacterProfile profile = _selectedCharacter?.Appearance ?? _profileStore.LoadOrCreateDefault("default");
    profile.Normalize();

    _coopCoordinator.SendLocalProfile(
      profile.HairStyleId,
      profile.HairColorRgb.R,
      profile.HairColorRgb.G,
      profile.HairColorRgb.B);
  }

  private static bool TryResolveHostSteamId(out Steamworks.SteamId hostSteamId)
  {
    hostSteamId = default;

    string? envValue = Environment.GetEnvironmentVariable("ASH_HOST_STEAM_ID");
    if (TryParseSteamId(envValue, out hostSteamId))
    {
      return true;
    }

    string[] args = Environment.GetCommandLineArgs();
    for (int i = 0; i < args.Length - 1; i++)
    {
      if (string.Equals(args[i], "--host", StringComparison.OrdinalIgnoreCase) &&
          TryParseSteamId(args[i + 1], out hostSteamId))
      {
        return true;
      }
    }

    string filePath = Path.Combine(AppContext.BaseDirectory, "host_steam_id.txt");
    if (File.Exists(filePath))
    {
      string content = File.ReadAllText(filePath).Trim();
      if (TryParseSteamId(content, out hostSteamId))
      {
        return true;
      }
    }

    return false;
  }

  private static bool TryParseSteamId(string? raw, out Steamworks.SteamId steamId)
  {
    steamId = default;
    if (string.IsNullOrWhiteSpace(raw))
    {
      return false;
    }

    if (ulong.TryParse(raw.Trim(), out ulong value) && value != 0)
    {
      steamId = value;
      return true;
    }

    return false;
  }

  private void DisposeCoopSession()
  {
    if (_coopCoordinator != null)
    {
      _coopCoordinator.DialogueStateReceived -= _gameState.ApplyRemoteDialogueState;
      if (_onAssignedLocalPlayerId != null)
      {
        _coopCoordinator.LocalPlayerIdAssigned -= _onAssignedLocalPlayerId;
      }
    }

    _onAssignedLocalPlayerId = null;
    _gameState.Coordinator = null;
    _coopCoordinator?.Dispose();
    _coopCoordinator = null;
    _gameState.SkipLocalWorldSimulation = false;
    _playSession.SetFocusPlayerId(LocalPlayerId);
  }

  private void UpdateCamera()
  {
    if (!_playSession.TryGetLocalPlayerFocusPoint(out float targetX, out float targetY))
    {
      return;
    }

    if (_playSession.MapWorldWidth is not float mapWorldWidth ||
        _playSession.MapWorldHeight is not float mapWorldHeight)
    {
      return;
    }

    _camera.Follow(
      targetX,
      targetY,
      _window.Width,
      _window.Height,
      mapWorldWidth,
      mapWorldHeight,
      RenderScale);
  }

  private static (float MoveX, float MoveY) ReadMovementVector(IActionInput? actions, IGameInput? input)
  {
    float x = 0f;
    float y = 0f;

    if (actions != null)
    {
      if (actions.IsActionDown(GameAction.MoveLeft)) x -= 1f;
      if (actions.IsActionDown(GameAction.MoveRight)) x += 1f;
      if (actions.IsActionDown(GameAction.MoveUp)) y -= 1f;
      if (actions.IsActionDown(GameAction.MoveDown)) y += 1f;
    }

    return (Math.Clamp(x, -1f, 1f), Math.Clamp(y, -1f, 1f));
  }

  protected override void Render()
  {
    base.Render();

    if (ReferenceEquals(_currentState, _menuState) && _pauseMenuSession.IsOpen)
    {
      _window.QueueRectangle(0, 0, _window.Width, _window.Height, new EngineColor(16, 20, 28, 255));
      _pauseMenuSession.Render(_window);
    }
    else
    {
      _currentState.Render(
        _window,
        _mapRenderer,
        _playerRenderer,
        _dialogueBoxRenderer,
        _camera,
        RenderScale);

      if (_pauseMenuSession.IsOpen)
      {
        _pauseMenuSession.Render(_window);
      }
    }

    if (!ReferenceEquals(_currentState, _menuState) &&
        !ReferenceEquals(_currentState, _characterSelectState) &&
        !ReferenceEquals(_currentState, _characterCreationState) &&
        _settings.ShowNetHud)
    {
      string hudText = BuildNetHudText();
      _window.QueueRectangle(8, 8, hudText.Length * 6 * 2 + 12, 24, new EngineColor(12, 16, 24, 210));
      _window.QueueText(hudText, 14, 13, new EngineColor(235, 242, 255, 255), 2);
    }
  }

  private string BuildNetHudText()
  {
    string modeLabel = _startMode switch
    {
      GameStartMode.HostCoop => "HOST",
      GameStartMode.ClientCoop => "CLIENT",
      _ => "SOLO"
    };

    CoopSessionCoordinator? coordinator = _coopCoordinator;
    if (coordinator == null)
    {
      return $"MODE {modeLabel} - NET OFF";
    }

    string peerInfo = coordinator.AssignedLocalPlayerId is int id
      ? $"PID {id}"
      : "PID -";

    string extra = string.Empty;
    if (_startMode == GameStartMode.HostCoop && Steamworks.SteamClient.IsValid)
    {
      extra = $" - SID {Steamworks.SteamClient.SteamId.Value}";
    }

    string status = coordinator.IsConnected ? "CONNECTED" : "DISCONNECTED";
    return $"MODE {modeLabel} - {status} - {peerInfo}{extra}";
  }

  private void OpenSettingsFromMenu()
  {
    _pauseMenuSession.OpenSettingsDirect(closeMenuOnBack: true);
  }

  private void OpenCharacterCreation(GameStartMode mode)
  {
    ulong steamId = ResolveActiveSteamId();
    string worldId = mode == GameStartMode.HostCoop ? "coop_world" : "solo_world";
    string worldName = mode == GameStartMode.HostCoop ? "Co-op Dunyasi" : "Tekli Dunya";

    _characterSelectState.Begin(worldId, worldName, steamId, mode);
    _currentState = _characterSelectState;
  }

  private static ulong ResolveActiveSteamId()
  {
    if (Steamworks.SteamClient.IsValid && Steamworks.SteamClient.SteamId.Value != 0)
    {
      return Steamworks.SteamClient.SteamId.Value;
    }

    return 0;
  }
}