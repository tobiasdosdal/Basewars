using System.Collections.Generic;
using System.Linq;

namespace BaseWars;

public enum ShopCategory
{
	Printers,
	Structures,
	Weapons,
	Drugs,
	Equipment
}

public sealed record ShopItemDefinition(
	string Id,
	string Name,
	string Description,
	ShopCategory Category,
	int Cost,
	int MaxLimit = 0,
	string LimitGroup = ""
);

/// <summary>
/// Central catalog of all BaseWars purchasable printers, structures, weapons, drugs, and gear.
/// Prices and limits mirror gamemode/vars.lua.
/// </summary>
public static class ShopCatalog
{
	public static IReadOnlyList<ShopItemDefinition> Items { get; } = new List<ShopItemDefinition>
	{
		// --- Printers ---
		new( "printer_bronze", "Bronze Money Printer", "Prints $82-$110 every 18s (upgradable). Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.BronzePrinterCost, BaseWarsConfig.MaxBronzePrinters, "printer_bronze" ),
		new( "printer_washing", "Washing Machine Printer", "Prints $250 every 25s (up to $1,000 upgraded). Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.WashingMachinePrinterCost, BaseWarsConfig.MaxWashingMachines, "printer_washing" ),
		new( "printer_silver", "Silver Money Printer", "Prints $820-$1,100 every 68s. Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.SilverPrinterCost, BaseWarsConfig.MaxSilverPrinters, "printer_silver" ),
		new( "printer_gold", "Gold Money Printer", "Prints $5,000-$5,750 every 90s. Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.GoldPrinterCost, BaseWarsConfig.MaxGoldPrinters, "printer_gold" ),
		new( "printer_platinum", "Platinum Money Printer", "Prints $20,000-$22,500 every 100s. Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.PlatinumPrinterCost, BaseWarsConfig.MaxPlatinumPrinters, "printer_platinum" ),
		new( "printer_diamond", "Diamond Money Printer", "Prints $75,000 every 125s. Requires 1 power.", ShopCategory.Printers, BaseWarsConfig.DiamondPrinterCost, BaseWarsConfig.MaxDiamondPrinters, "printer_diamond" ),
		new( "printer_nuclear", "Nuclear Money Printer", "Prints 3x $1,000,000 bags every 23s. High maintenance! Requires 2 power.", ShopCategory.Printers, BaseWarsConfig.NuclearPrinterCost, BaseWarsConfig.MaxNuclearPrinters, "printer_nuclear" ),

		// --- Structures ---
		new( "struct_generator", "Power Plant", "Provides 5 power sockets within 1024u. Upkeep: $5/min.", ShopCategory.Structures, BaseWarsConfig.GeneratorCost, BaseWarsConfig.MaxGenerators, "struct_generator" ),
		new( "struct_supergenerator", "Super Power Plant", "Provides 10 power sockets within 1024u. Upkeep: $10/min.", ShopCategory.Structures, BaseWarsConfig.SuperGeneratorCost, BaseWarsConfig.MaxSuperGenerators, "struct_supergenerator" ),
		new( "struct_turret", "Auto Sentry Turret", "Automated base defense. Press Use to build & toggle ON/OFF.", ShopCategory.Structures, BaseWarsConfig.TurretCost, BaseWarsConfig.MaxTurrets, "struct_turret" ),
		new( "struct_dispenser", "Ammo & Health Dispenser", "Restores +15 HP & refills ammo on Use. Lvl 2 grants armor.", ShopCategory.Structures, BaseWarsConfig.DispenserCost, BaseWarsConfig.MaxDispensers, "struct_dispenser" ),
		new( "struct_spawnpoint", "Base Spawnpoint", "Sets your personal respawn point inside your base.", ShopCategory.Structures, BaseWarsConfig.SpawnPointCost, BaseWarsConfig.MaxSpawnPoints, "struct_spawnpoint" ),
		new( "struct_radartower", "Radar Tower", "Charges scans every 2 min & alerts when a Big Bomb is nearby.", ShopCategory.Structures, BaseWarsConfig.RadarTowerCost, BaseWarsConfig.MaxRadarTowers, "struct_radartower" ),
		new( "struct_druglab", "Drug Lab", "Generates $25-$150 drug profits periodically when powered.", ShopCategory.Structures, BaseWarsConfig.DrugLabCost, BaseWarsConfig.MaxDrugLabs, "struct_druglab" ),
		new( "struct_bigbomb", "Big Bomb", "Devastating raiding bomb. 120s fuse; destroys enemy props & shields.", ShopCategory.Structures, BaseWarsConfig.BigBombCost, BaseWarsConfig.MaxBigBombs, "struct_bigbomb" ),

		// --- Weapons ---
		new( "wep_p228", "P228 Pistol", "Reliable starter sidearm.", ShopCategory.Weapons, 200 ),
		new( "wep_deagle", "Desert Eagle", "High-caliber semi-auto pistol.", ShopCategory.Weapons, 210 ),
		new( "wep_glock", "Glock-18", "Fast-firing pistol with 20-round mag.", ShopCategory.Weapons, 220 ),
		new( "wep_usp", "USP Tactical", "Accurate tactical sidearm.", ShopCategory.Weapons, 220 ),
		new( "wep_fiveseven", "Five-SeveN", "Armor-piercing pistol.", ShopCategory.Weapons, 230 ),
		new( "wep_mac10", "MAC-10", "Compact high-ROF submachine gun.", ShopCategory.Weapons, 1100 ),
		new( "wep_tmp", "TMP", "Stealthy rapid-fire SMG.", ShopCategory.Weapons, 1200 ),
		new( "wep_ump45", "UMP-45", "Hard-hitting .45 ACP SMG.", ShopCategory.Weapons, 1300 ),
		new( "wep_m4", "M4A1 Carbine", "Versatile assault rifle.", ShopCategory.Weapons, 1400 ),
		new( "wep_shotgun", "Pump Shotgun", "Devastating close-quarters buckshot.", ShopCategory.Weapons, 1500 ),
		new( "wep_mp5", "MP5", "Balanced tactical SMG.", ShopCategory.Weapons, 1600 ),
		new( "wep_ak47", "AK-47", "High-damage 7.62mm assault rifle.", ShopCategory.Weapons, 2000 ),
		new( "wep_aug", "Steyr AUG", "Accurate scoped assault rifle.", ShopCategory.Weapons, 2000 ),
		new( "wep_sniper", "AWP Sniper", "Extreme single-shot damage.", ShopCategory.Weapons, 2200 ),
		new( "wep_autoshotgun", "XM1014 Auto Shotgun", "Semi-auto rapid-fire shotgun.", ShopCategory.Weapons, 2500 ),
		new( "wep_galil", "Galil", "Large-mag sustained assault rifle.", ShopCategory.Weapons, 3000 ),
		new( "wep_autosnipe", "G3SG1 Auto-Sniper", "Rapid semi-auto sniper rifle.", ShopCategory.Weapons, 3500 ),
		new( "wep_para", "M249 Para", "100-round light machine gun.", ShopCategory.Weapons, 5000 ),
		new( "wep_rpg", "Rocket Launcher", "Explosive raid weapon.", ShopCategory.Weapons, 5000 ),
		new( "wep_welder", "Raid Welder", "Melts enemy props and structures at close range.", ShopCategory.Weapons, 750 ),
		new( "wep_medkit", "Med-Kit", "Heal yourself or allies.", ShopCategory.Weapons, 250 ),

		// --- Drugs ---
		new( "drug_regen", "Regeneration", "Regenerates +4 HP/s and +2 Armor/s for 100s.", ShopCategory.Drugs, 1000 ),
		new( "drug_steroid", "Steroids", "Massively boosts movement speed for 140s.", ShopCategory.Drugs, 1000 ),
		new( "drug_amplifier", "Amplifier", "Boosts outgoing weapon damage by +35% for 100s.", ShopCategory.Drugs, 2000 ),
		new( "drug_painkiller", "Painkillers", "Reduces incoming damage by 35% for 60s.", ShopCategory.Drugs, 2000 ),
		new( "drug_reflect", "Reflect", "Reflects 35% of incoming damage back at attackers for 60s.", ShopCategory.Drugs, 2000 ),
		new( "drug_antidote", "Antidote", "Rapidly clears poison, burn, and stun effects for 100s.", ShopCategory.Drugs, 1000 ),
		new( "drug_adrenaline", "Adrenaline", "Increases Max Health & current Health by 50% for 130s.", ShopCategory.Drugs, 700 ),
		new( "drug_doubletap", "Double Tap", "Increases weapon fire rate by ~48% for 100s.", ShopCategory.Drugs, 600 ),
		new( "drug_focus", "Focus", "Tightens weapon spread and recoil for 60s.", ShopCategory.Drugs, 300 ),
		new( "drug_leech", "Leech", "Heals you for 25% of damage dealt for 100s.", ShopCategory.Drugs, 400 ),
		new( "drug_doublejump", "Double Jump", "Allows mid-air double jumping for 250s.", ShopCategory.Drugs, 400 ),
		new( "drug_armorpiercer", "Armor Piercer", "+25% damage vs structures and armored targets for 60s.", ShopCategory.Drugs, 400 ),
		new( "drug_shockwave", "Shockwave", "Bullets deal explosive splash damage for 60s.", ShopCategory.Drugs, 400 ),
		new( "drug_knockback", "Knockback", "Shots launch targets backwards for 110s.", ShopCategory.Drugs, 400 ),
		new( "drug_magicbullet", "Magic Bullet", "Rounds bend slightly toward nearby enemies for 60s.", ShopCategory.Drugs, 400 ),

		// --- Equipment ---
		new( "equip_armor", "Kevlar Armor", "Restores Armor to 100.", ShopCategory.Equipment, BaseWarsConfig.ArmorCost ),
		new( "equip_helmet", "Ballistic Helmet", "Reduces headshot damage until broken.", ShopCategory.Equipment, BaseWarsConfig.HelmetCost ),
		new( "equip_shield", "Snipe Shield", "Absorbs one lethal sniper or heavy blast hit.", ShopCategory.Equipment, BaseWarsConfig.SnipeShieldCost ),
		new( "equip_toolkit", "Engineer Toolkit", "Build turrets 3x faster and defuse Big Bombs faster.", ShopCategory.Equipment, BaseWarsConfig.ToolkitCost ),
		new( "equip_health", "Health Pack", "Instantly restores +50 Health.", ShopCategory.Equipment, BaseWarsConfig.HealthKitCost )
	};

	public static ShopItemDefinition GetById( string id ) => Items.FirstOrDefault( i => i.Id == id );

	public static IEnumerable<ShopItemDefinition> GetByCategory( ShopCategory category ) =>
		Items.Where( i => i.Category == category );
}
