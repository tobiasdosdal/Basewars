using System;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of drug_lab / meth_lab.
/// Generates drug payouts periodically when powered; upgradable up to level 2.
/// Pressing E dispenses a random drug boost directly to the owner.
/// </summary>
public sealed class DrugLab : BaseStructure
{
	private TimeUntil _nextPayout;
	private TimeUntil _nextDrugBrew;

	protected override Vector3 DefaultVisualScale => new( 0.55f, 0.55f, 0.65f );
	protected override Color DefaultVisualColor => Color.FromBytes( 155, 70, 200 );

	protected override void OnStart()
	{
		MaxHealth = 200f;
		Health = MaxHealth;
		RequiredPower = 1;
		DestroyPayout = 500;
		base.OnStart();

		if ( Networking.IsHost )
		{
			_nextPayout = 35f;
			_nextDrugBrew = 0f;
		}
	}

	public override string GetStatusText()
	{
		if ( !IsPowered ) return $"UNPOWERED ({CurrentPower}/{RequiredPower})";
		return _nextDrugBrew ? $"Ready — Press E for Random Drug (Lvl {UpgradeLevel})" : $"Brewing... (Lvl {UpgradeLevel})";
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !IsPowered ) return;

		if ( _nextPayout )
		{
			_nextPayout = 35f;
			var owner = BaseWarsGameManager.Instance?.GetPlayerBySteamId( OwnerSteamId );
			if ( owner.IsValid() )
			{
				int payout = UpgradeLevel switch
				{
					0 => BaseWarsConfig.MaxDrugLabs * 15 + Random.Shared.Next( 25, 60 ),
					1 => Random.Shared.Next( 120, 180 ),
					_ => Random.Shared.Next( 250, 350 )
				};
				owner.AddMoney( payout );
			}
		}
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( !IsPowered )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "Drug Lab needs power!", NotificationType.Warning );
			return;
		}

		if ( !_nextDrugBrew ) return;
		_nextDrugBrew = UpgradeLevel >= 2 ? 20f : 40f;

		var drugs = player.Components.Get<PlayerDrugController>();
		drugs?.ApplyRandomDrug();
	}
}
