using Godot;
using System;

public partial class Enemy : CharacterBody3D, IDamageable
{
    [Signal] public delegate void DiedEventHandler();

    [ExportGroup("Stats")]
    [Export] public float MaxHealth = 100f;
    public float Health;
    [Export] public float MoveSpeed = 12f;
    [Export] public float Acceleration = 40f;
    [Export] public float TurnSpeed = 10f;

    [ExportGroup("Spacing")]
    [Export] public float MinDistance = 5f;
    [Export] public float MaxDistance = 10f;
    [Export] public float StrafeSpeedFactor = 0.5f;

    [ExportGroup("Shooting")]
    [Export] public PackedScene ProjectileScene;
    [Export] public Node3D Muzzle;
    [Export] public float ShootRange = 14f;
    [Export] public float FireInterval = 1.5f;
    [Export] public float ProjectileSpeed = 40f;
    [Export] public float ProjectileDamage = 8f;
    [Export] public float AimInaccuracyDeg = 3f;
    [Export] public float AimHeight = 1.0f;
    [Export(PropertyHint.Layers3DPhysics)] public uint LineOfSightMask = 1;

    [Export] public NavigationAgent3D Agent;

    private Node3D player;
    private bool dead;
    private float _fireTimer;
    private float _repathTimer;
    private float _strafeTimer;
    private float _strafeDir = 1f;
    private readonly RandomNumberGenerator rng = new();

    public override void _Ready()
    {
        Health = MaxHealth;

        rng.Randomize();
        _fireTimer = FireInterval * rng.RandfRange(0.5f, 1.5f);
        player = GetTree().GetFirstNodeInGroup("Player") as Node3D;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (player == null || dead) return;

        Vector3 toPlayer = player.GlobalPosition - GlobalPosition;
        Vector3 flat = new(toPlayer.X, 0, toPlayer.Z);
        float dist = flat.Length();

        // ---- Decide where to move ----
        Vector3 desired;
        if (dist > MaxDistance)
        {
            desired = FollowPath(player.GlobalPosition, dt);              // too far: chase
        }
        else if (dist < MinDistance)
        {
            Vector3 away = GlobalPosition - flat.Normalized() * 6f;        // too close: back off
            away = NavigationServer3D.MapGetClosestPoint(Agent.GetNavigationMap(), away);
            desired = FollowPath(away, dt);
        }
        else
        {
            desired = Strafe(flat, dt);                                    // in the sweet spot
        }

        // ---- Apply movement ----
        Vector3 v = Velocity;
        Vector2 horiz = new Vector2(v.X, v.Z).MoveToward(new Vector2(desired.X, desired.Z), Acceleration * dt);
        v.X = horiz.X;
        v.Z = horiz.Y;
        if (!IsOnFloor()) v += GetGravity() * dt; else v.Y = 0f;
        Velocity = v;
        MoveAndSlide();

        // ---- Face the player ----
        if (dist > 0.1f)
        {
            float targetYaw = Mathf.Atan2(-flat.X, -flat.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, targetYaw, TurnSpeed * dt), 0);
        }

        // ---- Shoot ----
        _fireTimer -= dt;
        if (_fireTimer <= 0f && dist <= ShootRange && HasLineOfSight())
        {
            Shoot();
            _fireTimer = FireInterval;
        }
    }

    // Repaths a few times per second instead of every frame
    private Vector3 FollowPath(Vector3 target, float dt)
    {
        _repathTimer -= dt;
        if (_repathTimer <= 0f)
        {
            Agent.TargetPosition = target;
            _repathTimer = 0.2f;
        }

        if (Agent.IsNavigationFinished()) return Vector3.Zero;

        Vector3 dir = Agent.GetNextPathPosition() - GlobalPosition;
        dir.Y = 0;
        return dir.LengthSquared() < 0.0001f ? Vector3.Zero : dir.Normalized() * MoveSpeed;
    }

    // Sidestep perpendicular to the player, flipping direction every couple of seconds
    private Vector3 Strafe(Vector3 flatToPlayer, float dt)
    {
        _strafeTimer -= dt;
        if (_strafeTimer <= 0f)
        {
            _strafeDir = rng.Randf() < 0.5f ? -1f : 1f;
            _strafeTimer = rng.RandfRange(1.5f, 3f);
        }

        Vector3 side = new Vector3(-flatToPlayer.Z, 0, flatToPlayer.X).Normalized();
        return side * _strafeDir * MoveSpeed * StrafeSpeedFactor;
    }

    private bool HasLineOfSight()
    {
        Vector3 from = Muzzle != null ? Muzzle.GlobalPosition : GlobalPosition + Vector3.Up;
        Vector3 to = player.GlobalPosition + Vector3.Up * AimHeight;

        var query = PhysicsRayQueryParameters3D.Create(from, to, LineOfSightMask);
        query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };

        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 || hit["collider"].As<Node>() == player;
    }

    private void Shoot()
    {
	    Vector3 origin = Muzzle != null ? Muzzle.GlobalPosition : GlobalPosition + Vector3.Up;
	    Vector3 target = player.GlobalPosition + Vector3.Up * AimHeight;
	    Vector3 dir = (target - origin).Normalized();

	    float spread = Mathf.DegToRad(AimInaccuracyDeg);
	    dir = dir.Rotated(Vector3.Up, rng.RandfRange(-spread, spread));

	    var projectile = ProjectileScene.Instantiate<Projectile>();
	    (GetTree().CurrentScene ?? GetParent()).AddChild(projectile);

	    projectile.AddToGroup("Enemy Bullets");
	    projectile.Speed = ProjectileSpeed;
	    projectile.Damage = ProjectileDamage;

	    projectile.AddCollisionExceptionWith(this);
	    AddCollisionExceptionWith(projectile);

	    projectile.GlobalPosition = origin;
	    projectile.LookAt(origin + dir, Vector3.Up);
    }

    public virtual void TakeDamage(float damage)
    {
        if (dead) return;

        Health -= damage;
        GD.Print("Enemy Health: ", Health);

        if (Health <= 0f)
        {
            GD.Print("Enemy dead gang");
            Die();
        }
    }

    private void Die()
    {
        dead = true;
        EmitSignal(SignalName.Died);   // CombatRoom listens to this
        QueueFree();
    }
}