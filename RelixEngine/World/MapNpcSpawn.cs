namespace RelixEngine.World
{
  public readonly struct MapNpcSpawn
  {
    public string NpcKey { get; }
    public string DisplayName { get; }
    public string SpritePath { get; }
    public float X { get; }
    public float Y { get; }
    public string? Facing { get; }
    public float Speed { get; }
    public string? ColliderProfile { get; }

    public MapNpcSpawn(
      string npcKey,
      string displayName,
      string spritePath,
      float x,
      float y,
      string? facing = null,
      float speed = 0f,
      string? colliderProfile = null)
    {
      NpcKey = npcKey;
      DisplayName = displayName;
      SpritePath = spritePath;
      X = x;
      Y = y;
      Facing = facing;
      Speed = speed;
      ColliderProfile = colliderProfile;
    }
  }
}