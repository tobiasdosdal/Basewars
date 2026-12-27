namespace BaseWars;

/// <summary>
/// Faithful C# port of GMod BaseWars gamemode/vars.lua (CfgVars).
/// All economy costs, entity limits, drug durations, and modifiers live here.
/// </summary>
public static class BaseWarsConfig
{
	public const int StartingMoney = 5000;
	public const int MaxMoney = 2_147_483_647;
	public const float PaydayIntervalSeconds = 60f;
	public const float AfkTimeoutSeconds = 600f;
	public const float UpgradeCostMultiplier = 1.0f;
	public const int MaxUpgradeLevel = 2;
	public const float PowerDistance = 1024f;
	public const float DestroyPayoutRatio = 0.75f;
	public const int PrinterResupplyCost = 40;

	// Drug modifiers (from vars.lua)
	public const float DrugDoubleTapFireRateMod = 0.675f;
	public const float DrugArmorPiercerMod = 1.25f;
	public const float DrugShockwaveMultiplier = 1.0f;
	public const float DrugAmplifierDamageMod = 1.35f;
	public const float DrugPainkillerDamageMod = 0.65f;
	public const float DrugReflectRatio = 0.35f;
	public const float DrugLeechRatio = 0.25f;
	public const float DrugAdrenalineHealthMod = 1.5f;

	// Drug durations in seconds (from vars.lua)
	public const float SteroidDuration = 140f;
	public const float RegenDuration = 100f;
	public const float AmpDuration = 100f;
	public const float PainkillerDuration = 60f;
	public const float ReflectDuration = 60f;
	public const float FocusDuration = 60f;
	public const float AntidoteDuration = 100f;
	public const float MagicBulletDuration = 60f;
	public const float LeechDuration = 100f;
	public const float DoubleTapDuration = 100f;
	public const float ShockwaveDuration = 60f;
	public const float DoubleJumpDuration = 250f;
	public const float KnockbackDuration = 110f;
	public const float AdrenalineDuration = 130f;
	public const float ArmorPiercerDuration = 60f;
	public const float RandomDrugDuration = 100f;
	public const float SuperDrugDuration = 100f;
	public const float UberDrugDuration = 200f;

	// Printer Costs & Limits
	public const int BronzePrinterCost = 1500;
	public const int SilverPrinterCost = 20000;
	public const int GoldPrinterCost = 150000;
	public const int PlatinumPrinterCost = 750000;
	public const int DiamondPrinterCost = 1500000;
	public const int NuclearPrinterCost = 100000000;
	public const int WashingMachinePrinterCost = 50000;

	public const int MaxBronzePrinters = 6;
	public const int MaxSilverPrinters = 4;
	public const int MaxGoldPrinters = 2;
	public const int MaxPlatinumPrinters = 2;
	public const int MaxDiamondPrinters = 1;
	public const int MaxNuclearPrinters = 1;
	public const int MaxWashingMachines = 1;

	// Structure Costs & Limits
	public const int GeneratorCost = 400;
	public const int SuperGeneratorCost = 1400;
	public const int TurretCost = 1000;
	public const int DispenserCost = 400;
	public const int SpawnPointCost = 150;
	public const int RadarTowerCost = 400;
	public const int DrugLabCost = 1000;
	public const int MethLabCost = 1000;
	public const int StableMethLabCost = 25000;
	public const int BigBombCost = 100000;

	public const int MaxGenerators = 5;
	public const int MaxSuperGenerators = 2;
	public const int MaxTurrets = 4;
	public const int MaxDispensers = 2;
	public const int MaxSpawnPoints = 1;
	public const int MaxRadarTowers = 1;
	public const int MaxDrugLabs = 5;
	public const int MaxMethLabs = 3;
	public const int MaxBigBombs = 4;

	// Equipment & Gear Costs
	public const int ArmorCost = 700;
	public const int HelmetCost = 400;
	public const int SnipeShieldCost = 500;
	public const int ToolkitCost = 100;
	public const int HealthKitCost = 250;
	public const int ScanCost = 25;
}
