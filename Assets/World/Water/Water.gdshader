
shader_type spatial;
render_mode blend_mix, cull_back;

// WATER
uniform vec4 water_color : source_color =
    vec4(0.025, 0.22, 0.30, 1.0);

uniform float water_alpha = 0.82;

uniform vec4 crest_color : source_color =
    vec4(0.12, 0.42, 0.48, 1.0);

uniform float crest_strength = 0.18;


// SHORE FOAM
uniform sampler2D depth_texture :
    hint_depth_texture, repeat_disable, filter_nearest;

uniform vec4 foam_color : source_color =
    vec4(0.85, 0.94, 0.93, 1.0);

uniform float foam_strength = 0.9;
uniform float foam_depth = 2.5;
uniform float shore_wave_damping = 0.5;


// WAVES
uniform float main_amplitude = 0.12;
uniform float main_frequency = 0.08;
uniform float main_wavelength = 16.0;
uniform vec2 main_direction = vec2(1.0, 0.0);

uniform float secondary_amplitude = 0.06;
uniform float secondary_frequency = 0.14;
uniform float secondary_wavelength = 10.0;
uniform vec2 secondary_direction = vec2(0.4, 1.0);

uniform float small_amplitude = 0.025;
uniform float small_frequency = 0.22;
uniform float small_wavelength = 6.0;
uniform vec2 small_direction = vec2(-1.0, 0.6);

varying vec2 world_position_xz;
varying float total_wave_height;


// WAVE CALCULATION
// x = height
// y = slope along X
// z = slope along Z

vec3 calculate_wave(
    vec2 position,
    vec2 direction,
    float amplitude,
    float wavelength,
    float frequency
) {
    vec2 dir = direction / max(length(direction), 0.0001);

    float k = TAU / max(wavelength, 0.001);
    float omega = TAU * frequency;

    float phase =
        k * dot(dir, position) - omega * TIME;

    float s = sin(phase);
    float c = cos(phase);

    return vec3(
        amplitude * s,
        amplitude * k * c * dir.x,
        amplitude * k * c * dir.y
    );
}


// VERTEX
void vertex() {
    vec3 world_position =
        (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;

    world_position_xz = world_position.xz;

    vec3 main_wave = calculate_wave(
        world_position.xz,
        main_direction,
        main_amplitude,
        main_wavelength,
        main_frequency
    );

    vec3 secondary_wave = calculate_wave(
        world_position.xz,
        secondary_direction,
        secondary_amplitude,
        secondary_wavelength,
        secondary_frequency
    );

    vec3 small_wave = calculate_wave(
        world_position.xz,
        small_direction,
        small_amplitude,
        small_wavelength,
        small_frequency
    );

    // Only the large wave displaces geometry.
    VERTEX.y += main_wave.x;

    // Preserve combined wave height for crest shading.
    total_wave_height =
        main_wave.x +
        secondary_wave.x +
        small_wave.x;
}


// FRAGMENT
void fragment() {
    // Calculate smooth normals per pixel.
    vec3 main_wave = calculate_wave(
        world_position_xz,
        main_direction,
        main_amplitude,
        main_wavelength,
        main_frequency
    );

    vec3 secondary_wave = calculate_wave(
        world_position_xz,
        secondary_direction,
        secondary_amplitude,
        secondary_wavelength,
        secondary_frequency
    );

    vec3 small_wave = calculate_wave(
        world_position_xz,
        small_direction,
        small_amplitude,
        small_wavelength,
        small_frequency
    );

    // Read scene depth behind the transparent water.
    float raw_depth = textureLod(
        depth_texture,
        SCREEN_UV,
        0.0
    ).r;

    vec4 depth_position =
        INV_PROJECTION_MATRIX *
        vec4(
            SCREEN_UV * 2.0 - 1.0,
            raw_depth,
            1.0
        );

    depth_position.xyz /= depth_position.w;

    float scene_depth = -depth_position.z;
    float water_depth = -VERTEX.z;

    float depth_difference = max(
        scene_depth - water_depth,
        0.0
    );

    // Detect shallow water near shore.
    float foam = 0.0;

    if (foam_depth > 0.001) {
        foam = 1.0 - smoothstep(
            0.05,
            foam_depth,
            depth_difference
        );
    }

    // Reduce small-scale reflections near shallow areas.
    float normal_scale = mix(
        1.0,
        1.0 - clamp(shore_wave_damping, 0.0, 1.0),
        foam
    );

    float slope_x =
        main_wave.y +
        secondary_wave.y +
        small_wave.y;

    float slope_z =
        main_wave.z +
        secondary_wave.z +
        small_wave.z;

    vec3 world_normal = normalize(vec3(
        -slope_x * normal_scale,
        1.0,
        -slope_z * normal_scale
    ));

    // Convert world normal into view space.
    NORMAL = normalize(
        (VIEW_MATRIX * vec4(world_normal, 0.0)).xyz
    );

    // Water colour and crest highlights.
    float crest = smoothstep(
        0.08,
        0.22,
        total_wave_height
    );

    vec3 surface_color = mix(
        water_color.rgb,
        crest_color.rgb,
        crest * crest_strength
    );

    ALBEDO = mix(
        surface_color,
        foam_color.rgb,
        foam * foam_strength
    );

    ALPHA = mix(
        water_alpha,
        0.96,
        foam * foam_strength
    );

    // Smooth specular reflections.
    ROUGHNESS = 0.12;
    METALLIC = 0.0;
    SPECULAR = 0.5;
}
