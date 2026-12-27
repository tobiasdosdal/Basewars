using System;
using System.Collections.Generic;
using Sandbox;

namespace BaseWars;

public enum DrugType
{
	// Defensive (Type 0)
	Regen,
	Antidote,
	Painkiller,
	Reflect,
	Adrenaline,

	// Offensive (Type 1)
	Steroid,
	Amplifier,
	Leech,
	DoubleJump,
	ArmorPiercer,

	// Weapon Mod (Type 2)
	MagicBullet,
	Focus,
	Shockwave,
	DoubleTap,
	Knockback
}

public sealed record DrugMeta(
	DrugType Type,
	string Name,
	string Symbol,
	Color Color,
	int Category,
	float DefaultDuration
);

/// <summary>
/// Full C# port of gamemode/drugs.lua and gamemode/shared.lua drugtable.
/// Manages all 15 BaseWars drugs, overdose checks, and Stun/Burn/Poison status effects.
/// </summary>
public sealed class PlayerDrugController : Component
{
	public static IReadOnlyDictionary<DrugType, DrugMeta> Metadata { get; } = new Dictionary<DrugType, DrugMeta>
	{
		// Type 0: Defensive
		[DrugType.Regen] = new( DrugType.Regen, "Regeneration", "R", Color.FromBytes( 50, 150, 50 ), 0, BaseWarsConfig.RegenDuration ),
		[DrugType.Antidote] = new( DrugType.Antidote, "Antidote", "A", Color.FromBytes( 50, 150, 150 ), 0, BaseWarsConfig.AntidoteDuration ),
		[DrugType.Painkiller] = new( DrugType.Painkiller, "Painkiller", "P", Color.FromBytes( 50, 50, 150 ), 0, BaseWarsConfig.PainkillerDuration ),
		[DrugType.Reflect] = new( DrugType.Reflect, "Reflect", "M", Color.FromBytes( 100, 125, 0 ), 0, BaseWarsConfig.ReflectDuration ),
		[DrugType.Adrenaline] = new( DrugType.Adrenaline, "Adrenaline", "+", Color.FromBytes( 100, 125, 150 ), 0, BaseWarsConfig.AdrenalineDuration ),

		// Type 1: Offensive
		[DrugType.Steroid] = new( DrugType.Steroid, "Steroids", "S", Color.FromBytes( 150, 50, 50 ), 1, BaseWarsConfig.SteroidDuration ),
		[DrugType.Amplifier] = new( DrugType.Amplifier, "Amplifier", "!", Color.FromBytes( 100, 50, 125 ), 1, BaseWarsConfig.AmpDuration ),
		[DrugType.Leech] = new( DrugType.Leech, "Leech", "L", Color.FromBytes( 120, 20, 20 ), 1, BaseWarsConfig.LeechDuration ),
		[DrugType.DoubleJump] = new( DrugType.DoubleJump, "Double Jump", "^", Color.FromBytes( 100, 100, 100 ), 1, BaseWarsConfig.DoubleJumpDuration ),
		[DrugType.ArmorPiercer] = new( DrugType.ArmorPiercer, "Armor Piercer", "X", Color.FromBytes( 125, 125, 100 ), 1, BaseWarsConfig.ArmorPiercerDuration ),

		// Type 2: Weapon Mod
		[DrugType.MagicBullet] = new( DrugType.MagicBullet, "Magic Bullet", "W", Color.FromBytes( 100, 75, 0 ), 2, BaseWarsConfig.MagicBulletDuration ),
		[DrugType.Focus] = new( DrugType.Focus, "Focus", "F", Color.FromBytes( 200, 125, 50 ), 2, BaseWarsConfig.FocusDuration ),
		[DrugType.Shockwave] = new( DrugType.Shockwave, "Shockwave", "I", Color.FromBytes( 150, 125, 75 ), 2, BaseWarsConfig.ShockwaveDuration ),
		[DrugType.DoubleTap] = new( DrugType.DoubleTap, "Double Tap", "G", Color.FromBytes( 150, 150, 0 ), 2, BaseWarsConfig.DoubleTapDuration ),
		[DrugType.Knockback] = new( DrugType.Knockback, "Knockback", "*", Color.FromBytes( 200, 200, 150 ), 2, BaseWarsConfig.KnockbackDuration ),
	};

	/// <summary>
	/// Synced map of DrugType (as int) -> remaining seconds.
	/// </summary>
	[Sync] public NetDictionary<int, float> ActiveDrugs { get; set; } = new();

	[Sync] public float StunTicks { get; set; }
	[Sync] public float BurnTicks { get; set; }
	[Sync] public float PoisonTicks { get; set; }
	[Sync] public bool IsSuperDrugProtected { get; set; }

	private BaseWarsPlayer _player;
	private GameObject _burnAttacker;
	private GameObject _poisonAttacker;
	private TimeUntil _nextRegenTick;
	private TimeUntil _nextStatusTick;
	private TimeUntil _nextStunTick;

	protected override void OnAwake()
	{
		_player = Components.Get<BaseWarsPlayer>();
	}

	public bool HasDrug( DrugType type ) =>
		ActiveDrugs.TryGetValue( (int)type, out var remaining ) && remaining > 0f;

	public float GetRemainingTime( DrugType type ) =>
		ActiveDrugs.TryGetValue( (int)type, out var remaining ) ? remaining : 0f;

	public void ApplyDrug( DrugType type, float? customDuration = null, bool checkOverdose = true )
	{
		if ( !Networking.IsHost ) return;

		var meta = Metadata[type];
		float duration = customDuration ?? meta.DefaultDuration;
		bool alreadyActive = HasDrug( type );

		if ( type == DrugType.Adrenaline && !alreadyActive && _player.IsValid() )
		{
			_player.MaxHealth *= BaseWarsConfig.DrugAdrenalineHealthMod;
			_player.Health *= BaseWarsConfig.DrugAdrenalineHealthMod;
		}

		ActiveDrugs[(int)type] = duration;

		if ( _player.IsValid() )
		{
			BaseWarsGameManager.Instance?.SendNotification(
				_player.SteamId,
				$"You have taken {meta.Name} ({duration:0}s).",
				NotificationType.Drug,
				3f
			);
		}

		if ( checkOverdose )
			CheckOverdose();
	}

	public void ApplyRandomDrug( float? duration = null )
	{
		if ( !Networking.IsHost ) return;

		var all = Enum.GetValues<DrugType>();
		var candidates = new List<DrugType>();
		foreach ( var d in all )
		{
			if ( !HasDrug( d ) )
				candidates.Add( d );
		}

		if ( candidates.Count == 0 ) return;
		var pick = candidates[Random.Shared.Next( candidates.Count )];
		ApplyDrug( pick, duration ?? BaseWarsConfig.RandomDrugDuration );
	}

	public void ApplyStun( float ticks )
	{
		if ( !Networking.IsHost ) return;
		StunTicks = MathF.Min( 70f, StunTicks + ticks );
	}

	public void ApplyBurn( float ticks, GameObject attacker )
	{
		if ( !Networking.IsHost ) return;
		BurnTicks = MathF.Min( 20f, BurnTicks + ticks );
		_burnAttacker = attacker;
	}

	public void ApplyPoison( float ticks, GameObject attacker )
	{
		if ( !Networking.IsHost ) return;
		PoisonTicks = MathF.Min( 60f, PoisonTicks + ticks );
		_poisonAttacker = attacker;
	}

	public void ClearAll()
	{
		if ( !Networking.IsHost ) return;

		if ( HasDrug( DrugType.Adrenaline ) && _player.IsValid() )
		{
			_player.MaxHealth = 100f;
			_player.Health = MathF.Min( _player.Health, _player.MaxHealth );
		}

		ActiveDrugs.Clear();
		StunTicks = 0f;
		BurnTicks = 0f;
		PoisonTicks = 0f;
		IsSuperDrugProtected = false;
	}

	private void CheckOverdose()
	{
		if ( IsSuperDrugProtected || !_player.IsValid() ) return;

		int count = 0;
		foreach ( var kvp in ActiveDrugs )
		{
			if ( kvp.Value > 0f ) count++;
		}

		int roll = Random.Shared.Next( 1, 11 );
		if ( count >= 5 && roll > 2 )
		{
			_player.ApplyDirectDamage( 150f, GameObject );
			ApplyPoison( 50f, GameObject );
			BaseWarsGameManager.Instance?.SendNotification( _player.SteamId, "You have overdosed!", NotificationType.Error );
		}
		else if ( count == 4 && roll > 4 )
		{
			_player.HasSnipeShield = false;
			_player.ApplyDirectDamage( 90f, GameObject );
			ApplyPoison( 40f, GameObject );
			BaseWarsGameManager.Instance?.SendNotification( _player.SteamId, "You have overdosed!", NotificationType.Error );
		}
		else if ( count == 3 && roll > 5 )
		{
			ApplyPoison( 40f, GameObject );
			_player.ApplyDirectDamage( 60f, GameObject );
			BaseWarsGameManager.Instance?.SendNotification( _player.SteamId, "You are overdosing!", NotificationType.Error );
		}
		else if ( count == 2 && roll > 9 )
		{
			ApplyPoison( 30f, GameObject );
			_player.ApplyDirectDamage( 30f, GameObject );
			BaseWarsGameManager.Instance?.SendNotification( _player.SteamId, "You are overdosing!", NotificationType.Error );
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !_player.IsValid() || _player.IsDead )
			return;

		// Tick active drug timers
		var expired = new List<int>();
		var keys = new List<int>( ActiveDrugs.Keys );
		foreach ( var key in keys )
		{
			float remaining = ActiveDrugs[key] - Time.Delta;
			if ( remaining <= 0f )
			{
				expired.Add( key );
			}
			else
			{
				ActiveDrugs[key] = remaining;
			}
		}

		foreach ( var key in expired )
		{
			ActiveDrugs.Remove( key );
			var type = (DrugType)key;
			OnDrugExpired( type );
		}

		// Regeneration tick (+4 HP or +2 Armor every 1s)
		if ( HasDrug( DrugType.Regen ) && _nextRegenTick )
		{
			_nextRegenTick = 1f;
			if ( _player.Health < _player.MaxHealth )
			{
				_player.Health = MathF.Min( _player.MaxHealth, _player.Health + 4f );
			}
			else if ( _player.Armor < _player.MaxArmor )
			{
				_player.Armor = MathF.Min( _player.MaxArmor, _player.Armor + 2f );
			}
		}

		// Stun tick (every 0.2s)
		if ( StunTicks > 0f && _nextStunTick )
		{
			_nextStunTick = 0.2f;
			StunTicks -= HasDrug( DrugType.Antidote ) ? 4f : 1f;
			if ( StunTicks < 0f ) StunTicks = 0f;
		}

		// Burn & Poison tick (every 1s)
		if ( (BurnTicks > 0f || PoisonTicks > 0f) && _nextStatusTick )
		{
			_nextStatusTick = 1f;

			if ( BurnTicks > 0f )
			{
				BurnTicks -= HasDrug( DrugType.Antidote ) ? 4f : 1f;
				float dmg = MathF.Ceiling( MathF.Max( 1f, BurnTicks ) / 3f );
				_player.ApplyDirectDamage( dmg, _burnAttacker );
				if ( BurnTicks <= 0f ) BurnTicks = 0f;
			}

			if ( PoisonTicks > 0f )
			{
				PoisonTicks -= HasDrug( DrugType.Antidote ) ? 6f : 1f;
				float dmg = MathF.Ceiling( MathF.Max( 1f, PoisonTicks ) / 8f );
				_player.ApplyDirectDamage( dmg, _poisonAttacker );
				if ( PoisonTicks <= 0f ) PoisonTicks = 0f;
			}
		}
	}

	private void OnDrugExpired( DrugType type )
	{
		if ( type == DrugType.Adrenaline && _player.IsValid() )
		{
			_player.MaxHealth = MathF.Max( 100f, _player.MaxHealth / BaseWarsConfig.DrugAdrenalineHealthMod );
			_player.Health = MathF.Min( _player.MaxHealth, _player.Health / BaseWarsConfig.DrugAdrenalineHealthMod );
		}

		if ( _player.IsValid() )
		{
			var meta = Metadata[type];
			BaseWarsGameManager.Instance?.SendNotification( _player.SteamId, $"{meta.Name} wore off.", NotificationType.Drug, 3f );
		}
	}
}
