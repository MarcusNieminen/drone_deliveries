using Godot;

[Tool]
[GlobalClass]
public partial class WaterProfile : Resource
{
	[ExportGroup("Appearance")]

	[Export] public Color WaterColor { get; set; } =
		new(0.025f, 0.22f, 0.30f, 1);

	[Export] public float WaterAlpha { get; set; } = 0.82f;

	[Export] public Color CrestColor { get; set; } =
		new(0.12f, 0.42f, 0.48f, 1);

	[Export] public float CrestStrength { get; set; } = 0.18f;


	[ExportGroup("Shore Foam")]

	[Export] public Color FoamColor { get; set; } =
		new(0.85f, 0.94f, 0.93f, 1);

	[Export] public float FoamStrength { get; set; } = 0.9f;
	[Export] public float FoamDepth { get; set; } = 2.5f;
	[Export] public float ShoreWaveDamping { get; set; } = 0.5f;


	[ExportGroup("Main Wave")]

	[Export] public float MainAmplitude { get; set; } = 0.12f;
	[Export] public float MainFrequency { get; set; } = 0.08f;
	[Export] public float MainWavelength { get; set; } = 16.0f;
	[Export] public Vector2 MainDirection { get; set; } = new(1, 0);


	[ExportGroup("Secondary Wave")]

	[Export] public float SecondaryAmplitude { get; set; } = 0.06f;
	[Export] public float SecondaryFrequency { get; set; } = 0.14f;
	[Export] public float SecondaryWavelength { get; set; } = 10.0f;
	[Export] public Vector2 SecondaryDirection { get; set; } = new(0.4f, 1);


	[ExportGroup("Small Wave")]

	[Export] public float SmallAmplitude { get; set; } = 0.025f;
	[Export] public float SmallFrequency { get; set; } = 0.22f;
	[Export] public float SmallWavelength { get; set; } = 6.0f;
	[Export] public Vector2 SmallDirection { get; set; } = new(-1, 0.6f);
}
