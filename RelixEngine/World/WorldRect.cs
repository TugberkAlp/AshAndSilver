namespace RelixEngine.World
{
  public readonly struct WorldRect
  {
    public float X { get; }
    public float Y { get; }
    public float Width { get; }
    public float Height { get; }

    public float Right => X + Width;
    public float Bottom => Y + Height;

    public WorldRect(float x, float y, float width, float height)
    {
      X = x;
      Y = y;
      Width = width;
      Height = height;
    }

    public bool Intersects(WorldRect other)
    {
      return Right > other.X &&
                   X < other.Right &&
                   Bottom > other.Y &&
                   Y < other.Bottom;
    }
  }
}