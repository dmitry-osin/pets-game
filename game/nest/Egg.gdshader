shader_type spatial;

uniform vec4 accent : source_color;
uniform float warmth;
uniform float cracked;
varying vec3 pos;

void vertex() {
    pos = VERTEX;
}

float spot(vec2 p, float radius) {
    return 1.0 - smoothstep(radius-0.003, radius+0.003, length(p));
}

void fragment() {
    float a = atan(-pos.z, pos.x);
    float h = pos.y;
    float seam = .044*sin(11.*a+.48)+.014*sin(5.*a+.8);
    float x = (fract(a*7./TAU+.5)-.5)*.37;
    vec2 p = vec2(abs(x),h-.148);
    float along = dot(p,vec2(.65,.76));
    float across = dot(p,vec2(-.76,.65));
    float edge = abs(across)-.047*pow(max(0.,sin(PI*clamp(along/.185,0.,1.))),.75);
    float leaves = (1.-smoothstep(-.003,.003,edge))*step(.001,p.x);
    float vein = 1.-smoothstep(.001,.004,abs(across)+max(along-.14,0.));
    float dots = spot(p-vec2(.185,.038),.018)+spot(p-vec2(.0,.196),.023)
        +spot(p-vec2(.0,.259),.011)+spot(p-vec2(.0,-.303),.014);
    vec3 ivory = mix(vec3(1.,.79,.52),vec3(1.,.972,.84),smoothstep(-.48,.46,h));
    vec3 paint = mix(accent.rgb*.71,accent.rgb*1.17, smoothstep(.01,.17,along));
    vec3 coat = mix(ivory,paint+vec3(.18,.14,.08)*vein,leaves);
    coat = mix(coat,vec3(1.,.59,.086),dots);
    float crack = cracked*(1.-smoothstep(.004,.009,abs(h-seam)));
    ALBEDO = mix(coat,vec3(1.,.59,.17),crack);
    EMISSION = vec3(1.,.52,.11)*(1.55*crack+warmth*(.15+.42*dots+.17*leaves));
    ROUGHNESS = .47;
}
