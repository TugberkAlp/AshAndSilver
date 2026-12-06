namespace AshAndSilverGame.Rendering;

public sealed class Camera
{
  private const float ZeroWorldCoord = 0f;
  private const float CenterFactor = 0.5f;
  private const float MinRenderScale = 0.0001f;

  public float X { get; private set; }
  public float Y { get; private set; }

  public void Follow(
    float targetX,
    float targetY,
    int viewportWidth,
    int viewportHeight,
    float mapWorldWidth,
    float mapWorldHeight,
    float renderScale)
  {
    float safeScale = renderScale > MinRenderScale ? renderScale : MinRenderScale;
    float visibleWorldWidth = viewportWidth / safeScale;
    float visibleWorldHeight = viewportHeight / safeScale;

    X = CalculateAxisPosition(targetX, visibleWorldWidth, mapWorldWidth);
    Y = CalculateAxisPosition(targetY, visibleWorldHeight, mapWorldHeight);
  }

  private static float CalculateAxisPosition(
    float targetCenter,
    float visibleWorldSize,
    float mapWorldSize)
  {
    if (mapWorldSize <= visibleWorldSize)
    {
      return (mapWorldSize - visibleWorldSize) * CenterFactor;
    }

    float desired = targetCenter - (visibleWorldSize * CenterFactor);
    float maxOffset = mapWorldSize - visibleWorldSize;
    return Math.Clamp(desired, ZeroWorldCoord, maxOffset);
  }
}