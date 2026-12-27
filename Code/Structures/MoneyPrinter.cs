using System;
using Sandbox;

namespace BaseWars;

public enum PrinterTier
{
	Bronze,
	WashingMachine,
	Silver,
	Gold,
	Platinum,
	Diamond,
	Nuclear
}

/// <summary>
/// Unified component implementing all 7 GMod BaseWars Money Printer tiers:
/// Bronze, WashingMachine, Silver, Gold, Platinum, Diamond, and Nuclear.
/// Preserves exact print intervals, upgrade payouts, inactivity timers, and $40 resupply.
/// </summary>
public sealed class MoneyPrinter : BaseStructure
{
	[Sync] public PrinterTier Tier { get; set; } = PrinterTier.Bronze;

	private float _printInterval;
	private float _warnAfterSeconds;
	private float _shutoffAfterSeconds;
	private float _reloadWarnSeconds;
	private float _reloadShutoffSeconds;
	private Color _tierColor;
	private int _bagsPerPrint = 1;

	private TimeUntil _nextPrint;
	private TimeUntil _warnTimer;
	private TimeUntil _shutoffTimer;
	private bool _warned;

	protected override Vector3 DefaultVisualScale => Tier == PrinterTier.Nuclear
		? new Vector3( 0.7f, 0.7f, 0.9f )
		: new Vector3( 0.55f, 0.45f, 0.30f );

	protected override Color DefaultVisualColor => _tierColor;

	protected override void OnStart()
	{
		ConfigureTierStats();
		base.OnStart();

		SetVisualColor( _tierColor );

		if ( Networking.IsHost )
		{
			_nextPrint = _printInterval;
			_warnTimer = _warnAfterSeconds;
			_shutoffTimer = _shutoffAfterSeconds;
		}
	}

	private void ConfigureTierStats()
	{
		switch ( Tier )
		{
			case PrinterTier.Bronze:
				MaxHealth = 100f;
				RequiredPower = 1;
				DestroyPayout = 1000;
				_printInterval = 18f;
				_warnAfterSeconds = 700f;
				_shutoffAfterSeconds = 750f;
				_reloadWarnSeconds = 200f;
				_reloadShutoffSeconds = 250f;
				_tierColor = Color.FromBytes( 140, 120, 83 );
				break;

			case PrinterTier.WashingMachine:
				MaxHealth = 200f;
				RequiredPower = 1;
				DestroyPayout = 50000;
				_printInterval = 25f;
				_warnAfterSeconds = 750f;
				_shutoffAfterSeconds = 1000f;
				_reloadWarnSeconds = 480f;
				_reloadShutoffSeconds = 600f;
				_tierColor = Color.FromBytes( 235, 240, 245 );
				break;

			case PrinterTier.Silver:
				MaxHealth = 200f;
				RequiredPower = 1;
				DestroyPayout = 10000;
				_printInterval = 68f;
				_warnAfterSeconds = 1000f;
				_shutoffAfterSeconds = 1200f;
				_reloadWarnSeconds = 200f;
				_reloadShutoffSeconds = 250f;
				_tierColor = Color.FromBytes( 205, 210, 225 );
				break;

			case PrinterTier.Gold:
				MaxHealth = 400f;
				RequiredPower = 1;
				DestroyPayout = 100000;
				_printInterval = 90f;
				_warnAfterSeconds = 1000f;
				_shutoffAfterSeconds = 1200f;
				_reloadWarnSeconds = 200f;
				_reloadShutoffSeconds = 250f;
				_tierColor = Color.FromBytes( 255, 215, 0 );
				break;

			case PrinterTier.Platinum:
				MaxHealth = 1000f;
				RequiredPower = 1;
				DestroyPayout = 250000;
				_printInterval = 100f;
				_warnAfterSeconds = 1000f;
				_shutoffAfterSeconds = 1200f;
				_reloadWarnSeconds = 400f;
				_reloadShutoffSeconds = 500f;
				_tierColor = Color.FromBytes( 229, 228, 226 );
				break;

			case PrinterTier.Diamond:
				MaxHealth = 1000f;
				RequiredPower = 1;
				DestroyPayout = 1000000;
				_printInterval = 125f;
				_warnAfterSeconds = 1400f;
				_shutoffAfterSeconds = 1500f;
				_reloadWarnSeconds = 400f;
				_reloadShutoffSeconds = 500f;
				_tierColor = Color.FromBytes( 110, 220, 255 );
				break;

			case PrinterTier.Nuclear:
				MaxHealth = 1000f;
				RequiredPower = 2;
				DestroyPayout = 10000000;
				_printInterval = 23f;
				_warnAfterSeconds = 50f;
				_shutoffAfterSeconds = 60f;
				_reloadWarnSeconds = 50f;
				_reloadShutoffSeconds = 60f;
				_bagsPerPrint = 3;
				_tierColor = Color.FromBytes( 0, 255, 85 );
				break;
		}

		Health = MaxHealth;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		if ( !_warned && _warnTimer )
		{
			_warned = true;
			IsNearInactive = true;
			SetVisualColor( Color.FromBytes( 255, 150, 150 ) );
			BaseWarsGameManager.Instance?.SendNotification(
				OwnerSteamId,
				$"{DisplayName} is about to go inactive! Press E on it to resupply ($40).",
				NotificationType.Warning
			);
		}

		if ( !IsInactive && _shutoffTimer )
		{
			IsInactive = true;
			IsNearInactive = true;
			SetVisualColor( Color.FromBytes( 255, 40, 40 ) );
			BaseWarsGameManager.Instance?.SendNotification(
				OwnerSteamId,
				$"{DisplayName} has gone INACTIVE! Press E on it to resupply.",
				NotificationType.Error
			);
		}

		if ( _nextPrint )
		{
			_nextPrint = _printInterval;
			TryPrintMoney();
		}
	}

	private void TryPrintMoney()
	{
		if ( IsInactive )
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} is inactive — press E to reactivate.", NotificationType.Warning );
			return;
		}

		if ( !IsPowered )
		{
			BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} needs power! Build a Power Plant.", NotificationType.Warning );
			return;
		}

		int amount = RollPrintAmount();
		for ( int i = 0; i < _bagsPerPrint; i++ )
		{
			var offset = Vector3.Up * 24f + Transform.Rotation.Forward * (14f * (i - (_bagsPerPrint - 1) * 0.5f));
			var bagObj = Scene.CreateObject();
			bagObj.Name = $"MoneyBag (${amount:N0})";
			bagObj.Transform.World = new Transform( Transform.Position + offset, Transform.Rotation );

			var bag = bagObj.Components.Create<MoneyBag>();
			bag.Amount = amount;
			bagObj.NetworkSpawn();
		}

		int total = amount * _bagsPerPrint;
		BaseWarsGameManager.Instance?.SendNotification( OwnerSteamId, $"{DisplayName} printed ${total:N0}.", NotificationType.Money, 2.5f );
	}

	private int RollPrintAmount()
	{
		return (Tier, UpgradeLevel) switch
		{
			(PrinterTier.Bronze, 0) => Random.Shared.Next( 82, 111 ),
			(PrinterTier.Bronze, 1) => Random.Shared.Next( 192, 221 ),
			(PrinterTier.Bronze, _) => Random.Shared.Next( 302, 331 ),

			(PrinterTier.WashingMachine, 0) => Random.Shared.Next( 250, 252 ),
			(PrinterTier.WashingMachine, 1) => Random.Shared.Next( 500, 511 ),
			(PrinterTier.WashingMachine, _) => Random.Shared.Next( 1000, 1011 ),

			(PrinterTier.Silver, 0) => Random.Shared.Next( 820, 1101 ),
			(PrinterTier.Silver, 1) => Random.Shared.Next( 1100, 1376 ),
			(PrinterTier.Silver, _) => Random.Shared.Next( 1815, 1926 ),

			(PrinterTier.Gold, 0) => Random.Shared.Next( 5000, 5751 ),
			(PrinterTier.Gold, 1) => Random.Shared.Next( 7500, 7751 ),
			(PrinterTier.Gold, _) => Random.Shared.Next( 10000, 12501 ),

			(PrinterTier.Platinum, 0) => Random.Shared.Next( 20000, 22501 ),
			(PrinterTier.Platinum, 1) => Random.Shared.Next( 35000, 37501 ),
			(PrinterTier.Platinum, _) => Random.Shared.Next( 50000, 52501 ),

			(PrinterTier.Diamond, 0) => Random.Shared.Next( 75000, 75101 ),
			(PrinterTier.Diamond, 1) => Random.Shared.Next( 100000, 100101 ),
			(PrinterTier.Diamond, _) => Random.Shared.Next( 200000, 200101 ),

			(PrinterTier.Nuclear, 0) => Random.Shared.Next( 1000000, 1001001 ),
			(PrinterTier.Nuclear, 1) => 1250000,
			(PrinterTier.Nuclear, _) => Random.Shared.Next( 2500000, 2501001 ),
			_ => 100
		};
	}

	protected override void OnStructureUsed( BaseWarsPlayer player )
	{
		if ( player.SteamId != OwnerSteamId ) return;
		if ( !IsNearInactive && !IsInactive ) return;

		if ( !player.CanAfford( BaseWarsConfig.PrinterResupplyCost ) )
		{
			BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"Need ${BaseWarsConfig.PrinterResupplyCost} to resupply printer.", NotificationType.Error );
			return;
		}

		player.AddMoney( -BaseWarsConfig.PrinterResupplyCost );
		IsInactive = false;
		IsNearInactive = false;
		_warned = false;
		_warnTimer = _reloadWarnSeconds;
		_shutoffTimer = _reloadShutoffSeconds;
		SetVisualColor( _tierColor );

		BaseWarsGameManager.Instance?.SendNotification( player.SteamId, $"{DisplayName} resupplied.", NotificationType.Info );
	}
}
