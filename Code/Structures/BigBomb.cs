using System;
using System.Linq;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of entities/entities/bigbomb.
/// High-end raiding bomb: hold/press E to arm (50 ticks), 120s countdown,
/// can be defused by defenders (60 ticks, faster with Toolkit).
/// On detonation: shatters Snipe Shields within 1024u and deals massive blast damage
/// to players and structures within 1536u.
/// </summary>
public sealed class BigBomb : BaseStructure
{
	[Sync] public bool IsArmed { get; set; }
	[Sync] public float DetonationTimeRemaining { get; set; }
	[Sync] public int ArmProgress { get; set; } = 0;
	[Sync] public int DefuseProgress { get; set; } = 0;

	public override bool CanBeUpgraded => false;

	private const int ArmTicksRequired = 50;
	private const int DefuseTicksRequired = 60;
	private const float FuseDuration = 120f;
	private const float BlastRadius = 1536f;

	private TimeSince _lastInteract;
	private TimeUntil _nextDefuseDecay;

	protected override Vector3 DefaultVisualScale => new( 0.55f, 0.55f, 0.85f );
	protected override Color DefaultVisualColor => Color.FromBytes( 190, 45, 35 );

	protected override void OnStart()
	{
		// BigBomb is indestructible by normal gunfire (must be defused!)
		MaxHealth = 999999f;
		Health = MaxHealth;
		RequiredPower = 0;
		DestroyPayout = 0;
		base.OnStart();
	}

	public override string GetStatusText()
	{
		if ( !IsArmed )
			return $"UNARMED — Press E to arm ({ArmProgress}/{ArmTicksRequired})";

		return $"ARMED! Detonating in {DetonationTimeRemaining:0.0}s — Press E to DEFUSE ({DefuseProgress}/{DefuseTicksRequired})";
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( _lastInteract < 0.08f ) return;
		_lastInteract = 0f;

		if ( !IsArmed )
		{
			ArmProgress += 5;
			if ( ArmProgress >= ArmTicksRequired )
			{
				ArmBomb( player );
			}
		}
		else
		{
			DefuseProgress += player.HasToolkit ? 6 : 3;
			_nextDefuseDecay = 3f;

			if ( DefuseProgress >= DefuseTicksRequired )
			{
				BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "Big Bomb DEFUSED!", NotificationType.Info, 5f );
				BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, "Your Big Bomb has been defused!", NotificationType.Error, 5f );
				GameObject.Destroy();
			}
		}
	}

	private void ArmBomb( BaseWarsPlayer planter )
	{
		IsArmed = true;
		DetonationTimeRemaining = FuseDuration;
		ArmProgress = ArmTicksRequired;
		DefuseProgress = 0;

		var rb = Components.Get<Rigidbody>();
		if ( rb.IsValid() )
			rb.MotionEnabled = false;

		SetVisualColor( Color.FromBytes( 255, 20, 20 ) );

		// Warn owners of structures within blast radius
		var warnedOwners = Scene.GetAllComponents<BaseStructure>()
			.Where( s => s.IsValid() && s != this && Vector3.DistanceBetween( Transform.Position, s.Transform.Position ) <= BlastRadius )
			.Select( s => s.OwnerSteamId )
			.Distinct();

		foreach ( var ownerId in warnedOwners )
		{
			BaseWarsGameManager.Instance?.SendNotification( ownerId, "ALERT: A Big Bomb has been armed near your base! (120s)", NotificationType.Error, 8f );
		}

		BaseWarsGameManager.Instance?.SendNotification( planter.SteamId, "Big Bomb ARMED! 120 seconds until detonation.", NotificationType.Warning, 6f );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !IsArmed ) return;

		DetonationTimeRemaining -= Time.Delta;

		if ( _nextDefuseDecay && DefuseProgress > 0 )
		{
			_nextDefuseDecay = 1f;
			DefuseProgress = Math.Max( 0, DefuseProgress - 2 );
		}

		if ( DetonationTimeRemaining <= 0f )
		{
			Detonate();
		}
	}

	private void Detonate()
	{
		var ownerObj = BaseWarsGameManager.Instance?.GetPlayerBySteamId( OwnerSteamId )?.GameObject ?? GameObject;

		// Shatter nearby Snipe Shields & deal blast damage to players
		foreach ( var player in Scene.GetAllComponents<BaseWarsPlayer>().ToList() )
		{
			if ( !player.IsValid() || player.IsDead ) continue;

			float dist = Vector3.DistanceBetween( Transform.Position, player.Transform.Position );
			if ( dist < 1024f && player.HasSnipeShield )
			{
				player.HasSnipeShield = false;
				BaseWarsGameManager.Instance?.SendNotification( player.SteamId, "The force of the Big Bomb shattered your Snipe Shield!", NotificationType.Error );
			}

			if ( dist <= BlastRadius )
			{
				float falloff = 1f - (dist / BlastRadius);
				player.OnDamage( new DamageInfo
				{
					Damage = 2000f * falloff,
					Attacker = ownerObj,
					Weapon = GameObject,
					Position = Transform.Position
				} );
			}
		}

		// Destroy structures in blast radius
		foreach ( var structure in Scene.GetAllComponents<BaseStructure>().ToList() )
		{
			if ( !structure.IsValid() || structure == this ) continue;
			float dist = Vector3.DistanceBetween( Transform.Position, structure.Transform.Position );
			if ( dist <= BlastRadius )
			{
				structure.OnDamage( new DamageInfo
				{
					Damage = 2500f,
					Attacker = ownerObj,
					Weapon = GameObject,
					Position = Transform.Position
				} );
			}
		}

		GameObject.Destroy();
	}
}
