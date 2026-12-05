using System.Collections.Generic;
using RelixEngine.World;

namespace AshAndSilver.World
{
  public sealed class CollisionChecker
  {
    private readonly IReadOnlyList<WorldRect> _colliders;

    public CollisionChecker(IReadOnlyList<WorldRect> colliders)
    {
      _colliders = colliders;
    }

    public bool CanMoveTo(float x, float y, float width, float height)
    {
      if (_colliders == null)
      {
        return true;
      }

      var candidateRect = new WorldRect(x, y, width, height);

      foreach (WorldRect collider in _colliders)
      {
        if (candidateRect.Intersects(collider))
        {
          return false;
        }
      }

      return true;
    }

    public void MoveWithSlide(
        ref float x,
        ref float y,
        float width,
        float height,
        float deltaX,
        float deltaY)
    {
      if (deltaX != 0f)
      {
        float nextX = x + deltaX;
        if (CanMoveTo(nextX, y, width, height))
        {
          x = nextX;
        }
      }

      if (deltaY != 0f)
      {
        float nextY = y + deltaY;
        if (CanMoveTo(x, nextY, width, height))
        {
          y = nextY;
        }
      }
    }
  }
}