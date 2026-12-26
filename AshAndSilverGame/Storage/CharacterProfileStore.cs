using System.Text.Json;
using AshAndSilverGame.Models;

namespace AshAndSilverGame.Storage;

public sealed class CharacterProfileStore
{
  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    WriteIndented = true
  };

  private readonly string _profilesDirectory;

  public CharacterProfileStore(string? baseDirectory = null)
  {
    string root = baseDirectory ?? AppContext.BaseDirectory;
    _profilesDirectory = Path.Combine(root, "profiles");
    Directory.CreateDirectory(_profilesDirectory);
  }

  public string GetProfilePath(string profileId)
  {
    string safeId = string.Concat(profileId.Where(char.IsLetterOrDigit));
    if (string.IsNullOrWhiteSpace(safeId))
      safeId = "default";

    return Path.Combine(_profilesDirectory, $"character_{safeId}.json");
  }

  public void Save(CharacterProfile profile)
  {
    profile.Normalize();
    string path = GetProfilePath(profile.Id);
    string json = JsonSerializer.Serialize(profile, JsonOptions);
    File.WriteAllText(path, json);
  }

  public CharacterProfile LoadOrCreateDefault(string profileId = "default")
  {
    string path = GetProfilePath(profileId);
    if (!File.Exists(path))
    {
      var created = new CharacterProfile { Id = profileId };
      Save(created);
      return created;
    }

    string json = File.ReadAllText(path);
    var loaded = JsonSerializer.Deserialize<CharacterProfile>(json, JsonOptions) ?? new CharacterProfile { Id = profileId };
    loaded.Id = profileId;
    loaded.Normalize();
    return loaded;
  }

  public IReadOnlyList<CharacterProfile> LoadAll()
  {
    if (!Directory.Exists(_profilesDirectory))
      return Array.Empty<CharacterProfile>();

    var list = new List<CharacterProfile>();
    foreach (string file in Directory.GetFiles(_profilesDirectory, "character_*.json"))
    {
      try
      {
        string json = File.ReadAllText(file);
        var profile = JsonSerializer.Deserialize<CharacterProfile>(json, JsonOptions);
        if (profile is null)
          continue;

        profile.Normalize();
        list.Add(profile);
      }
      catch
      {
        // Bozuk profil dosyası diğer profilleri engellemesin.
      }
    }

    return list;
  }
}