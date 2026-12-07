using Godot;

public partial class TargetArea : Area3D
{
	[Signal] public delegate void AllCratesDeliveredEventHandler();

	private int _deliveredCount = 0;
	private int _totalCrates = 0;

	public override void _Ready()
	{
		_totalCrates = GetTree().GetNodesInGroup("crates").Count;
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node3D body)
	{
		if (body is not Crate crate) return;
		if (crate.IsDelivered) return;

		crate.IsDelivered = true;
		_deliveredCount++;

		GD.Print($"Delivered {_deliveredCount}/{_totalCrates}");

		if (_deliveredCount >= _totalCrates)
			EmitSignal(SignalName.AllCratesDelivered);
	}
}
