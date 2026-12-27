using System;
using System.Linq;
using Sandbox;

namespace BaseWars;

public struct OwnedWeaponState
{
	public string WeaponId { get; set; }
	public int Clip { get; set; }
	public int Reserve { get; set; }
	public bool IsUpgraded { get; set; }
}

/// <summary>
/// Manages a BaseWarsPlayer's weapons, firing, reloading, upgrading, and drug synergies
/// (DoubleTap, Focus, Shockwave, MagicBullet, Amplifier, ArmorPiercer).
/// </summary>
public sealed class PlayerWeaponInventory : Component
{
	[Sync] public NetList<OwnedWeaponState> Weapons { get; set; } = new();
	[Sync] public int ActiveIndex { get; set; } = 0;

	private BaseWarsPlayer _player;
	private PlayerDrugController _drugs;
	private TimeUntil _nextFire;
	private TimeUntil _reloadFinish;
	private bool _isReloading;

	protected override void OnAwake()
	{
		_player = Components.Get<BaseWarsPlayer>();
		_drugs = Components.Get<PlayerDrugController>();
	}

	protected override void OnStart()
	{
		if ( Networking.IsHost )
		{
			EnsureStarterLoadout();
		}
	}

	public void EnsureStarterLoadout()
	{
		if ( !Networking.IsHost ) return;
		if ( !HasWeapon( "wep_p228" ) )
			GiveWeapon( "wep_p228" );
	}

	public bool HasWeapon( string weaponId ) =>
		Weapons.Any( w => w.WeaponId == weaponId );

	public OwnedWeaponState? GetActiveWeapon()
	{
		if ( Weapons.Count == 0 ) return null;
		int idx = Math.Clamp( ActiveIndex, 0, Weapons.Count - 1 );
		return Weapons[idx];
	}

	public WeaponSpec GetActiveSpec()
	{
		var active = GetActiveWeapon();
		return active.HasValue ? WeaponDefinitions.Get( active.Value.WeaponId ) : null;
	}

	public void GiveWeapon( string weaponId )
	{
		if ( !Networking.IsHost ) return;
		var spec = WeaponDefinitions.Get( weaponId );
		if ( spec is null ) return;

		if ( HasWeapon( weaponId ) )
		{
			RefillWeaponAmmo( weaponId );
			return;
		}

		Weapons.Add( new OwnedWeaponState
		{
			WeaponId = weaponId,
			Clip = spec.ClipSize,
			Reserve = spec.MaxReserve,
			IsUpgraded = false
		} );

		ActiveIndex = Weapons.Count - 1;
	}

	public void RefillWeaponAmmo( string weaponId )
	{
		if ( !Networking.IsHost ) return;
		var spec = WeaponDefinitions.Get( weaponId );
		if ( spec is null ) return;

		for ( int i = 0; i < Weapons.Count; i++ )
		{
			if ( Weapons[i].WeaponId == weaponId )
			{
				var w = Weapons[i];
				w.Reserve = spec.MaxReserve;
				Weapons[i] = w;
				return;
			}
		}
	}

	public void RefillActiveWeaponAmmo()
	{
		var active = GetActiveWeapon();
		if ( active.HasValue )
			RefillWeaponAmmo( active.Value.WeaponId );
	}

	protected override void OnUpdate()
	{
		if ( IsProxy || !_player.IsValid() || _player.IsDead || _player.IsBuyMenuOpen )
			return;

		// Slot selection
		if ( Input.Pressed( "Slot1" ) ) RpcSelectSlot( 0 );
		if ( Input.Pressed( "Slot2" ) ) RpcSelectSlot( 1 );
		if ( Input.Pressed( "Slot3" ) ) RpcSelectSlot( 2 );
		if ( Input.Pressed( "Slot4" ) ) RpcSelectSlot( 3 );
		if ( Input.Pressed( "Slot5" ) ) RpcSelectSlot( 4 );
		if ( Input.Pressed( "SlotNext" ) && Weapons.Count > 1 ) RpcSelectSlot( (ActiveIndex + 1) % Weapons.Count );
		if ( Input.Pressed( "SlotPrev" ) && Weapons.Count > 1 ) RpcSelectSlot( (ActiveIndex - 1 + Weapons.Count) % Weapons.Count );

		if ( Input.Pressed( "reload" ) )
			RpcReload();

		var spec = GetActiveSpec();
		if ( spec is null ) return;

		bool wantsFire = spec.Automatic ? Input.Down( "attack1" ) : Input.Pressed( "attack1" );
		if ( wantsFire && _nextFire )
		{
			RpcFirePrimary( _player.GetEyeRay().Position, _player.EyeAngles.Forward );
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		if ( _isReloading && _reloadFinish )
		{
			_isReloading = false;
			CompleteReload();
		}
	}

	[Rpc.Host]
	private void RpcSelectSlot( int index )
	{
		if ( Weapons.Count == 0 ) return;
		ActiveIndex = Math.Clamp( index, 0, Weapons.Count - 1 );
		_isReloading = false;
	}

	[Rpc.Host]
	private void RpcReload()
	{
		if ( _isReloading || Weapons.Count == 0 ) return;
		int idx = Math.Clamp( ActiveIndex, 0, Weapons.Count - 1 );
		var w = Weapons[idx];
		var spec = WeaponDefinitions.Get( w.WeaponId );
		if ( spec is null || spec.Kind is WeaponKind.Welder or WeaponKind.MedKit ) return;
		if ( w.Clip >= spec.ClipSize || w.Reserve <= 0 ) return;

		_isReloading = true;
		_reloadFinish = 1.5f;
	}

	private void CompleteReload()
	{
		if ( Weapons.Count == 0 ) return;
		int idx = Math.Clamp( ActiveIndex, 0, Weapons.Count - 1 );
		var w = Weapons[idx];
		var spec = WeaponDefinitions.Get( w.WeaponId );
		if ( spec is null ) return;

		int needed = spec.ClipSize - w.Clip;
		int transfer = Math.Min( needed, w.Reserve );
		w.Clip += transfer;
		w.Reserve -= transfer;
		Weapons[idx] = w;
	}

	[Rpc.Host]
	private void RpcFirePrimary( Vector3 origin, Vector3 forward )
	{
		if ( !_player.IsValid() || _player.IsDead || _isReloading || !_nextFire ) return;
		if ( Weapons.Count == 0 ) return;

		int idx = Math.Clamp( ActiveIndex, 0, Weapons.Count - 1 );
		var w = Weapons[idx];
		var spec = WeaponDefinitions.Get( w.WeaponId );
		if ( spec is null ) return;

		bool consumesAmmo = spec.Kind is WeaponKind.Hitscan or WeaponKind.Explosive;
		if ( consumesAmmo )
		{
			if ( w.Clip <= 0 )
			{
				RpcReload();
				return;
			}
			w.Clip--;
			Weapons[idx] = w;
		}

		float fireDelay = spec.FireDelay;
		if ( w.IsUpgraded ) fireDelay *= 0.85f;
		if ( _drugs.IsValid() && _drugs.HasDrug( DrugType.DoubleTap ) )
			fireDelay *= BaseWarsConfig.DrugDoubleTapFireRateMod;

		_nextFire = fireDelay;

		float damage = spec.Damage * (w.IsUpgraded ? 1.25f : 1.0f);
		float spread = spec.Spread;
		if ( _drugs.IsValid() && _drugs.HasDrug( DrugType.Focus ) )
			spread *= 0.35f;

		switch ( spec.Kind )
		{
			case WeaponKind.Hitscan:
				FireHitscan( origin, forward.Normal, spec, damage, spread );
				break;
			case WeaponKind.Explosive:
				FireExplosive( origin, forward.Normal, spec, damage );
				break;
			case WeaponKind.Welder:
				FireWelder( origin, forward.Normal, spec, damage );
				break;
			case WeaponKind.MedKit:
				FireMedKit( origin, forward.Normal, spec, damage );
				break;
		}
	}

	private void FireHitscan( Vector3 origin, Vector3 dir, WeaponSpec spec, float damage, float spread )
	{
		bool hasMagicBullet = _drugs.IsValid() && _drugs.HasDrug( DrugType.MagicBullet );
		bool hasShockwave = _drugs.IsValid() && _drugs.HasDrug( DrugType.Shockwave );

		for ( int i = 0; i < spec.Pellets; i++ )
		{
			var pelletDir = (dir + Vector3.Random * spread).Normal;
			if ( hasMagicBullet )
			{
				pelletDir = ApplyMagicBulletAssist( origin, pelletDir );
			}

			var tr = Scene.Trace.Ray( origin, origin + pelletDir * spec.Range )
				.IgnoreGameObjectHierarchy( GameObject )
				.Run();

			if ( !tr.Hit || !tr.GameObject.IsValid() ) continue;

			var dmgTarget = tr.GameObject.Components.GetInAncestorsOrSelf<Component.IDamageable>();
			dmgTarget?.OnDamage( new DamageInfo
			{
				Damage = damage,
				Attacker = GameObject,
				Weapon = GameObject,
				Position = tr.HitPosition
			} );

			if ( hasShockwave )
			{
				ApplySplashDamage( tr.HitPosition, 120f, damage * 0.45f * BaseWarsConfig.DrugShockwaveMultiplier );
			}
		}
	}

	private Vector3 ApplyMagicBulletAssist( Vector3 origin, Vector3 dir )
	{
		BaseWarsPlayer best = null;
		float bestDot = 0.94f; // ~20 degree cone

		foreach ( var other in Scene.GetAllComponents<BaseWarsPlayer>() )
		{
			if ( !other.IsValid() || other.IsDead || _player.IsAlliedWith( other ) ) continue;
			var toTarget = ((other.Transform.Position + Vector3.Up * 38f) - origin).Normal;
			float dot = Vector3.Dot( dir, toTarget );
			if ( dot > bestDot )
			{
				bestDot = dot;
				best = other;
			}
		}

		return best.IsValid()
			? ((best.Transform.Position + Vector3.Up * 38f) - origin).Normal
			: dir;
	}

	private void FireExplosive( Vector3 origin, Vector3 dir, WeaponSpec spec, float damage )
	{
		var tr = Scene.Trace.Ray( origin, origin + dir * spec.Range )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		var hitPos = tr.Hit ? tr.HitPosition : tr.EndPosition;
		ApplySplashDamage( hitPos, spec.SplashRadius, damage );
	}

	private void ApplySplashDamage( Vector3 center, float radius, float maxDamage )
	{
		foreach ( var target in Scene.GetAllComponents<Component.IDamageable>().ToList() )
		{
			if ( target is not Component comp || !comp.IsValid() ) continue;
			float dist = Vector3.DistanceBetween( center, comp.Transform.Position );
			if ( dist > radius ) continue;

			float falloff = 1f - (dist / radius);
			target.OnDamage( new DamageInfo
			{
				Damage = maxDamage * falloff,
				Attacker = GameObject,
				Weapon = GameObject,
				Position = center
			} );
		}
	}

	private void FireWelder( Vector3 origin, Vector3 dir, WeaponSpec spec, float damage )
	{
		var tr = Scene.Trace.Ray( origin, origin + dir * spec.Range )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		if ( !tr.Hit || !tr.GameObject.IsValid() ) return;

		var structure = tr.GameObject.Components.GetInAncestorsOrSelf<BaseStructure>();
		if ( structure.IsValid() )
		{
			structure.OnDamage( new DamageInfo
			{
				Damage = damage * 1.5f,
				Attacker = GameObject,
				Weapon = GameObject,
				Position = tr.HitPosition
			} );
		}
	}

	private void FireMedKit( Vector3 origin, Vector3 dir, WeaponSpec spec, float healAmount )
	{
		var tr = Scene.Trace.Ray( origin, origin + dir * spec.Range )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		var targetPlayer = tr.Hit ? tr.GameObject?.Components.GetInAncestorsOrSelf<BaseWarsPlayer>() : null;
		if ( targetPlayer.IsValid() && !targetPlayer.IsDead )
		{
			targetPlayer.Health = MathF.Min( targetPlayer.MaxHealth, targetPlayer.Health + healAmount );
		}
		else
		{
			_player.Health = MathF.Min( _player.MaxHealth, _player.Health + healAmount * 0.8f );
		}
	}
}
