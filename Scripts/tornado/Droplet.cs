using Godot;

public partial class Droplet : RigidBody3D
{
	[Export] public float AirResistance = 1f;
	[Export] public float LiftForce = 100f;
	[Export] public float WindBaseForce = 2f;
	[Export] public float WindHeightCoefficient = 6f;
	[Export] public float InwardForce = 8f;
	[Export] public float Lifetime = 15f;
	[Export] public float DropletRadius = 0.4f;

	public Vector3 AxisOrigin;
	public float SizeScale = 1f;

	private float _elapsed = 0f;

	public override void _Ready()
	{
		LinearDamp = AirResistance;

		var meshInstance = GetNode<MeshInstance3D>("MeshInstance3D");

		var sphere = new SphereMesh();
		sphere.Radius = DropletRadius;
		sphere.Height = DropletRadius * 2f;
		meshInstance.Mesh = sphere;

		var mat = new StandardMaterial3D();
		mat.AlbedoColor = new Color(0f, 0f, 0f);
		meshInstance.MaterialOverride = mat;
	}

	public override void _PhysicsProcess(double delta)
	{
		_elapsed += (float)delta;
		if (_elapsed >= Lifetime)
		{
			QueueFree();
			return;
		}

		Vector3 offset = GlobalPosition - AxisOrigin;
		float dx = offset.X;
		float dz = offset.Z;
		float h = Mathf.Max(offset.Y, 0f);
		float r = Mathf.Max(Mathf.Sqrt(dx * dx + dz * dz), 0.05f);

		Vector3 lift = Vector3.Up * LiftForce * SizeScale;

		Vector3 windDir = new Vector3(-dz, 0f, dx) / r;
		float windMagnitude = (WindBaseForce + WindHeightCoefficient * h) * SizeScale;
		Vector3 wind = windDir * windMagnitude;

		Vector3 inwardDir = new Vector3(-dx, 0f, -dz) / r;
		Vector3 inward = inwardDir * InwardForce * SizeScale;

		ApplyCentralForce(lift + wind + inward);
	}
}
