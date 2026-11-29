using Godot;
using System;

public partial class Enemy : CharacterBody3D, IDamageable
{
    [Export] public float MaxHealth = 100f;
	public float Health;

    public override void _Ready(){
		Health = MaxHealth;
	}
    
    public virtual void TakeDamage(float damage){
		if(Health-damage <= 0f){
			GD.Print("Enemy dead gang");
            Die();
		}
		Health -= damage;
        GD.Print("Enemy Health: ", Health);
	}

    private void Die(){
        QueueFree();
    }
}
