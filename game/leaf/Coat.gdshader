shader_type spatial;

uniform sampler2D base_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normals : hint_normal;
uniform sampler2D spring : source_color, filter_linear_mipmap_anisotropic;
uniform vec4 paint : source_color;
uniform float blink;
uniform bool newborn;

// A clean patch between two embroidered flowers in the original spring atlas.
// Mirrored repeats avoid a hard join. Only the local contrast is transferred.
float nap(vec2 coords) {
    vec2 tile = abs(fract(coords * vec2(2.6, 4.7)) - .5) * 2.;
    vec2 patch = vec2(.361, .437) + tile * vec2(.086, .039);
    float strand = texture(spring, patch).g;
    float mean = textureLod(spring, patch, 3.).g;
    return clamp((strand - mean) / max(.18, mean), -.23, .23);
}

instance uniform float age_light = 0.0;

void fragment() {
    vec3 base = texture(base_map, UV).rgb;
    vec3 normal = texture(normals,UV).rgb;
    if (newborn) {
        // A hairline on the newborn's left sclera, just inside the outer lash.
        vec2 p = UV*2048. - vec2(177.,408.);
        vec2 d = vec2(18.,12.);
        float distance_to_line = length(p-d*clamp(dot(p,d)/dot(d,d),0.,1.));
        float repair = 1.-smoothstep(1.45,3.,distance_to_line);
        base = mix(base,textureLod(base_map,vec2(188.,411.)/2048.,0.).rgb,repair);
        normal = mix(normal,vec3(.5,.5,1.),repair);
    }
    float luma = dot(base, vec3(.299, .587, .114));
    vec2 eye = COLOR.rg - .5;
    float socket = smoothstep(.73, .98, COLOR.b) * (1.-smoothstep(.29,.375,length(eye * vec2(1.06,1.))));
    float foliage = smoothstep(-.168, -.052, base.g - base.r) * smoothstep(.02, .10, base.g - base.b);
    // Warm white and compressed highlights can pass the fleece colour test.
    float hue = (base.g-base.r)/max(.08,base.r);
    float saturation = smoothstep(.35,.55,1.-base.b/max(.01,base.g)) * smoothstep(.07,.17,base.g);
    float olive = smoothstep(-.20,-.045,hue) * saturation;
    float protect = smoothstep(.72,.93,COLOR.b);
    float temple = smoothstep(.205,.26,length(eye)) * smoothstep(.5,.91,olive);
    foliage *= 1. - protect * (1. - temple);
    // Neutralise the original yellow-green undertone along the cream edge.
    float undertone = smoothstep(-.30,-.16,hue) * saturation;
    base = mix(base,vec3(1.39,1.,.60)*base.g,undertone*protect);
    vec3 tone = paint.rgb * vec3(1.65, 1.28, 2.48);
    if (paint.g > paint.r && paint.b < .12) {
        tone = mix(vec3(.95, 1.09, .40), vec3(1.53, 1.45, .34), COLOR.a);
    }
    vec3 color = mix(base * 1.12, tone * luma, foliage);
    float fiber = nap(UV2) + .47 * nap(vec2(-UV2.y, UV2.x) * .83);
    color *= 1. + 2.3 * foliage * fiber;
    float glint = smoothstep(.59,.83,base.b) * socket;
    float iris = socket * (1.-smoothstep(.055,.175,luma));
    color = mix(color, vec3(.005,.014,.028) + base * .5, iris);
    float lid = smoothstep(.35,.91,blink) * socket;
    float crease = abs(eye.y + .05 - eye.x * eye.x);
    float lash = (1.-smoothstep(.17,.218,abs(eye.x))) * (1.-smoothstep(.009,.025,crease));
    vec3 closed = mix(vec3(.94,.77,.49), vec3(.12,.046,.023), lash);
    float access = min(1., COLOR.b / .72);
    ALBEDO = mix(color * access, closed, lid);
    EMISSION = vec3(1.,.94,.8) * glint * .55 * (1.-lid);
    NORMAL_MAP = mix(normal, vec3(.5,.5,1.), lid);
    ROUGHNESS = mix(.91,.50,iris * (1.-lid));
    ALBEDO = mix(ALBEDO, vec3(1.,.94,.76), age_light);
    EMISSION += vec3(1.35,1.04,.62) * age_light;
    RIM = .12;
}
