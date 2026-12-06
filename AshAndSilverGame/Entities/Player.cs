using RelixEngine;

namespace AshAndSilverGame.Entities;

public class Player : Entity
{
  private const float DefaultTilesPerSecond = 5f;
  private const float ZeroAxisValue = 0f;
  private const float UnitStep = 1f;

  public Player(int id, float x, float y,
                float baseSpeed = DefaultTilesPerSecond * AshAndSilver.DefaultTileSize)
                : base(id, x, y, baseSpeed)
  {
  }

  public void Update(float deltaTime, IActionInput actions)
  {
    float moveX = ZeroAxisValue;
    float moveY = ZeroAxisValue;
    if (actions.IsActionDown(GameAction.MoveLeft))
    {
      moveX -= UnitStep;
    }
    if (actions.IsActionDown(GameAction.MoveRight))
    {
      moveX += UnitStep;
    }
    if (actions.IsActionDown(GameAction.MoveUp))
    {
      moveY -= UnitStep;
    }
    if (actions.IsActionDown(GameAction.MoveDown))
    {
      moveY += UnitStep;
    }
    ApplyMovement(moveX, moveY, deltaTime);
  }
}