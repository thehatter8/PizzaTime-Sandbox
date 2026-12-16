using System;
using Sandbox;

public sealed class DeliveryDestinationMarker : Component
{
	private const float RingRadius = 42f;
	private const int RingSegments = 32;

	[Property] public WebSlingerGameplay Gameplay { get; set; }
	[Property] public MapInstance Map { get; set; }

	private GameObject _marker;
	private GameObject _markedCustomer;
	private Vector3 _markedPosition;
	private Sprite _sparkSprite;

	protected override void OnUpdate()
	{
		var customer = FindLocalCustomer();
		if ( !customer.IsValid() )
		{
			ClearMarker();
			return;
		}

		var position = Gameplay.CurrentDestination;
		if ( _marker.IsValid() && customer == _markedCustomer && position == _markedPosition ) return;

		ClearMarker();
		_marker = CreateMarker( customer, position );
		_markedCustomer = customer;
		_markedPosition = position;
	}

	private GameObject FindLocalCustomer()
	{
		if ( Application.IsHeadless || !Gameplay.IsValid() || !Gameplay.IsStarted || !Gameplay.HasDeliveryDestination ) return null;
		if ( Map.IsValid() && !Map.IsLoaded ) return null;

		var carrier = Gameplay.PizzaPlayer;
		if ( !carrier.IsValid() || carrier.IsProxy ) return null;

		var customer = Scene.Directory.FindByGuid( Gameplay.ObjectiveId );
		return customer.IsValid() && customer.Components.Get<SkinnedModelRenderer>( FindMode.InSelf ).IsValid()
			? customer : null;
	}

	private GameObject CreateMarker( GameObject customer, Vector3 position )
	{
		var floor = Scene.Trace.Ray( position + Vector3.Up * 24f, position - Vector3.Up * 96f )
			.IgnoreGameObjectHierarchy( customer )
			.WithoutTags( "player", "trigger" )
			.Run();
		var hasFloor = floor.Hit && !floor.StartedSolid && floor.Normal.z >= 0.7f;
		var center = (hasFloor ? floor.EndPosition : position) + Vector3.Up * 2f;
		var rotation = hasFloor ? Rotation.FromToRotation( Vector3.Up, floor.Normal ) : Rotation.Identity;
		var marker = new GameObject( Scene, false, "DeliveryMarker" ) { NetworkMode = NetworkMode.Never };
		marker.WorldPosition = center;
		marker.WorldRotation = rotation;

		var points = new List<Vector3>( RingSegments + 1 );
		for ( int i = 0; i < RingSegments; i++ )
		{
			var angle = MathF.Tau * i / RingSegments;
			var offset = new Vector3( MathF.Cos( angle ), MathF.Sin( angle ), 0f ) * RingRadius;
			points.Add( center + rotation * offset );
		}
		points.Add( points[0] );

		var ring = marker.Components.Create<LineRenderer>();
		ring.UseVectorPoints = true;
		ring.VectorPoints = points;
		ring.Width = 2f;
		ring.Color = DeliveryOverlay.Accent;
		ring.Additive = true;
		ring.Lighting = false;
		ring.CastShadows = false;

		AddSparks( marker );
		marker.Enabled = true;
		return marker;
	}

	private void AddSparks( GameObject marker )
	{
		var particles = marker.Components.Create<ParticleEffect>();
		particles.MaxParticles = 16;
		particles.Lifetime = 1.3f;
		particles.InitialVelocity = Vector3.Up * 24f;
		particles.StartVelocity = 3f;
		particles.ApplyShape = true;
		particles.InitialScale = new ParticleFloat( 0.85f, 1.6f );
		particles.ApplyColor = true;
		particles.Tint = DeliveryOverlay.Accent;
		particles.ApplyAlpha = true;
		particles.Alpha = new ParticleFloat
		{
			Type = ParticleFloat.ValueType.Curve,
			CurveA = new Curve( new Curve.Frame( 0f, 0.85f ), new Curve.Frame( 1f, 0f ) )
		};

		var emitter = marker.Components.Create<ParticleRingEmitter>();
		emitter.Radius = RingRadius;
		emitter.Thickness = 3f;
		emitter.Flatness = 1f;
		emitter.Loop = true;
		emitter.Duration = 2f;
		emitter.Rate = 10f;
		emitter.Burst = 0f;

		var renderer = marker.Components.Create<ParticleSpriteRenderer>();
		renderer.ParticleEffect = particles;
		renderer.Sprite = _sparkSprite ??= Sprite.FromTexture( Texture.White );
		renderer.Additive = true;
		renderer.Lighting = false;
		renderer.Shadows = false;
	}

	protected override void OnDisabled() => ClearMarker();
	protected override void OnDestroy() => ClearMarker();

	private void ClearMarker()
	{
		if ( _marker.IsValid() ) _marker.Destroy();
		_marker = null;
		_markedCustomer = null;
	}
}
