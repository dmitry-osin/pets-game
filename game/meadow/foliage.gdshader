shader_type spatial;
render_mode diffuse_burley;

// Shared meadow clock stops with the game. Local +Y starts at the roots.
uniform float seconds;
uniform bool lawn;
uniform bool canopy;
uniform bool flower;
uniform float fold;
uniform float moisture = 1.0;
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
    if (flower && (dew > 0.5 || (COLOR.r > 0.7 && COLOR.b > 0.4))) {
        // Cup the outer petals toward the blossom's tilted face, keeping its centre fixed.
        vec3 axis = normalize(vec3(0.0, 0.63, 0.78));
        vec3 offset = VERTEX - vec3(0.0, 0.416, 0.008);
        vec3 radial = offset - axis * dot(offset, axis);
        float curl = fold * smoothstep(0.05, 0.24, length(radial));
        VERTEX += curl * (axis * length(radial) * 0.76 - radial * 0.53);
    }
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
    ROUGHNESS = mix(0.87, 0.14, dew * moisture);
    EMISSION = vec3(0.75, 0.97, 1.0) * dew * moisture * (0.32 + gleam * 1.45);
    if (dew > 0.5 && moisture < 1.0) {
        ALBEDO = mix(flower ? vec3(0.95, 0.87, 0.65) : vec3(0.32, 0.58, 0.065), ALBEDO, moisture);
    }
}
