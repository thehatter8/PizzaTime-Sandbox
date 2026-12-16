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

	[Property] public int RopeSegments { get; set; } = 12;
	[Property] public float RopeDampingFactor { get; set; } = 0.1f;
	[Property] public float RopeStiffness { get; set; } = 0.8f;
	[Property] public float RopeSlack { get; set; } = 20f;
	[Property, Range( 0.1f, 5f )] public float RopeWidth { get; set; } = 1f;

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
	private PlayerController _controller;
	private float _boostTimeRemaining;
	private float _cooldownTimeRemaining;
	private GameObject _ropeObject;
	private GameObject _anchorObject;
	private VerletRope _rope;
	private LineRenderer _ropeRenderer;

	protected override void OnStart()
	{
		_body = Components.Get<Rigidbody>( FindMode.InSelf );
	}

	protected override void OnUpdate()
	{
		CanStartGrapple = false;
		if ( !IsProxy && _body.IsValid() )
			UpdateGrapple();

		if ( !Application.IsHeadless )
			UpdateRope();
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

	private void UpdateRope()
	{
		if ( !IsGrappling )
		{
			DestroyRope();
			return;
		}

		var origin = GetRopeOrigin();
		if ( !_ropeObject.IsValid() )
			CreateRope( origin );

		_anchorObject.WorldPosition = GrapplePoint;
		_ropeObject.WorldPosition = origin;
		_rope.LengthOverride = Vector3.DistanceBetween( origin, GrapplePoint );
		_ropeRenderer.Color = RopeColor;
	}

	private Vector3 GetRopeOrigin()
	{
		if ( !_controller.IsValid() )
			_controller = Components.Get<PlayerController>( FindMode.InSelf );

		if ( _controller.IsValid() )
		{
			if ( !IsProxy && _controller is { UseCameraControls: true, ThirdPerson: false, HideBodyInFirstPerson: true } )
			{
				var camera = Scene.Camera;
				if ( camera.IsValid() )
				{
					// Position the wrist in the view when the local player's body is hidden.
					var view = camera.View;
					var wristRay = camera.ScreenNormalToRay( new Vector3( 0.78f, 0.87f, 0f ) );
					var direction = view.Rotation.Inverse * wristRay.Forward;
					var eyes = _controller.EyeTransform;
					var cameraOffset = view.Position - camera.WorldPosition;
					return eyes.Position + cameraOffset + eyes.Rotation * direction * 8f;
				}
			}

			var renderer = _controller.Renderer;
			if ( renderer.IsValid() && renderer.TryGetBoneTransform( "hand_R", out var wrist ) )
				return wrist.Position;
		}

		float height = _controller.IsValid() ? _controller.CurrentHeight : 72f;
		return WorldPosition + Vector3.Up * height * 0.55f + WorldRotation.Right * 12f;
	}

	private void CreateRope( Vector3 origin )
	{
		// Every client renders the rope from the owner's grapple state.
		_anchorObject = new GameObject( Scene, true, "WebAnchor" ) { NetworkMode = NetworkMode.Never };
		_anchorObject.WorldPosition = GrapplePoint;
		_ropeObject = new GameObject( Scene, false, "WebRope" ) { NetworkMode = NetworkMode.Never };
		_ropeObject.WorldPosition = origin;

		_ropeRenderer = _ropeObject.Components.Create<LineRenderer>();
		_ropeRenderer.Width = RopeWidth;
		_rope = _ropeObject.Components.Create<VerletRope>();
		_rope.Attachment = _anchorObject;
		_rope.SegmentCount = RopeSegments;
		_rope.DampingFactor = RopeDampingFactor;
		_rope.Stiffness = RopeStiffness;
		_rope.Slack = RopeSlack;
		_rope.LinkedRenderer = _ropeRenderer;
		_ropeObject.Enabled = true;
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

	private void DestroyRope()
	{
		if ( _ropeObject.IsValid() ) _ropeObject.Destroy();
		if ( _anchorObject.IsValid() ) _anchorObject.Destroy();
		_ropeObject = null;
		_anchorObject = null;
		_rope = null;
		_ropeRenderer = null;
	}

	protected override void OnDisabled()
	{
		CanStartGrapple = false;
		if ( !IsProxy ) StopGrapple();
		DestroyRope();
	}

	protected override void OnDestroy() => DestroyRope();
}
