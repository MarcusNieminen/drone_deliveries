using Godot;

public partial class DroneCamera : Camera3D
{
	[Export] public RigidBody3D Target { get; set; }

	[ExportGroup("Camera")]
	[Export] public float Distance { get; set; } = 7.0f;
	[Export] public float Height { get; set; } = 3.0f;
	[Export] public float LookHeight { get; set; } = 0.5f;
	[Export] public float FollowSpeed { get; set; } = 8.0f;

	[ExportGroup("Freelook")]
	[Export] public float MouseSensitivity { get; set; } = 0.003f;
	[Export] public float MinPitchDegrees { get; set; } = -20.0f;
	[Export] public float MaxPitchDegrees { get; set; } = 75.0f;

	private float _yaw;
	private float _pitch;
	private Vector2 _mouseMotion;

	public override void _Ready()
	{
		if (Target == null)
		{
			GD.PushError("DroneCamera: Target is missing.");
			SetProcess(false);
			return;
		}

		Current = true;

		Transform3D targetTransform = Target.GetGlobalTransformInterpolated();

		if (TryGetHeading(targetTransform.Basis, out float heading))
			_yaw = heading;

		_pitch = Mathf.Atan2(Height, Mathf.Max(Distance, 0.1f));
	}

	public override void _Input(InputEvent inputEvent)
	{
		if (GameManager.Instance?.FreeLookEnabled != true)
			return;

		if (inputEvent is InputEventMouseMotion motion)
			_mouseMotion += motion.ScreenRelative;
	}

	public override void _Process(double delta)
	{
		if (Target == null)
			return;

		Transform3D targetTransform = Target.GetGlobalTransformInterpolated();
		bool freelook = GameManager.Instance?.FreeLookEnabled == true;

		if (freelook)
		{
			_yaw -= _mouseMotion.X * MouseSensitivity;
			_pitch -= _mouseMotion.Y * MouseSensitivity;

			_pitch = Mathf.Clamp(
				_pitch,
				Mathf.DegToRad(MinPitchDegrees),
				Mathf.DegToRad(MaxPitchDegrees)
			);
		}
		else if (TryGetHeading(targetTransform.Basis, out float targetYaw))
		{
			float blend = 1.0f - Mathf.Exp(
				-Mathf.Max(FollowSpeed, 0.0f) * (float)delta
			);

			_yaw = Mathf.LerpAngle(_yaw, targetYaw, blend);

			float defaultPitch = Mathf.Atan2(
				Height,
				Mathf.Max(Distance, 0.1f)
			);

			_pitch = Mathf.Lerp(_pitch, defaultPitch, blend);
		}

		_mouseMotion = Vector2.Zero;

		float horizontalDistance = Mathf.Cos(_pitch) * Distance;
		float verticalDistance = Mathf.Sin(_pitch) * Distance;

		Vector3 focus = targetTransform.Origin +
						Vector3.Up * LookHeight;

		Vector3 offset = new(
			Mathf.Sin(_yaw) * horizontalDistance,
			verticalDistance,
			Mathf.Cos(_yaw) * horizontalDistance
		);

		GlobalPosition = focus + offset;
		LookAt(focus, Vector3.Up);
	}

	private static bool TryGetHeading(Basis basis, out float yaw)
	{
		Vector3 forward = -basis.Orthonormalized().Z;
		forward.Y = 0.0f;

		if (forward.LengthSquared() < 0.001f)
		{
			yaw = 0.0f;
			return false;
		}

		forward = forward.Normalized();
		yaw = Mathf.Atan2(-forward.X, -forward.Z);

		return true;
	}
}
