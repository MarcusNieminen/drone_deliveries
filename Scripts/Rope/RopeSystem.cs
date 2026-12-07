using Godot;
using System.Collections.Generic;

public partial class RopeSystem : Node3D
{
	[Signal] public delegate void RopeBrokenEventHandler();

	[Export] public float SpringConstant = 1900f;
	[Export] public float RestLength = 0.3f;
	[Export] public float MaxForce = 800f;
	[Export] public float RopeRadius = 0.03f;
	[Export] public int RadialSegments = 8;
	[Export] public int SamplesPerSegment = 6;
	[Export] public float VertexMass = 1f;
	[Export] public float VertexGravityScale = 0.3f;
	[Export] public float VertexLinearDamp = 2.5f;
	[Export] public float VertexAngularDamp = 2.5f;
	[Export] public float MaxLinearVelocity = 10f;
	[Export] public float MaxStretchMultiplier = 1.1f;
	[Export] public float WaterLevel = -1.01f;

	private List<RigidBody3D> vertices = new();
	private bool[] _segmentBroken;
	private int[] _overloadFrames;
	private bool _hasBroken = false;
	private int _breakIndex = -1;

	private MeshInstance3D _ropeMeshTop;
	private MeshInstance3D _ropeMeshBottom;
	private StandardMaterial3D _ropeMat;
	private Vector3 _tubeFrameNormal = Vector3.Up;

	private Label _currentForceLabel;
	private Label _maxAllowedLabel;

	public override void _Ready()
	{
		foreach (Node child in GetChildren())
			if (child is RigidBody3D rb)
				vertices.Add(rb);

		vertices[0].Freeze = true;

		var ropePhysMat = new PhysicsMaterial { Bounce = 0f, Friction = 1f };

		for (int i = 1; i < vertices.Count; i++)
		{
			vertices[i].Mass = VertexMass;
			vertices[i].GravityScale = VertexGravityScale;
			vertices[i].LinearDamp = VertexLinearDamp;
			vertices[i].AngularDamp = VertexAngularDamp;
			vertices[i].PhysicsMaterialOverride = ropePhysMat;
			vertices[i].ContinuousCd = true;
			vertices[i].CollisionLayer = 1;
			vertices[i].CollisionMask = 1;
		}

		_segmentBroken = new bool[vertices.Count - 1];
		_overloadFrames = new int[vertices.Count - 1];

		_ropeMat = new StandardMaterial3D
		{
			AlbedoColor = new Color(0.62f, 0.52f, 0.35f),
			Roughness = 0.95f
		};

		_ropeMeshTop = new MeshInstance3D { MaterialOverride = _ropeMat };
		_ropeMeshBottom = new MeshInstance3D { MaterialOverride = _ropeMat, Visible = false };
		AddChild(_ropeMeshTop);
		AddChild(_ropeMeshBottom);

		_currentForceLabel = GetNode<Label>("CanvasLayer/CurrentForceLabel");
		_maxAllowedLabel = GetNode<Label>("CanvasLayer/MaxAllowedLabel");
		_maxAllowedLabel.Text = $"Limit: {MaxForce:N0} N";
	}

	private bool AnyCrateAttached()
	{
		foreach (Node node in GetTree().GetNodesInGroup("crates"))
		{
			if (node is Crate crate && crate.IsAttached)
				return true;
		}
		return false;
	}

	public override void _PhysicsProcess(double delta)
	{
		float maxCurrentForce = 0f;

		for (int i = 0; i < vertices.Count - 1; i++)
		{
			if (_segmentBroken[i]) continue;

			RigidBody3D a = vertices[i];
			RigidBody3D b = vertices[i + 1];

			Vector3 diff = b.GlobalPosition - a.GlobalPosition;
			float currentLen = diff.Length();
			if (currentLen == 0f) continue;
			Vector3 dir = diff / currentLen;

			// Inextensibility — always on. This used to be gated on having no
			// crate attached, which turned the rope into a bungee under load.
			float constraintForce = 0f;
			float maxStretch = RestLength * MaxStretchMultiplier;
			if (currentLen > maxStretch)
			{
				b.GlobalPosition = a.GlobalPosition + dir * maxStretch;

				float velAlongDir = b.LinearVelocity.Dot(dir);
				if (velAlongDir > 0f)
				{
					b.LinearVelocity -= dir * velAlongDir;
					// the cancelled velocity is an impulse; impulse / dt is the
					// force the constraint had to supply to hold the rope together
					constraintForce = b.Mass * velAlongDir / (float)delta;
				}

				currentLen = maxStretch;
			}

			// a rope pulls but cannot push
			float springForce = Mathf.Max(0f, SpringConstant * (currentLen - RestLength));

			// real tension: the elastic part plus whatever the constraint carried
			float absForce = springForce + constraintForce;

			if (absForce > maxCurrentForce) maxCurrentForce = absForce;

			Vector3 force = dir * Mathf.Min(springForce, 5000f);
			if (i > 0) a.ApplyCentralForce(force);
			b.ApplyCentralForce(-force);

			if (!_hasBroken && absForce > MaxForce)
				_overloadFrames[i]++;
			else
				_overloadFrames[i] = 0;

			if (!_hasBroken && _overloadFrames[i] >= 20)
			{
				_segmentBroken[i] = true;
				_hasBroken = true;
				_breakIndex = i;
				GD.Print($"Segment {i} broke! Force was {absForce:F1} N (limit {MaxForce:F1} N)");
				EmitSignal(SignalName.RopeBroken);
			}
		}

		foreach (var v in vertices)
		{
			if (v.Freeze) continue;
			if (v.LinearVelocity.Length() > MaxLinearVelocity)
				v.LinearVelocity = v.LinearVelocity.Normalized() * MaxLinearVelocity;
		}

		if (!_hasBroken && vertices[0].GlobalPosition.Y <= WaterLevel)
		{
			_hasBroken = true;
			_breakIndex = 0;
			_segmentBroken[0] = true;

			GD.Print("Drone touched water! Rope breaks.");
			EmitSignal(SignalName.RopeBroken);
		}

		UpdateUI(maxCurrentForce);
		RebuildRopeMesh();
	}

	private void RebuildRopeMesh()
	{
		if (_breakIndex == -1)
		{
			var pts = new List<Vector3>();
			foreach (var v in vertices) pts.Add(v.GlobalPosition - GlobalPosition);
			_ropeMeshTop.Mesh = BuildTubeMesh(pts);
			_ropeMeshBottom.Visible = false;
		}
		else
		{
			var topPts = new List<Vector3>();
			for (int i = 0; i <= _breakIndex; i++)
				topPts.Add(vertices[i].GlobalPosition - GlobalPosition);
			_ropeMeshTop.Mesh = topPts.Count >= 2 ? BuildTubeMesh(topPts) : null;

			var bottomPts = new List<Vector3>();
			for (int i = _breakIndex + 1; i < vertices.Count; i++)
				bottomPts.Add(vertices[i].GlobalPosition - GlobalPosition);
			if (bottomPts.Count >= 2)
			{
				_ropeMeshBottom.Mesh = BuildTubeMesh(bottomPts);
				_ropeMeshBottom.Visible = true;
			}
		}
	}

	private Mesh BuildTubeMesh(List<Vector3> points)
	{
		var curve = new Curve3D();
		for (int i = 0; i < points.Count; i++)
		{
			Vector3 tangent;
			if (i == 0) tangent = (points[Mathf.Min(1, points.Count - 1)] - points[0]);
			else if (i == points.Count - 1) tangent = (points[i] - points[i - 1]);
			else tangent = (points[i + 1] - points[i - 1]) * 0.5f;

			curve.AddPoint(points[i], -tangent / 3f, tangent / 3f);
		}

		float totalLength = curve.GetBakedLength();
		int sampleCount = Mathf.Max(2, (points.Count - 1) * SamplesPerSegment);

		var pathPoints = new List<Vector3>();
		for (int s = 0; s <= sampleCount; s++)
		{
			float t = (float)s / sampleCount;
			pathPoints.Add(curve.SampleBaked(t * totalLength));
		}

		var st = new SurfaceTool();
		st.Begin(Mesh.PrimitiveType.Triangles);

		var rings = new List<Vector3[]>();
		Vector3 prevNormal = _tubeFrameNormal;

		for (int i = 0; i < pathPoints.Count; i++)
		{
			Vector3 tangent;
			if (i == 0) tangent = (pathPoints[1] - pathPoints[0]).Normalized();
			else if (i == pathPoints.Count - 1) tangent = (pathPoints[i] - pathPoints[i - 1]).Normalized();
			else tangent = (pathPoints[i + 1] - pathPoints[i - 1]).Normalized();

			Vector3 normal = (prevNormal - tangent * prevNormal.Dot(tangent));
			if (normal.LengthSquared() < 0.0001f)
				normal = Mathf.Abs(tangent.Dot(Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up;
			normal = normal.Normalized();
			Vector3 binormal = tangent.Cross(normal).Normalized();
			normal = binormal.Cross(tangent).Normalized();
			prevNormal = normal;

			var ring = new Vector3[RadialSegments];
			for (int r = 0; r < RadialSegments; r++)
			{
				float angle = (float)r / RadialSegments * Mathf.Tau;
				Vector3 offset = (Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal) * RopeRadius;
				ring[r] = pathPoints[i] + offset;
			}
			rings.Add(ring);
		}

		_tubeFrameNormal = prevNormal;

		for (int i = 0; i < rings.Count - 1; i++)
		{
			for (int r = 0; r < RadialSegments; r++)
			{
				int rNext = (r + 1) % RadialSegments;
				Vector3 a0 = rings[i][r];
				Vector3 a1 = rings[i][rNext];
				Vector3 b0 = rings[i + 1][r];
				Vector3 b1 = rings[i + 1][rNext];

				st.AddVertex(a0); st.AddVertex(b0); st.AddVertex(a1);
				st.AddVertex(a1); st.AddVertex(b0); st.AddVertex(b1);
			}
		}

		st.GenerateNormals();
		return st.Commit();
	}

	public void AttachToDrone(Node3D droneUnderside)
	{
		vertices[0].GetParent()?.RemoveChild(vertices[0]);
		droneUnderside.AddChild(vertices[0]);
		vertices[0].Position = Vector3.Zero;
	}

	private void UpdateUI(float maxCurrentForce)
	{
		_currentForceLabel.Text = $"Load: {maxCurrentForce:N1} N";
	}
	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey keyEvent && keyEvent.Pressed && keyEvent.Keycode == Key.T)
		{
			int mid = vertices.Count / 2;
			vertices[mid].ApplyImpulse(new Vector3(9990f, 99f, 99f));
			GD.Print($"Test push applied to vertex {mid}");
		}
	}
}
