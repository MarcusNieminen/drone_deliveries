using Godot;
using System.Collections.Generic;

public partial class Magnet : Area3D
{
	[Export] public bool Active = true;
	[Export] public bool DebugAttach = true;
	[Export] public bool RigidGrip = true;
	[Export] public float MagnetStiffness = 0.9f;
	[Export] public float MagnetDamping = 1.0f;
	[Export] public float AnchorMassKg = 60f;

	private RigidBody3D _ropeTip;
	private RigidBody3D _anchorBody;
	private List<Crate> _attachedCrates = new();
	private List<Joint3D> _joints = new();

	public override void _Ready()
	{
		_ropeTip = GetParent<RigidBody3D>();
		_anchorBody = _ropeTip;
		BodyEntered += OnBodyEntered;

		CallDeferred(nameof(ApplyAnchorMass));

		if (DebugAttach)
			GD.Print($"[Magnet] ready. grip={(RigidGrip ? "welded" : "pin")} monitoring={Monitoring} mask={CollisionMask} anchor={_ropeTip?.Name}");

		CallDeferred(nameof(TryAttachOverlapping));
	}

	private void OnBodyEntered(Node3D body)
	{
		if (DebugAttach)
			GD.Print($"[Magnet] body entered: {body.Name} ({body.GetType().Name})");

		if (!Active)
		{
			if (DebugAttach) GD.Print("[Magnet]   rejected: magnet inactive");
			return;
		}
		if (body is not Crate crate)
		{
			if (DebugAttach) GD.Print("[Magnet]   rejected: not a Crate");
			return;
		}
		if (crate.IsAttached)
		{
			if (DebugAttach) GD.Print("[Magnet]   rejected: already attached");
			return;
		}

		AttachCrate(crate);
	}

	public void ApplyAnchorMass()
	{
		if (AnchorMassKg <= 0f || _ropeTip == null) return;
		if (Mathf.IsEqualApprox(_ropeTip.Mass, AnchorMassKg)) return;

		_ropeTip.Mass = AnchorMassKg;
		if (DebugAttach)
			GD.Print($"[Magnet] anchor {_ropeTip.Name} mass -> {AnchorMassKg:F0} kg");
	}

	public void TryAttachOverlapping()
	{
		if (!Active) return;

		foreach (Node3D body in GetOverlappingBodies())
			OnBodyEntered(body);
	}

	private void AttachCrate(Crate crate)
	{
		ApplyAnchorMass();

		Joint3D joint = RigidGrip ? BuildWeldJoint() : BuildPinJoint();

		GetTree().CurrentScene.AddChild(joint);
		joint.GlobalPosition = crate.GlobalPosition;
		joint.NodeA = _anchorBody.GetPath();
		joint.NodeB = crate.GetPath();

		crate.IsAttached = true;

		_attachedCrates.Add(crate);
		_joints.Add(joint);

		if (DebugAttach)
			GD.Print($"[Magnet]   ATTACHED {crate.Name} ({crate.Mass:F0} kg) to {_anchorBody.Name} ({_anchorBody.Mass:F1} kg)");

		_anchorBody = crate;
	}

	private Generic6DofJoint3D BuildWeldJoint()
	{
		var j = new Generic6DofJoint3D();

		j.SetFlagX(Generic6DofJoint3D.Flag.EnableLinearLimit, true);
		j.SetFlagY(Generic6DofJoint3D.Flag.EnableLinearLimit, true);
		j.SetFlagZ(Generic6DofJoint3D.Flag.EnableLinearLimit, true);

		j.SetFlagX(Generic6DofJoint3D.Flag.EnableAngularLimit, true);
		j.SetFlagY(Generic6DofJoint3D.Flag.EnableAngularLimit, true);
		j.SetFlagZ(Generic6DofJoint3D.Flag.EnableAngularLimit, true);

		foreach (var p in new[] {
			Generic6DofJoint3D.Param.LinearLowerLimit,
			Generic6DofJoint3D.Param.LinearUpperLimit,
			Generic6DofJoint3D.Param.AngularLowerLimit,
			Generic6DofJoint3D.Param.AngularUpperLimit })
		{
			j.SetParamX(p, 0f);
			j.SetParamY(p, 0f);
			j.SetParamZ(p, 0f);
		}

		return j;
	}

	private PinJoint3D BuildPinJoint()
	{
		var j = new PinJoint3D();
		j.SetParam(PinJoint3D.Param.Bias, MagnetStiffness);
		j.SetParam(PinJoint3D.Param.Damping, MagnetDamping);
		j.SetParam(PinJoint3D.Param.ImpulseClamp, 0f);
		return j;
	}

	public void ReleaseAll()
	{
		foreach (var joint in _joints)
			joint.QueueFree();
		_joints.Clear();

		foreach (var crate in _attachedCrates)
			crate.IsAttached = false;
		_attachedCrates.Clear();

		_anchorBody = _ropeTip;

		if (DebugAttach) GD.Print("[Magnet] released all");
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey keyEvent && keyEvent.Pressed && keyEvent.Keycode == Key.Space)
		{
			Active = !Active;

			if (!Active)
				ReleaseAll();
			else
				TryAttachOverlapping();
		}
	}
}
