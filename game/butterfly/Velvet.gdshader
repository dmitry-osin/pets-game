shader_type spatial;
uniform vec4 coat : source_color;
varying vec3 point;

void vertex() {
    point = VERTEX;
}

void fragment() {
    float band = .5+.5*cos((point.y+.33)*30.);
    float front = smoothstep(-.09,.055,point.z);
    ALBEDO = mix(coat.rgb,vec3(1.,.79,.37),.68*front+.32*band);
    ROUGHNESS = .91;
    RIM = .15;
}
