namespace RelixEngine.World
{
  public readonly struct MapPortal
  {
    public WorldRect Bounds { get; }
    public string TargetMap { get; }
    public float SpawnX { get; }
    public float SpawnY { get; }

    public MapPortal(WorldRect bounds, string targetMap, float spawnX, float spawnY)
    {
      Bounds = bounds;
      TargetMap = targetMap;
      SpawnX = spawnX;
      SpawnY = spawnY;
    }
  }
}