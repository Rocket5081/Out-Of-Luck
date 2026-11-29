using Godot;

public partial class Projectile : CharacterBody3D
{
	[Export] public float Speed = 35.0f;
	[Export] public float Damage = 5.0f;

	public override void _PhysicsProcess(double delta)
	{
		Velocity = -GlobalTransform.Basis.Z * Speed;
		MoveAndSlide();
	}

	public virtual void OnBodyEntered(Node3D body)
	{
		if (IsIgnored(body)) return;

		TryDamage(body);
		QueueFree();
	}

	// Skips other projectiles and the projectile's own team.
	protected bool IsIgnored(Node3D body)
	{
		if (body.IsInGroup("Player Bullets") || body.IsInGroup("Enemy Bullets")) return true;
		if (IsInGroup("Player Bullets") && body.IsInGroup("Player")) return true;
		if (IsInGroup("Enemy Bullets") && body.IsInGroup("Enemy")) return true;
		return false;
	}

	protected bool TryDamage(Node3D body)
	{
		if (body is IDamageable damageable)
		{
			damageable.TakeDamage(Damage);
			return true;
		}
		return false;
	}
}