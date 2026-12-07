using Godot;

public partial class Crate : RigidBody3D
{
	public enum WeightClass { Light, Medium, Heavy }

	[Export] public WeightClass Weight = WeightClass.Light;

	// Optional: drag a wood texture image here. Leave empty for the no-asset look.
	[Export] public Texture2D WoodTexture;

	public bool IsAttached = false;
	public bool IsDelivered = false;

	public override void _Ready()
	{
		AddToGroup("crates");

		switch (Weight)
		{
			case WeightClass.Light:
				Mass = 10f;
				SetupVisual(new Color(0.6f, 1.0f, 0.6f)); // light green
				break;
			case WeightClass.Medium:
				Mass = 50f;
				SetupVisual(new Color(1.0f, 0.9f, 0.5f)); // light yellow
				break;
			case WeightClass.Heavy:
				Mass = 100f;
				SetupVisual(new Color(1.0f, 0.6f, 0.6f)); // light red
				break;
		}
	}

	private void SetupVisual(Color tintColor)
	{
		var meshInstance = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
		if (meshInstance == null) return;

		var mat = new StandardMaterial3D
		{
			Roughness = 0.75f,
			Metallic = 0.0f,
		};

		if (WoodTexture != null)
		{
			// Option B: textured wood look, tinted by weight class
			mat.AlbedoTexture = WoodTexture;
			mat.AlbedoColor = tintColor;
		}
		else
		{
			// Option A: no-asset look, flat tint with nicer material response
			mat.AlbedoColor = tintColor;
			AddCrateBands(tintColor);
		}

		meshInstance.MaterialOverride = mat;
	}

	private void AddCrateBands(Color tintColor)
	{
		// Darker "plank band" material for corner/edge reinforcement look
		var bandColor = tintColor.Darkened(0.5f);
		var bandMat = new StandardMaterial3D
		{
			AlbedoColor = bandColor,
			Roughness = 0.9f,
			Metallic = 0.0f
		};

		// Four thin bands wrapping around the box like crate reinforcement strips
		AddBand(new Vector3(0, 0.3f, 0), new Vector3(1.05f, 0.08f, 1.05f), bandMat);
		AddBand(new Vector3(0, -0.3f, 0), new Vector3(1.05f, 0.08f, 1.05f), bandMat);
		AddBand(new Vector3(0, 0, 0.3f), new Vector3(1.05f, 1.05f, 0.08f), bandMat);
		AddBand(new Vector3(0, 0, -0.3f), new Vector3(1.05f, 1.05f, 0.08f), bandMat);
	}

	private void AddBand(Vector3 position, Vector3 size, Material material)
	{
		var band = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = material,
			Position = position
		};
		AddChild(band);
	}
}
