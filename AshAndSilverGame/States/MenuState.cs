using AshAndSilver.World;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class MenuState : IGameState
{
  private const string TitleText = "ASH AND SILVER";
  private const string SinglePlayerLabel = "OYUNA BAŞLA";
  private const string HostCoopLabel = "ODA KUR (HOST)";
  private const string JoinCoopLabel = "KATIL (JOIN)";
  private const string SettingsLabel = "AYARLAR";
  private string? _statusMessage;

  private const int TitleScale = 4;
  private const int ButtonScale = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;

  private const int ButtonWidth = 280;
  private const int ButtonHeight = 48;
  private const int ButtonSpacing = 14;
  private const int FirstButtonOffsetY = -28;
  private const int TitleOffsetY = -124;
  private const int BorderThickness = 2;

  private static readonly EngineColor BackgroundTint = new(16, 20, 28, 255);
  private static readonly EngineColor TitleColor = new(235, 240, 250, 255);
  private static readonly EngineColor ButtonNormalFill = new(28, 34, 46, 255);
  private static readonly EngineColor ButtonHoverFill = new(44, 54, 74, 255);
  private static readonly EngineColor ButtonNormalBorder = new(130, 142, 164, 255);
  private static readonly EngineColor ButtonHoverBorder = new(220, 230, 248, 255);
  private static readonly EngineColor ButtonTextColor = new(240, 245, 255, 255);
  private static readonly EngineColor WarningTextColor = new(255, 190, 95, 255);
  private const int WarningScale = 1;

  private readonly Action<GameStartMode> _onStartGame;
  private readonly Action? _onOpenSettings;
  private readonly IGameInput? _input;
  private readonly MenuButton[] _buttons;
  private bool _wasConfirmDown;

  public MenuState(Action<GameStartMode> onStartGame, IGameInput? input = null, Action? onOpenSettings = null)
  {
    _onStartGame = onStartGame ?? throw new ArgumentNullException(nameof(onStartGame));
    _input = input;
    _onOpenSettings = onOpenSettings;

    _buttons =
    [
      new MenuButton(SinglePlayerLabel, 0, 0, ButtonWidth, ButtonHeight, () => _onStartGame(GameStartMode.SinglePlayer)),
      new MenuButton(HostCoopLabel, 0, 0, ButtonWidth, ButtonHeight, () => _onStartGame(GameStartMode.HostCoop)),
      new MenuButton(JoinCoopLabel, 0, 0, ButtonWidth, ButtonHeight, () => _onStartGame(GameStartMode.ClientCoop)),
      new MenuButton(SettingsLabel, 0, 0, ButtonWidth, ButtonHeight, () => _onOpenSettings?.Invoke())
    ];
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    IGameInput? activeInput = input ?? _input;

    foreach (MenuButton button in _buttons)
    {
      button.Update(activeInput);
    }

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
      _onStartGame(GameStartMode.SinglePlayer);
    }
  }

  public void SetStatusMessage(string? message)
  {
    _statusMessage = string.IsNullOrWhiteSpace(message) ? null : message;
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

    int totalButtonsHeight = (_buttons.Length * ButtonHeight) + ((_buttons.Length - 1) * ButtonSpacing);
    int startY = Math.Max(titleY + (GlyphBaseHeight * TitleScale) + 28, centerY + FirstButtonOffsetY);
    if (startY + totalButtonsHeight > window.Height - 24)
    {
      startY = Math.Max(24, window.Height - totalButtonsHeight - 24);
    }

    for (int i = 0; i < _buttons.Length; i++)
    {
      MenuButton button = _buttons[i];
      button.X = centerX - (ButtonWidth / 2);
      button.Y = startY + (i * (ButtonHeight + ButtonSpacing));
      RenderButton(window, button);
    }
    if (!string.IsNullOrEmpty(_statusMessage))
    {
      int warningWidth = _statusMessage.Length * GlyphBaseWidth * WarningScale;
      int warningX = centerX - (warningWidth / 2);
      int warningY = startY + totalButtonsHeight + 18;
      window.QueueText(_statusMessage, warningX, warningY, WarningTextColor, WarningScale);
    }
  }

  private static void RenderButton(IGameWindow window, MenuButton button)
  {
    EngineColor fillColor = button.IsHovered ? ButtonHoverFill : ButtonNormalFill;
    EngineColor borderColor = button.IsHovered ? ButtonHoverBorder : ButtonNormalBorder;

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, borderColor);

    window.QueueRectangle(
      button.X + BorderThickness,
      button.Y + BorderThickness,
      button.Width - (BorderThickness * 2),
      button.Height - (BorderThickness * 2),
      fillColor);

    int labelWidth = button.Label.Length * GlyphBaseWidth * ButtonScale;
    int labelHeight = GlyphBaseHeight * ButtonScale;
    int labelX = button.X + ((button.Width - labelWidth) / 2);
    int labelY = button.Y + ((button.Height - labelHeight) / 2);
    window.QueueText(button.Label, labelX, labelY, ButtonTextColor, ButtonScale);
  }
}