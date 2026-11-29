using Godot;

public partial class Reticle : Control
{
    [Export] public float DotRadius = 3.0f;
    [Export] public Color DotColor = Colors.White;

    public override void _Ready()
    {
        // Triggers _Draw() when the node enters the scene
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Draws a simple dot at (0,0), which CenterContainer places at the exact screen center
        DrawCircle(Vector2.Zero, DotRadius, DotColor);
    }
}
