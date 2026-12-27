using Sandbox;

namespace BaseWars;

/// <summary>
/// Port of entities/entities/spawnpoint.
/// Sets the owner's personal base respawn location until destroyed.
/// </summary>
public sealed class SpawnPointStructure : BaseStructure
{
	public override bool CanBeUpgraded => false;
	protected override bool UsePhysics => false;
	protected override Vector3 DefaultVisualScale => new( 0.8f, 0.8f, 0.08f );
	protected override Color DefaultVisualColor => Color.FromBytes( 80, 210, 255 );

	protected override void OnStart()
	{
		MaxHealth = 100f;
		Health = MaxHealth;
		RequiredPower = 0;
		DestroyPayout = 75;
		base.OnStart();
	}

	public override string GetStatusText() => $"Personal Spawnpoint ({OwnerName})";
}
