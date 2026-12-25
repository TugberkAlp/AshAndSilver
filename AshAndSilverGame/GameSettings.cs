using System.Text.Json;

namespace AshAndSilverGame;

public sealed class GameSettings
{
  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    WriteIndented = true
  };

  public bool Fullscreen { get; set; }
  public bool ShowNetHud { get; set; } = true;

  public static GameSettings Load(string path)
  {
    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
    {
      return new GameSettings();
    }

    try
    {
      string json = File.ReadAllText(path);
      GameSettings? loaded = JsonSerializer.Deserialize<GameSettings>(json);
      return loaded ?? new GameSettings();
    }
    catch
    {
      return new GameSettings();
    }
  }
  public void Save(string path)
  {
    if(string.IsNullOrWhiteSpace(path))
    {
      return;
    }

    try
    {
      string? directory = Path.GetDirectoryName(path);
      if(!string.IsNullOrWhiteSpace(directory))
      {
        Directory.CreateDirectory(directory);
      }
      string json = JsonSerializer.Serialize(this, JsonOptions);
      File.WriteAllText(path, json);
    }
    catch
    {
    }
  }
}