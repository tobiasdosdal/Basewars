using Sandbox;

namespace BaseWars;

/// <summary>
/// Collectible money stack spawned by Money Printers (port of prop_moneybag).
/// Merges with nearby money bags and deposits cash on Use.
/// </summary>
public sealed class MoneyBag : Component, Component.IPressable, Component.ITriggerListener
{
	[Sync] public int Amount { get; set; }

	private bool _collected;

	protected override void OnStart()
	{
		GameObject.Tags.Add( "pickup" );

		var renderer = Components.GetOrCreate<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = Color.FromBytes( 120, 235, 130 );
		Transform.LocalScale = new Vector3( 0.28f, 0.16f, 0.10f );

		var box = Components.GetOrCreate<BoxCollider>();
		box.Scale = new Vector3( 50f, 50f, 50f );

		if ( !Components.Get<Rigidbody>().IsValid() )
		{
			Components.Create<Rigidbody>();
		}
	}

	public bool CanPress( Component.IPressable.Event e ) => !_collected && GameObject.IsValid;

	public bool Press( Component.IPressable.Event e )
	{
		RequestCollect();
		return true;
	}

	[Rpc.Host]
	public void RequestCollect()
	{
		if ( _collected ) return;
		var player = BaseWarsGameManager.Instance?.GetPlayerByConnection( Rpc.Caller );
		if ( !player.IsValid() || player.IsDead ) return;

		CollectBy( player );
	}

	public void OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || _collected ) return;

		// Merge with another moneybag (mirrors prop_moneybag/init.lua)
		var otherBag = other.GameObject.Components.GetInAncestorsOrSelf<MoneyBag>();
		if ( otherBag.IsValid() && otherBag != this && !otherBag._collected && otherBag.Amount <= Amount )
		{
			Amount += otherBag.Amount;
			otherBag._collected = true;
			otherBag.GameObject.Destroy();
			return;
		}

		var player = other.GameObject.Components.GetInAncestorsOrSelf<BaseWarsPlayer>();
		if ( player.IsValid() && !player.IsDead )
		{
			CollectBy( player );
		}
	}

	private void CollectBy( BaseWarsPlayer player )
	{
		if ( _collected ) return;
		_collected = true;

		player.AddMoney( Amount );
		BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"Picked up ${Amount:N0}.", NotificationType.Money, 2.5f );
		GameObject.Destroy();
	}
}
