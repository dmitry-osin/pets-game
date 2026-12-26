shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform float strength = 1.0;
varying vec3 local;

void vertex() {
    local = VERTEX;
}

void fragment() {
    float edge = 1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
    float h = clamp(-local.y / 2.49, 0.0, 1.0);
    float azimuth = atan(abs(local.x)+.0001, abs(local.z));
    float sweep = azimuth + .28*sin(4.5*h) - .28;
    float silk = .5+.5*cos(17.*h+azimuth*3.);
    vec3 pearl = mix(vec3(.35,.83,1.),vec3(.98,.70,.99),silk*.64);
    float sheen = pow(max(0.,dot(NORMAL,normalize(vec3(-.44,.55,.71)))),65.);
    float thread = .5+.5*cos(18.*sweep);
    float border = smoothstep(.5,.95,azimuth)+smoothstep(.77,1.,h)+1.-smoothstep(.1,.30,h);
    float gold = smoothstep(.954,.997,thread)*clamp(border,0.,1.);
    float rim = pow(edge,2.1);
    ALBEDO = mix(pearl,vec3(1.,.92,.68),rim)+sheen*.75;
    ALBEDO = mix(ALBEDO,vec3(1.,.57,.11),gold);
    ALPHA = strength*clamp(.05+.79*rim+.42*sheen+.65*gold,0.,1.);
}
