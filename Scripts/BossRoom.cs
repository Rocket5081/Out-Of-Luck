using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class BossRoom : Room
{
    [Export] public PackedScene BossScene;
    [Export] public Marker3D BossSpawnPoint;     // center of the room, on the floor

    [ExportGroup("Summons")]
    [Export] public PackedScene MinionScene;
    [Export] public Node3D MinionSpawnRoot;      // Node3D holding the spawn markers
    [Export] public int MaxMinionsAlive = 4;
    [Export] public int MinionsPerSummonMin = 3;
    [Export] public int MinionsPerSummonMax = 4;

    [Signal] public delegate void BossDefeatedEventHandler();

    private bool _triggered;
    private Boss _boss;
    private readonly List<Enemy> _minions = new();
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        Type = RoomType.Boss;
        _rng.Randomize();
    }

    // Connect the trigger Area3D's body_entered signal to this method in the editor
    void OnBodyEntered(Node3D body)
    {
        if (_triggered || body is not Player) return;
        _triggered = true;

        Callable.From(() => StartBossFight(body)).CallDeferred();
    }

    void StartBossFight(Node3D player)
    {
        _boss = BossScene.Instantiate<Boss>();
        AddChild(_boss);
        _boss.GlobalPosition = BossSpawnPoint.GlobalPosition;

        _boss.CanSummon = () => _minions.Count < MaxMinionsAlive;
        _boss.SummonRequested += OnSummonRequested;
        _boss.Died += OnBossDied;

        GD.Print("[BossRoom] Fight started");
        _boss.StartFight(player);
    }

    void OnSummonRequested()
    {
        GD.Print("[BossRoom] Summon request received");
        Callable.From(SpawnMinions).CallDeferred();
    }

    void SpawnMinions()
    {
        if (_boss == null || !IsInstanceValid(_boss)) return;

        if (MinionScene == null)
        {
            GD.PushError("[BossRoom] MinionScene is not assigned");
            return;
        }
        if (MinionSpawnRoot == null)
        {
            GD.PushError("[BossRoom] MinionSpawnRoot is not assigned");
            return;
        }

        int slots = MaxMinionsAlive - _minions.Count;
        int want = Mathf.Min(slots, _rng.RandiRange(MinionsPerSummonMin, MinionsPerSummonMax));

        // any Node3D child works as a spawn point (Marker3D or plain Node3D)
        var points = MinionSpawnRoot.GetChildren().OfType<Node3D>()
            .OrderBy(_ => _rng.Randi())
            .Take(want)
            .ToList();

        if (points.Count == 0)
            GD.PushWarning("[BossRoom] No spawn points found under MinionSpawnRoot");

        foreach (var p in points)
        {
            var minion = MinionScene.Instantiate<Enemy>();
            AddChild(minion);
            minion.GlobalPosition = p.GlobalPosition;
            minion.Died += () => _minions.Remove(minion);
            _minions.Add(minion);
        }

        GD.Print($"[BossRoom] Spawned {points.Count} minions ({_minions.Count} alive)");
    }

    void OnBossDied()
    {
        foreach (var m in _minions.ToList())
            if (IsInstanceValid(m)) m.TakeDamage(float.MaxValue);   // clear leftover minions

        EmitSignal(SignalName.BossDefeated);
    }
}