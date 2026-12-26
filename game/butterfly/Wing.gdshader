shader_type spatial;
uniform vec4 base_tint : source_color;
uniform vec4 edge_tint : source_color;
uniform vec4 petals : source_color;
uniform float bloom;
varying vec3 wing;

void vertex() {
    wing = VERTEX;
}

float oval(vec2 p, vec2 center, vec2 axis, vec2 size) {
    vec2 d = p-center;
    return length(vec2(dot(d,axis),dot(d,vec2(-axis.y,axis.x)))/size);
}

float mark(vec2 p) {
    float mask = 0.;
    for (int i=0;i<3;i++) {
        float a=float(i)*2.0944+.3;
        vec2 axis = vec2(cos(a),sin(a));
        float r=oval(p,.079*axis,axis,vec2(.082,.053));
        mask=max(mask,1.-smoothstep(.89,1.,r));
    }
    return mask;
}

void fragment() {
    vec2 p=wing.xy;
    vec2 upper=normalize(vec2(.81,.59));
    vec2 lower=normalize(vec2(.78,-.63));
    float u=oval(p,vec2(.813,.512),upper,vec2(.886,.414));
    float l=oval(p,vec2(.578,-.352),lower,vec2(.597,.358));
    float r=min(u,l);
    float edge=smoothstep(.72,1.025,r);
    vec3 color=mix(base_tint.rgb,edge_tint.rgb,edge*.97);
    float veins=.0;
    for (int i=-1;i<=1;i++) {
        float n=float(i);
        vec2 dir=normalize(upper+vec2(-.59,.81)*n*.27);
        float a=oval(p,dir*.649,dir,vec2(.59-.11*abs(n),.126));
        dir=normalize(lower+vec2(.63,.78)*n*.28);
        float b=oval(p-vec2(0.,.04),dir*.443,dir,vec2(.401-.061*abs(n),.095));
        veins=max(veins,1.-smoothstep(.93,1.,min(a,b)));
    }
    color=mix(color,mix(petals.rgb,vec3(1.,.92,.62),.44),veins*bloom*(1.-edge)*.87);
    vec2 f=u<l ? p-vec2(1.13,.731) : (p-vec2(.711,-.48))*1.18;
    color=mix(color,vec3(1.,.94,.72),mark(f)*bloom);
    color=mix(color,vec3(1.,.48,.045),(1.-smoothstep(.041,.049,length(f)))*bloom);
    vec2 ray = u<l ? upper : lower;
    vec2 delta = u<l ? p : p-vec2(0.,.04);
    float stem = abs(dot(delta,vec2(-ray.y,ray.x)));
    float line = (1.-smoothstep(.005,.015,stem))*(1.-smoothstep(.58,.93,r));
    color = mix(color,edge_tint.rgb,line*.53*bloom);
    float fuzz=fract(52.982*fract(dot(floor(p*620.),vec2(.06711,.005837))));
    ALBEDO=color*(.954+.08*fuzz);
    ROUGHNESS=.89;
    RIM=.16;
}
