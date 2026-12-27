using System;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Base component for all BaseWars structures (port of entities/entities/base_structure).
/// Supports power requirements, health & damage, ArmorPiercer bonus, raider destroy payout,
/// upgrading (levels 0-2), and Use interaction.
/// </summary>
public abstract class BaseStructure : Component, Component.IDamageable, Component.IPressable
{
	[Sync] public ulong OwnerSteamId { get; set; }
	[Sync] public string OwnerName { get; set; } = "Unknown";
	[Sync] public string DisplayName { get; set; } = "Structure";
	[Sync] public string LimitGroup { get; set; } = "";

	[Sync] public float Health { get; set; } = 100f;
	[Sync] public float MaxHealth { get; set; } = 100f;
	[Sync] public int UpgradeLevel { get; set; } = 0;
	[Sync] public int RequiredPower { get; set; } = 0;
	[Sync] public int CurrentPower { get; set; } = 0;
	[Sync] public int BaseCost { get; set; } = 0;
	[Sync] public int DestroyPayout { get; set; } = 0;
	[Sync] public bool IsInactive { get; set; }
	[Sync] public bool IsNearInactive { get; set; }

	public bool IsPowered => CurrentPower >= RequiredPower;
	public virtual bool CanBeUpgraded => UpgradeLevel < BaseWarsConfig.MaxUpgradeLevel;

	protected ModelRenderer VisualRenderer { get; private set; }

	protected virtual Vector3 DefaultVisualScale => new( 0.6f, 0.6f, 0.4f );
	protected virtual Color DefaultVisualColor => Color.FromBytes( 140, 140, 150 );
	protected virtual bool UsePhysics => true;

	protected override void OnStart()
	{
		EnsureVisualAndCollider();
	}

	protected void EnsureVisualAndCollider()
	{
		VisualRenderer = Components.Get<ModelRenderer>();
		if ( !VisualRenderer.IsValid() )
		{
			VisualRenderer = Components.Create<ModelRenderer>();
			VisualRenderer.Model = Model.Load( "models/dev/box.vmdl" );
			VisualRenderer.Tint = DefaultVisualColor;
		}

		if ( Transform.LocalScale == Vector3.One )
		{
			Transform.LocalScale = DefaultVisualScale;
		}

		var collider = Components.Get<BoxCollider>();
		if ( !collider.IsValid() )
		{
			collider = Components.Create<BoxCollider>();
			collider.Scale = new Vector3( 50f, 50f, 50f );
		}

		if ( UsePhysics && !Components.Get<Rigidbody>().IsValid() )
		{
			var rb = Components.Create<Rigidbody>();
			rb.MotionEnabled = true;
		}
	}

	protected void SetVisualColor( Color color )
	{
		if ( VisualRenderer.IsValid() )
			VisualRenderer.Tint = color;
	}

	public int GetNextUpgradeCost()
	{
		if ( !CanBeUpgraded ) return 0;
		// From vars.lua: level 1 costs BaseCost * multiplier, level 2 costs 2x
		int levelMult = UpgradeLevel + 1;
		return (int)MathF.Ceiling( BaseCost * BaseWarsConfig.UpgradeCostMultiplier * levelMult );
	}

	public virtual string GetStatusText()
	{
		if ( RequiredPower > 0 && !IsPowered )
			return $"UNPOWERED ({CurrentPower}/{RequiredPower})";
		if ( IsInactive )
			return "INACTIVE — Press E to resupply";
		if ( IsNearInactive )
			return "LOW POWER/INK — Press E to resupply";
		return UpgradeLevel > 0 ? $"Online (Lvl {UpgradeLevel})" : "Online";
	}

	// =========================================================================
	// Interaction & Upgrading
	// =========================================================================

	public bool CanPress( Component.IPressable.Event e ) => GameObject.IsValid;

	public bool Press( Component.IPressable.Event e )
	{
		RequestUse();
		return true;
	}

	[Rpc.Host]
	public void RequestUse()
	{
		var player = BaseWarsGameManager.Instance?.GetPlayerByConnection( Rpc.Caller );
		if ( !player.IsValid() || player.IsDead ) return;
		OnStructureUsed( player );
	}

	protected virtual void OnStructureUsed( BaseWarsPlayer player ) { }

	[Rpc.Host]
	public void RequestUpgrade()
	{
		var player = BaseWarsGameManager.Instance?.GetPlayerByConnection( Rpc.Caller );
		if ( !player.IsValid() || player.IsDead ) return;

		if ( player.SteamId != OwnerSteamId )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "You can only upgrade your own structures.", NotificationType.Warning );
			return;
		}

		if ( !CanBeUpgraded )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"{DisplayName} is already at max level.", NotificationType.Info );
			return;
		}

		int cost = GetNextUpgradeCost();
		if ( !player.CanAfford( cost ) )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"Upgrade requires ${cost:N0}.", NotificationType.Error );
			return;
		}

		player.AddMoney( -cost );
		UpgradeLevel++;
		OnUpgraded( UpgradeLevel );

		BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"Upgraded {DisplayName} to Level {UpgradeLevel} (${cost:N0}).", NotificationType.Money );
	}

	protected virtual void OnUpgraded( int newLevel ) { }

	// =========================================================================
	// Damage & Destruction
	// =========================================================================

	public void OnDamage( in DamageInfo damage )
	{
		if ( !Networking.IsHost || Health <= 0f ) return;

		float amount = damage.Damage;
		var attackerPlayer = damage.Attacker?.Components.GetInAncestorsOrSelf<BaseWarsPlayer>();
		var attackerDrugs = attackerPlayer?.Components.Get<PlayerDrugController>();

		// ArmorPiercer deals 1.25x damage to structures (from base_structure/init.lua)
		if ( !damage.Tags.Contains( "explosion" ) && attackerDrugs.IsValid() && attackerDrugs.HasDrug( DrugType.ArmorPiercer ) )
		{
			amount *= BaseWarsConfig.DrugArmorPiercerMod;
		}

		Health -= amount;
		if ( Health <= 0f )
		{
			Health = 0f;
			OnDestroyed( attackerPlayer );
		}
	}

	protected virtual void OnDestroyed( BaseWarsPlayer attacker )
	{
		if ( DestroyPayout > 0 && attacker.IsValid() && attacker.SteamId != OwnerSteamId )
		{
			int payout = (int)MathF.Ceiling( DestroyPayout * BaseWarsConfig.DestroyPayoutRatio );
			attacker.AddMoney( payout );
			BaseWarsGameManager.Instance?.SendNotification(
				attacker.SteamId,
				$"Paid ${payout:N0} for destroying a {DisplayName}!",
				NotificationType.Money
			);
		}

		if ( OwnerSteamId != 0 && (attacker is null || attacker.SteamId != OwnerSteamId) )
		{
			BaseWarsGameManager.Instance?.SendNotification(
				OwnerSteamId,
				$"Your {DisplayName} was destroyed!",
				NotificationType.Error
			);
		}

		GameObject.Destroy();
	}
}
