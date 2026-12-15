using AshAndSilver.World;
using AshAndSilverGame.Dialogue;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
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

  public AshAndSilver() : this(new MonoGameWindow())
  {
  }

  private AshAndSilver(IGameWindow window) : base(window)
  {
    _window = window;
    _dialogueProvider = new JsonDialogueProvider(DialogueDataPath);
    _playSession = new PlaySession(_dialogueProvider, LocalPlayerId);
  }

  protected override void Initialize()
  {
    _window.BackgroundColor = EngineColor.Black;
    _playSession.Initialize(InitialMapPath);

    base.Initialize();
  }

  protected override void Update(float deltaTime)
  {
    base.Update(deltaTime);

    _playSession.Update(deltaTime, _window.Actions);
    UpdateCamera();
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

    _playSession.Render(
      _window,
      _mapRenderer,
      _playerRenderer,
      _dialogueBoxRenderer,
      _camera,
      RenderScale);
  }
}