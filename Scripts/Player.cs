using Godot;
using System;

public partial class Player : CharacterBody3D, IDamageable
{
	public const float Speed = 15.0f;
	[Export] public float Acceleration {get; set;} = 70.0f;
	public const float JumpVelocity = 9.8f;
	[Export] public float rotationSpeed {get; set;} = 12.0f;
	[Export] public float MaxHealth = 100f;
	public float Health;

	[Export] public float dashSpeed = 50.0f;
	[Export] public float dashDuration = 0.1f;
	[Export] public float dashCooldown = 2.5f;

	private float dashTimer, cooldownTimer;
	private Vector3 dashDirection;

	[Export] public GpuParticles3D DashEffect1;
	[Export] public GpuParticles3D DashEffect2;

	[Export (PropertyHint.Range, "0,1")] public float MouseSensitivity {get; set;} = 0.25f;
	public float TiltUpperLimit {get; set;} = Mathf.Pi / 3.0f;
	public float TiltLowerLimit {get; set;} = -Mathf.Pi / 8.0f;

	[Export] public Node3D cameraPivot;
	[Export] public Camera3D camera;

	private Vector2 _cameraInputDirection = Vector2.Zero;
	private Vector3 _lastMovementDirection = Vector3.Back;

	[Export] public Node3D mesh;

	[Export] public PackedScene Projectile;
	[Export] public Marker3D AxeSocket;
	[Export] public Node3D AttachedHead;     

	[Export] public float BaseDamage = 25.0f;
	public float damageMultiplier = 1.0f;
	public float currentDamage => BaseDamage * damageMultiplier;

	

	private bool headAttached = true;

	public override void _Ready(){
		Health = MaxHealth;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			Input.MouseMode = Input.MouseModeEnum.Visible;
		}
		else if (@event.IsActionPressed("attack"))
		{
			if(Input.MouseMode != Input.MouseModeEnum.Captured){
				Input.MouseMode = Input.MouseModeEnum.Captured;
			}
			else{
				ThrowAxeHead();
			}
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion &&
			Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			_cameraInputDirection = motion.ScreenRelative * MouseSensitivity;
		}
	}
	
	public override void _PhysicsProcess(double delta)
	{
		//Camera
		Vector3 pivotRot = cameraPivot.Rotation;
		pivotRot.X -= _cameraInputDirection.Y * (float)delta;
		pivotRot.X = Mathf.Clamp(pivotRot.X, TiltLowerLimit, TiltUpperLimit);
		pivotRot.Y -= _cameraInputDirection.X * (float)delta;
		cameraPivot.Rotation = pivotRot;

		_cameraInputDirection = Vector2.Zero;

		//Movement
		Vector2 rawInput = Input.GetVector("left", "right", "forward", "back");
		Vector3 forward = camera.GlobalBasis.Z;
		Vector3 right = camera.GlobalBasis.X;
		Vector3 moveDirection = forward * rawInput.Y + right * rawInput.X;
		moveDirection.Y = 0.0f;
		moveDirection = moveDirection.Normalized();

		cooldownTimer -= (float)delta;

		if (Input.IsActionJustPressed("dash") && dashTimer <= 0f && cooldownTimer <= 0f)
		{
			dashDirection = moveDirection.Length() > 0.2f ? moveDirection : _lastMovementDirection;
			dashTimer = dashDuration;
			cooldownTimer = dashCooldown;
			DashEffect1.Emitting = true;
			DashEffect2.Emitting = true;
		}

		Vector3 velocity = Velocity;

		if(dashTimer > 0.0f){
			dashTimer -= (float)delta;
			velocity.X = dashDirection.X * dashSpeed;
			velocity.Z = dashDirection.Z * dashSpeed;
		}
		else{
			float yVelocity = velocity.Y;
			velocity.Y = 0.0f;
			velocity = velocity.MoveToward(moveDirection * Speed, Acceleration * (float)delta);
			velocity.Y = yVelocity;
		}

		// Add the gravity.
		if (!IsOnFloor())
		{
			velocity += GetGravity() * (float)delta;
		}

		// Handle Jump.
		if (Input.IsActionJustPressed("jump") && IsOnFloor())
		{
			velocity.Y = JumpVelocity;
		}

		Velocity = velocity;
		MoveAndSlide();

		if (moveDirection.Length() > 0.2f)
		{
			_lastMovementDirection = moveDirection;
		}
		float targetAngle = Vector3.Forward.SignedAngleTo(_lastMovementDirection, Vector3.Up);
		Vector3 meshRot = mesh.GlobalRotation;
		meshRot.Y = Mathf.LerpAngle(mesh.Rotation.Y, targetAngle, rotationSpeed * (float)delta);
		mesh.GlobalRotation = meshRot;
	}

	public virtual void TakeDamage(float damage){
		if(Health-damage <= 0f){
			GD.Print("Your dead gang");
		}
		Health -= damage;
		GD.Print("Player Health: ", Health);
	}

	public void CollectHeal(float amount){
		if(Health == MaxHealth) return;

		Health = Mathf.Min(Health + amount, MaxHealth);

	}

	public void DmgUpgrade(float percent){
		damageMultiplier *= (1f + percent / 100f);
	}

	private void ThrowAxeHead()
	{
		if (!headAttached || Projectile == null) return;

		// Find what the center of the screen is pointing at
		Vector3 rayStart = camera.GlobalPosition;
		Vector3 rayEnd = rayStart + (-camera.GlobalBasis.Z * 200f);

		var query = PhysicsRayQueryParameters3D.Create(rayStart, rayEnd);
		query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };

		var result = GetWorld3D().DirectSpaceState.IntersectRay(query);
		Vector3 aimPoint = result.Count > 0 ? (Vector3)result["position"] : rayEnd;

		Vector3 aimDirection = (aimPoint - AxeSocket.GlobalPosition).Normalized();

		headAttached = false;
		AttachedHead.Visible = false;

		var head = Projectile.Instantiate<AxeHead>();
		head.Damage = currentDamage;
		GetTree().CurrentScene.AddChild(head);

		head.AddCollisionExceptionWith(this);
		AddCollisionExceptionWith(head);

		head.GlobalPosition = AxeSocket.GlobalPosition;
		head.LookAt(head.GlobalPosition + aimDirection, Vector3.Up);

		head.ReturnTarget = AxeSocket;
		head.Returned += OnHeadReturned;
	}

	private void OnHeadReturned()
	{
		headAttached = true;
		AttachedHead.Visible = true;
	}

}
