using Godot;
using System.Collections.Generic;

public partial class WhirlwindEmitter : Node3D
{
	[ExportGroup("Droplets")]
	[Export] public PackedScene DropletScene;
	[Export] public float EmitRate = 150f;
	[Export] public float InitialSpeed = 10f;
	[Export] public float ConeAngleDegrees = 25f;

	[ExportGroup("Forces (also applied to anything caught inside)")]
	[Export] public float LiftForce = 15f;
	[Export] public float WindBaseForce = 2f;
	[Export] public float WindHeightCoefficient = 2.5f;
	[Export] public float InwardForce = 10f;
	[Export] public float BodyDamping = 3f;
	[Export] public float MaxForcePerBody = 4000f;
	[Export] public float CenterDeadzone = 4f;
	[Export] public float FalloffPower = 2f;

	[ExportGroup("Size Scaling")]
	[Export] public float BaselineRadius = 15f;

	[ExportGroup("Wandering")]
	[Export] public float MinMoveSpeed = 0.5f;
	[Export] public float MaxMoveSpeed = 4f;
	[Export] public float MinStepDistance = 20f;
	[Export] public float MaxStepDistance = 80f;
	[Export] public float WaypointChangeInterval = 6f;
	[Export] public bool SnapToTerrain = true;
	[Export] public bool UseMapBounds = false;
	[Export] public Vector2 MapBoundsMin = new Vector2(-500f, -500f);
	[Export] public Vector2 MapBoundsMax = new Vector2(500f, 500f);

	[ExportGroup("Influence Area")]
	[Export] public float InfluenceRadius = 40f;
	[Export] public float InfluenceHeight = 100f;

	private float _emitTimer = 0f;
	private Vector3 _targetPosition;
	private float _waypointTimer = 0f;
	private float _currentMoveSpeed;

	private Area3D _influenceArea;
	private HashSet<RigidBody3D> _affectedBodies = new();

	private float SizeFactor => InfluenceRadius / Mathf.Max(BaselineRadius, 0.01f);

	public override void _Ready()
	{
		_targetPosition = GlobalPosition;
		_currentMoveSpeed = MinMoveSpeed;

		_influenceArea = new Area3D();
		var shape = new CollisionShape3D();
		var cyl = new CylinderShape3D();
		cyl.Radius = InfluenceRadius;
		cyl.Height = InfluenceHeight;
		shape.Shape = cyl;
		shape.Position = new Vector3(0, InfluenceHeight / 2f, 0);
		_influenceArea.AddChild(shape);
		AddChild(_influenceArea);

		_influenceArea.BodyEntered += OnBodyEntered;
		_influenceArea.BodyExited += OnBodyExited;
	}

	private void OnBodyEntered(Node3D body)
	{
		if (body is RigidBody3D rb)
			_affectedBodies.Add(rb);
	}

	private void OnBodyExited(Node3D body)
	{
		if (body is RigidBody3D rb)
			_affectedBodies.Remove(rb);
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		UpdateWandering(dt);
		UpdateEmission(dt);
		UpdateAffectedBodies();
	}

	private void UpdateWandering(float dt)
	{
		_waypointTimer += dt;
		if (_waypointTimer >= WaypointChangeInterval)
		{
			_waypointTimer = 0f;
			float angle = (float)GD.RandRange(0.0, Mathf.Tau);
			float dist = (float)GD.RandRange(MinStepDistance, MaxStepDistance);

			Vector3 candidate = GlobalPosition + new Vector3(
				Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

			if (UseMapBounds)
			{
				candidate.X = Mathf.Clamp(candidate.X, MapBoundsMin.X, MapBoundsMax.X);
				candidate.Z = Mathf.Clamp(candidate.Z, MapBoundsMin.Y, MapBoundsMax.Y);
			}

			_targetPosition = candidate;
			_currentMoveSpeed = (float)GD.RandRange(MinMoveSpeed, MaxMoveSpeed);
		}

		Vector3 toTarget = _targetPosition - GlobalPosition;
		toTarget.Y = 0f;
		if (toTarget.Length() > 0.1f)
		{
			Vector3 move = toTarget.Normalized() * _currentMoveSpeed * dt;
			GlobalPosition += move;
		}

		if (SnapToTerrain)
			SnapToSurface();
	}

	private void SnapToSurface()
	{
		var spaceState = GetWorld3D().DirectSpaceState;
		Vector3 from = GlobalPosition + Vector3.Up * 50f;
		Vector3 to = GlobalPosition + Vector3.Down * 50f;

		var query = PhysicsRayQueryParameters3D.Create(from, to);
		var result = spaceState.IntersectRay(query);

		if (result.Count > 0)
		{
			Vector3 hitPos = (Vector3)result["position"];
			GlobalPosition = new Vector3(GlobalPosition.X, hitPos.Y, GlobalPosition.Z);
		}
	}

	private void UpdateEmission(float dt)
	{
		_emitTimer += dt;
		float interval = 1f / EmitRate;

		while (_emitTimer >= interval)
		{
			_emitTimer -= interval;
			SpawnDroplet();
		}
	}

	private void SpawnDroplet()
	{
		var droplet = DropletScene.Instantiate<Droplet>();
		GetTree().CurrentScene.AddChild(droplet);

		droplet.GlobalPosition = GlobalPosition;
		droplet.AxisOrigin = GlobalPosition;
		droplet.SizeScale = SizeFactor;

		float coneRad = Mathf.DegToRad(ConeAngleDegrees);
		float azimuth = (float)GD.RandRange(0.0, Mathf.Tau);
		float polar = (float)GD.RandRange(0.0, coneRad);

		Vector3 dir = new Vector3(
			Mathf.Sin(polar) * Mathf.Cos(azimuth),
			Mathf.Cos(polar),
			Mathf.Sin(polar) * Mathf.Sin(azimuth)
		);

		droplet.LinearVelocity = dir * InitialSpeed;
	}

	private void UpdateAffectedBodies()
	{
		_affectedBodies.RemoveWhere(b => !GodotObject.IsInstanceValid(b));

		float sizeFactor = SizeFactor;

		foreach (var body in _affectedBodies)
		{
			Vector3 offset = body.GlobalPosition - GlobalPosition;
			float dx = offset.X;
			float dz = offset.Z;
			float h = Mathf.Max(offset.Y, 0f);
			float r = Mathf.Max(Mathf.Sqrt(dx * dx + dz * dz), 1f);

			float mass = body.Mass;

			// 1 at the center, fades to 0 at the edge of InfluenceRadius
			float edgeFalloff = Mathf.Clamp(1f - (r / InfluenceRadius), 0f, 1f);
			edgeFalloff = Mathf.Pow(edgeFalloff, FalloffPower);

			float centerFade = Mathf.Clamp(r / CenterDeadzone, 0f, 1f);

			Vector3 lift = Vector3.Up * LiftForce * mass * sizeFactor * edgeFalloff;

			Vector3 windDir = new Vector3(-dz, 0f, dx) / r;
			float windMagnitude = (WindBaseForce + WindHeightCoefficient * h) * mass * sizeFactor * edgeFalloff;
			Vector3 wind = windDir * windMagnitude;

			Vector3 inwardDir = new Vector3(-dx, 0f, -dz) / r;
			Vector3 inward = inwardDir * InwardForce * mass * sizeFactor * edgeFalloff * centerFade;

			Vector3 damping = -body.LinearVelocity * BodyDamping * mass * edgeFalloff;

			Vector3 total = lift + wind + inward + damping;

			float totalMag = total.Length();
			if (totalMag > MaxForcePerBody * mass)
				total = total.Normalized() * MaxForcePerBody * mass;

			body.ApplyCentralForce(total);
		}
	}
}
