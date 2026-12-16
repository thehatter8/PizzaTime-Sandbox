using Sandbox;
using System;

public sealed class PizzaPlayerAppearance : Component
{
	[Property] public SkinnedModelRenderer Body { get; set; }
	[Sync( SyncFlags.FromHost )] public int OutfitIndex { get; private set; } = -1;

	private const string ClothingPrefix = "Clothing - ";
	private int _appliedOutfit = -1;

	[SkipHotload]
	private static readonly (string BodyGroup, string[] Models)[] Wardrobe =
	[
		("Chest",
		[
			"models/citizen_clothes/shirt/tshirt/models/tshirt_m_human.vmdl",
			"models/citizen_clothes/shirt/chef_shirt/models/chef_shirt_m_human.vmdl",
			"models/citizen_clothes/shirt/flannel_shirt/variations/blue_shirt/flannel_shirt_blue_m_human.vmdl",
			"models/citizen_clothes/jacket/hoodie/models/hoodie_black_m_human.vmdl"
		]),
		("Legs",
		[
			"models/citizen_clothes/trousers/jeans/models/jeans_m_human.vmdl",
			"models/citizen_clothes/trousers/jeans/models/jeans_black_m_human.vmdl",
			"models/citizen_clothes/trousers/cargopants/models/brown_cargo_pants_m_human.vmdl",
			"models/citizen_clothes/trousers/trackiebottoms/models/trackie_bottoms_black_m_human.vmdl"
		]),
		("Feet",
		[
			"models/citizen_clothes/shoes/sneakers/models/sneakers_m_human.vmdl",
			"models/citizen_clothes/shoes/sneakers/models/blue_sneakers_m_human.vmdl",
			"models/citizen_clothes/shoes/boots/models/boots_m_human.vmdl",
			"models/citizen_clothes/shoes/trainers/models/trainers_m_human.vmdl"
		])
	];

	protected override void OnUpdate()
	{
		if ( OutfitIndex < 0 && Networking.IsHost )
			AssignOutfit();

		if ( OutfitIndex < 0 || OutfitIndex == _appliedOutfit ) return;
		if ( Application.IsHeadless || !Body.IsValid() || !Body.Model.IsValid() || Body.Model.IsError ) return;

		foreach ( var clothing in Body.GameObject.Children.Where( child =>
			child.NetworkMode == NetworkMode.Never && child.Tags.Has( "clothing" )
			&& child.Name.StartsWith( ClothingPrefix, StringComparison.Ordinal ) ).ToArray() )
		{
			clothing.Destroy();
		}

		Body.BodyGroups = Body.Model.Parts.DefaultMask;
		int outfit = OutfitIndex;
		foreach ( var (bodyGroup, models) in Wardrobe )
		{
			var path = models[outfit % models.Length];
			outfit /= models.Length;
			var model = Model.Load( path );
			if ( !model.IsValid() || model.IsError )
			{
				Log.Warning( $"Could not load outfit model {path}." );
				continue;
			}

			var garment = new GameObject( Body.GameObject, false, ClothingPrefix + bodyGroup )
			{
				NetworkMode = NetworkMode.Never,
				LocalTransform = global::Transform.Zero
			};
			garment.Tags.Add( "clothing" );

			var renderer = garment.Components.Create<SkinnedModelRenderer>();
			renderer.Model = model;
			renderer.BoneMergeTarget = Body;
			renderer.UseAnimGraph = false;
			garment.Enabled = true;

			// The Human rig's third choice hides the corresponding skin mesh.
			Body.SetBodyGroup( bodyGroup, 2 );
		}
		_appliedOutfit = OutfitIndex;
	}

	private void AssignOutfit()
	{
		int count = Wardrobe.Aggregate( 1, (total, slot) => total * slot.Models.Length );
		if ( GameObject.GetComponent<PlayerController>().IsValid() )
		{
			var taken = Scene.GetAllComponents<PlayerController>()
				.Where( WebSlingerWarmup.CanDeliver )
				.Select( player => player.GameObject.GetComponent<PizzaPlayerAppearance>()?.OutfitIndex ?? -1 )
				.ToHashSet();
			var available = Enumerable.Range( 0, count ).Where( index => !taken.Contains( index ) ).ToArray();
			if ( available.Length > 0 )
			{
				OutfitIndex = available[Game.Random.Int( 0, available.Length - 1 )];
				return;
			}
		}

		OutfitIndex = Game.Random.Int( 0, count - 1 );
	}
}
