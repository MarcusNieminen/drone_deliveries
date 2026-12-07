using Godot;

public partial class TargetArea : Area3D
{
	[Signal] public delegate void AllCratesDeliveredEventHandler();

	private int _deliveredCount = 0;
	private int _totalCrates = 0;

	public override void _Ready()
	{
		_totalCrates = GetTree().GetNodesInGroup("crates").Count;
		GD.Print($"TargetArea ready. Total crates found: {_totalCrates}");
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node3D body)
	{
		GD.Print($"TargetArea detected body: {body.Name} ({body.GetType()})");

		if (body is not Crate crate)
		{
			GD.Print("Not a Crate, ignoring.");
			return;
		}
		if (crate.IsDelivered)
		{
			GD.Print($"{crate.Name} already delivered, ignoring.");
			return;
		}

		crate.IsDelivered = true;
		_deliveredCount++;

		GD.Print($"Delivered {_deliveredCount}/{_totalCrates}");

		if (_deliveredCount >= _totalCrates)
			EmitSignal(SignalName.AllCratesDelivered);
	}
}
