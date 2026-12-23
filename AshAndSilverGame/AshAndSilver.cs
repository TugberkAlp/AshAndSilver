using AshAndSilver.World;
using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using AshAndSilverGame.States;
using RelixEngine;

namespace AshAndSilverGame;

public class AshAndSilver : GameEngine
{
  private const int LocalPlayerId = 1;
  private const float RenderScale = 3f;
  public const float DefaultTileSize = 16f;

  private const string InitialMapPath = "maps/test_house.json";
  private const string DialogueDataPath = "Assets/Data/dialogues.json";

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

  private IGameState _currentState;

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _dialogueProvider = new JsonDialogueProvider(DialogueDataPath);
    _playSession = new PlaySession(_dialogueProvider, LocalPlayerId);
    _dialogueSession = new DialogueSession(_dialogueProvider);
    _pauseMenuSession = new PauseMenuSession();
    _gameState = new GameState
    (_playSession,
     _dialogueSession,
     _pauseMenuSession
     );
    _menuState = new MenuState(StartGame, _window.Input);
    _currentState = _menuState;
  }

  protected override void Initialize()
  {
    _window.BackgroundColor = EngineColor.Black;
    _playSession.Initialize(InitialMapPath);
    UpdateCamera();

    base.Initialize();
  }

  protected override void Update(float deltaTime)
  {
    base.Update(deltaTime);
    
    _currentState.Update(deltaTime, _window.Actions, _window.Input);
    
    if(ReferenceEquals(_currentState, _gameState))
    {
      if(_pauseMenuSession.ShouldExitToMenu)
      {
        _pauseMenuSession.ResetExitRequest();
        _currentState = _menuState;
        return;
      }
      UpdateCamera();
    }
  }

  private void StartGame()
  {
    _playSession.Initialize(InitialMapPath);
    UpdateCamera();
    _currentState = _gameState;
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

  protected override void Render()
  {
    base.Render();

    _currentState.Render(
      _window,
      _mapRenderer,
      _playerRenderer,
      _dialogueBoxRenderer,
      _camera,
      RenderScale);
  }
}