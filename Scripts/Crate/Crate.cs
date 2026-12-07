using Godot;

public partial class Crate : RigidBody3D
{
	public enum WeightClass { Light, Medium, Heavy }

	[Export] public WeightClass Weight = WeightClass.Light;

	public bool IsAttached = false;
	public bool IsDelivered = false;

	public override void _Ready()
	{
		AddToGroup("crates");

		switch (Weight)
		{
			case WeightClass.Light:
				Mass = 10f;
				SetColor(new Color(0.2f, 0.8f, 0.2f)); // green
				break;
			case WeightClass.Medium:
				Mass = 50f;
				SetColor(new Color(0.9f, 0.7f, 0.1f)); // yellow
				break;
			case WeightClass.Heavy:
				Mass = 100f;
				SetColor(new Color(0.8f, 0.1f, 0.1f)); // red
				break;
		}
	}

	private void SetColor(Color color)
	{
		var meshInstance = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
		if (meshInstance == null) return;

		var mat = new StandardMaterial3D { AlbedoColor = color };
		meshInstance.MaterialOverride = mat;
	}
}
