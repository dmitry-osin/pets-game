shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform float strength = 1.0;

void fragment() {
    float edge = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 1.6);
    float sheen = pow(max(0.0, dot(NORMAL, normalize(vec3(-0.45,0.65,0.62)))), 70.0);
    ALBEDO = mix(vec3(0.30,0.77,0.98),vec3(1.0,0.86,0.64),edge) + sheen;
    ALPHA = strength * (0.067 + 0.78 * edge + 0.33 * sheen);
}
