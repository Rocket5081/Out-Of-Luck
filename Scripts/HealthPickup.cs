using Godot;
using System;

public partial class HealthPickup : Area3D
{
    [Export] public float healthAmount;
    [Export] public Label3D Label;
    [Export] public GpuParticles3D spawnPoof;

    public void SetAmount(float amount){
        healthAmount = amount;
        Label.Text = Label.Text = $"+{amount} HP";
    }

    public override void _Ready(){
        spawnPoof.Emitting = true;
    }
    
    private void OnBodyEntered(Node3D body){
        if(body is Player player){
            player.CollectHeal(healthAmount);
            QueueFree();
        }
    }
}
