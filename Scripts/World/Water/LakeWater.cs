using System;
using Godot;

[Tool]
public partial class LakeWater : MeshInstance3D
{
	private const float DefaultSpacing = 2.666667f;
	private const int MaxDivisions = 256;

	private static readonly string[] Groups =
	{
		"Appearance", "Shore Foam", "Main Wave",
		"Secondary Wave", "Small Wave"
	};

	private static readonly (string Name, Variant.Type Type, string Hint)[] Fields =
	{
		("WaterColor", Variant.Type.Color, ""),
		("WaterAlpha", Variant.Type.Float, "0,1,0.01"),
		("CrestColor", Variant.Type.Color, ""),
		("CrestStrength", Variant.Type.Float, "0,1,0.01"),

		("FoamColor", Variant.Type.Color, ""),
		("FoamStrength", Variant.Type.Float, "0,2,0.01"),
		("FoamDepth", Variant.Type.Float, "0,20,0.1"),
		("ShoreWaveDamping", Variant.Type.Float, "0,1,0.01"),

		("MainAmplitude", Variant.Type.Float, "0,2,0.01"),
		("MainFrequency", Variant.Type.Float, "0,5,0.01"),
		("MainWavelength", Variant.Type.Float, "0.1,100,0.1"),
		("MainDirection", Variant.Type.Vector2, ""),

		("SecondaryAmplitude", Variant.Type.Float, "0,2,0.01"),
		("SecondaryFrequency", Variant.Type.Float, "0,5,0.01"),
		("SecondaryWavelength", Variant.Type.Float, "0.1,100,0.1"),
		("SecondaryDirection", Variant.Type.Vector2, ""),

		("SmallAmplitude", Variant.Type.Float, "0,1,0.005"),
		("SmallFrequency", Variant.Type.Float, "0,5,0.01"),
		("SmallWavelength", Variant.Type.Float, "0.1,100,0.1"),
		("SmallDirection", Variant.Type.Vector2, "")
	};

	private Vector2 _sizeMeters = new(128, 128);
	private WaterProfile _fallbackProfile;
	private ShaderMaterial _waterMaterial;

	private bool _ready;
	private bool _materialErrorReported;

	private int _lod;
	private int _geometryHash;
	private int _materialHash;

	private double _updateTimer;

	[ExportGroup("Lake")]
	[Export]
	public Vector2 SizeMeters
	{
		get => _sizeMeters;
		set
		{
			value = new(
				Mathf.Max(0.1f, value.X),
				Mathf.Max(0.1f, value.Y)
			);

			if (_sizeMeters == value)
				return;

			_sizeMeters = value;

			if (_ready)
				RebuildMesh();
		}
	}

	[ExportGroup("Shared Settings")]
	[Export] public WaterQualityPreset QualityPreset { get; set; }
	[Export] public WaterProfile Profile { get; set; }

	// Stores per-lake overrides without exposing the dictionary in the Inspector.
	[Export] public Godot.Collections.Dictionary LocalOverrides { get; set; } = new();

	private WaterProfile Defaults =>
		Profile ?? (_fallbackProfile ??= new WaterProfile());

	private float VertexSpacing =>
		Mathf.Max(0.25f, QualityPreset?.VertexSpacing ?? DefaultSpacing);

	public override void _Ready()
	{
		_ready = true;
		SetProcess(true);

		RebuildMesh();
		ApplyMaterial();
	}

	public override void _ExitTree()
	{
		_ready = false;
	}

	public override void _Process(double delta)
	{
		_updateTimer += delta;

		if (_updateTimer < 0.25)
			return;

		_updateTimer = 0;

		if (GetGeometryHash() != _geometryHash)
			RebuildMesh();

		if (GetMaterialHash() != _materialHash)
			ApplyMaterial();

		if (!Engine.IsEditorHint())
			UpdateLod();
	}

	// ------------------------------------------------------------
	// Mesh
	// ------------------------------------------------------------

	private void RebuildMesh()
	{
		float spacing = VertexSpacing * (1 << _lod);

		int xDivisions = Mathf.Clamp(
			Mathf.CeilToInt(SizeMeters.X / spacing), 1, MaxDivisions
		);

		int zDivisions = Mathf.Clamp(
			Mathf.CeilToInt(SizeMeters.Y / spacing), 1, MaxDivisions
		);

		int columns = xDivisions + 1;
		int rows = zDivisions + 1;

		Vector3[] vertices = new Vector3[columns * rows];
		Vector3[] normals = new Vector3[vertices.Length];
		Vector2[] uvs = new Vector2[vertices.Length];
		int[] indices = new int[xDivisions * zDivisions * 6];

		for (int z = 0; z < rows; z++)
		{
			for (int x = 0; x < columns; x++)
			{
				int i = z * columns + x;

				float u = (float)x / xDivisions;
				float v = (float)z / zDivisions;

				vertices[i] = new Vector3(
					Mathf.Lerp(-SizeMeters.X * 0.5f, SizeMeters.X * 0.5f, u),
					0,
					Mathf.Lerp(-SizeMeters.Y * 0.5f, SizeMeters.Y * 0.5f, v)
				);

				normals[i] = Vector3.Up;
				uvs[i] = new Vector2(u, v);
			}
		}

		int index = 0;

		for (int z = 0; z < zDivisions; z++)
		{
			for (int x = 0; x < xDivisions; x++)
			{
				int a = z * columns + x;
				int b = a + columns;
				int c = a + 1;
				int d = b + 1;

				indices[index++] = a;
				indices[index++] = c;
				indices[index++] = b;

				indices[index++] = c;
				indices[index++] = d;
				indices[index++] = b;
			}
		}

		Godot.Collections.Array arrays = new();
		arrays.Resize((int)Mesh.ArrayType.Max);

		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Index] = indices;

		ArrayMesh mesh = new();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

		Mesh = mesh;

		CustomAabb = new Aabb(
			new Vector3(-SizeMeters.X * 0.5f, -2, -SizeMeters.Y * 0.5f),
			new Vector3(SizeMeters.X, 4, SizeMeters.Y)
		);

		_geometryHash = GetGeometryHash();
	}

	// ------------------------------------------------------------
	// Material
	// ------------------------------------------------------------

	private bool EnsureMaterial()
	{
		if (_waterMaterial != null && MaterialOverride == _waterMaterial)
			return true;

		if (MaterialOverride is not ShaderMaterial source)
		{
			if (!_materialErrorReported)
			{
				GD.PushError($"{Name}: Assign a Water ShaderMaterial to Material Override.");
				_materialErrorReported = true;
			}

			return false;
		}

		_materialErrorReported = false;
		_waterMaterial = (ShaderMaterial)source.Duplicate();
		MaterialOverride = _waterMaterial;

		return true;
	}

	private void ApplyMaterial()
	{
		if (!EnsureMaterial())
			return;

		float wavelengthScale = 1.0f + _lod * 0.35f;
		float secondaryScale = Mathf.Max(0, 1.0f - _lod * 0.25f);
		float smallScale = _lod == 0 ? 1.0f : _lod == 1 ? 0.35f : 0.0f;

		foreach (var field in Fields)
		{
			Variant value = GetValue(field.Name);

			switch (field.Name)
			{
				case "MainWavelength":
				case "SecondaryWavelength":
				case "SmallWavelength":
					value = value.AsSingle() * wavelengthScale;
					break;

				case "SecondaryAmplitude":
					value = value.AsSingle() * secondaryScale;
					break;

				case "SmallAmplitude":
					value = value.AsSingle() * smallScale;
					break;
			}

			_waterMaterial.SetShaderParameter(
				ToSnakeCase(field.Name), value
			);
		}

		_materialHash = GetMaterialHash();
	}

	private static string ToSnakeCase(string value)
	{
		string result = "";

		foreach (char c in value)
		{
			if (char.IsUpper(c))
				result += "_" + char.ToLowerInvariant(c);
			else
				result += c;
		}

		return result;
	}

	// ------------------------------------------------------------
	// LOD
	// ------------------------------------------------------------

	private void UpdateLod()
	{
		Camera3D camera = GetViewport()?.GetCamera3D();

		if (camera == null)
			return;

		Vector3 local = ToLocal(camera.GlobalPosition);

		Vector3 closest = new(
			Mathf.Clamp(local.X, -SizeMeters.X * 0.5f, SizeMeters.X * 0.5f),
			0,
			Mathf.Clamp(local.Z, -SizeMeters.Y * 0.5f, SizeMeters.Y * 0.5f)
		);

		float distance = camera.GlobalPosition.DistanceTo(ToGlobal(closest));

		float d1 = QualityPreset?.Lod1Distance ?? 150;
		float d2 = Mathf.Max(d1, QualityPreset?.Lod2Distance ?? 350);
		float d3 = Mathf.Max(d2, QualityPreset?.Lod3Distance ?? 700);
		float hysteresis = QualityPreset?.LodHysteresis ?? 15;

		float boundary = _lod switch
		{
			0 => d1,
			1 => d2,
			2 => d3,
			_ => float.MaxValue
		};

		int nextLod = _lod;

		if (_lod < 3 && distance > boundary + hysteresis)
			nextLod++;
		else if (_lod > 0)
		{
			boundary = _lod switch
			{
				1 => d1,
				2 => d2,
				_ => d3
			};

			if (distance < boundary - hysteresis)
				nextLod--;
		}

		if (nextLod == _lod)
			return;

		_lod = nextLod;
		RebuildMesh();
		ApplyMaterial();
	}

	// ------------------------------------------------------------
	// Profiles and overrides
	// ------------------------------------------------------------

	private Variant GetDefaultValue(string property) =>
		Defaults.Get(property);

	private Variant GetValue(string property)
	{
		if (LocalOverrides != null && LocalOverrides.ContainsKey(property))
			return LocalOverrides[property];

		return GetDefaultValue(property);
	}

	private static bool IsWaterField(string property)
	{
		foreach (var field in Fields)
		{
			if (field.Name == property)
				return true;
		}

		return false;
	}

	public override Godot.Collections.Array<Godot.Collections.Dictionary> _GetPropertyList()
	{
		Godot.Collections.Array<Godot.Collections.Dictionary> list = new();

		for (int i = 0; i < Fields.Length; i++)
		{
			if (i % 4 == 0)
			{
				list.Add(new Godot.Collections.Dictionary
				{
					{ "name", Groups[i / 4] },
					{ "type", (int)Variant.Type.Nil },
					{ "usage", (int)PropertyUsageFlags.Category }
				});
			}

			var field = Fields[i];

			list.Add(new Godot.Collections.Dictionary
			{
				{ "name", field.Name },
				{ "type", (int)field.Type },
				{ "hint", (int)(field.Hint == "" ? PropertyHint.None : PropertyHint.Range) },
				{ "hint_string", field.Hint },
				{ "usage", (int)PropertyUsageFlags.Editor }
			});
		}

		return list;
	}

	public override Variant _Get(StringName property)
	{
		string name = property.ToString();

		return IsWaterField(name) ? GetValue(name) : default;
	}

	public override bool _Set(StringName property, Variant value)
	{
		string name = property.ToString();

		if (!IsWaterField(name))
			return false;

		LocalOverrides ??= new Godot.Collections.Dictionary();

		if (value.Equals(GetDefaultValue(name)))
			LocalOverrides.Remove(name);
		else
			LocalOverrides[name] = value;

		ApplyMaterial();
		return true;
	}

	public override bool _PropertyCanRevert(StringName property) =>
		IsWaterField(property.ToString());

	public override Variant _PropertyGetRevert(StringName property) =>
		GetDefaultValue(property.ToString());

	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		if (property["name"].AsString() == nameof(LocalOverrides))
			property["usage"] = (int)PropertyUsageFlags.Storage;
	}

	// ------------------------------------------------------------
	// Change detection
	// ------------------------------------------------------------

	private int GetGeometryHash() =>
		HashCode.Combine(SizeMeters, VertexSpacing, _lod);

	private int GetMaterialHash()
	{
		HashCode hash = new();

		foreach (var field in Fields)
			hash.Add(GetValue(field.Name));

		hash.Add(_lod);

		return hash.ToHashCode();
	}
}
