shader_type spatial;

uniform sampler2D leaf_map : source_color, filter_linear_mipmap_anisotropic;
varying vec3 pos;

void vertex() {
    pos = VERTEX;
}

void fragment() {
    vec3 paint = texture(leaf_map,UV).rgb;
    float mid = abs(pos.z);
    float rib = 1.-smoothstep(.006,.026,mid);
    float along = pos.x-mid*.9;
    float veins = (1.-smoothstep(.001,.012,abs(fract(along*3.1+.5)-.5)))*(1.-smoothstep(.1,.47,mid));
    float patch = 1.-smoothstep(.16,.42,length(vec2(pos.x+.07,mid*2.)));
    vec3 green = mix(paint*vec3(1.37,1.23,.54),vec3(.22,.55,.054),patch);
    ALBEDO = green+vec3(.20,.17,.04)*(rib+.54*veins);
    ROUGHNESS = .78;
}
