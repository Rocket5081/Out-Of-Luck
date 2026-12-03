using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

public partial class Boss : CharacterBody3D, IDamageable
{
    [Signal] public delegate void DiedEventHandler();
    [Signal] public delegate void SummonRequestedEventHandler();
    [Signal] public delegate void IntroFinishedEventHandler();
    [Signal] public delegate void HealthChangedEventHandler(float current, float max);

    private enum Attack { LSwipe, RSwipe, FistPound, Summon }

    [ExportGroup("Stats")]
    [Export] public float MaxHealth = 1000f;
    public float Health;
    [Export] public float TurnSpeed = 3f;

    [ExportGroup("Nodes")]
    [Export] public AnimationPlayer Anim;

    [ExportGroup("Animation Names")]
    [Export] public string IntroAnim = "Intro";
    [Export] public string IdleAnim = "IdlePose";
    [Export] public string LSwipeAnim = "LSwipe";
    [Export] public string RSwipeAnim = "RSwipe";
    [Export] public string FistPoundAnim = "FistPound";
    [Export] public string SummonAnim = "Summon";
    [Export] public string LaughAnim = "Laugh";
    [Export] public string DeathAnim = "TPose";

    [ExportGroup("Damage")]
    [Export] public float SwipeDamage = 15f;
    [Export] public float PoundDamage = 30f;
    [Export(PropertyHint.Range, "0,1,0.05")] public float HitWindowStart = 0.3f;
    [Export(PropertyHint.Range, "0,1,0.05")] public float HitWindowEnd = 0.8f;

    [ExportGroup("Summon")]
    [Export(PropertyHint.Range, "0,1,0.05")] public float SummonSpawnPoint = 0.5f;

    [ExportGroup("Pacing")]
    [Export] public float IdleTimeMin = 1.2f;
    [Export] public float IdleTimeMax = 2.5f;
    [Export(PropertyHint.Range, "0,1")] public float LaughChance = 0.25f;

    public Func<bool> CanSummon;

    private Node3D _player;
    private bool _dead;
    private bool _invulnerable = true;
    private bool _attacking;
    private float _currentDamage;
    private bool _hitThisSwing;
    private Attack? _lastAttack;
    private readonly Queue<Attack> _bag = new();
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        _rng.Randomize();
        Health = MaxHealth;
    }

    public async void StartFight(Node3D player)
    {
        _player = player;
        FaceInstant();

        _invulnerable = true;
        await PlayThenIdle(IntroAnim);
        if (!Alive()) return;

        _invulnerable = false;
        EmitSignal(SignalName.IntroFinished);

        await FightLoop();
    }

    private async Task FightLoop()
    {
        while (Alive())
        {
            await Wait(_rng.RandfRange(IdleTimeMin, IdleTimeMax));
            if (!Alive()) return;

            await DoAttack(NextAttack());
            if (!Alive()) return;

            if (_rng.Randf() < LaughChance)
            {
                await PlayThenIdle(LaughAnim);
                if (!Alive()) return;
            }
        }
    }

    private async Task DoAttack(Attack attack)
    {
        _hitThisSwing = false;
        _currentDamage = attack == Attack.FistPound ? PoundDamage : SwipeDamage;

        string anim = attack switch
        {
            Attack.LSwipe => LSwipeAnim,
            Attack.RSwipe => RSwipeAnim,
            Attack.FistPound => FistPoundAnim,
            _ => SummonAnim
        };

        _attacking = true;

        if (attack == Attack.Summon) _ = SummonAfterDelay();

        await PlayThenIdle(anim);
        _attacking = false;
    }

    private async Task SummonAfterDelay()
    {
        float length = Anim.HasAnimation(SummonAnim) ? (float)Anim.GetAnimation(SummonAnim).Length : 1f;
        await Wait(length * SummonSpawnPoint);

        if (!Alive()) return;

        EmitSignal(SignalName.SummonRequested);
    }

    // Shuffled bag: every attack is used once before any repeats, and none twice in a row
    private Attack NextAttack()
    {
        while (true)
        {
            if (_bag.Count == 0) RefillBag();

            var a = _bag.Dequeue();
            if (a == Attack.Summon && CanSummon != null && !CanSummon()) continue;

            _lastAttack = a;
            return a;
        }
    }

    private void RefillBag()
    {
        var list = Enum.GetValues<Attack>().OrderBy(_ => _rng.Randi()).ToList();
        if (_lastAttack.HasValue && list[0] == _lastAttack.Value)
        {
            (list[0], list[^1]) = (list[^1], list[0]);
        }
        foreach (var a in list) _bag.Enqueue(a);
    }

    private async Task PlayThenIdle(string name)
    {
        if (!Anim.HasAnimation(name))
        {
            GD.PushWarning($"[Boss] Missing animation '{name}'");
            return;
        }

        Anim.Play(name);
        await ToSignal(Anim, AnimationPlayer.SignalName.AnimationFinished);
        if (!Alive()) return;

        Anim.Play(IdleAnim);    
    }

    private async Task Wait(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private bool Alive() => !_dead && IsInstanceValid(this);

    private void OnHandBodyEntered(Node3D body)
    {
        
        if (body is AxeHead axe)
        {
            TakeDamage(axe.Damage);
            axe.StartReturning();
            return;
        }
        
        if (_hitThisSwing || !_attacking || !InHitWindow()) return;

        if (body is Player && body is IDamageable target)
        {
            _hitThisSwing = true;          // one hit per swing
            target.TakeDamage(_currentDamage);
        }
    }

    private bool InHitWindow()
    {
        double length = Anim.CurrentAnimationLength;
        if (length <= 0.0) return true;

        double t = Anim.CurrentAnimationPosition / length;
        return t >= HitWindowStart && t <= HitWindowEnd;
    }

    public void TakeDamage(float damage)
    {
        if (_dead || _invulnerable) return;

        Health = Mathf.Max(0f, Health - damage);
        EmitSignal(SignalName.HealthChanged, Health, MaxHealth);

        if (Health <= 0f) Die();
    }

    private async void Die()
    {
        _dead = true;
        EmitSignal(SignalName.Died);

        if (Anim.HasAnimation(DeathAnim))
        {
            Anim.Play(DeathAnim);
            await ToSignal(Anim, AnimationPlayer.SignalName.AnimationFinished);
        }

        //QueueFree();  
    }

    public override void _PhysicsProcess(double delta)
    {
        // turn toward the player only between attacks so swings stay readable
        if (_player == null || _dead || _invulnerable || _attacking) return;

        float targetYaw = YawToPlayer();
        float yaw = Mathf.LerpAngle(Rotation.Y, targetYaw, TurnSpeed * (float)delta);
        Rotation = new Vector3(0, yaw, 0);
    }

    private void FaceInstant()
    {
        if (_player != null) Rotation = new Vector3(0, YawToPlayer(), 0);
    }

    private float YawToPlayer()
    {
        Vector3 d = _player.GlobalPosition - GlobalPosition;
        return Mathf.Atan2(d.X, d.Z);
    }
}