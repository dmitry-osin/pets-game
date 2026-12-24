shader_type spatial;
render_mode cull_disabled;
uniform int style;
varying vec3 local;
void vertex() { local=VERTEX; }

void fragment() {
    vec2 p=style==4 ? local.xz*1.65 : vec2(atan(local.z,local.x)*1.27324,local.y*5.0);
    vec2 cell=fract(p+0.5)-0.5;
    float a=atan(cell.y,cell.x);
    float r=length(cell);
    vec3 cream=vec3(1.,.92,.68);
    vec3 gold=vec3(1.,.56,.04);
    vec3 base=style==4 ? vec3(.90,.20,.38) : vec3(.035,.46,.54);
    if(style==1) {
        float y=local.y*8.+.4*sin(local.x*7.);
        base=.55+.43*cos(floor(y)*1.15+vec3(0.,2.1,4.2));
    } else if(style==3) {
        base=mix(vec3(.29,.12,.76),gold,1.-smoothstep(.0,.018,r-.25-.105*cos(5.*a-1.57)));
    } else {
        base=mix(base,cream,1.-smoothstep(.0,.018,r-.24-.055*cos(5.*a)));
        base=mix(base,gold,1.-smoothstep(.08,.095,r));
    }
    ALBEDO=base;
    ROUGHNESS=.72;
}
