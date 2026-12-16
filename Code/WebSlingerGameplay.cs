using Sandbox;
using System;
using System.Collections.Generic;

public enum PizzaRoundPhase
{
	Warmup,
	Pickup,
	Delivery
}

public sealed class WebSlingerGameplay : Component
{
	[Property] public int Duration { get; set; } = 600;
	[Property] public Model PizzaModel { get; set; }
	[Property] public Model DestinationModel { get; set; }
	[Property] public WebSlingerWarmup Warmup { get; set; }
	[Property] public float PickupDistance { get; set; } = 100f;
	[Property] public float DeliveryDistance { get; set; } = 150f;

	[Sync( SyncFlags.FromHost )] public double RoundEndsAt { get; private set; }
	[Sync( SyncFlags.FromHost )] public Vector3 PizzaLocation { get; private set; }
	[Sync( SyncFlags.FromHost )] public Guid PizzaPlayerId { get; private set; }
	[Sync( SyncFlags.FromHost )] public int DestinationIndex { get; private set; } = -1;
	[Sync( SyncFlags.FromHost )] public Guid ObjectiveId { get; private set; }

	public bool IsStarted => RoundEndsAt > 0;
	public PizzaRoundPhase Phase => !IsStarted ? PizzaRoundPhase.Warmup
		: PlayerHasPizza ? PizzaRoundPhase.Delivery : PizzaRoundPhase.Pickup;
	public int TimeRemaining => IsStarted
		? Math.Max( 0, (int)Math.Ceiling( RoundEndsAt - Time.NowDouble ) )
		: Warmup.IsValid() ? Warmup.TimeRemaining : 0;
	public bool PlayerHasPizza => PizzaPlayerId != Guid.Empty;
	public PlayerController PizzaPlayer => PlayerHasPizza ? Scene.Directory.FindComponentByGuid( PizzaPlayerId ) as PlayerController : null;
	public bool HasDeliveryDestination => DestinationIndex >= 0 && DestinationIndex < DestinationLocations.Length
		&& !string.IsNullOrEmpty( DestinationLocations[DestinationIndex].Name );
	public Vector3 CurrentDestination => HasDeliveryDestination ? DestinationLocations[DestinationIndex].Location : Vector3.Zero;
	public string CurrentDestinationName => HasDeliveryDestination ? DestinationLocations[DestinationIndex].Name : string.Empty;
	public string CurrentDestinationLabel
	{
		get
		{
			const int maxLength = 20;
			var name = CurrentDestinationName;
			return name.Length > maxLength ? $"{name[..(maxLength - 1)].TrimEnd()}…" : name;
		}
	}

	private readonly record struct DeliveryDestination( string Name, Vector3 Location, Rotation Rotation );

	private static readonly List<Vector3> PizzaSpots = new()
	{
		new Vector3( -1135f,  	32f,  	-11010f ),
		new Vector3( -6346,  	-1710f, -11010f ),
		new Vector3( 787f,  	-7711f, -11010f ),
		new Vector3( -12667f,  	-10544f,-11010f ),
		new Vector3( -1135f,  	32f,  	-11010f ), // keep
		new Vector3( -1135f, 	-300f, 	-11010f ), // keep
		new Vector3( -11485f, 	2622f, 	-11010f ),
		new Vector3( -8193f, 	7638f, 	-8706f ),
		new Vector3( 4610f, 	27f, 	-8514f ),
		new Vector3( -1135f, 	-300f, 	-11010f ),
		// Increase height from player height by about 25
	};
	// Rebuild the authored locations when the editor replaces the assembly.
	[SkipHotload]
	private static readonly DeliveryDestination[] DestinationLocations =
	[
		new DeliveryDestination( "High Rooftop",     new Vector3( 1922f,  -9360f, 548f ),      	Rotation.From( 0, 90, 0 ) ),
		new DeliveryDestination( "Factory Entrance", new Vector3( 12490f, -12156f, -11036f ),  	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Corner Apartment", new Vector3( -10760f, 3055f, -11036f ),   	Rotation.From( 0, 270, 0 ) ),
		new DeliveryDestination( "Back Alley",       new Vector3( -11710f, -11967f, -11036f ), 	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Sketchy Alley",    new Vector3( -8373f, 9534f, -11036f ), 	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Some Alley",    	 new Vector3( -8147f, -11745f, -11036f ), 	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Garbage Patch",    new Vector3( 242f, 11194f, -10745f ), 		Rotation.From( 0, 145, 0 ) ),
		new DeliveryDestination( "Courtyard",    	 new Vector3( -1183f, 4853f, -11036f ), 	Rotation.From( 0, 145, 0 ) ),
		new DeliveryDestination( "Sewer Entrance 1", new Vector3( 13100f, 4604f, -11320f ),    	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Sewer Entrance 2", new Vector3( 3290f, 2213f, -11320f ),     	Rotation.From( 0, 90, 0 ) ),
		new DeliveryDestination( "Sewer Entrance 3", new Vector3( 7806f, -13174f, -11316f ),   	Rotation.From( 0, 90, 0 ) ),
		new DeliveryDestination( "Sewer Entrance 4", new Vector3( 3292f, 13207f, -11316f ),   	Rotation.From( 0, 90, 0 ) ),
		new DeliveryDestination( "Shack 1", 		 new Vector3( 4428f, 5685f, -11036f ),     	Rotation.From( 0, 35, 0 ) ),
		new DeliveryDestination( "Warehouse 1", 	 new Vector3( 11521f, 1524f, -11036f ),    	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Warehouse 2", 	 new Vector3( 11235f, 6741f, -11036f ),    	Rotation.From( 0, 45, 0 ) ),
		new DeliveryDestination( "Skybridge 1", 	 new Vector3( 1919f, -11245f, -7788f ),    	Rotation.From( 0, 90, 0 ) ),
		new DeliveryDestination( "Skybridge 2", 	 new Vector3( -4379f, -9984f, -9372f ),    	Rotation.From( 0, 0, 0 ) ),
		new DeliveryDestination( "Some Apartments",  new Vector3( -7155f, -4441f, -10780f ),   	Rotation.From( 0, 180, 0 ) ),
		new DeliveryDestination( "Underground",      new Vector3( -9533f, -5304f, -11036f ),   	Rotation.From( 0, 45, 0 ) ),
		new DeliveryDestination( "Round Apartment",  new Vector3( -10995f, -11776f, -10140f ), 	Rotation.From( 0, 0, 0 ) ),
		new DeliveryDestination( "Square Apartment",  new Vector3( -8027f, -11390f, -9116f ), 	Rotation.From( 0, 0, 0 ) ),
	];

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost || !Warmup.IsValid() || !Warmup.IsFinished ) return;

		if ( IsStarted && Time.NowDouble >= RoundEndsAt )
		{
			Log.Info( "Gameplay timer finished!" );
			EndRound();
			return;
		}

		switch ( Phase )
		{
			case PizzaRoundPhase.Warmup:
				StartRound();
				break;
			case PizzaRoundPhase.Pickup:
				TryPickUpPizza();
				break;
			case PizzaRoundPhase.Delivery:
				UpdateDelivery();
				break;
		}
	}

	private void StartRound()
	{
		if ( !Scene.GetAllComponents<PlayerController>().Any( WebSlingerWarmup.CanDeliver ) )
		{
			Warmup.ResetWarmup();
			return;
		}

		SpawnPizza();
		RoundEndsAt = Time.NowDouble + Math.Max( 0, Duration );
		Warmup.PlayPizzaSound();
	}

	private void UpdateDelivery()
	{
		var player = PizzaPlayer;
		if ( !WebSlingerWarmup.CanDeliver( player ) || !HasDeliveryDestination )
		{
			EndRound();
			return;
		}

		var destination = DestinationLocations[DestinationIndex];
		var customer = Scene.Directory.FindByGuid( ObjectiveId );
		if ( customer.IsValid() && customer.WorldPosition != destination.Location )
		{
			customer.WorldPosition = destination.Location;
			customer.WorldRotation = destination.Rotation;
		}

		if ( Vector3.DistanceBetween( player.WorldPosition, destination.Location ) < DeliveryDistance )
		{
			Log.Info( $"{player.GameObject.Name} delivered the pizza!" );
			EndRound();
		}
	}

	private void TryPickUpPizza()
	{
		PlayerController closestPlayer = null;
		float closestDistance = PickupDistance;
		foreach ( var player in Scene.GetAllComponents<PlayerController>() )
		{
			if ( !WebSlingerWarmup.CanDeliver( player ) ) continue;

			var distance = Vector3.DistanceBetween( player.WorldPosition, PizzaLocation );
			if ( distance >= closestDistance ) continue;

			closestPlayer = player;
			closestDistance = distance;
		}

		if ( !closestPlayer.IsValid() ) return;

		DestroyObjective();
		SpawnDeliveryDestination();
		PizzaPlayerId = closestPlayer.Id;
		Log.Info( $"{closestPlayer.GameObject.Name} picked up the pizza!" );
	}

	private void SpawnPizza()
	{
		PizzaLocation = PizzaSpots[Game.Random.Int( 0, PizzaSpots.Count - 1 )];
		Log.Info( $"Pizza location set to: {PizzaLocation}" );

		if ( PizzaModel is null )
		{
			Log.Warning( "No model assigned to PizzaModel!" );
			return;
		}

		var pizza = new GameObject( Scene, true, "PizzaModel" );
		pizza.WorldPosition = PizzaLocation;
		pizza.WorldRotation = Rotation.From( 0f, 0f, 90f );
		pizza.WorldScale = Vector3.One * 2f;
		var renderer = pizza.AddComponent<ModelRenderer>();
		renderer.Model = PizzaModel;
		SpawnObjective( pizza );
	}

	private void SpawnDeliveryDestination()
	{
		int index;
		do
		{
			index = Game.Random.Int( 0, DestinationLocations.Length - 1 );
		}
		while ( index == DestinationIndex );

		DestinationIndex = index;
		var destination = DestinationLocations[index];
		Log.Info( $"Deliver to: {destination.Name} at {destination.Location}" );

		if ( DestinationModel is null )
		{
			Log.Warning( "No model assigned to DestinationModel!" );
			return;
		}

		var customer = new GameObject( Scene, true, "DeliveryDestination" );
		customer.WorldPosition = destination.Location;
		customer.WorldRotation = destination.Rotation;
		customer.WorldScale = Vector3.One * 1.3f;
		var renderer = customer.AddComponent<SkinnedModelRenderer>();
		renderer.Model = DestinationModel;
		var appearance = customer.AddComponent<PizzaPlayerAppearance>();
		appearance.Body = renderer;
		SpawnObjective( customer );
	}

	private void SpawnObjective( GameObject objective )
	{
		if ( Networking.IsActive )
		{
			var options = new NetworkSpawnOptions
			{
				OwnerTransfer = OwnerTransfer.Fixed,
				OrphanedMode = NetworkOrphaned.ClearOwner,
				AlwaysTransmit = true
			};

			if ( !objective.NetworkSpawn( options ) )
			{
				Log.Warning( $"Could not replicate {objective.Name}." );
				objective.Destroy();
				return;
			}
		}

		ObjectiveId = objective.Id;
	}

	private void DestroyObjective()
	{
		if ( ObjectiveId == Guid.Empty ) return;
		var objective = Scene.Directory.FindByGuid( ObjectiveId );
		if ( objective.IsValid() ) objective.Destroy();
		ObjectiveId = Guid.Empty;
	}

	private void EndRound()
	{
		DestroyObjective();
		PizzaPlayerId = Guid.Empty;
		RoundEndsAt = 0;
		Warmup.ResetWarmup();
	}
}
