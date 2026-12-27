using System.Collections.Generic;

namespace BaseWars;

public enum WeaponKind
{
	Hitscan,
	Explosive,
	Welder,
	MedKit
}

public sealed record WeaponSpec(
	string Id,
	string Name,
	WeaponKind Kind,
	float Damage,
	float FireDelay,
	int ClipSize,
	int MaxReserve,
	float Spread,
	int Pellets = 1,
	bool Automatic = true,
	float Range = 4096f,
	float SplashRadius = 0f
);

/// <summary>
/// Faithful stat definitions for the GMod BaseWars weapon arsenal.
/// </summary>
public static class WeaponDefinitions
{
	public static IReadOnlyDictionary<string, WeaponSpec> All { get; } = new Dictionary<string, WeaponSpec>
	{
		["wep_p228"] = new( "wep_p228", "P228", WeaponKind.Hitscan, 22f, 0.18f, 13, 78, 0.020f, Automatic: false ),
		["wep_deagle"] = new( "wep_deagle", "Desert Eagle", WeaponKind.Hitscan, 48f, 0.30f, 7, 42, 0.025f, Automatic: false ),
		["wep_glock"] = new( "wep_glock", "Glock-18", WeaponKind.Hitscan, 18f, 0.14f, 20, 120, 0.025f, Automatic: false ),
		["wep_usp"] = new( "wep_usp", "USP Tactical", WeaponKind.Hitscan, 24f, 0.18f, 12, 72, 0.016f, Automatic: false ),
		["wep_fiveseven"] = new( "wep_fiveseven", "Five-SeveN", WeaponKind.Hitscan, 25f, 0.16f, 20, 100, 0.018f, Automatic: false ),

		["wep_mac10"] = new( "wep_mac10", "MAC-10", WeaponKind.Hitscan, 16f, 0.075f, 30, 180, 0.045f ),
		["wep_tmp"] = new( "wep_tmp", "TMP", WeaponKind.Hitscan, 17f, 0.072f, 30, 180, 0.035f ),
		["wep_ump45"] = new( "wep_ump45", "UMP-45", WeaponKind.Hitscan, 24f, 0.105f, 25, 150, 0.028f ),
		["wep_mp5"] = new( "wep_mp5", "MP5", WeaponKind.Hitscan, 21f, 0.085f, 30, 180, 0.026f ),

		["wep_m4"] = new( "wep_m4", "M4A1", WeaponKind.Hitscan, 28f, 0.092f, 30, 180, 0.022f ),
		["wep_ak47"] = new( "wep_ak47", "AK-47", WeaponKind.Hitscan, 34f, 0.105f, 30, 180, 0.028f ),
		["wep_aug"] = new( "wep_aug", "Steyr AUG", WeaponKind.Hitscan, 30f, 0.095f, 30, 180, 0.018f ),
		["wep_galil"] = new( "wep_galil", "Galil", WeaponKind.Hitscan, 29f, 0.095f, 35, 210, 0.025f ),

		["wep_shotgun"] = new( "wep_shotgun", "Pump Shotgun", WeaponKind.Hitscan, 14f, 0.85f, 8, 48, 0.075f, Pellets: 8, Automatic: false, Range: 1200f ),
		["wep_autoshotgun"] = new( "wep_autoshotgun", "XM1014 Auto Shotgun", WeaponKind.Hitscan, 12f, 0.30f, 7, 49, 0.085f, Pellets: 7, Automatic: true, Range: 1100f ),

		["wep_sniper"] = new( "wep_sniper", "AWP Sniper", WeaponKind.Hitscan, 105f, 1.25f, 10, 40, 0.004f, Automatic: false, Range: 8192f ),
		["wep_autosnipe"] = new( "wep_autosnipe", "G3SG1 Auto-Sniper", WeaponKind.Hitscan, 55f, 0.28f, 20, 80, 0.010f, Automatic: true, Range: 8192f ),

		["wep_para"] = new( "wep_para", "M249 Para", WeaponKind.Hitscan, 31f, 0.082f, 100, 300, 0.042f ),
		["wep_rpg"] = new( "wep_rpg", "Rocket Launcher", WeaponKind.Explosive, 160f, 1.6f, 1, 8, 0.005f, Automatic: false, Range: 4096f, SplashRadius: 260f ),

		["wep_welder"] = new( "wep_welder", "Raid Welder", WeaponKind.Welder, 22f, 0.15f, 999, 999, 0.01f, Automatic: true, Range: 140f ),
		["wep_medkit"] = new( "wep_medkit", "Med-Kit", WeaponKind.MedKit, 25f, 0.65f, 999, 999, 0.0f, Automatic: false, Range: 160f ),
	};

	public static WeaponSpec Get( string id ) => All.TryGetValue( id, out var spec ) ? spec : null;
}
