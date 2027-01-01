using AshAndSilver.World;
using AshAndSilverGame.Models;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Sessions;
using AshAndSilverGame.Storage;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class CharacterCreationState : IGameState
{
  private const int ButtonWidth = 240;
  private const int ButtonHeight = 40;
  private const int HairNavButtonWidth = 110;
  private const int SliderWidth = 350;
  private const int SliderHeight = 20;
  private const int BorderThickness = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;
  private const int MaxCharacterNameLength = 16;
  private const int NameLabelOffsetX = 76;

  private static readonly (string Label, int R, int G, int B)[] ColorPresets =
  [
    ("KESTANE", 120, 80, 50),
    ("ALTIN SARI", 215, 165, 70),
    ("KIZIL", 185, 75, 55),
    ("KUZGUNI", 48, 52, 64),
    ("GUMUS", 195, 205, 220)
  ];

  private static readonly (string Label, int RowIndex)[] PreviewDirections =
  [
    ("ASAGI", 0),
    ("YUKARI", 1),
    ("SOL", 2),
    ("SAG", 3)
  ];

  private sealed class RgbSlider(string label, Func<int> getter, Action<int> setter, EngineColor barColor)
  {
    public string Label { get; } = label;
    public Func<int> Getter { get; } = getter;
    public Action<int> Setter { get; } = setter;
    public EngineColor BarColor { get; } = barColor;
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; } = SliderWidth;
    public int Height { get; set; } = SliderHeight;
    public bool IsDragging { get; set; }
  }

  private readonly CharacterProfileStore _profileStore;
  private readonly CharacterAppearanceCatalog _appearanceCatalog;
  private readonly WorldCharacterStore _worldCharacterStore;
  private readonly Action<CharacterSaveData, GameStartMode> _onConfirmSave;
  private readonly Action _onCancel;

  private CharacterProfile _profile;
  private CharacterSaveData? _existingSave;
  private bool _isEditingExisting;
  private GameStartMode _pendingMode = GameStartMode.SinglePlayer;
  private string _activeWorldId = "solo_world";
  private ulong _activeSteamId;
  private string _characterName = "Gezgin";
  private string _confirmButtonLabel = "KAYDET VE BASLA";
  private bool _isTypingName;
  private bool _wasBackspaceDown;
  private bool _wasEnterDown;
  private string? _validationError;

  private int _presetIndex;
  private int _previewDirectionIndex;

  private readonly MenuButton _nameFieldButton;
  private readonly MenuButton _hairPrevButton;
  private readonly MenuButton _hairNextButton;
  private readonly MenuButton _presetButton;
  private readonly MenuButton _directionButton;
  private readonly MenuButton _confirmButton;
  private readonly MenuButton _backButton;

  private readonly RgbSlider _rSlider;
  private readonly RgbSlider _gSlider;
  private readonly RgbSlider _bSlider;

  private int _panelX;
  private int _panelY;
  private int _panelWidth = 760;
  private int _panelHeight = 490;

  public CharacterCreationState(
    CharacterProfileStore profileStore,
    CharacterAppearanceCatalog appearanceCatalog,
    WorldCharacterStore worldCharacterStore,
    Action<CharacterSaveData, GameStartMode> onConfirmSave,
    Action onCancel)
  {
    _profileStore = profileStore;
    _appearanceCatalog = appearanceCatalog;
    _worldCharacterStore = worldCharacterStore;
    _onConfirmSave = onConfirmSave;
    _onCancel = onCancel;
    _profile = _profileStore.LoadOrCreateDefault("default");

    _nameFieldButton = new MenuButton("ISIM", 0, 0, 350 - NameLabelOffsetX, 36, () => _isTypingName = true);
    _hairPrevButton = new MenuButton("ONCEKI", 0, 0, HairNavButtonWidth, ButtonHeight, () => CycleHair(-1));
    _hairNextButton = new MenuButton("SONRAKI", 0, 0, HairNavButtonWidth, ButtonHeight, () => CycleHair(1));
    _presetButton = new MenuButton("HAZIR RENK", 0, 0, ButtonWidth, ButtonHeight, CyclePreset);
    _directionButton = new MenuButton("YON: ASAGI", 0, 0, ButtonWidth, ButtonHeight, CycleDirection);

    _rSlider = new RgbSlider("R", () => _profile.HairColorRgb.R, v => _profile.HairColorRgb.R = v, new EngineColor(215, 75, 75, 255));
    _gSlider = new RgbSlider("G", () => _profile.HairColorRgb.G, v => _profile.HairColorRgb.G = v, new EngineColor(75, 205, 110, 255));
    _bSlider = new RgbSlider("B", () => _profile.HairColorRgb.B, v => _profile.HairColorRgb.B = v, new EngineColor(85, 145, 235, 255));

    _confirmButton = new MenuButton("KAYDET VE BASLA", 0, 0, 260, 46, ConfirmAndStart);
    _backButton = new MenuButton("GERI", 0, 0, 140, 46, Cancel);
  }

  public void Begin(
    GameStartMode mode,
    string worldId,
    ulong activeSteamId,
    CharacterSaveData? existingSave = null,
    bool isEditingExisting = false)
  {
    _pendingMode = mode;
    _activeWorldId = string.IsNullOrWhiteSpace(worldId) ? "solo_world" : worldId.Trim();
    _activeSteamId = activeSteamId;
    _isEditingExisting = isEditingExisting && existingSave is not null;
    _existingSave = _isEditingExisting ? existingSave : null;

    _profile = _existingSave?.Appearance is not null
      ? new CharacterProfile
        {
          Id = _existingSave.Appearance.Id,
          HairStyleId = _existingSave.Appearance.HairStyleId,
          HairColorRgb = new RgbColor(
            _existingSave.Appearance.HairColorRgb.R,
            _existingSave.Appearance.HairColorRgb.G,
            _existingSave.Appearance.HairColorRgb.B)
        }
      : _profileStore.LoadOrCreateDefault("default");
    _profile.Normalize();

    _characterName = _existingSave is not null && !string.IsNullOrWhiteSpace(_existingSave.Name)
      ? _existingSave.Name
      : "Gezgin";

    _confirmButtonLabel = _isEditingExisting ? "DEGISIKLIKLERI KAYDET" : "KAYDET VE BASLA";

    _previewDirectionIndex = 0;
    _isTypingName = false;
    _wasBackspaceDown = false;
    _wasEnterDown = false;
    _validationError = null;
    _rSlider.IsDragging = false;
    _gSlider.IsDragging = false;
    _bSlider.IsDragging = false;
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    _nameFieldButton.Update(input);
    if (input?.WasMouseButtonJustPressed(MouseButton.Left) == true)
    {
      bool clickedNameBox = _nameFieldButton.IsHovered;
      _isTypingName = clickedNameBox;
      if (!_isTypingName && input is MonoGameInput clearMono)
      {
        clearMono.ClearTextInput();
      }
    }

    if (input != null)
    {
      HandleNameInput(input);
    }

    _hairPrevButton.Update(input);
    _hairNextButton.Update(input);
    _presetButton.Update(input);
    _directionButton.Update(input);

    UpdateSlider(_rSlider, input);
    UpdateSlider(_gSlider, input);
    UpdateSlider(_bSlider, input);

    _confirmButton.Update(input);
    _backButton.Update(input);
  }

  private void HandleNameInput(IGameInput input)
  {
    MonoGameInput? monoInput = input as MonoGameInput;

    if (!_isTypingName)
    {
      _wasBackspaceDown = input.IsKeyDown(EngineKey.Backspace);
      _wasEnterDown = input.IsKeyDown(EngineKey.Enter);
      monoInput?.ClearTextInput();
      return;
    }

    bool backspaceDown = input.IsKeyDown(EngineKey.Backspace);
    if (backspaceDown && !_wasBackspaceDown && _characterName.Length > 0)
    {
      _characterName = _characterName[..^1];
      _validationError = null;
    }
    _wasBackspaceDown = backspaceDown;

    bool enterDown = input.IsKeyDown(EngineKey.Enter);
    if (enterDown && !_wasEnterDown)
    {
      _isTypingName = false;
      _wasEnterDown = enterDown;
      monoInput?.ClearTextInput();
      return;
    }
    _wasEnterDown = enterDown;

    if (monoInput == null)
    {
      return;
    }

    while (monoInput.TryDequeueTextInput(out char ch))
    {
      if (char.IsControl(ch))
      {
        continue;
      }

      if (!IsAllowedNameChar(ch))
      {
        continue;
      }

      if (_characterName.Length < MaxCharacterNameLength)
      {
        _characterName += ch;
        _validationError = null;
      }
    }
  }

  private static bool IsAllowedNameChar(char ch) =>
    char.IsLetterOrDigit(ch) || ch is ' ' or '-' or '_';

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

    string title = _isEditingExisting ? "KARAKTERI DUZENLE" : "KARAKTER OLUSTUR";
    window.QueueText(title, _panelX + 28, _panelY + 20, new EngineColor(238, 243, 252, 255), 3);

    int nameLabelX = _panelX + 28;
    int nameLabelY = _nameFieldButton.Y + ((_nameFieldButton.Height - (GlyphBaseHeight * 2)) / 2);
    window.QueueText("ISIM:", nameLabelX, nameLabelY, new EngineColor(215, 224, 240, 255), 2);

    string nameValue = _isTypingName ? $"{_characterName}|" : _characterName;
    DrawButtonWithLabel(_nameFieldButton, nameValue, window, alignLeft: true, isActive: _isTypingName);

    int leftX = _panelX + 28;
    int topY = _panelY + 106;

    window.QueueText($"SAC STILI: {_profile.HairStyleId.ToUpperInvariant()}", leftX, topY, new EngineColor(215, 224, 240, 255), 2);
    DrawButton(_hairPrevButton, window);
    DrawButton(_hairNextButton, window);

    DrawButton(_presetButton, window);

    string dirButtonLabel = $"YON: {PreviewDirections[_previewDirectionIndex].Label}";
    DrawButtonWithLabel(_directionButton, dirButtonLabel, window);

    window.QueueText(
      $"SAC RENGI  R:{_profile.HairColorRgb.R,3}  G:{_profile.HairColorRgb.G,3}  B:{_profile.HairColorRgb.B,3}",
      leftX, topY + 184, new EngineColor(238, 243, 252, 255), 2);

    DrawSlider(_rSlider, window);
    DrawSlider(_gSlider, window);
    DrawSlider(_bSlider, window);

    int previewBoxX = _panelX + 490;
    int previewBoxY = _panelY + 102;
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

    int shadowW = 34;
    int shadowH = 8;
    int shadowX = spriteDstX + ((64 - shadowW) / 2);
    int shadowY = spriteDstY + 122;

    window.QueueRectangle(shadowX, shadowY + 1, shadowW, shadowH - 2, new EngineColor(8, 11, 16, 110));
    window.QueueRectangle(shadowX + 4, shadowY, shadowW - 8, shadowH, new EngineColor(8, 11, 16, 165));

    window.QueueSprite(bodyPath, 0, srcY, 16, 32, spriteDstX, spriteDstY, 64, 128, EngineColor.White);

    if (File.Exists(hairMaskPath))
    {
      window.QueueSprite(hairMaskPath, 0, srcY, 16, 32, spriteDstX, spriteDstY, 64, 128, hairTint);
    }
    else
    {
      window.QueueText("MASK YOK", previewBoxX + 46, previewBoxY + 184, new EngineColor(255, 160, 120, 255), 2);
    }

    string dirLabel = $"YON: {PreviewDirections[_previewDirectionIndex].Label}";
    window.QueueText(dirLabel, previewBoxX + 24, previewBoxY + 216, new EngineColor(215, 224, 240, 255), 2);

    if (!string.IsNullOrWhiteSpace(_validationError))
    {
      window.QueueText(_validationError, _panelX + 28, _panelY + _panelHeight - 102, new EngineColor(255, 140, 120, 255), 2);
    }

    DrawButtonWithLabel(_confirmButton, _confirmButtonLabel, window);
    DrawButton(_backButton, window);
  }

  private void UpdateSlider(RgbSlider slider, IGameInput? input)
  {
    if (input == null)
    {
      slider.IsDragging = false;
      return;
    }

    int mx = input.MouseX;
    int my = input.MouseY;
    bool down = input.IsMouseButtonDown(MouseButton.Left);

    bool overSlider =
      mx >= slider.X - 6 &&
      mx <= slider.X + slider.Width + 6 &&
      my >= slider.Y - 4 &&
      my <= slider.Y + slider.Height + 4;

    if (input.WasMouseButtonJustPressed(MouseButton.Left) && overSlider)
    {
      slider.IsDragging = true;
    }

    if (!down)
    {
      slider.IsDragging = false;
    }

    if (slider.IsDragging)
    {
      float t = Math.Clamp((mx - slider.X) / (float)slider.Width, 0f, 1f);
      int value = (int)MathF.Round(t * 255f);
      slider.Setter(value);
      _profile.HairColorRgb.Clamp();
    }
  }

  private static void DrawSlider(RgbSlider slider, IGameWindow window)
  {
    int value = Math.Clamp(slider.Getter(), 0, 255);
    float ratio = value / 255f;
    int fillWidth = (int)MathF.Round(slider.Width * ratio);

    window.QueueText(slider.Label, slider.X - 24, slider.Y + 2, new EngineColor(225, 232, 245, 255), 2);
    window.QueueRectangle(slider.X, slider.Y, slider.Width, slider.Height, new EngineColor(16, 20, 28, 255));
    if (fillWidth > 0)
    {
      window.QueueRectangle(slider.X, slider.Y, fillWidth, slider.Height, slider.BarColor);
    }

    byte borderAlpha = slider.IsDragging ? (byte)255 : (byte)140;
    var borderColor = new EngineColor(225, 234, 250, borderAlpha);
    window.QueueRectangle(slider.X, slider.Y, slider.Width, BorderThickness, borderColor);
    window.QueueRectangle(slider.X, slider.Y + slider.Height - BorderThickness, slider.Width, BorderThickness, borderColor);

    int thumbW = 10;
    int thumbX = Math.Clamp(slider.X + fillWidth - (thumbW / 2), slider.X, slider.X + slider.Width - thumbW);
    window.QueueRectangle(thumbX, slider.Y - 3, thumbW, slider.Height + 6, new EngineColor(245, 248, 255, 255));
    window.QueueText($"{value,3}", slider.X + slider.Width + 12, slider.Y + 2, new EngineColor(238, 243, 252, 255), 2);
  }

  private void LayoutControls()
  {
    int leftX = _panelX + 28;
    _nameFieldButton.X = leftX + NameLabelOffsetX;
    _nameFieldButton.Y = _panelY + 58;

    int topY = _panelY + 106;

    _hairPrevButton.X = leftX;
    _hairPrevButton.Y = topY + 28;
    _hairNextButton.X = leftX + HairNavButtonWidth + 12;
    _hairNextButton.Y = topY + 28;

    _presetButton.X = leftX;
    _presetButton.Y = topY + 80;

    _directionButton.X = leftX;
    _directionButton.Y = topY + 128;

    int sliderY = topY + 212;
    _rSlider.X = leftX + 26;
    _rSlider.Y = sliderY;

    _gSlider.X = leftX + 26;
    _gSlider.Y = sliderY + 34;

    _bSlider.X = leftX + 26;
    _bSlider.Y = sliderY + 68;

    _confirmButton.X = _panelX + _panelWidth - 288;
    _confirmButton.Y = _panelY + _panelHeight - 70;

    _backButton.X = _panelX + 28;
    _backButton.Y = _panelY + _panelHeight - 70;
  }

  private void CycleDirection()
  {
    _previewDirectionIndex = (_previewDirectionIndex + 1) % PreviewDirections.Length;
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

  private void ConfirmAndStart()
  {
    string trimmedName = _characterName.Trim();
    if (string.IsNullOrWhiteSpace(trimmedName))
    {
      _validationError = "KARAKTER ISMI BOS OLAMAZ.";
      return;
    }

    if (_activeSteamId == 0)
    {
      _validationError = "STEAM ID BULUNAMADI.";
      return;
    }

    _profile.Normalize();
    _profileStore.Save(_profile);

    WorldPositionSave position = _isEditingExisting && _existingSave?.Position is not null
      ? new WorldPositionSave
        {
          MapId = string.IsNullOrWhiteSpace(_existingSave.Position.MapId) ? "default" : _existingSave.Position.MapId,
          MapKey = _existingSave.Position.MapKey,
          X = _existingSave.Position.X,
          Y = _existingSave.Position.Y,
          Facing = string.IsNullOrWhiteSpace(_existingSave.Position.Facing) ? "Down" : _existingSave.Position.Facing
        }
      : new WorldPositionSave
        {
          MapId = "default",
          MapKey = "maps/test_house",
          X = PlaySession.DefaultPlayerStartX,
          Y = PlaySession.DefaultPlayerStartY,
          Facing = "Down"
        };

    var saveData = new CharacterSaveData
    {
      SchemaVersion = _isEditingExisting ? (_existingSave?.SchemaVersion ?? 1) : 1,
      WorldId = _activeWorldId,
      OwnerSteamId = _activeSteamId,
      Name = trimmedName,
      Appearance = new CharacterProfile
      {
        Id = _profile.Id,
        HairStyleId = _profile.HairStyleId,
        HairColorRgb = new RgbColor(
          _profile.HairColorRgb.R,
          _profile.HairColorRgb.G,
          _profile.HairColorRgb.B)
      },
      Position = position,
      InventorySlots = _isEditingExisting ? (_existingSave?.InventorySlots ?? []) : [],
      Skills = _isEditingExisting ? (_existingSave?.Skills ?? []) : [],
      Relationships = _isEditingExisting ? (_existingSave?.Relationships ?? []) : []
    };

    _worldCharacterStore.SaveCharacter(saveData);
    _onConfirmSave(saveData, _pendingMode);
  }

  private void Cancel()
  {
    _onCancel();
  }

  private static void DrawButton(MenuButton button, IGameWindow window)
  {
    DrawButtonWithLabel(button, button.Label, window);
  }

  private static void DrawButtonWithLabel(
    MenuButton button,
    string label,
    IGameWindow window,
    bool alignLeft = false,
    bool isActive = false)
  {
    bool highlighted = button.IsHovered || isActive;
    EngineColor fill = highlighted ? new EngineColor(48, 58, 80, 255) : new EngineColor(30, 36, 50, 255);
    EngineColor border = highlighted ? new EngineColor(225, 234, 250, 255) : new EngineColor(126, 138, 160, 255);

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, border);
    window.QueueRectangle(
      button.X + BorderThickness,
      button.Y + BorderThickness,
      button.Width - (BorderThickness * 2),
      button.Height - (BorderThickness * 2),
      fill);

    int textWidth = label.Length * GlyphBaseWidth * 2;
    int textX = alignLeft
      ? button.X + 12
      : button.X + ((button.Width - textWidth) / 2);
    int textY = button.Y + ((button.Height - (GlyphBaseHeight * 2)) / 2);
    window.QueueText(label, textX, textY, new EngineColor(240, 245, 255, 255), 2);
  }
}