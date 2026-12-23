shader_type spatial;
render_mode specular_disabled;

instance uniform float drift;
instance uniform vec2 rail = vec2(0.0, 96.0);
varying vec2 lawn;

void vertex() {
    lawn = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz + vec2(rail.x, 0.0);
}

float hash(vec2 p) {
    vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

// Wrap the lattice, including its right neighbour, at the orchard/meadow seam.
float noise(vec2 p, vec2 density) {
    float period = round(rail.y * density.x);
    p *= vec2(period / rail.y, density.y);
    vec2 i = floor(p);
    vec2 t = smoothstep(vec2(0.0), vec2(1.0), fract(p));
    i.x = mod(i.x, period);
    vec2 next = vec2(mod(i.x + 1.0, period), i.y);
    return mix(mix(hash(i), hash(next), t.x),
               mix(hash(i + vec2(0, 1)), hash(next + vec2(0, 1)), t.x), t.y);
}

void fragment() {
    vec2 p = lawn;
    float blades = noise(p, vec2(89.0, 54.0));
    float clumps = noise(p, vec2(18.0));
    float patches = noise(p, vec2(0.29, 0.42));
    float verge = abs(p.y + 1.3 * (patches - 0.5)) + 0.32 * clumps;
    float edge = smoothstep(2.15, 5.45, verge);
    vec2 canopy = p + vec2(drift, drift * 0.36);
    float shade = noise(canopy, vec2(0.84)) + 0.36 * noise(canopy, vec2(3.3));
    float dapple = smoothstep(0.67, 1.12, shade) * (0.25 + 0.75 * edge);
    vec3 grass = mix(vec3(0.355, 0.594, 0.052), vec3(0.154, 0.398, 0.044), edge);
    grass *= mix(vec3(0.77, 0.93, 1.1), vec3(1.12, 1.04, 0.92), patches);
    grass *= 0.76 + 0.33 * blades + 0.17 * clumps;
    ALBEDO = grass * mix(vec3(1.0), vec3(0.47, 0.64, 0.86), dapple);
}
