shader_type spatial;

uniform sampler2D base_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normals : hint_normal;
uniform sampler2D velvet_albedo_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D velvet_normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D velvet_orm : filter_linear_mipmap_anisotropic;
uniform float velvet_scale;
uniform vec4 paint : source_color;
uniform vec4 leaves : source_color;
uniform vec4 stem : source_color;
uniform bool spring_coat;
uniform vec2 antenna;
uniform float blink;
uniform bool newborn;

// Mirror a clean swatch from the original atlas, reversing the slope on each fold.
// The primary UVs wrap around each segment, unlike the projected colour bands.
float velvet(vec2 uv, out vec3 relief, out vec2 finish) {
    vec2 span = vec2(86.,46.)/1024.;
    vec2 cloth = uv * velvet_scale;
    // Break up straight mirror boundaries without moving the pile in animation.
    cloth += .004 * sin(cloth.yx * vec2(76.,58.) + cloth * vec2(31.,42.));
    vec2 tile = fract(cloth / (2.*span)) * 2. - 1.;
    vec2 patch = vec2(268.,198.)/1024. + abs(tile) * span;
    relief = texture(velvet_normal_map,patch).rgb;
    relief.xy = .5 + (relief.xy-.5) * sign(tile);
    finish = texture(velvet_orm,patch).gb;
    float strand = texture(velvet_albedo_map,patch).g;
    float mean = textureLod(velvet_albedo_map,patch,3.).g;
    return clamp((strand-mean)/max(.18,mean),-.24,.24);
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
    // Pollen highlights also have nearly equal red and green channels.
    foliage *= 1. - smoothstep(.85,.91,base.r);
    // Warm white and compressed highlights can pass the fleece colour test.
    float hue = (base.g-base.r)/max(.08,base.r);
    // At low luminance a chestnut brow and pale fur can have the same
    // absolute channel difference. Only dye the comparatively green fibres.
    foliage *= smoothstep(-.32,-.20,hue);
    float saturation = smoothstep(.35,.55,1.-base.b/max(.01,base.g)) * smoothstep(.07,.17,base.g);
    float olive = smoothstep(-.20,-.045,hue) * saturation;
    float protect = smoothstep(.72,.93,COLOR.b);
    float temple = smoothstep(.205,.26,length(eye)) * smoothstep(.5,.91,olive);
    foliage *= 1. - protect * (1. - temple);
    // Neutralise the original yellow-green undertone along the cream edge.
    float undertone = smoothstep(-.30,-.16,hue) * saturation;
    base = mix(base,vec3(1.39,1.,.60)*base.g,undertone*protect);
    float height = 1. - UV2.y;
    float sprout = smoothstep(antenna.x-.015,antenna.x+.015,height);
    float leaf = smoothstep(antenna.y-.02,antenna.y+.02,height);
    // Keep baked shading scalar so it cannot change the day-seven palette.
    float crown = smoothstep(.60,.9,height/antenna.x) * (1.-sprout);
    float detail = pow(luma,.74) * (1.+.09*crown);
    vec3 dyed = mix(paint.rgb * 1.65,mix(stem.rgb * 2.4,leaves.rgb * 2.,leaf),sprout) * detail;
    if (spring_coat) {
        vec3 bands = mix(vec3(.88, 1.10, .40), vec3(1.53, 1.5, .34), COLOR.a);
        dyed = mix(bands,vec3(1.42,1.45,.23),sprout) * luma * (1.+.11*crown);
    }
    vec3 color = mix(base * 1.12, dyed, foliage);
    vec3 relief;
    vec2 finish;
    float fiber = velvet(UV,relief,finish);
    float fleece = foliage * (1.-sprout);
    // The reference has shorter, softer nap on the crown.
    color *= 1. + mix(.92,.43,crown) * fleece * fiber;
    float glint = smoothstep(.59,.83,base.b) * socket;
    float iris = socket * (1.-smoothstep(.055,.175,luma));
    color = mix(color, vec3(.005,.014,.028) + base * .5, iris);
    // Move the lash with the upper lid. Cross-fading the closed eye used to
    // draw a second dark line across the pupil in the middle of a blink.
    float arc = eye.x * eye.x;
    float seam = arc - .05;
    float opening = (1.-blink) * max(0.,1.-arc/.054);
    float upper = seam + .25 * opening;
    float lower = seam - .23 * opening;
    float edge = max(eye.y - upper, lower - eye.y);
    float lid = smoothstep(-.025,.0,edge) * smoothstep(.0,.34,blink) * socket;
    float lash = (1.-smoothstep(.17,.218,abs(eye.x))) * (1.-smoothstep(.009,.025,abs(eye.y-upper)));
    vec3 closed = mix(vec3(.94,.77,.49), vec3(.12,.046,.023), lash);
    float access = min(1., COLOR.b / .72);
    ALBEDO = mix(color * access, closed, lid);
    EMISSION = vec3(1.,.94,.8) * glint * .55 * (1.-lid);
    NORMAL_MAP = mix(mix(normal,relief,fleece), vec3(.5,.5,1.), lid);
    ROUGHNESS = mix(mix(.91,.50,iris * (1.-lid)),finish.x,fleece);
    METALLIC = finish.y * fleece;
    ALBEDO = mix(ALBEDO, vec3(1.,.94,.76), age_light);
    EMISSION += vec3(1.35,1.04,.62) * age_light;
    RIM = .12;
    RIM_TINT = .45;
}
