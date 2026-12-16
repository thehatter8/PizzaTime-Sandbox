using Sandbox;
using System;

public sealed class FirstPersonCameraClearance : Component, ICameraModifier
{
	[Property] public PlayerController Controller { get; set; }

	private const float CameraRadius = 16f;
	private const float ContactOffset = 0.5f;
	private const float ResetDistance = 96f;

	private Vector3 _lastPosition;
	private bool _hasLastPosition;

	int ICameraModifier.CameraOrder => 100;

	void ICameraModifier.ModifyCamera( CameraComponent camera, ref CameraView view )
	{
		if ( IsProxy || Scene.Camera != camera ) return;

		if ( !Controller.IsValid() || !Controller.Enabled || !Controller.UseCameraControls || Controller.ThirdPerson )
		{
			_hasLastPosition = false;
			return;
		}

		view.ZNear = Math.Min( view.ZNear, 2.5f );
		view.Position = KeepClear( view.Position, view.Rotation );
		_lastPosition = view.Position;
		_hasLastPosition = true;
	}

	private Vector3 KeepClear( Vector3 desired, Rotation look )
	{
		if ( _hasLastPosition && (desired - _lastPosition).LengthSquared <= ResetDistance * ResetDistance )
		{
			var trace = Sweep( _lastPosition, desired );
			if ( !trace.StartedSolid )
			{
				if ( !trace.Hit ) return desired;

				// Let the view follow the player along the wall after contact.
				var contact = trace.EndPosition + trace.Normal * ContactOffset;
				var remaining = desired - trace.EndPosition;
				var alongWall = remaining - trace.Normal * Vector3.Dot( remaining, trace.Normal );
				if ( alongWall.LengthSquared <= 0.001f ) return contact;

				var slide = Sweep( contact, contact + alongWall );
				if ( slide.StartedSolid ) return trace.EndPosition;

				return slide.Hit ? slide.EndPosition + slide.Normal * ContactOffset : slide.EndPosition;
			}
		}

		var overlap = Sweep( desired, desired + Vector3.Up * ContactOffset );
		if ( !overlap.StartedSolid && !overlap.Hit ) return desired;

		// A spawn or camera-mode switch can begin with the clearance sphere overlapping a wall.
		ReadOnlySpan<Vector3> directions = [ -look.Forward, look.Right, -look.Right, Vector3.Up, Vector3.Down, look.Forward ];
		var closest = desired;
		float closestDistance = float.MaxValue;
		foreach ( var direction in directions )
		{
			var trace = Sweep( desired + direction * (2f * CameraRadius), desired );
			if ( trace.StartedSolid || !trace.Hit ) continue;

			var candidate = trace.EndPosition + trace.Normal * ContactOffset;
			var distance = (candidate - desired).LengthSquared;
			if ( distance >= closestDistance ) continue;

			closest = candidate;
			closestDistance = distance;
		}

		return closest;
	}

	private SceneTraceResult Sweep( Vector3 start, Vector3 end )
	{
		return Scene.Trace.Sphere( CameraRadius, start, end )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player", "trigger" )
			.Run();
	}
}
