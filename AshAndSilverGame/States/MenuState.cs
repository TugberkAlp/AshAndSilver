using AshAndSilver.World;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class MenuState : IGameState
{
  private const string TitleText = "ASH AND SILVER";
  private const string StartButtonLabel = "OYUNA BAŞLA";

  private const int TitleScale = 4;
  private const int ButtonScale = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;

  private const int ButtonWidth = 240;
  private const int ButtonHeight = 48;
  private const int ButtonOffsetY = 24;
  private const int TitleOffsetY = -72;
  private const int BorderThickness = 2;

  private static readonly EngineColor BackgroundTint = new(16, 20, 28, 255);
  private static readonly EngineColor TitleColor = new(235, 240, 250, 255);
  private static readonly EngineColor ButtonNormalFill = new(28, 34, 46, 255);
  private static readonly EngineColor ButtonHoverFill = new(44, 54, 74, 255);
  private static readonly EngineColor ButtonNormalBorder = new(130, 142, 164, 255);
  private static readonly EngineColor ButtonHoverBorder = new(220, 230, 248, 255);
  private static readonly EngineColor ButtonTextColor = new(240, 245, 255, 255);

  private readonly Action _onStartGame;
  private readonly IGameInput? _input;
  private readonly MenuButton _startButton;
  private bool _wasConfirmDown;

  public MenuState(Action onStartGame, IGameInput? input = null)
  {
    _onStartGame = onStartGame ?? throw new ArgumentNullException(nameof(onStartGame));
    _input = input;
    _startButton = new MenuButton(StartButtonLabel, 0, 0, ButtonWidth, ButtonHeight, _onStartGame);
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    IGameInput? activeInput = input ?? _input;
    _startButton.Update(activeInput);

    if (actions == null)
    {
      _wasConfirmDown = false;
      return;
    }

    bool isConfirmDown = actions.IsActionDown(GameAction.Interact);
    bool confirmJustPressed = isConfirmDown && !_wasConfirmDown;
    _wasConfirmDown = isConfirmDown;

    if (confirmJustPressed)
    {
      _onStartGame.Invoke();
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
    int centerX = window.Width / 2;
    int centerY = window.Height / 2;

    window.QueueRectangle(0, 0, window.Width, window.Height, BackgroundTint);

    int titleWidth = TitleText.Length * GlyphBaseWidth * TitleScale;
    int titleX = centerX - (titleWidth / 2);
    int titleY = centerY + TitleOffsetY;
    window.QueueText(TitleText, titleX, titleY, TitleColor, TitleScale);

    _startButton.X = centerX - (ButtonWidth / 2);
    _startButton.Y = centerY + ButtonOffsetY;

    EngineColor fillColor = _startButton.IsHovered ? ButtonHoverFill : ButtonNormalFill;
    EngineColor borderColor = _startButton.IsHovered ? ButtonHoverBorder : ButtonNormalBorder;

    window.QueueRectangle(
      _startButton.X,
      _startButton.Y,
      _startButton.Width,
      _startButton.Height,
      borderColor);

    window.QueueRectangle(
      _startButton.X + BorderThickness,
      _startButton.Y + BorderThickness,
      _startButton.Width - (BorderThickness * 2),
      _startButton.Height - (BorderThickness * 2),
      fillColor);

    int labelWidth = _startButton.Label.Length * GlyphBaseWidth * ButtonScale;
    int labelHeight = GlyphBaseHeight * ButtonScale;
    int labelX = _startButton.X + ((_startButton.Width - labelWidth) / 2);
    int labelY = _startButton.Y + ((_startButton.Height - labelHeight) / 2);
    window.QueueText(_startButton.Label, labelX, labelY, ButtonTextColor, ButtonScale);
  }
}