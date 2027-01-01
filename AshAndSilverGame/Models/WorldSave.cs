namespace AshAndSilverGame.Models;

public sealed class WorldSave
{
  public int SchemaVersion { get; set; } = 1;
  public string WorldId { get; set; } = string.Empty;
  public string WorldName { get; set; } = string.Empty;
  public ulong HostSteamId { get; set; }
  public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class WorldPositionSave
{
  public string MapId { get; set; } = "default";
  public string? MapKey { get; set; }
  public float X { get; set; }
  public float Y { get; set; }
  public string? Facing { get; set; }
}