using RelixEngine;

namespace AshAndSilverGame.Entities;

public class Player : Entity
{
  private const float DefaultTilesPerSecond = 5f;
  private const float ZeroAxisValue = 0f;
  private const float UnitStep = 1f;
  private const int PlayerSpriteFrameWidth = 16;
  private const int PlayerSpriteFrameHeight = 32;

  public Player(int id, float x, float y,
                float baseSpeed = DefaultTilesPerSecond * AshAndSilver.DefaultTileSize,
                ColliderProfile colliderProfile = ColliderProfile.Adult,
                float? customColliderWidth = null,
                float? customColliderHeight = null)
                : base(
                    id,
                    x,
                    y,
                    baseSpeed,
                    colliderProfile: colliderProfile,
                    customColliderWidth: customColliderWidth,
                    customColliderHeight: customColliderHeight,
                    spriteFrameWidth: PlayerSpriteFrameWidth,
                    spriteFrameHeight: PlayerSpriteFrameHeight)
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