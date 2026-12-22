shader_type spatial;

uniform vec4 tint : source_color;
uniform vec4 glow : source_color = vec4(0.0);
uniform float edge : hint_range(-2.0, 21.0) = -2.0;
varying vec2 wall;

void vertex() {
    // All parts of the removable facade share the same band of light.
    wall = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xy;
}

void fragment() {
    float wave = 0.55 * sin(wall.x * 0.48 + edge * 0.33) + 0.22 * cos(wall.x * 0.93);
    float distance_to_light = wall.y + wave - edge;
    if (distance_to_light < 0.0) { discard; }
    float light = 1.0 - smoothstep(0.0, 0.72, distance_to_light);
    ALBEDO = tint.rgb;
    ROUGHNESS = 0.73;
    EMISSION = glow.rgb + vec3(1.0, 0.65, 0.13) * light * 2.3;
}
