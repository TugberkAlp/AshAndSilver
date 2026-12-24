using RelixEngine.World;

namespace AshAndSilverGame.Entities;

public enum FacingDirection
{
  Up,
  Down,
  Left,
  Right
}

public enum ColliderProfile
{
  Adult,
  Child,
  Large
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
  private const int MinValidFrameSize = 1;

  private const float AdultColliderWidth = 12f;
  private const float AdultColliderHeight = 8f;
  private const float ChildColliderWidth = 8f;
  private const float ChildColliderHeight = 6f;
  private const float LargeColliderWidth = 24f;
  private const float LargeColliderHeight = 16f;
  private const int DefaultSpriteFrameWidth = 32;
  private const int DefaultSpriteFrameHeight = 32;

  private const float IdleBreathSpeed = 2.5f;
  private const float InitialBreathPhase = 0f;
  private const float MinBreathAmount = 0f;
  private const float BreathWaveScale = 0.5f;
  private const float BreathWaveOffset = 0.5f;

  private const float NetworkSnapDistanceThreshold = 64f;
  private const float NetworkLerpSpeed = 22f;

  private readonly int _frameCount;
  private float _animationTimer;
  private float _breathPhase;

  public int Id { get; }
  public float X { get; set; }
  public float Y { get; set; }
  public float BaseSpeed { get; set; }
  public float BonusSpeed { get; private set; }
  public float CurrentSpeed => BaseSpeed + BonusSpeed;
  public FacingDirection Direction { get; set; } = FacingDirection.Down;
  public bool IsMoving { get; protected set; }
  public int AnimationFrame { get; protected set; }
  public int SpriteFrameWidth { get; protected set; }
  public int SpriteFrameHeight { get; protected set; }
  public float BreathAmount { get; private set; }

  public virtual bool BlocksMovement => true;
  public float ColliderWidth { get; protected set; }
  public float ColliderHeight { get; protected set; }

  protected Entity(
    int id,
    float x,
    float y,
    float baseSpeed,
    int frameCount = DefaultFrameCount,
    ColliderProfile colliderProfile = ColliderProfile.Adult,
    float? customColliderWidth = null,
    float? customColliderHeight = null,
    int? spriteFrameWidth = null,
    int? spriteFrameHeight = null)
  {
    Id = id;
    X = x;
    Y = y;
    BaseSpeed = baseSpeed;
    BonusSpeed = DefaultBonusSpeed;
    _frameCount = frameCount >= MinValidFrameSize ? frameCount : DefaultFrameCount;
    AnimationFrame = InitialFrameIndex;
    _animationTimer = InitialAnimationTimer;
    _breathPhase = InitialBreathPhase;
    BreathAmount = MinBreathAmount;

    SpriteFrameWidth = spriteFrameWidth is >= MinValidFrameSize
      ? spriteFrameWidth.Value
      : DefaultSpriteFrameWidth;

    SpriteFrameHeight = spriteFrameHeight is >= MinValidFrameSize
      ? spriteFrameHeight.Value
      : DefaultSpriteFrameHeight;

    ApplyColliderProfile(colliderProfile, customColliderWidth, customColliderHeight);
  }

  public WorldRect GetCollisionBox()
  {
    return new WorldRect(X, Y, ColliderWidth, ColliderHeight);
  }

  public void ResetAnimation()
  {
    AnimationFrame = InitialFrameIndex;
    _animationTimer = InitialAnimationTimer;
    ResetBreathState();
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
      _animationTimer = InitialAnimationTimer;
      UpdateIdleAnimation(deltaTime);
      return;
    }

    if (!IsMoving)
    {
      AnimationFrame = InitialFrameIndex;
      _animationTimer = InitialAnimationTimer;
    }

    ResetBreathState();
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

  protected void UpdateIdleAnimation(float deltaTime)
  {
    AnimationFrame = InitialFrameIndex;
    _breathPhase += IdleBreathSpeed * deltaTime;
    BreathAmount = (MathF.Sin(_breathPhase) * BreathWaveScale) + BreathWaveOffset;
  }

  private void ResetBreathState()
  {
    _breathPhase = InitialBreathPhase;
    BreathAmount = MinBreathAmount;
  }

  private void ApplyColliderProfile(
    ColliderProfile profile,
    float? customWidth,
    float? customHeight)
  {
    (float defaultWidth, float defaultHeight) = profile switch
    {
      ColliderProfile.Child => (ChildColliderWidth, ChildColliderHeight),
      ColliderProfile.Large => (LargeColliderWidth, LargeColliderHeight),
      _ => (AdultColliderWidth, AdultColliderHeight)
    };

    ColliderWidth = customWidth ?? defaultWidth;
    ColliderHeight = customHeight ?? defaultHeight;
  }

  public void ApplyNetworkMovement(float moveX, float moveY, float deltaTime)
  {
    ApplyMovement(moveX, moveY, deltaTime);
  }

  public void SetNetworkPose(
    float x,
    float y,
    FacingDirection facing,
    bool isMoving,
    float deltaTime = 0f,
    bool snapPosition = false)
  {
    float prevX = X;
    float prevY = Y;

    float dx = x - X;
    float dy = y - Y;
    float distSq = (dx * dx) + (dy * dy);
    float snapSq = NetworkSnapDistanceThreshold * NetworkSnapDistanceThreshold;

    if (snapPosition || deltaTime <= 0f || distSq >= snapSq)
    {
      X = x;
      Y = y;
    }
    else
    {
      float t = Math.Clamp(deltaTime * NetworkLerpSpeed, 0f, 1f);
      X += dx * t;
      Y += dy * t;
    }

    Direction = facing;
    IsMoving = isMoving;

    if (!isMoving)
    {
      _animationTimer = InitialAnimationTimer;
      if (deltaTime > 0f)
      {
        UpdateIdleAnimation(deltaTime);
      }
      return;
    }

    ResetBreathState();

    float movedDistance = MathF.Sqrt(((X - prevX) * (X - prevX)) + ((Y - prevY) * (Y - prevY)));
    if (movedDistance > MinVectorLength)
    {
      _animationTimer += movedDistance;
      while (_animationTimer >= StrideDistance)
      {
        _animationTimer -= StrideDistance;
        AnimationFrame = (AnimationFrame + 1) % _frameCount;
      }
    }
    else if (deltaTime > 0f)
    {
      UpdateWalkAnimation(deltaTime);
    }
  }
}