using System;
using System.Linq;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of auto_turret + auto_turret_gun.
/// Must be built via Use (50 hits, 3x faster with Toolkit), then toggled ON/OFF by owner.
/// Targets non-owner, non-ally, non-faction players within 1000 units with line-of-sight.
/// </summary>
public sealed class AutoTurret : BaseStructure
{
	[Sync] public bool IsBuilt { get; set; }
	[Sync] public bool IsOn { get; set; }
	[Sync] public int BuildRemaining { get; set; } = 50;

	private const float MaxRange = 1000f;
	private int _lockTicks;
	private TimeUntil _nextScan;
	private TimeUntil _nextShot;
	private TimeSince _lastBuildUse;

	protected override bool UsePhysics => false;
	protected override Vector3 DefaultVisualScale => new( 0.45f, 0.45f, 0.7f );
	protected override Color DefaultVisualColor => Color.FromBytes( 90, 95, 110 );

	protected override void OnStart()
	{
		MaxHealth = 75f;
		Health = MaxHealth;
		RequiredPower = 1;
		DestroyPayout = 500;
		base.OnStart();
	}

	public override string GetStatusText()
	{
		if ( !IsBuilt )
			return $"Building... {50 - BuildRemaining}/50 (Press E)";
		if ( !IsOn )
			return "OFF — Press E to activate";
		if ( !IsPowered )
			return "ON (Low Power — Slow Fire)";
		return $"ACTIVE (Lvl {UpgradeLevel})";
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( !IsBuilt )
		{
			if ( _lastBuildUse < 0.08f ) return;
			_lastBuildUse = 0f;

			BuildRemaining -= player.HasToolkit ? 3 : 1;
			if ( BuildRemaining <= 0 )
			{
				BuildRemaining = 0;
				IsBuilt = true;
				IsOn = true;
				MaxHealth += 225f;
				Health += 225f;
				SetVisualColor( Color.FromBytes( 70, 150, 90 ) );
				BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "Sentry turret built and activated!", NotificationType.Info );
			}
			return;
		}

		if ( player.SteamId != OwnerSteamId )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "This is not your turret!", NotificationType.Warning );
			return;
		}

		IsOn = !IsOn;
		SetVisualColor( IsOn ? Color.FromBytes( 70, 150, 90 ) : Color.FromBytes( 90, 95, 110 ) );
		BaseWarsGameManager.Instance?.SendNotification( player.SteamId, IsOn ? "Sentry turret turned ON." : "Sentry turret turned OFF.", NotificationType.Info );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !IsBuilt || !IsOn ) return;
		if ( !_nextScan ) return;

		// Powered turrets scan every 0.34s; unpowered turrets scan every 2.0s
		_nextScan = IsPowered ? 0.34f : 2.0f;

		var target = FindNearestValidTarget();
		if ( !target.IsValid() )
		{
			_lockTicks = 0;
			return;
		}

		// Aim toward target
		var dir = ((target.Transform.Position + Vector3.Up * 40f) - (Transform.Position + Vector3.Up * 24f)).Normal;
		Transform.Rotation = Rotation.LookAt( dir.WithZ( 0 ), Vector3.Up );

		int requiredLocks = UpgradeLevel >= 2 ? 1 : 2;
		if ( _lockTicks >= requiredLocks )
		{
			FireAt( target );
		}
		else
		{
			_lockTicks++;
		}
	}

	private BaseWarsPlayer FindNearestValidTarget()
	{
		var owner = BaseWarsGameManager.Instance?.GetPlayerBySteamId( OwnerSteamId );

		// Don't fire near map spawn points (mirrors auto_turret_gun/init.lua spawn-camp protection)
		foreach ( var sp in Scene.GetAllComponents<SpawnPoint>() )
		{
			if ( Vector3.DistanceBetween( Transform.Position, sp.Transform.Position ) < MaxRange * 0.75f )
				return null;
		}

		BaseWarsPlayer nearest = null;
		float nearestDist = MaxRange;
		var eyePos = Transform.Position + Vector3.Up * 28f;

		foreach ( var player in Scene.GetAllComponents<BaseWarsPlayer>() )
		{
			if ( !player.IsValid() || player.IsDead ) continue;
			if ( player.SteamId == OwnerSteamId ) continue;
			if ( owner.IsValid() && owner.IsAlliedWith( player ) ) continue;

			float dist = Vector3.DistanceBetween( eyePos, player.Transform.Position );
			if ( dist > nearestDist ) continue;

			var tr = Scene.Trace.Ray( eyePos, player.Transform.Position + Vector3.Up * 36f )
				.IgnoreGameObjectHierarchy( GameObject )
				.Run();

			if ( tr.Hit && tr.GameObject.IsValid() && tr.GameObject.Components.GetInAncestorsOrSelf<BaseWarsPlayer>() == player )
			{
				nearest = player;
				nearestDist = dist;
			}
		}

		return nearest;
	}

	private void FireAt( BaseWarsPlayer target )
	{
		if ( !_nextShot ) return;
		_nextShot = 0.17f;

		float dmg = UpgradeLevel > 0 ? 15f : 10f;
		var ownerObj = BaseWarsGameManager.Instance?.GetPlayerBySteamId( OwnerSteamId )?.GameObject ?? GameObject;

		target.OnDamage( new DamageInfo
		{
			Damage = dmg,
			Attacker = ownerObj,
			Weapon = GameObject,
			Position = target.Transform.Position + Vector3.Up * 36f
		} );
	}
}
