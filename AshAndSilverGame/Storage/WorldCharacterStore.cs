namespace AshAndSilverGame.Storage;

using AshAndSilverGame.Models;
using System.IO;
using System.Text.Json;

public sealed class WorldCharacterStore
{
  private readonly string _savesRoot;
  private readonly JsonSerializerOptions _jsonOptions = new()
  {
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
  };

  public WorldCharacterStore(string? savesRoot = null)
  {
    _savesRoot = string.IsNullOrWhiteSpace(savesRoot)
      ? Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
          "AshAndSilver",
          "Saves")
      : savesRoot;
  }

  public string GetWorldDirectory(string worldId)
  {
    if (string.IsNullOrWhiteSpace(worldId))
    {
      throw new ArgumentException("World ID cannot be null or whitespace.", nameof(worldId));
    }

    if (worldId.Contains("..") || worldId.Contains('/') || worldId.Contains('\\'))
    {
      throw new ArgumentException("World ID contains invalid path characters.", nameof(worldId));
    }

    try
    {
      var worldDir = Path.Combine(_savesRoot, "Worlds", worldId);
      Directory.CreateDirectory(worldDir);
      return worldDir;
    }
    catch (Exception ex)
    {
      throw new InvalidOperationException($"Failed to get or create world directory for worldId '{worldId}'.", ex);
    }
  }

  public string GetPlayerSavePath(string worldId, ulong ownerSteamId)
  {
    if (ownerSteamId == 0)
    {
      throw new ArgumentException("Owner Steam ID cannot be zero.", nameof(ownerSteamId));
    }

    var worldDir = GetWorldDirectory(worldId);
    var playersDir = Path.Combine(worldDir, "Players");
    return Path.Combine(playersDir, $"steam_{ownerSteamId}.json");
  }

  public WorldSave EnsureWorld(string worldId, string worldName, ulong hostSteamId)
  {
    var worldDir = GetWorldDirectory(worldId);
    var worldFilePath = Path.Combine(worldDir, "world.json");

    if (!File.Exists(worldFilePath))
    {
      var worldSave = new WorldSave
      {
        WorldId = worldId,
        WorldName = string.IsNullOrWhiteSpace(worldName) ? worldId : worldName.Trim(),
        HostSteamId = hostSteamId,
        CreatedAtUtc = DateTime.UtcNow,
        SchemaVersion = 1
      };

      var json = JsonSerializer.Serialize(worldSave, _jsonOptions);
      WriteJsonAtomic(worldFilePath, json);
      return worldSave;
    }

    var existingJson = File.ReadAllText(worldFilePath);
    return JsonSerializer.Deserialize<WorldSave>(existingJson, _jsonOptions)
      ?? throw new InvalidOperationException("Failed to deserialize existing world save.");
  }

  public IReadOnlyList<CharacterSaveData> LoadCharactersForOwner(string worldId, ulong activeSteamId)
  {
    if (activeSteamId == 0)
    {
      throw new ArgumentException("Active Steam ID cannot be zero.", nameof(activeSteamId));
    }

    var playersDir = Path.Combine(GetWorldDirectory(worldId), "Players");
    if (!Directory.Exists(playersDir))
    {
      return Array.Empty<CharacterSaveData>();
    }

    var results = new List<CharacterSaveData>();

    foreach (var filePath in Directory.EnumerateFiles(playersDir, "steam_*.json", SearchOption.TopDirectoryOnly))
    {
      try
      {
        var json = File.ReadAllText(filePath);
        var data = JsonSerializer.Deserialize<CharacterSaveData>(json, _jsonOptions);

        if (data is null)
        {
          continue;
        }

        // Dünya ve SteamID64 izolasyonu: başka dünyaya veya başka hesaba ait dosyayı listeye alma
        if (!string.Equals(data.WorldId, worldId, StringComparison.Ordinal) ||
            data.OwnerSteamId != activeSteamId)
        {
          continue;
        }

        results.Add(data);
      }
      catch (JsonException)
      {
        // Bozuk tek bir save dosyası tüm listeyi çökertmesin
      }
      catch (IOException)
      {
        // Dosya o an kilitliyse atla
      }
    }

    return results;
  }

  public void SaveCharacter(CharacterSaveData data)
  {
    ArgumentNullException.ThrowIfNull(data);

    if (string.IsNullOrWhiteSpace(data.WorldId))
    {
      throw new ArgumentException("Character WorldId cannot be null or whitespace.", nameof(data));
    }

    if (data.OwnerSteamId == 0)
    {
      throw new ArgumentException("Character OwnerSteamId cannot be zero.", nameof(data));
    }

    var normalizedName = data.Name?.Trim() ?? string.Empty;
    if (string.IsNullOrWhiteSpace(normalizedName))
    {
      throw new ArgumentException("Character name cannot be empty.", nameof(data));
    }

    data.WorldId = data.WorldId.Trim();
    data.Name = normalizedName;
    data.SchemaVersion = data.SchemaVersion <= 0 ? 1 : data.SchemaVersion;
    data.Appearance ??= new CharacterProfile();
    data.Position ??= new WorldPositionSave();
    data.InventorySlots ??= [];
    data.Skills ??= [];
    data.Relationships ??= [];

    var targetPath = GetPlayerSavePath(data.WorldId, data.OwnerSteamId);
    var json = JsonSerializer.Serialize(data, _jsonOptions);
    WriteJsonAtomic(targetPath, json);
  }

  private static void WriteJsonAtomic(string targetPath, string json)
  {
    var directory = Path.GetDirectoryName(targetPath)
      ?? throw new InvalidOperationException("Target directory could not be resolved.");

    Directory.CreateDirectory(directory);

    var tempPath = Path.Combine(
      directory,
      $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");

    try
    {
      File.WriteAllText(tempPath, json);
      File.Move(tempPath, targetPath, overwrite: true);
    }
    catch
    {
      try
      {
        if (File.Exists(tempPath))
        {
          File.Delete(tempPath);
        }
      }
      catch
      {
        // Temizlik hatasını yut, asıl hatayı yukarı fırlat
      }

      throw;
    }
  }
}