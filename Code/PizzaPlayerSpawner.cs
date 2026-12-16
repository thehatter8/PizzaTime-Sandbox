using Sandbox;
using System;

public sealed class PizzaPlayerSpawner : Component, Component.INetworkListener
{
	[Property] public GameObject PlayerPrefab { get; set; }
	[Property] public MapInstance Map { get; set; }

	private static readonly double[] RetryDelays = [0.25, 0.5, 1.0];
	private readonly Dictionary<Connection, PendingSpawn> _pending = new();
	private readonly record struct PendingSpawn( int Failures, double NextAttemptAt );

	void INetworkListener.OnActive( Connection connection )
	{
		if ( Networking.IsHost && !connection.IsDedicatedServer )
			_pending.TryAdd( connection, default );
	}

	void INetworkListener.OnDisconnected( Connection connection ) => _pending.Remove( connection );

	void INetworkListener.OnBecameHost( Connection previousHost )
	{
		_pending.Clear();
		var existingOwners = Scene.GetAllComponents<PlayerController>().Select( player => player.Network.Owner ).ToHashSet();
		foreach ( var connection in Connection.All )
		{
			if ( connection != previousHost && connection.IsActive && !connection.IsDedicatedServer && !existingOwners.Contains( connection ) )
				_pending.TryAdd( connection, default );
		}
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost || _pending.Count == 0 || (Map.IsValid() && !Map.IsLoaded) ) return;

		if ( !PlayerPrefab.IsValid() )
		{
			Log.Warning( "PizzaPlayerSpawner needs a player prefab." );
			_pending.Clear();
			return;
		}

		var now = Time.NowDouble;
		foreach ( var connection in _pending.Keys.ToArray() )
		{
			if ( !_pending.TryGetValue( connection, out var pending ) ) continue;
			if ( !connection.IsActive )
			{
				_pending.Remove( connection );
				continue;
			}
			if ( now < pending.NextAttemptAt ) continue;

			if ( TrySpawnPlayer( connection ) )
			{
				_pending.Remove( connection );
				continue;
			}

			// A network spawn can invoke callbacks that remove this pending connection.
			if ( !_pending.ContainsKey( connection ) ) continue;
			if ( pending.Failures < RetryDelays.Length )
			{
				_pending[connection] = new PendingSpawn( pending.Failures + 1, now + RetryDelays[pending.Failures] );
				continue;
			}

			_pending.Remove( connection );
			Log.Warning( $"Could not spawn a player for {connection.DisplayName} after {pending.Failures + 1} attempts." );
		}
	}

	private bool TrySpawnPlayer( Connection connection )
	{
		var players = Scene.GetAllComponents<PlayerController>().ToArray();
		if ( players.Any( player => player.Network.Owner == connection ) ) return true;

		var spawn = WorldTransform.WithPosition( FindSpawnPosition( players ) );
		var pawn = PlayerPrefab.Clone( spawn, Scene, false, connection.DisplayName );

		if ( !pawn.IsValid() ) return false;
		if ( pawn.NetworkSpawn( new NetworkSpawnOptions
		{
			Owner = connection,
			OwnerTransfer = OwnerTransfer.Fixed,
			OrphanedMode = NetworkOrphaned.Destroy,
			AlwaysTransmit = true
		} ) ) return true;

		pawn.Destroy();
		return false;
	}

	private Vector3 FindSpawnPosition( PlayerController[] players )
	{
		var origin = WorldPosition;
		if ( players.All( player => Vector3.DistanceBetween( player.WorldPosition, origin ) >= 52f ) )
			return origin;

		var body = new BBox( new Vector3( -16, -16, 0 ), new Vector3( 16, 16, 72 ) );
		var nearestDistance = float.MaxValue;
		var position = origin;

		// Spread arrivals around the scene's original spawn on the same street.
		for ( int x = -4; x <= 4; x++ )
		{
			for ( int y = -4; y <= 4; y++ )
			{
				if ( x == 0 && y == 0 ) continue;
				var offset = new Vector3( x * 64, y * 64, 0 );
				if ( offset.LengthSquared >= nearestDistance ) continue;

				var candidate = origin + offset;
				var trace = Scene.Trace.Box( body, candidate + Vector3.Up * 32f, candidate - Vector3.Up * 72f )
					.WithoutTags( "player", "trigger" )
					.Run();
				if ( !trace.Hit || trace.StartedSolid || trace.Normal.z < 0.7f ) continue;

				var spot = trace.EndPosition + Vector3.Up * 2f;
				if ( players.Any( player => Vector3.DistanceBetween( player.WorldPosition, spot ) < 52f ) ) continue;

				position = spot;
				nearestDistance = offset.LengthSquared;
			}
		}

		return position;
	}
}
