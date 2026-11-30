using Godot;
using System;

public partial class TitleScreen : Control
{
    public void onStartButtonPressed()
	{
        SceneLoader.instance.LoadObject("res://Scenes/main_game.tscn");
        QueueFree();
	}

    public void onExitButtonPressed()
	{
		GetTree().Quit();
	}

}
