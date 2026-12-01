using Godot;
using System;

public partial class AxeHead : Projectile
{
	[Signal] public delegate void ReturnedEventHandler();

	[Export] public float ReturnSpeed = 45.0f;
	[Export] public float ReturnAcceleration = 40.0f;
	[Export] public float CatchDistance = 0.75f;
	[Export] public float MaxOutboundTime = 5.0f;

	public Marker3D ReturnTarget;

	private bool _returning = false;
	private float _outboundTimer = 0f;
	private float _currentReturnSpeed = 0f;

	public float RotationSpeed = 40.0f;

    [Export] public GpuParticles3D particles;
	[Export] public MeshInstance3D mesh;

	public override void _Ready()
	{
		
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		mesh.RotateY(RotationSpeed * dt);
		if (!_returning)
		{
			_outboundTimer += dt;
			if (_outboundTimer >= MaxOutboundTime)
			{
				StartReturning();
				return;
			}

			base._PhysicsProcess(delta);
			return;
		}

		if (!IsInstanceValid(ReturnTarget))
		{
			QueueFree();
			return;
		}

		Vector3 toTarget = ReturnTarget.GlobalPosition - GlobalPosition;
		if (toTarget.Length() <= CatchDistance)
		{
			EmitSignal(SignalName.Returned);
			QueueFree();
			return;
		}

		_currentReturnSpeed = Mathf.Min(_currentReturnSpeed + ReturnAcceleration * dt, ReturnSpeed);
		GlobalPosition += toTarget.Normalized() * _currentReturnSpeed * dt;
	}

	public override void OnBodyEntered(Node3D body)
	{
		if (_returning || IsIgnored(body)) return;

		TryDamage(body);
		StartReturning();
	}

	private void StartReturning()
	{
		_returning = true;
        particles.Emitting = false;
		CollisionMask = 0; // pass through walls/enemies on the way back
		CollisionLayer = 0;
	}
}