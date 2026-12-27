using System.Collections.Generic;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of powerplant (5 sockets, $5/min) and superpowerplant (10 sockets, $10/min).
/// Automatically supplies power to nearby unpowered BaseStructures within 1024 units.
/// </summary>
public sealed class PowerGenerator : BaseStructure
{
	[Sync] public bool IsSuperGenerator { get; set; }
	[Sync] public int ActiveSockets { get; set; }
	public int MaxSockets => IsSuperGenerator ? 10 : 5;
	private int UpkeepCost => IsSuperGenerator ? 10 : 5;

	private readonly List<BaseStructure> _connectedStructures = new();
	private TimeUntil _nextSocketScan;
	private TimeUntil _nextUpkeep;
	private TimeUntil _warnTimer;
	private TimeUntil _shutoffTimer;
	private bool _warned;

	public override bool CanBeUpgraded => false;

	protected override Vector3 DefaultVisualScale => IsSuperGenerator
		? new Vector3( 0.85f, 0.85f, 0.85f )
		: new Vector3( 0.7f, 0.55f, 0.6f );

	protected override Color DefaultVisualColor => IsSuperGenerator
		? Color.FromBytes( 60, 170, 230 )
		: Color.FromBytes( 220, 180, 40 );

	protected override void OnStart()
	{
		MaxHealth = 300f;
		Health = MaxHealth;
		RequiredPower = 0;
		DestroyPayout = IsSuperGenerator ? 700 : 200;

		base.OnStart();

		if ( Networking.IsHost )
		{
			_nextSocketScan = 0.5f;
			_nextUpkeep = 60f;
			_warnTimer = 1080f;
			_shutoffTimer = 1200f;
		}
	}

	public override string GetStatusText()
	{
		if ( IsInactive ) return "INACTIVE — Press E to restart";
		return $"Supplying {ActiveSockets}/{MaxSockets} sockets (${UpkeepCost}/min)";
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		if ( !_warned && _warnTimer )
		{
			_warned = true;
			IsNearInactive = true;
			SetVisualColor( Color.FromBytes( 255, 150, 150 ) );
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} is about to go inactive! Press E to maintain.", NotificationType.Warning );
		}

		if ( !IsInactive && _shutoffTimer )
		{
			ShutOff();
		}

		if ( _nextUpkeep )
		{
			_nextUpkeep = 60f;
			ChargeUpkeep();
		}

		if ( _nextSocketScan )
		{
			_nextSocketScan = 1f;
			UpdateSockets();
		}
	}

	private void ChargeUpkeep()
	{
		if ( IsInactive ) return;

		var owner = BaseWarsGameManager.Instance?.GetPlayerBySteamId( OwnerSteamId );
		if ( !owner.IsValid() ) return;

		if ( owner.CanAfford( UpkeepCost ) )
		{
			owner.AddMoney( -UpkeepCost );
		}
		else
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} shut off from lack of funds!", NotificationType.Error );
			ShutOff();
		}
	}

	private void ShutOff()
	{
		IsInactive = true;
		SetVisualColor( Color.FromBytes( 220, 40, 40 ) );
		ReleaseAllSockets();
	}

	private void UpdateSockets()
	{
		if ( IsInactive )
		{
			ReleaseAllSockets();
			return;
		}

		// Drop invalid or out-of-range connections
		for ( int i = _connectedStructures.Count - 1; i >= 0; i-- )
		{
			var s = _connectedStructures[i];
			if ( !s.IsValid() || Vector3.DistanceBetween( Transform.Position, s.Transform.Position ) > BaseWarsConfig.PowerDistance )
			{
				if ( s.IsValid() )
					s.CurrentPower = System.Math.Max( 0, s.CurrentPower - 1 );
				_connectedStructures.RemoveAt( i );
			}
		}

		// Fill free sockets with nearby underpowered structures
		if ( _connectedStructures.Count < MaxSockets )
		{
			foreach ( var structure in Scene.GetAllComponents<BaseStructure>() )
			{
				if ( _connectedStructures.Count >= MaxSockets ) break;
				if ( !structure.IsValid() || structure == this || structure.RequiredPower <= 0 ) continue;
				if ( structure.CurrentPower >= structure.RequiredPower ) continue;
				if ( Vector3.DistanceBetween( Transform.Position, structure.Transform.Position ) > BaseWarsConfig.PowerDistance ) continue;

				structure.CurrentPower++;
				_connectedStructures.Add( structure );
			}
		}

		ActiveSockets = _connectedStructures.Count;
	}

	private void ReleaseAllSockets()
	{
		foreach ( var s in _connectedStructures )
		{
			if ( s.IsValid() )
				s.CurrentPower = System.Math.Max( 0, s.CurrentPower - 1 );
		}

		_connectedStructures.Clear();
		ActiveSockets = 0;
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( player.SteamId != OwnerSteamId ) return;

		IsInactive = false;
		IsNearInactive = false;
		_warned = false;
		_warnTimer = 1080f;
		_shutoffTimer = 1200f;
		SetVisualColor( DefaultVisualColor );

		BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} restarted.", NotificationType.Info );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost )
			ReleaseAllSockets();
		base.OnDestroy();
	}
}
