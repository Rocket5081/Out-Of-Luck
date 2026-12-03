using Godot;
using System;

public partial class DamagePickup : Area3D
{
    [Export] public float DmgPercent;
    [Export] public Label3D Label;
    [Export] public GpuParticles3D spawnPoof;

    public void SetAmount(float amount){
        DmgPercent = amount;
        Label.Text = $"+{amount}% Dmg";
    }

    public override void _Ready(){
        spawnPoof.Emitting = true;
    }
    
    private void OnBodyEntered(Node3D body){
        if(body is Player player){
            player.DmgUpgrade(DmgPercent);
            QueueFree();
        }
    }
}
