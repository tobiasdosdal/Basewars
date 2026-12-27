using Sandbox;

namespace BaseWars;

public struct FactionInfo
{
	public int Id { get; set; }
	public string Name { get; set; }
	public Color Color { get; set; }
	public bool HasPassword { get; set; }
	public ulong LeaderSteamId { get; set; }
}

public enum NotificationType
{
	Info = 0,
	Error = 1,
	Money = 2,
	Drug = 3,
	Warning = 4
}

public struct HudNotification
{
	public string Message { get; set; }
	public NotificationType Type { get; set; }
	public float CreatedAt { get; set; }
	public float Duration { get; set; }
}
