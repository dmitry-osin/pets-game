shader_type spatial;

uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
varying vec3 pos;

void vertex() {
    pos = VERTEX;
}

float tuft(vec2 uv) {
    vec2 cell = floor(uv);
    vec2 p = fract(uv)-.5;
    float r = fract(52.982*fract(dot(cell,vec2(.06711,.00584))));
    p.x += .4*p.y*(r-.5);
    return r*(1.-smoothstep(.06,.48,length(p*vec2(1.7,.88))));
}

void fragment() {
    vec3 base = texture(albedo_map,UV).rgb;
    float d = length(pos.xz/vec2(1.14,.845));
    float grain = tuft(pos.xz*36.)+.6*tuft(pos.zx*72.);
    float cushion = 1.-smoothstep(.395,.575,d-grain*.04);
    vec3 moss = mix(vec3(.22,.38,.045),vec3(.55,.74,.12),.34+.42*grain);
    ALBEDO = mix(base*1.11,moss,cushion);
    NORMAL_MAP = texture(normal_map,UV).rgb;
    NORMAL_MAP_DEPTH = .73-.55*cushion;
    ROUGHNESS = .86;
}
