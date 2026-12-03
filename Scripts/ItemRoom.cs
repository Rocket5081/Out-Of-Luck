using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class ItemRoom : Room
{
    [Export] public Godot.Collections.Array<PackedScene> items;
    [Export] public Marker3D itemSpawn;

    private int[] DmgPer = { 25, 50, 100 };
    private int[] HealthAmount = { 25, 50, 75};

    private int Dmg;
    private int Health;
    private int ItemIndex;
    private bool spawned;


    private readonly RandomNumberGenerator rng = new();

    public override void _Ready()
    {
        Type = RoomType.Item;
        rng.Randomize();
        int DmgIndex = rng.RandiRange(0, DmgPer.Length - 1);
        int HealthIndex = rng.RandiRange(0, HealthAmount.Length - 1);

        Dmg = DmgPer[DmgIndex];
        Health = HealthAmount[HealthIndex];

        if (items != null && items.Count > 0)
            ItemIndex = rng.RandiRange(0, items.Count - 1);
    }

    public void OnBodyEntered(Node3D body){
        if (spawned || body is not Player) return;
        spawned = true;

        // can't add physics objects inside a physics callback
        Callable.From(SpawnItem).CallDeferred();
    }

    public void SpawnItem(){
        var item = items[ItemIndex].Instantiate<Node3D>();

        // pick the amount table based on the script attached to the item
        if (item is DamagePickup damageItem)
        {
            damageItem.SetAmount((float)Dmg);
        }
        else if (item is HealthPickup healthItem)
        {
            healthItem.SetAmount((float)Health);
        }
        else
        {
            GD.PushWarning($"[ItemRoom] {item.Name} isn't a known item type");
        }

        AddChild(item);
        item.GlobalPosition = itemSpawn.GlobalPosition;
    }
}