using Sandbox;
using System;

public sealed class WebSlingerWarmup : Component
{
	[Property] public int Duration { get; set; } = 10;
	[Property] public SoundEvent PizzaSound { get; set; }

	[Sync( SyncFlags.FromHost )] public double WarmupEndsAt { get; private set; }

	public bool IsFinished => WarmupEndsAt > 0 && Time.NowDouble >= WarmupEndsAt;
	public int TimeRemaining => Math.Max( 0, (int)Math.Ceiling( WarmupEndsAt - Time.NowDouble ) );

	internal static bool CanDeliver( PlayerController player )
	{
		return player.IsValid() && (!Networking.IsActive || player.Network.Owner?.IsActive == true);
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost || WarmupEndsAt > 0 ) return;
		if ( Scene.GetAllComponents<PlayerController>().Any( CanDeliver ) )
			WarmupEndsAt = Time.NowDouble + Math.Max( 0, Duration );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	internal void PlayPizzaSound()
	{
		if ( !Application.IsHeadless && PizzaSound is not null )
			Sound.Play( PizzaSound );
	}

	internal void ResetWarmup()
	{
		if ( Networking.IsHost ) WarmupEndsAt = 0;
	}
}
