namespace AshAndSilverGame.Entities;

public enum FacingDirection
{
  Up,
  Down,
  Left,
  Right
}

public abstract class Entity
{
  private const float DefaultBonusSpeed = 0f;
  private const float StrideDistance = 20f;
  private const int DefaultFrameCount = 2;
  private const int InitialFrameIndex = 0;
  private const float InitialAnimationTimer = 0f;
  private const float ZeroInputThreshold = 0f;
  private const float MinVectorLength = 0.0001f;

  private readonly int _frameCount;
  private float _animationTimer;

  public int Id { get; }
  public float X { get; set; }
  public float Y { get; set; }
  public float BaseSpeed { get; set; }
  public float BonusSpeed { get; private set; }
  public float CurrentSpeed => BaseSpeed + BonusSpeed;
  public FacingDirection Direction { get; set; } = FacingDirection.Down;
  public bool IsMoving { get; protected set; }
  public int AnimationFrame { get; protected set; }

  protected Entity(int id, float x, float y, float baseSpeed, int frameCount = DefaultFrameCount)
  {
    Id = id;
    X = x;
    Y = y;
    BaseSpeed = baseSpeed;
    BonusSpeed = DefaultBonusSpeed;
    _frameCount = frameCount > 0 ? frameCount : DefaultFrameCount;
    AnimationFrame = InitialFrameIndex;
    _animationTimer = InitialAnimationTimer;
  }

  public void ResetAnimation()
  {
    AnimationFrame = InitialFrameIndex;
    _animationTimer = InitialAnimationTimer;
  }

  public void AddSpeedBonus(float amount)
  {
    BonusSpeed += amount;
  }

  public void RemoveSpeedBonus(float amount)
  {
    BonusSpeed = MathF.Max(DefaultBonusSpeed, BonusSpeed - amount);
  }

  protected void ApplyMovement(float moveX, float moveY, float deltaTime)
  {
    float absX = MathF.Abs(moveX);
    float absY = MathF.Abs(moveY);
    bool hasMoveInput = absX > ZeroInputThreshold || absY > ZeroInputThreshold;

    if (!hasMoveInput)
    {
      IsMoving = false;
      ResetAnimation();
      return;
    }

    IsMoving = true;
    UpdateFacingDirection(moveX, moveY);

    float length = MathF.Sqrt(moveX * moveX + moveY * moveY);
    if (length > MinVectorLength)
    {
      float normalizedX = moveX / length;
      float normalizedY = moveY / length;

      X += normalizedX * CurrentSpeed * deltaTime;
      Y += normalizedY * CurrentSpeed * deltaTime;
    }

    UpdateWalkAnimation(deltaTime);
  }

  protected void UpdateFacingDirection(float moveX, float moveY)
  {
    if (MathF.Abs(moveX) >= MathF.Abs(moveY))
    {
      Direction = moveX < ZeroInputThreshold ? FacingDirection.Left : FacingDirection.Right;
    }
    else
    {
      Direction = moveY < ZeroInputThreshold ? FacingDirection.Up : FacingDirection.Down;
    }
  }

  protected void UpdateWalkAnimation(float deltaTime)
  {
    _animationTimer += CurrentSpeed * deltaTime;

    while (_animationTimer >= StrideDistance)
    {
      _animationTimer -= StrideDistance;
      AnimationFrame = (AnimationFrame + 1) % _frameCount;
    }
  }
}