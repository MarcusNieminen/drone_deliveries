using Godot;

public partial class RopeAttacher : Node
{
	[Export] public NodePath RopeSystemPath;
	[Export] public NodePath DroneUndersidePath;

	public override void _Ready()
	{
		CallDeferred(nameof(AttachRope));
	}

	private void AttachRope()
	{
		var rope = GetNode<RopeSystem>(RopeSystemPath);
		var underside = GetNode<Node3D>(DroneUndersidePath);
		rope.AttachToDrone(underside);
	}
}
