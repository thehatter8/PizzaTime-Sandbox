using Sandbox;
using System;

public sealed class WebSlinger : Component
{
	public const string BoostAction = "run";

	[Property] public float MaxDistance { get; set; } = 3500;
	[Property] public float PullStrength { get; set; } = 1000;
	[Property] public float StopDistance { get; set; } = 50f;
	[Property] public float BoostMultiplier { get; set; } = 3f;
	[Property] public float BoostDuration { get; set; } = 0.5f;
	[Property] public float BoostCooldown { get; set; } = 3f;

	[Sync] public bool IsGrappling { get; private set; }
	[Sync] public Vector3 GrapplePoint { get; private set; }
	[Sync] public Color RopeColor { get; private set; } = Color.Cyan;
	public bool CanStartGrapple { get; private set; }
	public bool IsBoosting => _boostTimeRemaining > 0f;
	public bool IsBoostOnCooldown => _cooldownTimeRemaining > 0f;
	public float BoostCharge
	{
		get
		{
			if ( IsBoosting && BoostDuration > 0f )
				return Math.Clamp( _boostTimeRemaining / BoostDuration, 0f, 1f );

			if ( IsBoostOnCooldown && BoostCooldown > 0f )
				return Math.Clamp( 1f - _cooldownTimeRemaining / BoostCooldown, 0f, 1f );

			return 1f;
		}
	}

	private Rigidbody _body;
	private float _boostTimeRemaining;
	private float _cooldownTimeRemaining;
	protected override void OnStart()
	{
		_body = Components.Get<Rigidbody>( FindMode.InSelf );
	}

	protected override void OnUpdate()
	{
		CanStartGrapple = false;
		if ( !IsProxy && _body.IsValid() )
			UpdateGrapple();
	}

	private void UpdateGrapple()
	{
		bool fire = !Input.MouseCursorVisible && Input.Down( "attack1" );
		if ( !fire )
			StopGrapple();

		if ( !IsGrappling && TryFindAnchor( out var point ) )
		{
			if ( fire )
			{
				GrapplePoint = point;
				IsGrappling = true;
			}
			else
			{
				CanStartGrapple = true;
			}
		}

		bool boostHeld = Input.Down( BoostAction );
		if ( !boostHeld )
			StopBoost();

		float delta = Time.Delta;
		if ( IsBoostOnCooldown )
		{
			float rechargeRate = IsGrappling ? 1f : 0.75f;
			_cooldownTimeRemaining = Math.Max( 0f, _cooldownTimeRemaining - delta * rechargeRate );
		}

		if ( !IsGrappling ) return;

		var toPoint = GrapplePoint - _body.WorldPosition;
		if ( toPoint.Length < StopDistance )
		{
			StopGrapple();
			return;
		}

		if ( boostHeld && Input.Pressed( BoostAction ) && !IsBoosting && !IsBoostOnCooldown )
			_boostTimeRemaining = BoostDuration;

		var direction = toPoint.Normal;
		float boostedTime = IsBoosting ? Math.Min( _boostTimeRemaining, delta ) : 0f;
		float normalTime = delta - boostedTime;
		_body.Velocity += direction * PullStrength * ( normalTime + boostedTime * BoostMultiplier );

		if ( boostedTime > 0f )
		{
			_boostTimeRemaining -= boostedTime;
			if ( !IsBoosting )
				_cooldownTimeRemaining = BoostCooldown;
		}

		float awaySpeed = Vector3.Dot( _body.Velocity, -direction );
		if ( awaySpeed > 0f )
			_body.Velocity += direction * awaySpeed;

		RopeColor = IsBoosting
			? Color.Yellow
			: IsBoostOnCooldown ? Color.Red : Color.Cyan;
	}

	private bool TryFindAnchor( out Vector3 point )
	{
		point = default;
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return false;

		var view = camera.View;
		var start = view.Position;
		var end = start + view.Rotation.Forward * MaxDistance;
		var trace = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player" )
			.Run();

		point = trace.EndPosition;
		return trace.Hit && Vector3.DistanceBetween( point, _body.WorldPosition ) >= StopDistance;
	}

	private void StopGrapple()
	{
		IsGrappling = false;
		StopBoost();
	}

	private void StopBoost()
	{
		if ( !IsBoosting ) return;

		_cooldownTimeRemaining = BoostCooldown * ( 1f - BoostCharge );
		_boostTimeRemaining = 0f;
	}

	protected override void OnDisabled()
	{
		CanStartGrapple = false;
		if ( !IsProxy ) StopGrapple();
	}
}
