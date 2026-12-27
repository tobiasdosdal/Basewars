using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace BaseWars;

/// <summary>
/// Central networked game manager for BaseWars [RGaming] on s&box.
/// Handles player spawning, Payday economy ticks, Faction/Tribe management,
/// shop purchases, structure limits, and notifications.
/// </summary>
public sealed class BaseWarsGameManager : Component, Component.INetworkListener
{
	public static BaseWarsGameManager Instance { get; private set; }

	[Property] public GameObject PlayerPrefab { get; set; }

	[Sync] public NetList<FactionInfo> Factions { get; set; } = new();

	// Server-only password map for password-protected factions
	private readonly Dictionary<string, string> _factionPasswords = new( StringComparer.OrdinalIgnoreCase );
	private int _nextFactionId = 2; // 1 = Citizen (default)
	private TimeUntil _nextPayday;

	// Local client notification feed
	public List<HudNotification> LocalNotifications { get; } = new();

	protected override void OnAwake()
	{
		Instance = this;
	}

	protected override void OnStart()
	{
		if ( Networking.IsHost )
		{
			_nextPayday = BaseWarsConfig.PaydayIntervalSeconds;
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost )
			return;

		if ( _nextPayday )
		{
			_nextPayday = BaseWarsConfig.PaydayIntervalSeconds;
			RunPayday();
		}
	}

	// =========================================================================
	// Network Lifecycle (Component.INetworkListener)
	// =========================================================================

	public void OnActive( Connection connection )
	{
		if ( !Networking.IsHost )
			return;

		var spawnTransform = GetMapSpawnTransform();
		GameObject playerObj;

		if ( PlayerPrefab.IsValid() )
		{
			playerObj = PlayerPrefab.Clone( spawnTransform );
		}
		else
		{
			playerObj = CreateDefaultPlayerObject( spawnTransform );
		}

		playerObj.Name = $"Player - {connection.DisplayName}";

		var bwPlayer = playerObj.Components.GetOrCreate<BaseWarsPlayer>();
		bwPlayer.SteamId = connection.SteamId;
		bwPlayer.DisplayName = connection.DisplayName;
		bwPlayer.LoadPersistedMoney();

		playerObj.NetworkSpawn( connection );

		SendNotification( connection.SteamId, $"Welcome to BaseWars [RGaming], {connection.DisplayName}! Press B to open the Buy Menu.", NotificationType.Info, 6f );
	}

	public void OnDisconnected( Connection connection )
	{
		if ( !Networking.IsHost )
			return;

		// Clean up all structures owned by the disconnecting player (mirrors ENT:Think owner check)
		foreach ( var structure in Scene.GetAllComponents<BaseStructure>().ToList() )
		{
			if ( structure.OwnerSteamId == connection.SteamId )
			{
				structure.GameObject.Destroy();
			}
		}

		foreach ( var player in Scene.GetAllComponents<BaseWarsPlayer>().ToList() )
		{
			if ( player.SteamId == connection.SteamId )
			{
				player.SavePersistedMoney();
				player.GameObject.Destroy();
			}
		}
	}

	private GameObject CreateDefaultPlayerObject( Transform spawnTransform )
	{
		var go = Scene.CreateObject();
		go.Transform.World = spawnTransform;
		go.Tags.Add( "player" );

		var cc = go.Components.Create<CharacterController>();
		cc.Radius = 16f;
		cc.Height = 64f;

		var body = Scene.CreateObject();
		body.Name = "BodyVisual";
		body.SetParent( go, false );
		body.Transform.LocalPosition = new Vector3( 0, 0, 32 );
		body.Transform.LocalScale = new Vector3( 0.6f, 0.6f, 1.3f );
		var renderer = body.Components.Create<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = Color.FromBytes( 80, 140, 220 );

		var camObj = Scene.CreateObject();
		camObj.Name = "EyeCamera";
		camObj.SetParent( go, false );
		camObj.Transform.LocalPosition = new Vector3( 0, 0, 56 );
		var cam = camObj.Components.Create<CameraComponent>();
		cam.FieldOfView = 85f;
		cam.IsMainCamera = false; // Enabled only for local owner in BaseWarsPlayer.OnStart

		go.Components.Create<BaseWarsPlayer>();
		go.Components.Create<PlayerDrugController>();
		go.Components.Create<PlayerWeaponInventory>();

		return go;
	}

	public Transform GetSpawnTransformForPlayer( BaseWarsPlayer player )
	{
		if ( player.IsValid() )
		{
			var customSpawn = Scene.GetAllComponents<SpawnPointStructure>()
				.FirstOrDefault( s => s.IsValid() && s.OwnerSteamId == player.SteamId );

			if ( customSpawn.IsValid() )
			{
				return new Transform( customSpawn.Transform.Position + Vector3.Up * 16f, customSpawn.Transform.Rotation );
			}
		}

		return GetMapSpawnTransform();
	}

	public Transform GetMapSpawnTransform()
	{
		var spawns = Scene.GetAllComponents<SpawnPoint>().ToList();
		if ( spawns.Count > 0 )
		{
			var pick = spawns[Random.Shared.Next( spawns.Count )];
			return pick.Transform.World;
		}

		return new Transform( new Vector3( 0, 0, 32 ), Rotation.Identity );
	}

	// =========================================================================
	// Payday System (from gamemode/init.lua & gamemode/player.lua)
	// =========================================================================

	private void RunPayday()
	{
		foreach ( var player in Scene.GetAllComponents<BaseWarsPlayer>() )
		{
			if ( !player.IsValid() )
				continue;

			if ( player.IsAfk )
			{
				SendNotification( player.SteamId, "You are AFK — no Payday received.", NotificationType.Warning, 4f );
				continue;
			}

			int amount = 1;
			if ( !player.CanAfford( 20000 ) ) amount += Random.Shared.Next( 25, 38 );
			if ( !player.CanAfford( 10000 ) ) amount += Random.Shared.Next( 50, 76 );
			if ( !player.CanAfford( 5000 ) ) amount += Random.Shared.Next( 100, 151 );
			if ( !player.CanAfford( 1500 ) ) amount += Random.Shared.Next( 200, 301 );

			player.AddMoney( amount );

			string msg = amount > 1
				? $"Payday! You received ${amount:N0}."
				: "You're rich! You received $1 for Payday.";

			SendNotification( player.SteamId, msg, NotificationType.Money, 4f );
		}
	}

	// =========================================================================
	// Faction / Tribe System (from gamemode/init.lua)
	// =========================================================================

	[Rpc.Host]
	public void RequestCreateFaction( string name, Color color, string password )
	{
		var caller = GetPlayerByConnection( Rpc.Caller );
		if ( !caller.IsValid() ) return;

		name = name?.Trim() ?? "";
		if ( string.IsNullOrWhiteSpace( name ) || name.Length > 24 )
		{
			SendNotification( caller.SteamId, "Faction name must be 1-24 characters.", NotificationType.Error );
			return;
		}

		if ( Factions.Any( f => string.Equals( f.Name, name, StringComparison.OrdinalIgnoreCase ) ) )
		{
			SendNotification( caller.SteamId, $"Faction '{name}' already exists.", NotificationType.Error );
			return;
		}

		var info = new FactionInfo
		{
			Id = _nextFactionId++,
			Name = name,
			Color = color,
			HasPassword = !string.IsNullOrEmpty( password ),
			LeaderSteamId = caller.SteamId
		};

		Factions.Add( info );
		if ( info.HasPassword )
			_factionPasswords[name] = password;

		caller.FactionId = info.Id;
		caller.FactionName = info.Name;
		caller.FactionColor = info.Color;
		caller.IsFactionLeader = true;

		SendNotification( caller.SteamId, $"Successfully created faction '{name}'.", NotificationType.Info );
	}

	[Rpc.Host]
	public void RequestJoinFaction( string name, string password )
	{
		var caller = GetPlayerByConnection( Rpc.Caller );
		if ( !caller.IsValid() ) return;

		var faction = Factions.FirstOrDefault( f => string.Equals( f.Name, name, StringComparison.OrdinalIgnoreCase ) );
		if ( faction.Id == 0 )
		{
			SendNotification( caller.SteamId, $"Faction '{name}' not found.", NotificationType.Error );
			return;
		}

		if ( faction.HasPassword )
		{
			if ( !_factionPasswords.TryGetValue( faction.Name, out var expected ) || expected != (password ?? "") )
			{
				SendNotification( caller.SteamId, "Incorrect faction password.", NotificationType.Error );
				return;
			}
		}

		caller.FactionId = faction.Id;
		caller.FactionName = faction.Name;
		caller.FactionColor = faction.Color;
		caller.IsFactionLeader = faction.LeaderSteamId == caller.SteamId;

		SendNotification( caller.SteamId, $"Joined faction '{faction.Name}'.", NotificationType.Info );
	}

	[Rpc.Host]
	public void RequestLeaveFaction()
	{
		var caller = GetPlayerByConnection( Rpc.Caller );
		if ( !caller.IsValid() ) return;

		caller.FactionId = 1;
		caller.FactionName = "Citizen";
		caller.FactionColor = Color.FromBytes( 125, 125, 125 );
		caller.IsFactionLeader = false;

		SendNotification( caller.SteamId, "Left your faction.", NotificationType.Info );
	}

	// =========================================================================
	// Shop & Spawning RPC
	// =========================================================================

	[Rpc.Host]
	public void RequestBuyItem( string itemId )
	{
		var player = GetPlayerByConnection( Rpc.Caller );
		if ( !player.IsValid() || player.IsDead )
			return;

		var item = ShopCatalog.GetById( itemId );
		if ( item is null )
		{
			SendNotification( player.SteamId, "Unknown shop item.", NotificationType.Error );
			return;
		}

		if ( !player.CanAfford( item.Cost ) )
		{
			SendNotification( player.SteamId, $"You need ${item.Cost:N0} to buy {item.Name}.", NotificationType.Error );
			return;
		}

		if ( item.MaxLimit > 0 )
		{
			int ownedCount = CountOwnedStructures( player.SteamId, item.LimitGroup );
			if ( ownedCount >= item.MaxLimit )
			{
				SendNotification( player.SteamId, $"Limit reached for {item.Name} ({ownedCount}/{item.MaxLimit}).", NotificationType.Warning );
				return;
			}
		}

		switch ( item.Category )
		{
			case ShopCategory.Printers:
			case ShopCategory.Structures:
				SpawnPurchasedStructure( player, item );
				break;

			case ShopCategory.Weapons:
				GivePurchasedWeapon( player, item );
				break;

			case ShopCategory.Drugs:
				ApplyPurchasedDrug( player, item );
				break;

			case ShopCategory.Equipment:
				ApplyPurchasedEquipment( player, item );
				break;
		}
	}

	private void SpawnPurchasedStructure( BaseWarsPlayer player, ShopItemDefinition item )
	{
		var spawnPos = player.GetPlacementPosition( 110f );
		var spawnRot = Rotation.FromYaw( player.EyeAngles.yaw + 180f );

		var go = Scene.CreateObject();
		go.Name = item.Name;
		go.Transform.World = new Transform( spawnPos, spawnRot );
		go.Tags.Add( "structure" );

		BaseStructure structure = item.Id switch
		{
			"printer_bronze" => CreatePrinter( go, PrinterTier.Bronze ),
			"printer_washing" => CreatePrinter( go, PrinterTier.WashingMachine ),
			"printer_silver" => CreatePrinter( go, PrinterTier.Silver ),
			"printer_gold" => CreatePrinter( go, PrinterTier.Gold ),
			"printer_platinum" => CreatePrinter( go, PrinterTier.Platinum ),
			"printer_diamond" => CreatePrinter( go, PrinterTier.Diamond ),
			"printer_nuclear" => CreatePrinter( go, PrinterTier.Nuclear ),

			"struct_generator" => CreateGenerator( go, isSuper: false ),
			"struct_supergenerator" => CreateGenerator( go, isSuper: true ),
			"struct_turret" => go.Components.Create<AutoTurret>(),
			"struct_dispenser" => go.Components.Create<Dispenser>(),
			"struct_spawnpoint" => go.Components.Create<SpawnPointStructure>(),
			"struct_radartower" => go.Components.Create<RadarTower>(),
			"struct_druglab" => go.Components.Create<DrugLab>(),
			"struct_bigbomb" => go.Components.Create<BigBomb>(),
			_ => null
		};

		if ( structure is null )
		{
			go.Destroy();
			return;
		}

		structure.OwnerSteamId = player.SteamId;
		structure.OwnerName = player.DisplayName;
		structure.LimitGroup = item.LimitGroup;
		structure.BaseCost = item.Cost;
		structure.DisplayName = item.Name;

		player.AddMoney( -item.Cost );
		go.NetworkSpawn();

		SendNotification( player.SteamId, $"Purchased {item.Name} for ${item.Cost:N0}.", NotificationType.Money );
	}

	private static MoneyPrinter CreatePrinter( GameObject go, PrinterTier tier )
	{
		var printer = go.Components.Create<MoneyPrinter>();
		printer.Tier = tier;
		return printer;
	}

	private static PowerGenerator CreateGenerator( GameObject go, bool isSuper )
	{
		var gen = go.Components.Create<PowerGenerator>();
		gen.IsSuperGenerator = isSuper;
		return gen;
	}

	private void GivePurchasedWeapon( BaseWarsPlayer player, ShopItemDefinition item )
	{
		var inv = player.Components.Get<PlayerWeaponInventory>();
		if ( !inv.IsValid() ) return;

		if ( inv.HasWeapon( item.Id ) )
		{
			inv.RefillWeaponAmmo( item.Id );
			player.AddMoney( -item.Cost );
			SendNotification( player.SteamId, $"Refilled ammo for {item.Name}.", NotificationType.Money );
			return;
		}

		player.AddMoney( -item.Cost );
		inv.GiveWeapon( item.Id );
		SendNotification( player.SteamId, $"Purchased {item.Name} for ${item.Cost:N0}.", NotificationType.Money );
	}

	private void ApplyPurchasedDrug( BaseWarsPlayer player, ShopItemDefinition item )
	{
		var drugs = player.Components.Get<PlayerDrugController>();
		if ( !drugs.IsValid() ) return;

		DrugType? drugType = item.Id switch
		{
			"drug_regen" => DrugType.Regen,
			"drug_steroid" => DrugType.Steroid,
			"drug_amplifier" => DrugType.Amplifier,
			"drug_painkiller" => DrugType.Painkiller,
			"drug_reflect" => DrugType.Reflect,
			"drug_antidote" => DrugType.Antidote,
			"drug_adrenaline" => DrugType.Adrenaline,
			"drug_doubletap" => DrugType.DoubleTap,
			"drug_focus" => DrugType.Focus,
			"drug_leech" => DrugType.Leech,
			"drug_doublejump" => DrugType.DoubleJump,
			"drug_armorpiercer" => DrugType.ArmorPiercer,
			"drug_shockwave" => DrugType.Shockwave,
			"drug_knockback" => DrugType.Knockback,
			"drug_magicbullet" => DrugType.MagicBullet,
			_ => null
		};

		if ( drugType is null ) return;

		player.AddMoney( -item.Cost );
		drugs.ApplyDrug( drugType.Value );
	}

	private void ApplyPurchasedEquipment( BaseWarsPlayer player, ShopItemDefinition item )
	{
		switch ( item.Id )
		{
			case "equip_armor":
				player.Armor = player.MaxArmor;
				break;
			case "equip_helmet":
				player.HasHelmet = true;
				break;
			case "equip_shield":
				player.HasSnipeShield = true;
				break;
			case "equip_toolkit":
				player.HasToolkit = true;
				break;
			case "equip_health":
				player.Health = MathF.Min( player.MaxHealth, player.Health + 50f );
				break;
			default:
				return;
		}

		player.AddMoney( -item.Cost );
		SendNotification( player.SteamId, $"Equipped {item.Name} for ${item.Cost:N0}.", NotificationType.Info );
	}

	// =========================================================================
	// Helpers & Notifications
	// =========================================================================

	public int CountOwnedStructures( ulong steamId, string limitGroup )
	{
		if ( string.IsNullOrEmpty( limitGroup ) )
			return 0;

		return Scene.GetAllComponents<BaseStructure>()
			.Count( s => s.IsValid() && s.OwnerSteamId == steamId && s.LimitGroup == limitGroup );
	}

	public BaseWarsPlayer GetPlayerBySteamId( ulong steamId )
	{
		return Scene.GetAllComponents<BaseWarsPlayer>()
			.FirstOrDefault( p => p.IsValid() && p.SteamId == steamId );
	}

	public BaseWarsPlayer GetPlayerByConnection( Connection conn )
	{
		if ( conn is null ) return null;
		return GetPlayerBySteamId( conn.SteamId );
	}

	public void SendNotification( ulong targetSteamId, string message, NotificationType type = NotificationType.Info, float duration = 4f )
	{
		RpcReceiveNotification( targetSteamId, message, (int)type, duration );
	}

	[Rpc.Broadcast]
	private void RpcReceiveNotification( ulong targetSteamId, string message, int typeInt, float duration )
	{
		if ( Connection.Local is null ) return;
		if ( targetSteamId != 0 && Connection.Local.SteamId != targetSteamId ) return;

		LocalNotifications.Add( new HudNotification
		{
			Message = message,
			Type = (NotificationType)typeInt,
			CreatedAt = Time.Now,
			Duration = duration
		} );

		if ( LocalNotifications.Count > 8 )
			LocalNotifications.RemoveAt( 0 );
	}
}
