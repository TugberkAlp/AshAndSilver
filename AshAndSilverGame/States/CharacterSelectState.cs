using AshAndSilver.World;
using AshAndSilverGame.Models;
using AshAndSilverGame.Net;
using AshAndSilverGame.Rendering;
using AshAndSilverGame.Storage;
using AshAndSilverGame.UI;
using RelixEngine;

namespace AshAndSilverGame.States;

public sealed class CharacterSelectState : IGameState
{
  private const int BorderThickness = 2;
  private const int GlyphBaseWidth = 6;
  private const int GlyphBaseHeight = 7;

  private readonly WorldCharacterStore _store;
  private readonly CharacterAppearanceCatalog _appearanceCatalog;
  private readonly Action<CharacterSaveData, GameStartMode> _onStartWithCharacter;
  private readonly Action<string, string, ulong, GameStartMode, CharacterSaveData?> _onOpenCreateCharacter;
  private readonly Action _onBack;

  private string _worldId = "default_world";
  private string _worldName = "Varsayilan Dunya";
  private ulong _activeSteamId;
  private GameStartMode _pendingMode = GameStartMode.SinglePlayer;

  private List<CharacterSaveData> _characters = [];
  private int _selectedIndex;
  private string? _statusMessage;

  private int _panelX;
  private int _panelY;
  private int _panelWidth = 760;
  private int _panelHeight = 490;

  private readonly List<MenuButton> _slotButtons = [];
  private readonly MenuButton _primaryButton;
  private readonly MenuButton _secondaryButton;
  private readonly MenuButton _backButton;

  public CharacterSelectState(
    WorldCharacterStore store,
    CharacterAppearanceCatalog appearanceCatalog,
    Action<CharacterSaveData, GameStartMode> onStartWithCharacter,
    Action<string, string, ulong, GameStartMode, CharacterSaveData?> onOpenCreateCharacter,
    Action onBack)
  {
    _store = store ?? throw new ArgumentNullException(nameof(store));
    _appearanceCatalog = appearanceCatalog ?? throw new ArgumentNullException(nameof(appearanceCatalog));
    _onStartWithCharacter = onStartWithCharacter ?? throw new ArgumentNullException(nameof(onStartWithCharacter));
    _onOpenCreateCharacter = onOpenCreateCharacter ?? throw new ArgumentNullException(nameof(onOpenCreateCharacter));
    _onBack = onBack ?? throw new ArgumentNullException(nameof(onBack));

    _primaryButton = new MenuButton("KARAKTER OLUSTUR", 0, 0, 250, 46, OnPrimaryAction);
    _secondaryButton = new MenuButton("YENI KARAKTER", 0, 0, 210, 46, OnSecondaryAction);
    _backButton = new MenuButton("GERI", 0, 0, 140, 46, () => _onBack());
  }

  public void Begin(string worldId, string worldName, ulong activeSteamId, GameStartMode mode)
  {
    _worldId = string.IsNullOrWhiteSpace(worldId) ? "default_world" : worldId.Trim();
    _worldName = string.IsNullOrWhiteSpace(worldName) ? _worldId : worldName.Trim();
    _activeSteamId = activeSteamId;
    _pendingMode = mode;
    _statusMessage = null;

    if (_activeSteamId == 0)
    {
      _characters = [];
      _selectedIndex = 0;
      _statusMessage = "STEAM ID BULUNAMADI";
      RebuildSlotButtons();
      return;
    }

    try
    {
      _store.EnsureWorld(_worldId, _worldName, _activeSteamId);
      RefreshCharacters();
    }
    catch (Exception ex)
    {
      _characters = [];
      _selectedIndex = 0;
      _statusMessage = $"KAYIT HATASI: {ex.Message}";
      RebuildSlotButtons();
    }
  }

  public void RefreshCharacters()
  {
    var loaded = _store.LoadCharactersForOwner(_worldId, _activeSteamId);
    _characters = new List<CharacterSaveData>(loaded);

    if (_characters.Count == 0)
    {
      _selectedIndex = 0;
    }
    else if (_selectedIndex >= _characters.Count)
    {
      _selectedIndex = _characters.Count - 1;
    }

    RebuildSlotButtons();
  }

  public void Update(float deltaTime, IActionInput? actions, IGameInput? input = null)
  {
    for (int i = 0; i < _slotButtons.Count; i++)
    {
      _slotButtons[i].Update(input);
    }

    _primaryButton.Update(input);

    if (_characters.Count > 0)
    {
      _secondaryButton.Update(input);
    }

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

    window.QueueText("KARAKTER SEC", _panelX + 28, _panelY + 22, new EngineColor(238, 243, 252, 255), 3);
    window.QueueText($"DUNYA: {_worldName.ToUpperInvariant()}", _panelX + 28, _panelY + 58, new EngineColor(175, 190, 215, 255), 2);

    if (!string.IsNullOrWhiteSpace(_statusMessage))
    {
      window.QueueText(_statusMessage, _panelX + 28, _panelY + 86, new EngineColor(255, 185, 115, 255), 2);
    }

    if (_characters.Count == 0)
    {
      window.QueueText(
        "BU DUNYADA KAYITLI KARAKTERIN YOK.",
        _panelX + 28,
        _panelY + 145,
        new EngineColor(215, 224, 240, 255),
        2);
      window.QueueText(
        "DEVAM ETMEK ICIN YENI KARAKTER OLUSTUR.",
        _panelX + 28,
        _panelY + 175,
        new EngineColor(150, 165, 190, 255),
        2);
    }
    else
    {
      for (int i = 0; i < _slotButtons.Count; i++)
      {
        CharacterSaveData item = _characters[i];
        bool isSelected = i == _selectedIndex;
        string label = $"{(isSelected ? "> " : "  ")}{item.Name}  |  SAC: {item.Appearance.HairStyleId.ToUpperInvariant()}";
        DrawButtonWithLabel(_slotButtons[i], label, window, isSelected);
      }

      CharacterSaveData selected = _characters[_selectedIndex];
      DrawPreviewBox(selected, window);
    }

    string primaryLabel = _characters.Count == 0 ? "KARAKTER OLUSTUR" : "SEC VE BASLA";
    DrawButtonWithLabel(_primaryButton, primaryLabel, window, isSelected: true);

    if (_characters.Count > 0)
    {
      DrawButtonWithLabel(_secondaryButton, "YENI KARAKTER", window, isSelected: false);
    }

    DrawButtonWithLabel(_backButton, "GERI", window, isSelected: false);
  }

  private void DrawPreviewBox(CharacterSaveData selected, IGameWindow window)
  {
    int previewBoxX = _panelX + 490;
    int previewBoxY = _panelY + 106;
    int previewBoxW = 220;
    int previewBoxH = 256;

    window.QueueRectangle(previewBoxX, previewBoxY, previewBoxW, previewBoxH, new EngineColor(15, 19, 27, 255));
    window.QueueRectangle(previewBoxX, previewBoxY, previewBoxW, BorderThickness, new EngineColor(115, 130, 158, 255));
    window.QueueText("ONIZLEME", previewBoxX + 54, previewBoxY + 12, new EngineColor(195, 208, 232, 255), 2);

    int spriteDstX = previewBoxX + ((previewBoxW - 64) / 2);
    int spriteDstY = previewBoxY + 52;

    var hairTint = new EngineColor(
      (byte)selected.Appearance.HairColorRgb.R,
      (byte)selected.Appearance.HairColorRgb.G,
      (byte)selected.Appearance.HairColorRgb.B,
      255);

    string bodyPath = "Assets/Sprites/Player/player_walk.png";
    string hairMaskPath = _appearanceCatalog.ResolveHairMaskPath(selected.Appearance.HairStyleId);

    window.QueueSprite(bodyPath, 0, 0, 16, 32, spriteDstX, spriteDstY, 64, 128, EngineColor.White);

    if (File.Exists(hairMaskPath))
    {
      window.QueueSprite(hairMaskPath, 0, 0, 16, 32, spriteDstX, spriteDstY, 64, 128, hairTint);
    }

    window.QueueText(selected.Name, previewBoxX + 20, previewBoxY + 216, new EngineColor(238, 243, 252, 255), 2);
  }

  private void RebuildSlotButtons()
  {
    _slotButtons.Clear();
    for (int i = 0; i < _characters.Count; i++)
    {
      int index = i;
      _slotButtons.Add(new MenuButton(
        _characters[i].Name,
        0,
        0,
        430,
        52,
        () => _selectedIndex = index));
    }
  }

  private void LayoutControls()
  {
    int listX = _panelX + 28;
    int listY = _panelY + 114;

    for (int i = 0; i < _slotButtons.Count; i++)
    {
      _slotButtons[i].X = listX;
      _slotButtons[i].Y = listY + (i * 62);
    }

    _backButton.X = _panelX + 28;
    _backButton.Y = _panelY + _panelHeight - 70;

    if (_characters.Count == 0)
    {
      _primaryButton.X = _panelX + _panelWidth - 278;
      _primaryButton.Y = _panelY + _panelHeight - 70;
    }
    else
    {
      _secondaryButton.X = _panelX + 210;
      _secondaryButton.Y = _panelY + _panelHeight - 70;

      _primaryButton.X = _panelX + _panelWidth - 278;
      _primaryButton.Y = _panelY + _panelHeight - 70;
    }
  }

  private void OnPrimaryAction()
  {
    if (_characters.Count == 0)
    {
      _onOpenCreateCharacter(_worldId, _worldName, _activeSteamId, _pendingMode, null);
      return;
    }

    _onStartWithCharacter(_characters[_selectedIndex], _pendingMode);
  }

  private void OnSecondaryAction()
  {
    CharacterSaveData? existing = _characters.Count > 0 ? _characters[_selectedIndex] : null;
    _onOpenCreateCharacter(_worldId, _worldName, _activeSteamId, _pendingMode, existing);
  }

  private static void DrawButtonWithLabel(MenuButton button, string label, IGameWindow window, bool isSelected)
  {
    EngineColor fill = button.IsHovered || isSelected
      ? new EngineColor(48, 58, 80, 255)
      : new EngineColor(30, 36, 50, 255);
    EngineColor border = button.IsHovered || isSelected
      ? new EngineColor(225, 234, 250, 255)
      : new EngineColor(126, 138, 160, 255);

    window.QueueRectangle(button.X, button.Y, button.Width, button.Height, border);
    window.QueueRectangle(
      button.X + BorderThickness,
      button.Y + BorderThickness,
      button.Width - (BorderThickness * 2),
      button.Height - (BorderThickness * 2),
      fill);

    int textWidth = label.Length * GlyphBaseWidth * 2;
    int textX = button.X + Math.Max(12, (button.Width - textWidth) / 2);
    int textY = button.Y + ((button.Height - (GlyphBaseHeight * 2)) / 2);
    window.QueueText(label, textX, textY, new EngineColor(240, 245, 255, 255), 2);
  }
}