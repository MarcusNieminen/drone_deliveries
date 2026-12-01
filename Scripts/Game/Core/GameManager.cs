using Godot;

public partial class GameManager : Node
{
	public static GameManager Instance { get; private set; }

	private bool _playerInMenu;

	public bool PlayerInMenu
	{
		get => _playerInMenu;
		set
		{
			if (_playerInMenu == value)
				return;

			_playerInMenu = value;
			ApplyMenuState();
		}
	}

	public bool FreeLookEnabled =>
		!_playerInMenu && Input.IsActionPressed("drone_toggle_mouse");

	public override void _EnterTree()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Ready()
	{
		ApplyMenuState();
	}

	public override void _ExitTree()
	{
		if (Instance == this)
			Instance = null;

		Input.MouseMode = Input.MouseModeEnum.Visible;
	}

	public override void _UnhandledInput(InputEvent inputEvent)
	{
		if (!inputEvent.IsActionPressed("ui_cancel"))
			return;

		PlayerInMenu = !PlayerInMenu;
		GetViewport().SetInputAsHandled();
	}

	private void ApplyMenuState()
	{
		if (!IsInsideTree())
			return;

		GetTree().Paused = _playerInMenu;

		Input.MouseMode = _playerInMenu
			? Input.MouseModeEnum.Visible
			: Input.MouseModeEnum.Captured;
	}
}
