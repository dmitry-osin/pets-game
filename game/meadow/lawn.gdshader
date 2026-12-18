shader_type spatial;
render_mode specular_disabled;

instance uniform float drift;
varying vec2 lawn;

void vertex() {
    lawn = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

float hash(vec2 p) {
    vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 t = smoothstep(vec2(0.0), vec2(1.0), fract(p));
    return mix(mix(hash(i), hash(i + vec2(1, 0)), t.x),
               mix(hash(i + vec2(0, 1)), hash(i + vec2(1)), t.x), t.y);
}

void fragment() {
    vec2 p = lawn;
    float blades = noise(p * vec2(89.0, 54.0));
    float clumps = noise(p * 18.0);
    float edge = smoothstep(0.68, 1.13, length(p / vec2(5.65, 3.65)) + 0.08 * clumps);
    vec2 canopy = p + vec2(drift, drift * 0.36);
    float shade = noise(canopy * 0.84) + 0.36 * noise(canopy * 3.3);
    float dapple = smoothstep(0.67, 1.12, shade) * (0.25 + 0.75 * edge);
    vec3 grass = mix(vec3(0.355, 0.594, 0.052), vec3(0.154, 0.398, 0.044), edge);
    grass *= 0.76 + 0.33 * blades + 0.17 * clumps;
    ALBEDO = grass * mix(vec3(1.0), vec3(0.47, 0.64, 0.86), dapple);
}
