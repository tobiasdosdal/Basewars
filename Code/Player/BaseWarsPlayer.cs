using System;
using System.Linq;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Core BaseWars player component for s&box.
/// Handles first-person movement, camera, money & persistence, allies/factions,
/// drug-modified combat damage, structure interaction/upgrading, and respawning.
/// </summary>
public sealed class BaseWarsPlayer : Component, Component.IDamageable
{
	public static BaseWarsPlayer Local { get; private set; }

	[Sync] public ulong SteamId { get; set; }
	[Sync] public string DisplayName { get; set; } = "Citizen";

	[Sync] public int Money { get; set; } = BaseWarsConfig.StartingMoney;
	[Sync] public float Health { get; set; } = 100f;
	[Sync] public float MaxHealth { get; set; } = 100f;
	[Sync] public float Armor { get; set; } = 0f;
	[Sync] public float MaxArmor { get; set; } = 100f;
	[Sync] public bool IsDead { get; set; }

	[Sync] public int FactionId { get; set; } = 1;
	[Sync] public string FactionName { get; set; } = "Citizen";
	[Sync] public Color FactionColor { get; set; } = Color.FromBytes( 125, 125, 125 );
	[Sync] public bool IsFactionLeader { get; set; }

	[Sync] public bool HasHelmet { get; set; }
	[Sync] public bool HasSnipeShield { get; set; }
	[Sync] public bool HasToolkit { get; set; }
	[Sync] public bool IsAfk { get; set; }

	[Sync] public int Kills { get; set; }
	[Sync] public int Deaths { get; set; }
	[Sync] public Angles EyeAngles { get; set; }

	[Sync] public NetList<ulong> AlliedSteamIds { get; set; } = new();

	// Local UI state
	public bool IsBuyMenuOpen { get; set; }
	public BaseStructure LookedAtStructure { get; private set; }

	private CharacterController _cc;
	private CameraComponent _camera;
	private PlayerDrugController _drugs;
	private PlayerWeaponInventory _inventory;

	private bool _hasDoubleJumped;
	private TimeSince _timeSinceLastInput;
	private TimeUntil _respawnTimer;

	private const float BaseWalkSpeed = 190f;
	private const float BaseRunSpeed = 300f;
	private const float SteroidWalkSpeed = 330f;
	private const float SteroidRunSpeed = 520f;
	private const float Gravity = 800f;
	private const float JumpSpeed = 310f;

	protected override void OnAwake()
	{
		_cc = Components.Get<CharacterController>();
		_camera = Components.GetInDescendantsOrSelf<CameraComponent>();
		_drugs = Components.Get<PlayerDrugController>();
		_inventory = Components.Get<PlayerWeaponInventory>();
	}

	protected override void OnStart()
	{
		if ( !IsProxy )
		{
			Local = this;
			if ( _camera.IsValid() )
				_camera.IsMainCamera = true;

			// Hide own body visual in first person
			var body = GameObject.Children.FirstOrDefault( c => c.Name == "BodyVisual" );
			if ( body.IsValid() )
				body.Enabled = false;
		}
		else
		{
			if ( _camera.IsValid() )
				_camera.IsMainCamera = false;
		}
	}

	protected override void OnDestroy()
	{
		if ( Local == this )
			Local = null;
	}

	// =========================================================================
	// Economy & Persistence (replaces gamemode/money.lua SQLite)
	// =========================================================================

	public bool CanAfford( int amount ) => amount >= 0 && Money >= amount;

	public void AddMoney( int amount )
	{
		if ( !Networking.IsHost ) return;

		if ( IsAfk && amount > 0 )
		{
			amount = -amount;
			BaseWarsGameManager.Instance?.SendNotification( SteamId, $"You are AFK! You lost ${-amount:N0}!", NotificationType.Error );
		}

		long next = (long)Money + amount;
		Money = (int)Math.Clamp( next, 0, BaseWarsConfig.MaxMoney );
		SavePersistedMoney();
	}

	private string GetMoneySavePath() => $"basewars_money_{SteamId}.json";

	public void LoadPersistedMoney()
	{
		if ( !Networking.IsHost || SteamId == 0 ) return;

		var path = GetMoneySavePath();
		if ( FileSystem.Data.FileExists( path ) )
		{
			var saved = FileSystem.Data.ReadJson<int>( path );
			Money = Math.Clamp( saved, 0, BaseWarsConfig.MaxMoney );
		}
		else
		{
			Money = BaseWarsConfig.StartingMoney;
			SavePersistedMoney();
		}
	}

	public void SavePersistedMoney()
	{
		if ( !Networking.IsHost || SteamId == 0 ) return;
		FileSystem.Data.WriteJson( GetMoneySavePath(), Money );
	}

	// =========================================================================
	// Allies & Factions
	// =========================================================================

	public bool IsAlliedWith( BaseWarsPlayer other )
	{
		if ( !other.IsValid() ) return false;
		if ( other == this ) return true;
		if ( FactionId > 1 && other.FactionId == FactionId ) return true;
		return AlliedSteamIds.Contains( other.SteamId );
	}

	[Rpc.Host]
	public void RequestToggleAlly( ulong targetSteamId )
	{
		if ( AlliedSteamIds.Contains( targetSteamId ) )
			AlliedSteamIds.Remove( targetSteamId );
		else
			AlliedSteamIds.Add( targetSteamId );
	}

	// =========================================================================
	// Update & Movement
	// =========================================================================

	protected override void OnUpdate()
	{
		if ( IsProxy ) return;

		if ( Input.Pressed( "BuyMenu" ) )
		{
			IsBuyMenuOpen = !IsBuyMenuOpen;
		}

		if ( IsDead ) return;

		if ( !IsBuyMenuOpen )
		{
			var look = Input.AnalogLook;
			var angles = EyeAngles;
			angles.pitch = Math.Clamp( angles.pitch + look.pitch, -89f, 89f );
			angles.yaw += look.yaw;
			angles.roll = 0f;
			EyeAngles = angles;

			if ( look.pitch != 0f || look.yaw != 0f || Input.AnalogMove.LengthSquared > 0.01f )
			{
				_timeSinceLastInput = 0f;
				if ( IsAfk ) RpcSetAfk( false );
			}
		}

		if ( _camera.IsValid() )
		{
			_camera.Transform.Rotation = EyeAngles.ToRotation();
		}

		Transform.Rotation = Rotation.FromYaw( EyeAngles.yaw );

		UpdateLookTarget();

		if ( !IsBuyMenuOpen )
		{
			if ( Input.Pressed( "use" ) )
				TryUseLookTarget();

			if ( Input.Pressed( "Upgrade" ) )
				TryUpgradeLookTarget();
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && IsDead && _respawnTimer )
		{
			Respawn();
			return;
		}

		if ( IsProxy || IsDead || !_cc.IsValid() ) return;

		if ( !IsAfk && _timeSinceLastInput > BaseWarsConfig.AfkTimeoutSeconds )
		{
			RpcSetAfk( true );
		}

		bool hasSteroids = _drugs.IsValid() && _drugs.HasDrug( DrugType.Steroid );
		float stunPenalty = _drugs.IsValid() ? _drugs.StunTicks * 2f : 0f;

		float walkSpeed = MathF.Max( 80f, (hasSteroids ? SteroidWalkSpeed : BaseWalkSpeed) - stunPenalty );
		float runSpeed = MathF.Max( 100f, (hasSteroids ? SteroidRunSpeed : BaseRunSpeed) - stunPenalty * 1.3f );

		Vector3 wishDir = Vector3.Zero;
		if ( !IsBuyMenuOpen )
		{
			var move = Input.AnalogMove;
			var rot = Rotation.FromYaw( EyeAngles.yaw );
			wishDir = (rot.Forward * move.x + rot.Left * move.y).WithZ( 0 ).Normal;
		}

		float targetSpeed = Input.Down( "Run" ) ? runSpeed : walkSpeed;
		if ( Input.Down( "Duck" ) ) targetSpeed *= 0.5f;

		if ( _cc.IsOnGround )
		{
			_hasDoubleJumped = false;
			_cc.Velocity = _cc.Velocity.WithZ( 0 );
			_cc.Accelerate( wishDir * targetSpeed );
			_cc.ApplyFriction( 6f );

			if ( !IsBuyMenuOpen && Input.Pressed( "Jump" ) )
			{
				_cc.Punch( Vector3.Up * JumpSpeed );
			}
		}
		else
		{
			_cc.Accelerate( wishDir * targetSpeed * 0.25f );
			_cc.Velocity += Vector3.Down * Gravity * Time.Delta;

			// Double Jump drug support
			if ( !IsBuyMenuOpen && !_hasDoubleJumped && _drugs.IsValid() && _drugs.HasDrug( DrugType.DoubleJump ) && Input.Pressed( "Jump" ) )
			{
				_hasDoubleJumped = true;
				_cc.Velocity = _cc.Velocity.WithZ( JumpSpeed * 1.05f );
			}
		}

		_cc.Move();
	}

	[Rpc.Host]
	private void RpcSetAfk( bool afk )
	{
		IsAfk = afk;
	}

	// =========================================================================
	// Interaction & Placement Traces
	// =========================================================================

	public Ray GetEyeRay()
	{
		var origin = _camera.IsValid()
			? _camera.Transform.Position
			: Transform.Position + Vector3.Up * 56f;
		return new Ray( origin, EyeAngles.Forward );
	}

	public Vector3 GetPlacementPosition( float maxDist = 110f )
	{
		var ray = GetEyeRay();
		var tr = Scene.Trace.Ray( ray, maxDist )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		return tr.Hit ? tr.HitPosition + tr.Normal * 16f : ray.Position + ray.Forward * maxDist;
	}

	private void UpdateLookTarget()
	{
		var tr = Scene.Trace.Ray( GetEyeRay(), 160f )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		LookedAtStructure = tr.Hit ? tr.GameObject?.Components.GetInAncestorsOrSelf<BaseStructure>() : null;
	}

	private void TryUseLookTarget()
	{
		var tr = Scene.Trace.Ray( GetEyeRay(), 150f )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		if ( !tr.Hit || !tr.GameObject.IsValid() ) return;

		var moneyBag = tr.GameObject.Components.GetInAncestorsOrSelf<MoneyBag>();
		if ( moneyBag.IsValid() )
		{
			moneyBag.RequestCollect();
			return;
		}

		var structure = tr.GameObject.Components.GetInAncestorsOrSelf<BaseStructure>();
		if ( structure.IsValid() )
		{
			structure.RequestUse();
		}
	}

	private void TryUpgradeLookTarget()
	{
		if ( LookedAtStructure.IsValid() )
		{
			LookedAtStructure.RequestUpgrade();
		}
	}

	// =========================================================================
	// Damage & Death (with BaseWars Drug & Gear Modifiers)
	// =========================================================================

	public void OnDamage( in DamageInfo damage )
	{
		if ( !Networking.IsHost || IsDead ) return;

		float amount = damage.Damage;
		var attackerPlayer = damage.Attacker?.Components.GetInAncestorsOrSelf<BaseWarsPlayer>();
		var attackerDrugs = attackerPlayer?.Components.Get<PlayerDrugController>();

		// Attacker drug modifiers
		if ( attackerDrugs.IsValid() )
		{
			if ( attackerDrugs.HasDrug( DrugType.Amplifier ) )
				amount *= BaseWarsConfig.DrugAmplifierDamageMod;

			if ( attackerDrugs.HasDrug( DrugType.ArmorPiercer ) && Armor > 0f )
				amount *= BaseWarsConfig.DrugArmorPiercerMod;

			if ( attackerDrugs.HasDrug( DrugType.Knockback ) && _cc.IsValid() )
			{
				var pushDir = (Transform.Position - damage.Attacker.Transform.Position).Normal;
				_cc.Punch( pushDir * 350f + Vector3.Up * 140f );
			}
		}

		// Defender drug & gear modifiers
		if ( _drugs.IsValid() )
		{
			if ( _drugs.HasDrug( DrugType.Painkiller ) )
				amount *= BaseWarsConfig.DrugPainkillerDamageMod;

			if ( _drugs.HasDrug( DrugType.Reflect ) && attackerPlayer.IsValid() && attackerPlayer != this )
			{
				attackerPlayer.ApplyDirectDamage( amount * BaseWarsConfig.DrugReflectRatio, GameObject );
			}
		}

		if ( HasSnipeShield && amount >= 65f )
		{
			HasSnipeShield = false;
			BaseWarsGameManager.Instance?.SendNotification( SteamId, "Your Snipe Shield absorbed a heavy hit!", NotificationType.Warning );
			return;
		}

		if ( HasHelmet && damage.Tags.Contains( "headshot" ) )
		{
			amount *= 0.45f;
			HasHelmet = false;
		}

		// Leech heals attacker
		if ( attackerDrugs.IsValid() && attackerDrugs.HasDrug( DrugType.Leech ) && attackerPlayer.IsValid() && attackerPlayer != this )
		{
			attackerPlayer.Health = MathF.Min( attackerPlayer.MaxHealth, attackerPlayer.Health + amount * BaseWarsConfig.DrugLeechRatio );
		}

		// Absorb partial damage with Armor
		if ( Armor > 0f )
		{
			float absorbed = MathF.Min( Armor, amount * 0.6f );
			Armor -= absorbed;
			amount -= absorbed;
		}

		ApplyDirectDamage( amount, damage.Attacker );
	}

	public void ApplyDirectDamage( float amount, GameObject attacker )
	{
		if ( !Networking.IsHost || IsDead ) return;

		Health -= amount;
		if ( Health <= 0f )
		{
			Die( attacker );
		}
	}

	private void Die( GameObject attacker )
	{
		IsDead = true;
		Health = 0f;
		Armor = 0f;
		Deaths++;
		_respawnTimer = 4f;

		var attackerPlayer = attacker?.Components.GetInAncestorsOrSelf<BaseWarsPlayer>();
		if ( attackerPlayer.IsValid() )
		{
			if ( attackerPlayer == this )
				attackerPlayer.Kills--;
			else
				attackerPlayer.Kills++;
		}

		_drugs?.ClearAll();
		HasHelmet = false;
		HasSnipeShield = false;
		HasToolkit = false;

		BaseWarsGameManager.Instance?.SendNotification( SteamId, "You died! Respawning in 4 seconds...", NotificationType.Error, 4f );
	}

	private void Respawn()
	{
		if ( !Networking.IsHost ) return;

		IsDead = false;
		MaxHealth = 100f;
		Health = MaxHealth;
		Armor = 0f;

		var spawn = BaseWarsGameManager.Instance?.GetSpawnTransformForPlayer( this )
			?? new Transform( new Vector3( 0, 0, 32 ), Rotation.Identity );

		Transform.World = spawn;
		if ( _cc.IsValid() )
			_cc.Velocity = Vector3.Zero;

		_inventory?.EnsureStarterLoadout();
	}
}
