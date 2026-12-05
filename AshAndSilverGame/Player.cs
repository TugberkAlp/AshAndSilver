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
  private const float DefaultMoveSpeed = 80f;

  public int Id { get; }
  public float X { get; set; }
  public float Y { get; set; }
  public float Speed { get; set; }
  public EngineColor Color { get; set; }
  public FacingDirection Direction { get; set; } = FacingDirection.Down;
  public bool IsMoving { get; private set; }

  public Player(int id, float x, float y, EngineColor color, float speed = DefaultMoveSpeed)
  {
    Id = id;
    X = x;
    Y = y;
    Speed = speed;
    Color = color;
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

    X += normalizedX * Speed * deltaTime;
    Y += normalizedY * Speed * deltaTime;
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