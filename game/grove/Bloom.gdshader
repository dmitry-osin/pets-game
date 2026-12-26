shader_type spatial;

uniform vec4 tint : source_color;
uniform float glow;
uniform bool bud;
uniform float unfurl = 1.;
varying vec3 pos;

void vertex() {
    pos = VERTEX;
    float fold = (1.-unfurl)*smoothstep(.1,.43,length(pos.xy));
    VERTEX.xy *= 1.-.49*fold;
    VERTEX.z += .25*fold;
}

void fragment() {
    float r = length(pos.xy);
    vec3 petals = mix(tint.rgb*.66, tint.rgb*1.22, smoothstep(.10,.39,r));
    vec3 nectar = vec3(1.,.51,.045);
    float core = bud ? 0. : smoothstep(.067,.115,pos.z)*(1.-smoothstep(.12,.133,r));
    ALBEDO = mix(petals,nectar,core);
    EMISSION = glow*mix(tint.rgb,nectar,core);
    ROUGHNESS = .65;
}
