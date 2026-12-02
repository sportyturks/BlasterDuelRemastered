using Godot;

public partial class Main : Node2D
{
    public override void _Ready()
    {
        GD.Print("BlasterDuelRemastered initialized successfully.");
        GD.Print($"Godot version: {Engine.GetVersionInfo()["string"]}");
        GD.Print($".NET version: {System.Environment.Version}");
    }
}