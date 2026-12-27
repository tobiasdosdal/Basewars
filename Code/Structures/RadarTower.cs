using System;
using System.Linq;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of entities/entities/radartower.
/// Charges up to 10 radar scans (1 per 120s) and alerts the owner when a Big Bomb is within 2048 units.
/// Pressing E scans and reports the nearest enemy player's distance & direction.
/// </summary>
public sealed class RadarTower : BaseStructure
{
	[Sync] public int ScanCharges { get; set; } = 1;

	private TimeUntil _nextCharge;
	private TimeUntil _nextBombCheck;
	private bool _notifiedBomb;

	public override bool CanBeUpgraded => false;
	protected override Vector3 DefaultVisualScale => new( 0.45f, 0.45f, 1.25f );
	protected override Color DefaultVisualColor => Color.FromBytes( 90, 160, 210 );

	protected override void OnStart()
	{
		MaxHealth = 250f;
		Health = MaxHealth;
		RequiredPower = 0;
		DestroyPayout = 200;
		base.OnStart();

		if ( Networking.IsHost )
		{
			_nextCharge = 120f;
			_nextBombCheck = 0.5f;
		}
	}

	public override string GetStatusText() => $"Charges: {ScanCharges}/10 — Press E to scan";

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		if ( _nextCharge )
		{
			_nextCharge = 120f;
			if ( ScanCharges < 10 )
			{
				ScanCharges++;
				BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"Radar Tower charged ({ScanCharges}/10).", NotificationType.Info, 3f );
			}
		}

		if ( _nextBombCheck )
		{
			_nextBombCheck = 0.5f;
			bool bombNearby = Scene.GetAllComponents<BigBomb>()
				.Any( b => b.IsValid() && Vector3.DistanceBetween( Transform.Position, b.Transform.Position ) < 2048f );

			if ( bombNearby && !_notifiedBomb )
			{
				_notifiedBomb = true;
				BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, "WARNING: Radar Tower detected a Big Bomb nearby!", NotificationType.Error, 6f );
			}
			else if ( !bombNearby )
			{
				_notifiedBomb = false;
			}
		}
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( player.SteamId != OwnerSteamId ) return;
		if ( ScanCharges <= 0 )
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, "Radar Tower has no scan charges.", NotificationType.Warning );
			return;
		}

		if ( !player.CanAfford( BaseWarsConfig.ScanCost ) )
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"Scan costs ${BaseWarsConfig.ScanCost}.", NotificationType.Error );
			return;
		}

		var nearestEnemy = Scene.GetAllComponents<BaseWarsPlayer>()
			.Where( p => p.IsValid() && !p.IsDead && !player.IsAlliedWith( p ) )
			.OrderBy( p => Vector3.DistanceBetween( Transform.Position, p.Transform.Position ) )
			.FirstOrDefault();

		player.AddMoney( -BaseWarsConfig.ScanCost );
		ScanCharges--;

		if ( !nearestEnemy.IsValid() )
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, "Radar Scan: No hostile players detected.", NotificationType.Info );
			return;
		}

		float dist = Vector3.DistanceBetween( Transform.Position, nearestEnemy.Transform.Position );
		BaseWarsGameManager.Instance?.SendNotification(
			OwnerSteamId,
			$"Radar Scan: Hostile '{nearestEnemy.DisplayName}' detected {dist:0}u away!",
			NotificationType.Warning,
			5f
		);
	}
}
