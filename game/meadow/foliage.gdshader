shader_type spatial;
render_mode diffuse_burley;

// Shared meadow clock stops with the game. Local +Y starts at the roots.
uniform float seconds;
uniform bool lawn;
uniform bool canopy;
instance uniform float shake;
instance uniform float dew_loss;
varying float dew;
varying float gleam;

void vertex() {
    vec3 root = MODEL_MATRIX[3].xyz;
    float phase = dot(root.xz, vec2(1.74, 2.3));
    float wind = sin(seconds * 1.43 + phase) + 0.35 * sin(seconds * 2.9 + phase);
    float height = max(0.0, VERTEX.y);
    dew = float(COLOR.b > COLOR.r + 0.09);
    gleam = pow(max(0.0, cos(seconds * 2.8 + phase * 14.0)), 8.0);

    if (lawn) {
        // INSTANCE_CUSTOM stores a world-space push, strength and last contact time.
        float press = INSTANCE_CUSTOM.z * (1.0 - smoothstep(0.04, 0.56, seconds - INSTANCE_CUSTOM.w));
        vec3 push = vec3(INSTANCE_CUSTOM.x, 0.0, INSTANCE_CUSTOM.y);
        vec2 local = vec2(dot(push, normalize(MODEL_MATRIX[0].xyz)), dot(push, normalize(MODEL_MATRIX[2].xyz)));
        VERTEX.xz += height * (local * press * 0.95 + vec2(0.11 * wind, 0.0));
        VERTEX.y -= height * press * 0.78;
        if (dew > 0.5 && fract(phase * 13.72) > 0.035) {
            VERTEX.y -= 0.22;
        }
    } else if (canopy) {
        // Leave the wooden trunk and roots anchored.
        VERTEX.x += smoothstep(2.6, 5.9, height) * 0.063 * wind;
    } else {
        VERTEX.x += height * (shake + 0.035 * wind);
        VERTEX.y -= height * shake * shake * 0.5;
        if (dew > 0.5) {
            VERTEX.y -= dew_loss;
        }
    }
}

void fragment() {
    ALBEDO = lawn && dew < 0.5 ? mix(COLOR.rgb, vec3(0.32, 0.58, 0.065), 0.38) : COLOR.rgb;
    ROUGHNESS = mix(0.87, 0.14, dew);
    EMISSION = vec3(0.75, 0.97, 1.0) * dew * (0.32 + gleam * 1.45);
}
