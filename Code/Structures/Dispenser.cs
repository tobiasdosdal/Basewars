using System;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of entities/entities/dispenser.
/// Restores +15 HP and refills active weapon ammo on Use.
/// Upgrade Level 1: faster cooldown (0.75s vs 1.0s).
/// Upgrade Level 2: also grants +2 Armor per use.
/// </summary>
public sealed class Dispenser : BaseStructure
{
	private TimeUntil _cooldown;

	protected override Vector3 DefaultVisualScale => new( 0.5f, 0.4f, 0.85f );
	protected override Color DefaultVisualColor => Color.FromBytes( 70, 180, 120 );

	protected override void OnStart()
	{
		MaxHealth = 500f;
		Health = MaxHealth;
		RequiredPower = 0;
		DestroyPayout = 200;
		base.OnStart();
	}

	public override string GetStatusText()
	{
		if ( !_cooldown ) return "Recharging...";
		return UpgradeLevel >= 2 ? "Ready (+HP, +Ammo, +Armor)" : "Ready (+HP, +Ammo)";
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( !_cooldown ) return;

		_cooldown = UpgradeLevel > 0 ? 0.75f : 1.0f;

		if ( player.Health < player.MaxHealth )
		{
			player.Health = MathF.Min( player.MaxHealth, player.Health + 15f );
		}

		var inv = player.Components.Get<PlayerWeaponInventory>();
		inv?.RefillActiveWeaponAmmo();

		if ( UpgradeLevel >= 2 && player.Armor < player.MaxArmor )
		{
			player.Armor = MathF.Min( player.MaxArmor, player.Armor + 2f );
		}
	}
}
