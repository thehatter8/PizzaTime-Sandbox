using System;
using Sandbox;

public sealed class WallJumpSlide : Component
{
	internal const string WallrideAction = "Attack2";
	private const float WallContactGrace = 0.1f;

	[Property] public PlayerController Controller { get; set; }
	[Property] public float WallJumpVelocityMultiplier { get; set; } = 400f;
	[Property] public float WallJumpUpVelocity { get; set; } = 300f;
	[Property] public float WallJumpPushOffSpeed { get; set; } = 220f;
	[Property] public int MaxWallJumps { get; set; } = 5;
	[Property] public float AirRegenDelay { get; set; } = 0.3f;
	[Property] public float WallSlideDistance { get; set; } = 10f;
	[Property] public float SlideDownSpeed { get; set; } = 60f;
	[Property] public float SlideAcceleration { get; set; } = 40f;
	public bool IsWallSliding { get; private set; }
	[Property] public float Stamina { get; private set; } = 100f;
	[Property] public float MaxStamina { get; set; } = 100f;
	[Property] public float StaminaDrainPerSecond { get; set; } = 60f;
	[Property] public float StaminaRegenPerSecond { get; set; } = 15f;

	private Rigidbody _rigidBody;
	private float _currentSlideZ;
	private Vector3 _lastWallNormal;
	private Vector3 _lastWallContactPosition;
	private float _wallContactRemaining;
	private bool _mustTouchGroundForRegen;
	private float _airRegenDelayTimer;
	private int _wallJumpCount;
	private bool _mustTouchGroundForWallJumpReset;
	private float _wallJumpAirResetTimer;
	private bool _wallJumpRequested;
	private float _wallJumpReleaseTimer;
	[Property] public float WallJumpReleaseDuration { get; set; } = 0.15f;
	protected override void OnStart()
	{
		if ( Controller == null )
			Controller = Components.Get<PlayerController>( FindMode.InSelf );
		_rigidBody = Components.Get<Rigidbody>( FindMode.InSelf );
		Stamina = MaxStamina;
	}
	protected override void OnUpdate()
	{
		if ( IsProxy || !Controller.IsValid() || !_rigidBody.IsValid() ) return;
		if ( Input.Pressed( "Jump" ) && CanUseWallJumpInput() )
			_wallJumpRequested = true;
	}
	protected override void OnFixedUpdate()
	{
		if ( IsProxy || !Controller.IsValid() || !_rigidBody.IsValid() ) return;

		var jumpRequested = _wallJumpRequested;
		_wallJumpRequested = false;
		_wallJumpReleaseTimer = Math.Max( 0f, _wallJumpReleaseTimer - Time.Delta );
		_wallContactRemaining = Math.Max( 0f, _wallContactRemaining - Time.Delta );

		if ( Controller.IsOnGround )
		{
			StopSlide( pushAway: false );
			ClearWallContact();
			_wallJumpReleaseTimer = 0f;
			_mustTouchGroundForRegen = false;
			_airRegenDelayTimer = 0f;
			_wallJumpCount = 0;
			_mustTouchGroundForWallJumpReset = false;
			_wallJumpAirResetTimer = 0f;
			RegenStamina();
			return;
		}

		AdvanceAirTimers();
		RegenStamina();
		if ( !Controller.IsAirborne )
		{
			StopSlide( pushAway: false );
			ClearWallContact();
			return;
		}
		if ( _wallJumpReleaseTimer > 0f ) return;

		var wall = Stamina > 0f && Input.Down( WallrideAction ) ? FindWall() : default;
		if ( wall.Hit )
		{
			_lastWallNormal = wall.Normal;
			_lastWallContactPosition = WorldPosition;
			_wallContactRemaining = WallContactGrace;
			if ( !IsWallSliding )
			{
				IsWallSliding = true;
				_currentSlideZ = 0f;
				Stamina = Math.Max( 0f, Stamina - 10f );
			}
		}

		if ( jumpRequested && CanUseWallJumpInput() && TryWallJump() ) return;
		if ( !wall.Hit )
		{
			StopSlide();
			return;
		}

		_currentSlideZ = Math.Min( _currentSlideZ + SlideAcceleration * Time.Delta, SlideDownSpeed );
		var horizontal = StripWallPenetration( _rigidBody.Velocity.WithZ( 0 ), wall.Normal );
		_rigidBody.Velocity = horizontal.WithZ( -_currentSlideZ );
		Stamina = Math.Max( 0f, Stamina - StaminaDrainPerSecond * Time.Delta );
	}
	private void AdvanceAirTimers()
	{
		if ( _mustTouchGroundForRegen && _airRegenDelayTimer > 0f )
		{
			_airRegenDelayTimer -= Time.Delta;
			if ( _airRegenDelayTimer <= 0f )
				_mustTouchGroundForRegen = false;
		}
		if ( _mustTouchGroundForWallJumpReset && _wallJumpAirResetTimer > 0f )
		{
			_wallJumpAirResetTimer -= Time.Delta;
			if ( _wallJumpAirResetTimer <= 0f )
				_wallJumpCount = 0;
		}
	}
	private SceneTraceResult FindWall()
	{
		var forward = WorldRotation.Forward;
		var right = WorldRotation.Right;
		var traceForward = DoTrace( forward );
		var traceBackward = DoTrace( -forward );
		var traceRight = DoTrace( right );
		var traceLeft = DoTrace( -right );
		if ( IsValidTrace( traceForward ) ) return traceForward;
		if ( IsValidTrace( traceBackward ) ) return traceBackward;
		if ( IsValidTrace( traceRight ) ) return traceRight;
		if ( IsValidTrace( traceLeft ) ) return traceLeft;
		return default;
	}
	private SceneTraceResult DoTrace( Vector3 dir )
	{
		var start = WorldPosition + Vector3.Up * 40f;
		var end = start + dir * (Controller.BodyRadius + WallSlideDistance);
		return Scene.Trace.Ray( start, end )
			.Size( 8f )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player" )
			.Run();
	}
	private static bool IsValidTrace( SceneTraceResult trace )
	{
		if ( !trace.Hit ) return false;
		float verticalDot = Math.Abs( Vector3.Dot( trace.Normal, Vector3.Up ) );
		return verticalDot < 0.3f;
	}
	private static Vector3 StripWallPenetration( Vector3 horizontal, Vector3 wallNormal )
	{
		float intoWall = Vector3.Dot( horizontal, -wallNormal );
		if ( intoWall > 0f )
			horizontal += wallNormal * intoWall;
		return horizontal;
	}
	private void StopSlide( bool pushAway = true )
	{
		if ( !IsWallSliding ) return;
		IsWallSliding = false;
		_currentSlideZ = 0f;
		_mustTouchGroundForRegen = true;
		_airRegenDelayTimer = AirRegenDelay;
		if ( pushAway )
		{
			var pushForce = _lastWallNormal.WithZ( 0 ) * 120f;
			_rigidBody.Velocity += pushForce;
		}
	}
	private void RegenStamina()
	{
		if ( _mustTouchGroundForRegen ) return;
		if ( !IsWallSliding )
			Stamina = Math.Min( MaxStamina, Stamina + StaminaRegenPerSecond * Time.Delta );
	}
	private bool CanUseWallJumpInput()
	{
		// The controller handles ground jumps, including its coyote window.
		return Controller.IsAirborne && Controller.TimeSinceGrounded > Controller.CoyoteTime;
	}
	private void ClearWallContact()
	{
		_wallContactRemaining = 0f;
		_lastWallNormal = Vector3.Zero;
	}
	private bool TryWallJump()
	{
		if ( _wallJumpCount >= MaxWallJumps || _wallContactRemaining <= 0f ) return false;
		if ( Vector3.DistanceBetween( WorldPosition, _lastWallContactPosition ) > Controller.BodyRadius + WallSlideDistance ) return false;

		var wallNormal = _lastWallNormal.WithZ( 0 ).Normal;
		var forward = WorldRotation.Forward.WithZ( 0 );
		var alongWall = (forward - Vector3.Dot( forward, wallNormal ) * wallNormal).Normal;
		var velocity = _rigidBody.Velocity;
		var horizontal = StripWallPenetration( velocity.WithZ( 0 ), wallNormal );
		var jump = alongWall * WallJumpVelocityMultiplier + wallNormal * WallJumpPushOffSpeed;
		StopSlide( pushAway: false );
		ClearWallContact();
		_rigidBody.Velocity = (horizontal + jump).WithZ( velocity.z + WallJumpUpVelocity );
		_wallJumpReleaseTimer = WallJumpReleaseDuration;
		_wallJumpCount++;
		_mustTouchGroundForWallJumpReset = true;
		_wallJumpAirResetTimer = AirRegenDelay;
		return true;
	}
}
