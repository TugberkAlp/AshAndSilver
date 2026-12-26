using AshAndSilver.World;
using AshAndSilverGame.Models;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Storage;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class CharacterCreationState : IGameState
{
  private const int ButtonWidth = 240;
  private const int ButtonHeight = 40;
  private const int SmallButtonWidth = 54;
  private const int HairNavButtonWidth = 110;
  private const int BorderThickness = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;
  private const int StepRgb = 15;

  private static readonly (string Label, int R, int G, int B)[] ColorPresets =
  [
    ("KESTANE", 120, 80, 50),
    ("ALTIN SARI", 215, 165, 70),
    ("KIZIL", 185, 75, 55),
    ("KUZGUNI", 48, 52, 64),
    ("GUMUS", 195, 205, 220)
  ];

  private readonly CharacterProfileStore _profileStore;
  private readonly CharacterAppearanceCatalog _appearanceCatalog;
  private readonly Action<GameStartMode> _onConfirmStart;
  private readonly Action _onCancel;

  private CharacterProfile _profile;
  private GameStartMode _pendingMode = GameStartMode.SinglePlayer;
  private int _presetIndex;

  private static readonly (string Label, int RowIndex)[] PreviewDirections =
  [
    ("ASAGI", 0),
    ("YUKARI", 1),
    ("SOL", 2),
    ("SAG", 3)
  ];

  private int _previewDirectionIndex;
  private readonly MenuButton _directionButton;

  private readonly MenuButton _hairPrevButton;
  private readonly MenuButton _hairNextButton;
  private readonly MenuButton _presetButton;
  private readonly MenuButton _rMinusButton;
  private readonly MenuButton _rPlusButton;
  private readonly MenuButton _gMinusButton;
  private readonly MenuButton _gPlusButton;
  private readonly MenuButton _bMinusButton;
  private readonly MenuButton _bPlusButton;
  private readonly MenuButton _confirmButton;
  private readonly MenuButton _backButton;

  private int _panelX;
  private int _panelY;
  private int _panelWidth = 760;
  private int _panelHeight = 460;

  public CharacterCreationState(
    CharacterProfileStore profileStore,
    CharacterAppearanceCatalog appearanceCatalog,
    Action<GameStartMode> onConfirmStart,
    Action onCancel)
  {
    _profileStore = profileStore;
    _appearanceCatalog = appearanceCatalog;
    _onConfirmStart = onConfirmStart;
    _onCancel = onCancel;
    _profile = _profileStore.LoadOrCreateDefault("default");

    _hairPrevButton = new MenuButton("ONCEKI", 0, 0, HairNavButtonWidth, ButtonHeight, () => CycleHair(-1));
    _hairNextButton = new MenuButton("SONRAKI", 0, 0, HairNavButtonWidth, ButtonHeight, () => CycleHair(1));
    _presetButton = new MenuButton("HAZIR RENK", 0, 0, ButtonWidth, ButtonHeight, CyclePreset);

    _rMinusButton = new MenuButton("R-", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(-StepRgb, 0, 0));
    _rPlusButton = new MenuButton("R+", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(StepRgb, 0, 0));
    _gMinusButton = new MenuButton("G-", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(0, -StepRgb, 0));
    _gPlusButton = new MenuButton("G+", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(0, StepRgb, 0));
    _bMinusButton = new MenuButton("B-", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(0, 0, -StepRgb));
    _bPlusButton = new MenuButton("B+", 0, 0, SmallButtonWidth, ButtonHeight, () => AdjustRgb(0, 0, StepRgb));

    _directionButton = new MenuButton("YON: ASAGI", 0, 0, ButtonWidth, ButtonHeight, CycleDirection);

    _confirmButton = new MenuButton("KAYDET VE BASLA", 0, 0, 260, 46, ConfirmAndStart);
    _backButton = new MenuButton("GERI", 0, 0, 140, 46, Cancel);
  }

  public void Begin(GameStartMode mode)
  {
    _pendingMode = mode;
    _profile = _profileStore.LoadOrCreateDefault("default");
    _profile.Normalize();
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    _hairPrevButton.Update(input);
    _hairNextButton.Update(input);
    _presetButton.Update(input);
    _rMinusButton.Update(input);
    _rPlusButton.Update(input);
    _gMinusButton.Update(input);
    _gPlusButton.Update(input);
    _bMinusButton.Update(input);
    _bPlusButton.Update(input);
    _directionButton.Update(input);
    _confirmButton.Update(input);
    _backButton.Update(input);
  }

  public void Render(
    IGameWindow window,
    WorldMapRenderer? mapRenderer,
    PlayerRenderer playerRenderer,
    DialogueBoxRenderer dialogueBoxRenderer,
    Camera camera,
    float renderScale)
  {
    window.QueueRectangle(0, 0, window.Width, window.Height, new EngineColor(14, 18, 25, 255));

    _panelX = (window.Width - _panelWidth) / 2;
    _panelY = (window.Height - _panelHeight) / 2;

    LayoutControls();

    window.QueueRectangle(_panelX, _panelY, _panelWidth, _panelHeight, new EngineColor(24, 29, 40, 255));
    window.QueueRectangle(_panelX, _panelY, _panelWidth, BorderThickness, new EngineColor(140, 154, 180, 255));
    window.QueueRectangle(_panelX, _panelY + _panelHeight - BorderThickness, _panelWidth, BorderThickness, new EngineColor(140, 154, 180, 255));

    window.QueueText("KARAKTER OLUSTUR", _panelX + 28, _panelY + 22, new EngineColor(238, 243, 252, 255), 3);

    int leftX = _panelX + 28;
    int topY = _panelY + 86;

    window.QueueText($"SAC STILI: {_profile.HairStyleId.ToUpperInvariant()}", leftX, topY, new EngineColor(215, 224, 240, 255), 2);
    DrawButton(_hairPrevButton, window);
    DrawButton(_hairNextButton, window);

    DrawButton(_presetButton, window);

    window.QueueText($"R:{_profile.HairColorRgb.R,3}  G:{_profile.HairColorRgb.G,3}  B:{_profile.HairColorRgb.B,3}",
      leftX, topY + 188, new EngineColor(238, 243, 252, 255), 2);

    DrawButton(_rMinusButton, window);
    DrawButton(_rPlusButton, window);
    DrawButton(_gMinusButton, window);
    DrawButton(_gPlusButton, window);
    DrawButton(_bMinusButton, window);
    DrawButton(_bPlusButton, window);

    // Canli onizleme kutusu (16x32 sheet -> 4x buyutme = 64x128)
    int previewBoxX = _panelX + 490;
    int previewBoxY = _panelY + 96;
    int previewBoxW = 220;
    int previewBoxH = 256;

    window.QueueRectangle(previewBoxX, previewBoxY, previewBoxW, previewBoxH, new EngineColor(15, 19, 27, 255));
    window.QueueRectangle(previewBoxX, previewBoxY, previewBoxW, BorderThickness, new EngineColor(115, 130, 158, 255));
    window.QueueText("ONIZLEME", previewBoxX + 54, previewBoxY + 12, new EngineColor(195, 208, 232, 255), 2);

    int spriteDstX = previewBoxX + ((previewBoxW - 64) / 2);
    int spriteDstY = previewBoxY + 52;
    int srcY = PreviewDirections[_previewDirectionIndex].RowIndex * 32;

    var hairTint = new EngineColor(
      (byte)_profile.HairColorRgb.R,
      (byte)_profile.HairColorRgb.G,
      (byte)_profile.HairColorRgb.B,
      255);

    string bodyPath = "Assets/Sprites/Player/player_walk.png";
    string hairMaskPath = _appearanceCatalog.ResolveHairMaskPath(_profile.HairStyleId);

    window.QueueSprite(
      bodyPath,
      0, srcY, 16, 32,
      spriteDstX, spriteDstY, 64, 128,
      EngineColor.White);

    if (File.Exists(hairMaskPath))
    {
      window.QueueSprite(
        hairMaskPath,
        0, srcY, 16, 32,
        spriteDstX, spriteDstY, 64, 128,
        hairTint);
    }
    else
    {
      window.QueueText("MASK YOK", previewBoxX + 46, previewBoxY + 196, new EngineColor(255, 160, 120, 255), 2);
    }

    string dirLabel = $"YON: {PreviewDirections[_previewDirectionIndex].Label}";
    window.QueueText(dirLabel, previewBoxX + 24, previewBoxY + 206, new EngineColor(215, 224, 240, 255), 2);

    string dirButtonLabel = $"YON: {PreviewDirections[_previewDirectionIndex].Label}";
    DrawButtonWithLabel(_directionButton, dirButtonLabel, window);

    DrawButton(_confirmButton, window);
    DrawButton(_backButton, window);
  }

  private static void DrawButtonWithLabel(MenuButton button, string label, IGameWindow window)
  {
    EngineColor fill = button.IsHovered ? new EngineColor(48, 58, 80, 255) : new EngineColor(30, 36, 50, 255);
    EngineColor border = button.IsHovered ? new EngineColor(225, 234, 250, 255) : new EngineColor(126, 138, 160, 255);

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, border);
    window.QueueRectangle(
      button.X + BorderThickness,
      button.Y + BorderThickness,
      button.Width - (BorderThickness * 2),
      button.Height - (BorderThickness * 2),
      fill);

    int textWidth = label.Length * GlyphBaseWidth * 2;
    int textX = button.X + ((button.Width - textWidth) / 2);
    int textY = button.Y + ((button.Height - (GlyphBaseHeight * 2)) / 2);
    window.QueueText(label, textX, textY, new EngineColor(240, 245, 255, 255), 2);
  }

  private void CycleDirection()
  {
    _previewDirectionIndex = (_previewDirectionIndex + 1) % PreviewDirections.Length;
  }

  private void LayoutControls()
  {
    int leftX = _panelX + 28;
    int topY = _panelY + 86;

    _hairPrevButton.X = leftX;
    _hairPrevButton.Y = topY + 28;
    _hairNextButton.X = leftX + HairNavButtonWidth + 12;
    _hairNextButton.Y = topY + 28;

    _presetButton.X = leftX;
    _presetButton.Y = topY + 82;

    _directionButton.X = leftX;
    _directionButton.Y = topY + 132;

    int rgbY = topY + 220;
    _rMinusButton.X = leftX;
    _rMinusButton.Y = rgbY;
    _rPlusButton.X = leftX + 62;
    _rPlusButton.Y = rgbY;

    _gMinusButton.X = leftX + 140;
    _gMinusButton.Y = rgbY;
    _gPlusButton.X = leftX + 202;
    _gPlusButton.Y = rgbY;

    _bMinusButton.X = leftX + 280;
    _bMinusButton.Y = rgbY;
    _bPlusButton.X = leftX + 342;
    _bPlusButton.Y = rgbY;

    _confirmButton.X = _panelX + _panelWidth - 288;
    _confirmButton.Y = _panelY + _panelHeight - 70;

    _backButton.X = _panelX + 28;
    _backButton.Y = _panelY + _panelHeight - 70;
  }

  private void CycleHair(int delta)
  {
    string[] styles = ["short"];
    int idx = Array.FindIndex(styles, s => string.Equals(s, _profile.HairStyleId, StringComparison.OrdinalIgnoreCase));
    if (idx < 0) idx = 0;
    idx = (idx + delta + styles.Length) % styles.Length;
    _profile.HairStyleId = styles[idx];
  }

  private void CyclePreset()
  {
    _presetIndex = (_presetIndex + 1) % ColorPresets.Length;
    var preset = ColorPresets[_presetIndex];
    _profile.HairColorRgb = new RgbColor(preset.R, preset.G, preset.B);
  }

  private void AdjustRgb(int dR, int dG, int dB)
  {
    _profile.HairColorRgb.R += dR;
    _profile.HairColorRgb.G += dG;
    _profile.HairColorRgb.B += dB;
    _profile.HairColorRgb.Clamp();
  }

  private void ConfirmAndStart()
  {
    _profile.Normalize();
    _profileStore.Save(_profile);
    _onConfirmStart(_pendingMode);
  }

  private void Cancel()
  {
    _onCancel();
  }

  private static void DrawButton(MenuButton button, IGameWindow window)
  {
    EngineColor fill = button.IsHovered ? new EngineColor(48, 58, 80, 255) : new EngineColor(30, 36, 50, 255);
    EngineColor border = button.IsHovered ? new EngineColor(225, 234, 250, 255) : new EngineColor(126, 138, 160, 255);

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, border);
    window.QueueRectangle(button.X + BorderThickness, button.Y + BorderThickness,
      button.Width - (BorderThickness * 2), button.Height - (BorderThickness * 2), fill);

    int textWidth = button.Label.Length * GlyphBaseWidth * 2;
    int textX = button.X + ((button.Width - textWidth) / 2);
    int textY = button.Y + ((button.Height - (GlyphBaseHeight * 2)) / 2);
    window.QueueText(button.Label, textX, textY, new EngineColor(240, 245, 255, 255), 2);
  }
}