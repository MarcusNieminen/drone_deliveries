using Godot;
using System.Collections.Generic;

public partial class Magnet : Area3D
{
	[Export] public bool Active = true;
	[Export] public float JointBias = 0.3f;

	private RigidBody3D _anchorBody;
	private List<Crate> _attachedCrates = new();
	private List<Joint3D> _joints = new();

	public override void _Ready()
	{
		_anchorBody = GetParent<RigidBody3D>();
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node3D body)
	{
		if (!Active) return;
		if (body is not Crate crate) return;
		if (crate.IsAttached) return;

		AttachCrate(crate);
	}

	private void AttachCrate(Crate crate)
	{
		var joint = new PinJoint3D();
		joint.SetParam(PinJoint3D.Param.Bias, JointBias);
		GetTree().CurrentScene.AddChild(joint);

		joint.GlobalPosition = crate.GlobalPosition;
		joint.NodeA = _anchorBody.GetPath();
		joint.NodeB = crate.GetPath();

		crate.IsAttached = true;

		_attachedCrates.Add(crate);
		_joints.Add(joint);

		_anchorBody = crate; // next crate sticks to this one, forming a chain
	}

	public void ReleaseAll()
	{
		foreach (var joint in _joints)
			joint.QueueFree();
		_joints.Clear();

		foreach (var crate in _attachedCrates)
			crate.IsAttached = false;
		_attachedCrates.Clear();

		_anchorBody = GetParent<RigidBody3D>();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey keyEvent && keyEvent.Pressed && keyEvent.Keycode == Key.Space)
		{
			Active = !Active;
			if (!Active)
				ReleaseAll();
		}
	}
}
