using Godot;
using System.Collections.Generic;

public partial class PropellerController : Node3D
{
	[Export] public PackedScene PropellerScene { get; set; } = null!;
	[Export] public float RotorSpeed { get; set; } = 30.0f;

	private readonly List<Node3D> _propellers = new();

	public override void _Ready()
	{
		if (PropellerScene == null)
		{
			GD.PushError("No propeller scene assigned!");
			return;
		}

		string[] markerNames = { "FL", "FR", "RR", "RL" };

		foreach (string markerName in markerNames)
		{
			Marker3D marker = GetNodeOrNull<Marker3D>(markerName);

			if (marker == null)
			{
				GD.PushError($"Missing marker: {markerName}");
				continue;
			}

			Node3D propeller = PropellerScene.Instantiate<Node3D>();

			marker.AddChild(propeller);
			propeller.Position = Vector3.Zero;

			_propellers.Add(propeller);
		}
	}

	public override void _Process(double delta)
	{
		for (int i = 0; i < _propellers.Count; i++)
		{
			float direction = (i == 0 || i == 2) ? 1.0f : -1.0f;

			_propellers[i].RotateY(
				RotorSpeed * direction * (float)delta
			);
		}
	}
}
