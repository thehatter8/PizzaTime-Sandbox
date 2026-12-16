using System;
using Sandbox;

public sealed class WebRopeVisual : Component
{
	[Property] public int RopeSegments { get; set; } = 12;
	[Property] public float RopeDampingFactor { get; set; } = 0.1f;
	[Property] public float RopeStiffness { get; set; } = 0.8f;
	[Property] public float RopeSlack { get; set; }
	[Property, Range( 0.1f, 5f )] public float RopeWidth { get; set; } = 1f;

	private WebSlinger _webSlinger;
	private PlayerController _controller;
	private GameObject _ropeObject;
	private GameObject _anchorObject;
	private VerletRope _rope;
	private LineRenderer _ropeRenderer;

	protected override void OnUpdate()
	{
		if ( Application.IsHeadless ) return;
		if ( !_webSlinger.IsValid() )
			_webSlinger = Components.Get<WebSlinger>( FindMode.InSelf );

		if ( !_webSlinger.IsValid() || !_webSlinger.Enabled || !_webSlinger.IsGrappling )
		{
			DestroyRope();
			return;
		}

		var createRope = !_ropeObject.IsValid() || !_anchorObject.IsValid();
		if ( createRope )
		{
			DestroyRope();
			CreateRope();
		}

		var origin = GetRopeOrigin();
		var anchor = _webSlinger.GrapplePoint;
		_anchorObject.WorldPosition = anchor;
		_ropeObject.WorldPosition = origin;
		// The engine ignores its Slack property when LengthOverride is set.
		_rope.LengthOverride = Vector3.DistanceBetween( origin, anchor ) + MathF.Max( 0f, RopeSlack );
		_ropeRenderer.Color = _webSlinger.RopeColor;
		if ( createRope ) _ropeObject.Enabled = true;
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

	private void CreateRope()
	{
		_anchorObject = new GameObject( Scene, true, "WebAnchor" ) { NetworkMode = NetworkMode.Never };
		_ropeObject = new GameObject( Scene, false, "WebRope" ) { NetworkMode = NetworkMode.Never };

		_ropeRenderer = _ropeObject.Components.Create<LineRenderer>();
		_ropeRenderer.Width = RopeWidth;
		_rope = _ropeObject.Components.Create<VerletRope>();
		_rope.Attachment = _anchorObject;
		_rope.SegmentCount = RopeSegments;
		_rope.DampingFactor = RopeDampingFactor;
		_rope.Stiffness = RopeStiffness;
		_rope.LinkedRenderer = _ropeRenderer;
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

	protected override void OnDisabled() => DestroyRope();
	protected override void OnDestroy() => DestroyRope();
}
