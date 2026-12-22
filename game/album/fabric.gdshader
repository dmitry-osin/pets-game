shader_type spatial;

instance uniform bool invitation = false;
varying vec3 local;

void vertex() {
    local = vec3(VERTEX.x, -VERTEX.z, VERTEX.y) / 0.00032;
}

float contact(vec2 p, vec2 radius) {
    return 1.0 - smoothstep(0.35, 1.0, length(p / radius));
}

void fragment() {
    vec2 p = local.xy;
    float fiber = fract(52.982 * fract(dot(floor(p * 1.45), vec2(0.06711, 0.00584))));
    float shade = 0.95 + 0.12 * fiber;
    if (local.z < -48.0) {
        float grain = p.y * 1.25 + 2.0*sin(p.x*0.014 + p.y*0.15);
        shade *= 0.79 + 0.055*sin(grain) + 0.045*sin(grain*0.31);
        shade *= 1.0 - 0.23*smoothstep(520.0,1100.0,length(p));
    } else {
        shade += 0.052*sin(p.x*2.7)*sin(p.y*2.7);
        if (local.z >= 127.9 && local.z < 128.1) {
            shade *= 0.99 - 0.17*exp(-abs(p.x)*0.024);
            if (invitation) {
                shade *= 1.0 - 0.24*contact(p+vec2(320.0,157.0),vec2(218.0,43.0));
                shade *= 1.0 - 0.21*contact(p-vec2(320.0,-220.0),vec2(252.0,40.0));
            }
        }
    }
    ALBEDO = COLOR.rgb * shade;
    ROUGHNESS = 0.86;
}
