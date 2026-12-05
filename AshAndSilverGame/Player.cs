using RelixEngine;

namespace AshAndSilverGame;

public class Player
{
  public int Id { get; }
  public float X { get; set; }
  public float Y { get; set; }
  public float Speed { get; set; }
  public EngineColor Color { get; set; }

  public Player(int id, float x, float y, EngineColor color, float speed = 200f)
  {
    Id = id;
    X = x;
    Y = y;
    Speed = speed;
    Color = color;
  }

  public void Update(float deltaTime, IActionInput actions)
  {
    if(actions.IsActionDown(GameAction.MoveLeft))
    {
      X -= Speed * deltaTime;
    }
    if(actions.IsActionDown(GameAction.MoveRight))
    {
      X += Speed * deltaTime;
    }
    if(actions.IsActionDown(GameAction.MoveUp))
    {
      Y -= Speed * deltaTime;
    }
    if(actions.IsActionDown(GameAction.MoveDown))
    {
      Y += Speed * deltaTime;
    }
  }
}