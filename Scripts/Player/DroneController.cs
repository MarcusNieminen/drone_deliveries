using Godot;

public partial class DroneController : RigidBody3D
{
	[ExportGroup("Lift and Motors")]
	[Export] public float Gravity { get; set; } = 9.8f;
	[Export] public float HoverThrottle { get; set; } = 1.0f;
	[Export] public float MaxThrottle { get; set; } = 1.6f;
	[Export] public float ThrottleControlRange { get; set; } = 0.45f;
	[Export] public float MotorSpoolUpRate { get; set; } = 1.5f;
	[Export] public float MotorSpoolDownRate { get; set; } = 0.8f;
	[Export] public float VerticalVelocityDamping { get; set; } = 0.25f;

	[ExportGroup("Manual Flight")]
	[Export] public float PitchTorque { get; set; } = 0.30f;
	[Export] public float RollTorque { get; set; } = 0.30f;
	[Export] public float YawTorque { get; set; } = 0.22f;
	[Export] public float AngularDamping { get; set; } = 0.35f;

	[ExportGroup("Mouse")]
	[Export] public float MouseSensitivity { get; set; } = 0.0015f;

	[ExportGroup("Auto Vectoring")]
	[Export] public float AutoVectoringMaxSpeed { get; set; } = 10.0f;
	[Export] public float MaxAssistTiltDegrees { get; set; } = 30.0f;
	[Export] public float PositionGain { get; set; } = 0.30f;
	[Export] public float VelocityGain { get; set; } = 1.2f;
	[Export] public float AutoAccelerationSmoothing { get; set; } = 12.0f;
	[Export] public float AutoAttitudeStrength { get; set; } = 3.0f;
	[Export] public float AutoAttitudeDamping { get; set; } = 2.2f;
	[Export] public float AutoYawDamping { get; set; } = 0.9f;

	[ExportGroup("Braking Assist")]
	[Export] public float MaxBrakingLiftBoost { get; set; } = 0.18f;
	[Export] public float BrakingBoostStartSpeed { get; set; } = 1.5f;
	[Export] public float BrakingBoostFullSpeed { get; set; } = 8.0f;
	[Export] public float BrakingBoostRiseRate { get; set; } = 2.0f;
	[Export] public float BrakingBoostFallRate { get; set; } = 1.3f;

	[ExportGroup("Air Resistance")]
	[Export] public float HorizontalAirResistance { get; set; } = 0.08f;

	private float _motorSpeed;
	private float _brakingAssist;

	private Vector2 _mouseMotion;
	private Vector3 _holdPosition;
	private Vector3 _smoothedAcceleration;

	private bool _autoVectoringEnabled;
	private bool _wasTranslationInput;

	public override void _Ready()
	{
		CanSleep = false;

		_motorSpeed = Mathf.Sqrt(Mathf.Max(HoverThrottle, 0.0f));
		_holdPosition = GlobalPosition;
	}

	public override void _Input(InputEvent inputEvent)
	{
		GameManager manager = GameManager.Instance;

		if (manager?.PlayerInMenu == true || manager?.FreeLookEnabled == true)
		{
			_mouseMotion = Vector2.Zero;
			return;
		}

		if (inputEvent is InputEventMouseMotion motion)
			_mouseMotion += motion.ScreenRelative;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (delta <= 0.0 || GameManager.Instance?.PlayerInMenu == true)
			return;

		float dt = (float)delta;

		if (Input.IsActionJustPressed("drone_auto_level"))
			ToggleAutoVectoring();

		Vector2 mouseMotion = _mouseMotion;
		_mouseMotion = Vector2.Zero;

		float pitch = Input.GetAxis("drone_backward", "drone_forward");
		float roll = Input.GetAxis("drone_left", "drone_right");
		float yaw = Input.GetAxis("drone_yaw_left", "drone_yaw_right");
		float throttle = Input.GetAxis("drone_down", "drone_up");

		if (GameManager.Instance?.FreeLookEnabled != true)
		{
			pitch -= mouseMotion.Y / dt * MouseSensitivity;
			roll += mouseMotion.X / dt * MouseSensitivity;
		}

		pitch = Mathf.Clamp(pitch, -1.0f, 1.0f);
		roll = Mathf.Clamp(roll, -1.0f, 1.0f);

		Basis basis = GlobalBasis.Orthonormalized();

		if (_autoVectoringEnabled)
			ApplyAutoVectoring(basis, pitch, roll, yaw, dt);
		else
			ApplyManualFlight(basis, pitch, roll, yaw, dt);

		ApplyMotorThrust(throttle, basis, dt);
		ApplyAirResistance();
	}

	// Flight mode

	private void ToggleAutoVectoring()
	{
		_autoVectoringEnabled = !_autoVectoringEnabled;

		_holdPosition = GlobalPosition;
		_smoothedAcceleration = Vector3.Zero;
		_brakingAssist = 0.0f;
		_wasTranslationInput = false;

		GD.Print("Auto Vectoring: ", _autoVectoringEnabled);
	}

	private void ApplyManualFlight(Basis basis, float pitch, float roll, float yaw, float dt)
	{
		_wasTranslationInput = false;
		_smoothedAcceleration = Vector3.Zero;

		_brakingAssist = Mathf.MoveToward(
			_brakingAssist,
			0.0f,
			BrakingBoostFallRate * dt
		);

		Vector3 localAngularVelocity = basis.Inverse() * AngularVelocity;

		Vector3 torque = new(
			-pitch * PitchTorque,
			-yaw * YawTorque,
			-roll * RollTorque
		);

		torque -= localAngularVelocity * AngularDamping;

		ApplyTorque(basis * torque);
	}

	private void ApplyAutoVectoring(
		Basis basis,
		float pitch,
		float roll,
		float yaw,
		float dt)
	{
		Vector3 forward = GetHorizontalForward(basis);
		Vector3 right = forward.Cross(Vector3.Up).Normalized();

		Vector3 velocity = LinearVelocity;
		velocity.Y = 0.0f;

		bool hasInput = Mathf.Abs(pitch) > 0.02f || Mathf.Abs(roll) > 0.02f;

		Vector3 desiredAcceleration;

		if (hasInput)
		{
			Vector3 direction = forward * pitch + right * roll;
			direction = ClampLength(direction, 1.0f);

			Vector3 targetVelocity = direction * Mathf.Max(AutoVectoringMaxSpeed, 0.0f);

			desiredAcceleration = (targetVelocity - velocity) * VelocityGain;
		}
		else
		{
			if (_wasTranslationInput)
				_holdPosition = GlobalPosition;

			Vector3 positionError = _holdPosition - GlobalPosition;
			positionError.Y = 0.0f;

			desiredAcceleration = positionError * PositionGain - velocity * VelocityGain;
		}

		_wasTranslationInput = hasInput;

		float maxTilt = Mathf.Clamp(MaxAssistTiltDegrees, 0.0f, 80.0f);
		float maxAcceleration = Gravity * Mathf.Tan(Mathf.DegToRad(maxTilt));

		desiredAcceleration = ClampLength(desiredAcceleration, maxAcceleration);

		float smoothing = 1.0f - Mathf.Exp(
			-Mathf.Max(AutoAccelerationSmoothing, 0.0f) * dt
		);

		_smoothedAcceleration = _smoothedAcceleration.Lerp(
			desiredAcceleration,
			smoothing
		);

		UpdateBrakingAssist(velocity, maxAcceleration, dt);
		ApplyAttitudeControl(basis, forward, yaw);
	}

	// Attitude and braking

	private void ApplyAttitudeControl(Basis basis, Vector3 forward, float yaw)
	{
		Vector3 desiredUp = new Vector3(
			_smoothedAcceleration.X,
			Gravity,
			_smoothedAcceleration.Z
		).Normalized();

		Vector3 desiredRight = forward.Cross(desiredUp).Normalized();
		Vector3 desiredBack = desiredRight.Cross(desiredUp).Normalized();

		Basis targetBasis = new Basis(
			desiredRight,
			desiredUp,
			desiredBack
		).Orthonormalized();

		Vector3 rotationError = (
			basis.X.Cross(targetBasis.X) +
			basis.Y.Cross(targetBasis.Y) +
			basis.Z.Cross(targetBasis.Z)
		) * 0.5f;

		Basis inverse = basis.Inverse();

		Vector3 localError = inverse * rotationError;
		Vector3 localAngularVelocity = inverse * AngularVelocity;

		Vector3 torque = new(
			localError.X * AutoAttitudeStrength -
				localAngularVelocity.X * AutoAttitudeDamping,

			-yaw * YawTorque -
				localAngularVelocity.Y * AutoYawDamping,

			localError.Z * AutoAttitudeStrength -
				localAngularVelocity.Z * AutoAttitudeDamping
		);

		ApplyTorque(basis * torque);
	}

	private void UpdateBrakingAssist(Vector3 velocity, float maxAcceleration, float dt)
	{
		float speed = velocity.Length();
		float brakingDemand = 0.0f;

		if (speed > 0.05f)
		{
			Vector3 direction = velocity / speed;

			float opposingAcceleration = Mathf.Max(
				0.0f,
				-_smoothedAcceleration.Dot(direction)
			);

			brakingDemand = Mathf.Clamp(
				opposingAcceleration / Mathf.Max(maxAcceleration, 0.01f),
				0.0f,
				1.0f
			);
		}

		float speedFactor = Mathf.Clamp(
			(speed - BrakingBoostStartSpeed) /
			Mathf.Max(BrakingBoostFullSpeed - BrakingBoostStartSpeed, 0.01f),
			0.0f,
			1.0f
		);

		float targetAssist = brakingDemand * speedFactor;

		float responseRate = targetAssist > _brakingAssist
			? BrakingBoostRiseRate
			: BrakingBoostFallRate;

		_brakingAssist = Mathf.MoveToward(
			_brakingAssist,
			targetAssist,
			responseRate * dt
		);
	}

	// Motors and air resistance

	private void ApplyMotorThrust(float throttleInput, Basis basis, float dt)
	{
		float throttle = Mathf.Clamp(
			HoverThrottle + throttleInput * ThrottleControlRange,
			0.0f,
			MaxThrottle
		);

		float brakingBoost = _autoVectoringEnabled
			? _brakingAssist * MaxBrakingLiftBoost
			: 0.0f;

		float targetMotorSpeed = Mathf.Sqrt(
			Mathf.Max(throttle + brakingBoost, 0.0f)
		);

		float spoolRate = targetMotorSpeed > _motorSpeed
			? MotorSpoolUpRate
			: MotorSpoolDownRate;

		_motorSpeed = Mathf.MoveToward(
			_motorSpeed,
			targetMotorSpeed,
			spoolRate * dt
		);

		float thrust = _motorSpeed * _motorSpeed;
		float tiltCompensation = 1.0f;

		if (_autoVectoringEnabled)
		{
			float verticalAlignment = basis.Y.Dot(Vector3.Up);

			if (verticalAlignment > 0.5f)
				tiltCompensation = 1.0f / verticalAlignment;
		}

		ApplyCentralForce(
			basis.Y * Mass * Gravity * thrust * tiltCompensation
		);
	}

	private void ApplyAirResistance()
	{
		Vector3 horizontalVelocity = LinearVelocity;
		horizontalVelocity.Y = 0.0f;

		Vector3 drag = -horizontalVelocity * Mass * HorizontalAirResistance;
		drag.Y -= LinearVelocity.Y * Mass * VerticalVelocityDamping;

		ApplyCentralForce(drag);
	}

	// Utilities

	private static Vector3 GetHorizontalForward(Basis basis)
	{
		Vector3 forward = -basis.Z;
		forward.Y = 0.0f;

		return forward.LengthSquared() < 0.001f
			? Vector3.Forward
			: forward.Normalized();
	}

	private static Vector3 ClampLength(Vector3 value, float maxLength)
	{
		if (maxLength <= 0.0f)
			return Vector3.Zero;

		float lengthSquared = value.LengthSquared();

		if (lengthSquared > maxLength * maxLength)
			return value * (maxLength / Mathf.Sqrt(lengthSquared));

		return value;
	}
}
