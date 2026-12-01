using Godot;

[Tool]
[GlobalClass]
public partial class WaterQualityPreset : Resource
{
	[ExportGroup("Geometry")]
	[Export] public float VertexSpacing { get; set; } = 2.666667f;

	[ExportGroup("Level of Detail")]
	[Export] public float Lod1Distance { get; set; } = 150.0f;
	[Export] public float Lod2Distance { get; set; } = 350.0f;
	[Export] public float Lod3Distance { get; set; } = 700.0f;

	[Export] public float LodHysteresis { get; set; } = 15.0f;
	[Export] public float LodCheckInterval { get; set; } = 0.25f;
}
