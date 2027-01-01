namespace AshAndSilverGame.Models;

public sealed class CharacterSaveData
{
  public int SchemaVersion { get; set; } = 1;
  public string WorldId { get; set; } = string.Empty;
  public ulong OwnerSteamId { get; set; }
  public string Name { get; set; } = string.Empty;

  // Mevcut görünüm modelini (HairStyleId, HairColorRgb) buraya bağla
  public CharacterProfile Appearance { get; set; } = new();

  // İleride doldurulacak alanlar (şimdilik varsayılan/boş)
  public WorldPositionSave Position { get; set; } = new();
  public List<string> InventorySlots { get; set; } = [];
  public Dictionary<string, int> Skills { get; set; } = [];
  public Dictionary<string, int> Relationships { get; set; } = [];
}