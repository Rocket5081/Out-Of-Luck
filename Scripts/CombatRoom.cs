using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class CombatRoom : Room
{
    [Export] public Area3D EnemyTrigger;   // needs a CollisionShape3D child with a BoxShape3D covering the room floor (don't rotate it)
    [Export] public PackedScene Enemy;

    //Enemy Spawn formula
    [Export] public float BaseSpawn = 3f;
    [Export] public float ScalingFactor = 1.4f;
    [Export] public float DampeningExponent = 0.7f;
    [Export] public float Variance = 0.10f;

    [ExportGroup("Spawn Placement")]
    [Export] public float MinDistanceFromPlayer = 20f;   // so enemies don't appear on top of the player
    [Export] public float MinDistanceBetweenEnemies = 4f;
    [Export] public float SpawnClearance = 1.5f;         // radius of free space needed around a spawn point
    [Export] public float EdgeMargin = 3f;               // stay away from the trigger's edges / walls
    [Export] public float NavSnapTolerance = 1.5f;       // max horizontal distance a point may move when snapped to the navmesh
    [Export] public int AttemptsPerEnemy = 40;
    [Export(PropertyHint.Layers3DPhysics)] public uint ObstacleMask = 1;   // layers of walls/props (not the floor-only or player layers)

    [Signal] public delegate void ClearedEventHandler();

    private bool entered = false;
    private int alive = 0;
    private Node3D player;

    public override void _Ready()
    {
        
    }

    void OnBodyEntered(Node3D body)
    {
        if (entered || body is not Player)
        {
            return;
        }

        entered = true;
        player = body;
        GameState.NumOfRooms++;

        SpawnEnemies();
    }

    async void SpawnEnemies()
    {
        // wait for the start of a physics frame so physics queries are allowed
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        float scaledEnemies = BaseSpawn + ScalingFactor * Mathf.Pow(GameState.NumOfRooms, DampeningExponent);

        //+ or - Variance to add variety between rooms
        float randVar = (float)GD.RandRange(-Variance, Variance);

        int total = Mathf.Max(1, Mathf.RoundToInt(scaledEnemies * (1.0f + randVar)));

        GD.Print("Room Entered");
        GD.Print("Number Rooms Entered: ", GameState.NumOfRooms);

        var spawnedPositions = new List<Vector3>();
        for (int i = 0; i < total; i++)
        {
            if (!TryFindSpawnPoint(spawnedPositions, out Vector3 pos))
            {
                GD.PushWarning($"[CombatRoom] {Name}: couldn't find a valid spot for enemy {i + 1}/{total}");
                continue;
            }

            var enemy = Enemy.Instantiate<Enemy>();
            AddChild(enemy);
            enemy.GlobalPosition = pos;
            enemy.Died += OnEnemyDied;

            spawnedPositions.Add(pos);
            alive++;
        }

        GD.Print("Spawned ", alive, " of ", total, " enemies.");
    }

    bool TryFindSpawnPoint(List<Vector3> taken, out Vector3 result)
    {
        result = Vector3.Zero;

        Aabb area = GetSpawnArea();
        Rid map = GetWorld3D().NavigationMap;
        var space = GetWorld3D().DirectSpaceState;
        var sphere = new SphereShape3D { Radius = SpawnClearance };

        for (int attempt = 0; attempt < AttemptsPerEnemy; attempt++)
        {
            // 1. random point inside the spawn area
            var sample = new Vector3(
                (float)GD.RandRange(area.Position.X + EdgeMargin, area.End.X - EdgeMargin),
                area.Position.Y,
                (float)GD.RandRange(area.Position.Z + EdgeMargin, area.End.Z - EdgeMargin));

            // 2. snap to the navmesh, reject if it had to move far (point was off the walkable area)
            Vector3 snapped = NavigationServer3D.MapGetClosestPoint(map, sample);
            if (new Vector2(snapped.X - sample.X, snapped.Z - sample.Z).Length() > NavSnapTolerance)
                continue;

            // 3. not too close to the player
            if (player != null && FlatDistance(snapped, player.GlobalPosition) < MinDistanceFromPlayer)
                continue;

            // 4. not too close to other enemies
            if (taken.Any(p => FlatDistance(snapped, p) < MinDistanceBetweenEnemies))
                continue;

            // 5. not inside walls/props (sphere lifted so the floor itself doesn't count)
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = sphere,
                Transform = new Transform3D(Basis.Identity, snapped + Vector3.Up * (SpawnClearance + 0.2f)),
                CollisionMask = ObstacleMask
            };
            if (space.IntersectShape(query, 1).Count > 0)
                continue;

            result = snapped;
            return true;
        }

        return false;
    }

    // World-space box of the trigger's shape, falls back to the room bounds
    Aabb GetSpawnArea()
    {
        var shapeNode = EnemyTrigger?.GetChildren().OfType<CollisionShape3D>().FirstOrDefault();
        if (shapeNode?.Shape is BoxShape3D box)
        {
            Vector3 size = box.Size * shapeNode.GlobalTransform.Basis.Scale;
            return new Aabb(shapeNode.GlobalPosition - size / 2f, size);
        }
        return WorldBounds();
    }

    static float FlatDistance(Vector3 a, Vector3 b) =>
        new Vector2(a.X - b.X, a.Z - b.Z).Length();

    void OnEnemyDied()
    {
        //spawn upgrade for player

        alive--;
        GD.Print(alive, " Enemies left");
        if (alive <= 0) EmitSignal(SignalName.Cleared);
    }
}