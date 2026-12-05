using RelixEngine;

namespace AshAndSilverGame;

public enum FacingDirection
{
  Up,
  Down,
  Left,
  Right
}

public class Player
{
  private const float DefaultTilesPerSecond = 5f;
  private const float DefaultBonusSpeed = 0f;
  public int Id { get; }
  public float X { get; set; }
  public float Y { get; set; }
  public float BaseSpeed { get; set; }
  public float BonusSpeed { get; private set; }
  public float CurrentSpeed => BaseSpeed + BonusSpeed;
  public EngineColor Color { get; set; }
  public FacingDirection Direction { get; set; } = FacingDirection.Down;
  public bool IsMoving { get; private set; }

  public Player(int id, float x, float y, EngineColor color, 
  float baseSpeed = DefaultTilesPerSecond * AshAndSilver.DefaultTileSize)
  {
    Id = id;
    X = x;
    Y = y;
    BaseSpeed = baseSpeed;
    BonusSpeed = DefaultBonusSpeed;
    Color = color;
  }

  public void AddSpeedBonus(float amount)
  {
    BonusSpeed += amount;
  }

  public void RemoveSpeedBonus(float amount)
  {
    BonusSpeed = MathF.Max(DefaultBonusSpeed, BonusSpeed - amount);
  }

  public void Update(float deltaTime, IActionInput actions)
  {
    float moveX = 0f;
    float moveY = 0f;
    if (actions.IsActionDown(GameAction.MoveLeft))
    {
      moveX -= 1f;
    }
    if (actions.IsActionDown(GameAction.MoveRight))
    {
      moveX += 1f;
    }
    if (actions.IsActionDown(GameAction.MoveUp))
    {
      moveY -= 1f;
    }
    if (actions.IsActionDown(GameAction.MoveDown))
    {
      moveY += 1f;
    }
    bool hasMoveInput = moveX != 0f || moveY != 0f;
    IsMoving = hasMoveInput;

    if (!hasMoveInput)
    {
      return;
    }

    UpdateFacingDirection(moveX, moveY);

    float length = MathF.Sqrt(moveX * moveX + moveY * moveY);
    float normalizedX = moveX / length;
    float normalizedY = moveY / length;

    X += normalizedX * CurrentSpeed * deltaTime;
    Y += normalizedY * CurrentSpeed * deltaTime;
  }
  private void UpdateFacingDirection(float moveX, float moveY)
  {
    if (MathF.Abs(moveX) >= MathF.Abs(moveY))
    {
      Direction = moveX < 0f ? FacingDirection.Left : FacingDirection.Right;
    }
    else
    {
      Direction = moveY < 0f ? FacingDirection.Up : FacingDirection.Down;
    }
  }
}