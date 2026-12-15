using AshAndSilverGame.Rendering;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.Sessions;

public sealed class PauseMenuSession
{
  private const string TitleText = "DURAKLATILDI";
  private const string SettingsTitleText = "AYARLAR";
  private const string SettingsPlaceholderText = "Ayarlar yakında eklenecek.";
  private const string ResumeLabel = "DEVAM ET";
  private const string SettingsLabel = "AYARLAR";
  private const string ExitLabel = "MENÜYE DÖN";
  private const string BackLabel = "GERİ";

  private const int TitleScale = 3;
  private const int ButtonScale = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;

  private const int PanelWidth = 340;
  private const int PanelHeight = 290;
  private const int ButtonWidth = 230;
  private const int ButtonHeight = 42;
  private const int ButtonSpacing = 14;
  private const int BorderThickness = 2;

  private static readonly EngineColor BackdropColor = new(0, 0, 0, 150);
  private static readonly EngineColor PanelFill = new(20, 24, 33, 245);
  private static readonly EngineColor PanelBorder = new(148, 158, 176, 255);
  private static readonly EngineColor TitleColor = new(238, 243, 252, 255);
  private static readonly EngineColor SubtextColor = new(195, 205, 224, 255);
  private static readonly EngineColor ButtonNormalFill = new(30, 36, 50, 255);
  private static readonly EngineColor ButtonHoverFill = new(48, 58, 80, 255);
  private static readonly EngineColor ButtonNormalBorder = new(126, 138, 160, 255);
  private static readonly EngineColor ButtonHoverBorder = new(225, 234, 250, 255);
  private static readonly EngineColor ButtonTextColor = new(240, 245, 255, 255);

  private readonly MenuButton _resumeButton;
  private readonly MenuButton _settingsButton;
  private readonly MenuButton _exitButton;
  private readonly MenuButton _backButton;

  private bool _isOpen;
  private bool _isSettingsSubmenuOpen;

  public bool IsOpen => _isOpen;
  public bool ShouldExitToMenu { get; private set; }

  public PauseMenuSession()
  {
    _resumeButton = new MenuButton(ResumeLabel, 0, 0, ButtonWidth, ButtonHeight, Resume);
    _settingsButton = new MenuButton(SettingsLabel, 0, 0, ButtonWidth, ButtonHeight, OpenSettings);
    _exitButton = new MenuButton(ExitLabel, 0, 0, ButtonWidth, ButtonHeight, ExitToMenu);
    _backButton = new MenuButton(BackLabel, 0, 0, ButtonWidth, ButtonHeight, CloseSettings);
  }

  public void Toggle()
  {
    if (_isOpen)
    {
      Close();
    }
    else
    {
      Open();
    }
  }

  public void Open()
  {
    _isOpen = true;
    _isSettingsSubmenuOpen = false;
    ShouldExitToMenu = false;
  }

  public void Close()
  {
    _isOpen = false;
    _isSettingsSubmenuOpen = false;
  }

  public void ResetExitRequest()
  {
    ShouldExitToMenu = false;
  }

  public void Update(float deltaTime, IGameInput? input, int windowWidth, int windowHeight)
  {
    if (!_isOpen)
    {
      return;
    }

    LayoutButtons(windowWidth, windowHeight);

    if (_isSettingsSubmenuOpen)
    {
      _backButton.Update(input);
    }
    else
    {
      _resumeButton.Update(input);
      _settingsButton.Update(input);
      _exitButton.Update(input);
    }
  }

  public void Render(IGameWindow window)
  {
    if (!_isOpen)
    {
      return;
    }

    LayoutButtons(window.Width, window.Height);

    window.QueueRectangle(0, 0, window.Width, window.Height, BackdropColor);

    int panelX = (window.Width - PanelWidth) / 2;
    int panelY = (window.Height - PanelHeight) / 2;

    window.QueueRectangle(panelX, panelY, PanelWidth, PanelHeight, PanelBorder);
    window.QueueRectangle(
      panelX + BorderThickness,
      panelY + BorderThickness,
      PanelWidth - (BorderThickness * 2),
      PanelHeight - (BorderThickness * 2),
      PanelFill);

    if (_isSettingsSubmenuOpen)
    {
      DrawCenteredText(window, SettingsTitleText, window.Width / 2, panelY + 24, TitleScale, TitleColor);
      DrawCenteredText(window, SettingsPlaceholderText, window.Width / 2, panelY + 95, ButtonScale, SubtextColor);
      DrawButton(window, _backButton);
    }
    else
    {
      DrawCenteredText(window, TitleText, window.Width / 2, panelY + 24, TitleScale, TitleColor);
      DrawButton(window, _resumeButton);
      DrawButton(window, _settingsButton);
      DrawButton(window, _exitButton);
    }
  }

  private void Resume()
  {
    Close();
  }

  private void OpenSettings()
  {
    _isSettingsSubmenuOpen = true;
  }

  private void CloseSettings()
  {
    _isSettingsSubmenuOpen = false;
  }

  private void ExitToMenu()
  {
    Close();
    ShouldExitToMenu = true;
  }

  private void LayoutButtons(int windowWidth, int windowHeight)
  {
    int centerX = windowWidth / 2;
    int panelY = (windowHeight - PanelHeight) / 2;
    int buttonX = centerX - (ButtonWidth / 2);
    int firstButtonY = panelY + 74;

    _resumeButton.X = buttonX;
    _resumeButton.Y = firstButtonY;

    _settingsButton.X = buttonX;
    _settingsButton.Y = firstButtonY + ButtonHeight + ButtonSpacing;

    _exitButton.X = buttonX;
    _exitButton.Y = firstButtonY + ((ButtonHeight + ButtonSpacing) * 2);

    _backButton.X = buttonX;
    _backButton.Y = panelY + PanelHeight - ButtonHeight - 24;
  }

  private static void DrawButton(IGameWindow window, MenuButton button)
  {
    EngineColor fill = button.IsHovered ? ButtonHoverFill : ButtonNormalFill;
    EngineColor border = button.IsHovered ? ButtonHoverBorder : ButtonNormalBorder;

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, border);
    window.QueueRectangle(
      button.X + BorderThickness,
      button.Y + BorderThickness,
      button.Width - (BorderThickness * 2),
      button.Height - (BorderThickness * 2),
      fill);

    int centerX = button.X + (button.Width / 2);
    int textY = button.Y + ((button.Height - (GlyphBaseHeight * ButtonScale)) / 2);
    DrawCenteredText(window, button.Label, centerX, textY, ButtonScale, ButtonTextColor);
  }

  private static void DrawCenteredText(
    IGameWindow window,
    string text,
    int centerX,
    int y,
    int scale,
    EngineColor color)
  {
    int textWidth = text.Length * GlyphBaseWidth * scale;
    int x = centerX - (textWidth / 2);
    window.QueueText(text, x, y, color, scale);
  }
}