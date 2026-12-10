using System.Collections.Generic;
using RelixEngine.World;

namespace AshAndSilver.World
{
  public sealed class CollisionChecker
  {
    private const float ZeroDelta = 0f;

    private readonly IReadOnlyList<WorldRect> _colliders;

    public CollisionChecker(IReadOnlyList<WorldRect> colliders)
    {
      _colliders = colliders;
    }

    public bool CanMoveTo(
      float x,
      float y,
      float width,
      float height,
      IEnumerable<WorldRect>? extraColliders = null)
    {
      var candidateRect = new WorldRect(x, y, width, height);

      if (_colliders != null)
      {
        foreach (WorldRect collider in _colliders)
        {
          if (candidateRect.Intersects(collider))
          {
            return false;
          }
        }
      }

      if (extraColliders != null)
      {
        foreach (WorldRect extraCollider in extraColliders)
        {
          if (candidateRect.Intersects(extraCollider))
          {
            return false;
          }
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
      float deltaY,
      IEnumerable<WorldRect>? extraColliders = null)
    {
      if (deltaX != ZeroDelta)
      {
        float nextX = x + deltaX;
        if (CanMoveTo(nextX, y, width, height, extraColliders))
        {
          x = nextX;
        }
      }

      if (deltaY != ZeroDelta)
      {
        float nextY = y + deltaY;
        if (CanMoveTo(x, nextY, width, height, extraColliders))
        {
          y = nextY;
        }
      }
    }
  }
}