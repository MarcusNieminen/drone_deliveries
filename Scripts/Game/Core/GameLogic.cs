using Godot;

public partial class GameLogic : Node
{
	[Export] public NodePath RopeSystemPath;
	[Export] public NodePath TargetAreaPath;
	[Export] public NodePath MissionCompletePanelPath;
	[Export] public NodePath GameOverPanelPath;
	[Export] public NodePath MissionTimeLabelPath;
	[Export] public NodePath RestartButtonPath;

	private float _missionTime = 0f;
	private bool _missionEnded = false;

	private Control _missionCompletePanel;
	private Control _gameOverPanel;
	private Label _missionTimeLabel;

	public override void _Ready()
	{
		var rope = GetNode<RopeSystem>(RopeSystemPath);
		var targetArea = GetNode<TargetArea>(TargetAreaPath);

		_missionCompletePanel = GetNode<Control>(MissionCompletePanelPath);
		_gameOverPanel = GetNode<Control>(GameOverPanelPath);
		_missionTimeLabel = GetNode<Label>(MissionTimeLabelPath);

		_missionCompletePanel.Visible = false;
		_gameOverPanel.Visible = false;

		rope.RopeBroken += OnRopeBroken;
		targetArea.AllCratesDelivered += OnAllCratesDelivered;

		var restartButton = GetNode<Button>(RestartButtonPath);
		restartButton.Pressed += OnRestartButtonPressed;
	}

	public override void _Process(double delta)
	{
		if (_missionEnded) return;
		_missionTime += (float)delta;
	}

	private void OnAllCratesDelivered()
	{
		if (_missionEnded) return;
		_missionEnded = true;

		_missionTimeLabel.Text = $"Mission Complete!\nTime: {_missionTime:F1}s";
		_missionCompletePanel.Visible = true;
		GetTree().Paused = true;
	}

	private async void OnRopeBroken()
	{
		if (_missionEnded) return;
		_missionEnded = true;

		await ToSignal(GetTree().CreateTimer(1.5f), SceneTreeTimer.SignalName.Timeout);

		GD.Print("ROPE BROKEN HANDLER REACHED - PAUSING NOW");
		_gameOverPanel.Visible = true;
		GetTree().Paused = true;
	}

	public void Restart()
	{
		GetTree().Paused = false;
		GetTree().ReloadCurrentScene();
	}

	private void OnRestartButtonPressed()
	{
		Restart();
	}
}
