shader_type spatial;
render_mode cull_disabled;

uniform sampler2D albedo_map : source_color;
uniform sampler2D normal_map : hint_normal;
uniform sampler2D orm;
uniform sampler2D weights;
uniform bool textured;
uniform bool feet;
uniform bool face;
uniform float rim_strength;
uniform float eye_light;
uniform float embroidery = 1.0;

// Alpha selects the original artwork (0) or an override (1).
uniform vec4 Body : source_color;
uniform vec4 Belly : source_color;
uniform vec4 Feet : source_color;
uniform vec4 Stem : source_color;
uniform vec4 Leaves : source_color;
uniform vec4 Petals : source_color;
uniform vec4 Pollen : source_color;
uniform vec4 Iris : source_color;
uniform vec4 Blush : source_color;

vec3 tint_delta(vec3 base, vec4 tint, float mask, float detail) {
    return (tint.rgb * detail - base) * mask * tint.a;
}

instance uniform float age_light = 0.0;

// A stray line in the left sclera of the 1024 px spring atlas follows a
// short arc below the lash. Sample adjacent white on the same UV island.
float sclera_patch(vec2 uv) {
    vec2 p = uv * 1024.;
    vec2 a = p - vec2(34.,79.);
    vec2 b = p - vec2(39.,76.);
    vec2 d = vec2(5.,-3.);
    vec2 e = vec2(5.,-7.);
    float dist = min(length(a-d*clamp(dot(a,d)/dot(d,d),0.,1.)),
                     length(b-e*clamp(dot(b,e)/dot(e,e),0.,1.)));
    // The tip of the same stroke continues across the atlas seam.
    dist = min(dist,length((p-vec2(734.,56.5))*vec2(.65,1.)));
    return 1.-smoothstep(1.65,3.55,dist);
}

// Neutralize the yellow cast baked into the spring face, including the
// butterfly's copy. Retain the atlas shading and leave eye detail untouched.
vec3 muzzle_tone(vec3 base, vec4 mask, float light) {
    float skin = smoothstep(.28,.45,base.g) * (1.-smoothstep(.03,.20,mask.b));
    // Keep warm brow, iris and tongue pigments, even outside the iris mask.
    float gold = smoothstep(.56,.71,base.g/max(.01,base.r));
    float yellow = smoothstep(.38,.56,1.-base.b/max(.01,base.g));
    float blush = mask.a / (.19 + .81 * mask.a);
    vec3 cream = vec3(1.27,.97,.56) * light;
    vec3 cheek = vec3(1.29,.65,.49) * mix(light,.61,.6);
    vec3 skin_color = mix(base,cream,gold*yellow);
    return mix(base,mix(skin_color,cheek,blush),skin);
}

// A narrow triangle can straddle a sample even when the pixel centre falls
// outside the lid's UV island. Keep the dye confined to fur-bearing triangles.
varying float fur_region;
void vertex() {
    fur_region = 1.;
    if (face && textured) {
        vec2 fur = textureLod(weights,UV,0.).rg;
        fur_region = smoothstep(0.,.10,max(fur.r,fur.g));
    }
}

void fragment() {
    vec3 base = COLOR.rgb;
    vec4 mask = vec4(0.0);
    if (textured) {
        base *= texture(albedo_map, UV).rgb;
        vec3 normal = texture(normal_map, UV).rgb;
        if (face) {
            float patch_weight = sclera_patch(UV);
            vec3 white = textureLod(albedo_map,vec2(42.,77.)/1024.,0.).rgb;
            base = mix(base,white,patch_weight);
            normal = mix(normal,vec3(.5,.5,1.),patch_weight);
        }
        NORMAL_MAP = normal;
        vec3 packed = texture(orm, UV).rgb;
        ROUGHNESS = packed.g;
        METALLIC = packed.b;
        mask = texture(weights, UV);
        mask.rg *= fur_region;
    } else {
        ROUGHNESS = 0.977;
        METALLIC = 0.02;
    }
    float light = dot(base, vec3(0.299, 0.587, 0.114));
    float warm = smoothstep(0.075, 0.19, base.r - base.g);
    vec3 color = base;
    if (feet) {
        color += tint_delta(base, Feet, 1.0, light * 1.6);
    } else if (face) {
        // Face UVs hold hood, sprout, iris (including highlights), blush.
        float glint = smoothstep(0.65, 0.88, base.b) * mask.b;
        float stem = min(mask.r, mask.g);
        float hood = (mask.r - stem) * smoothstep(.34,.55,mask.r - stem);
        if (textured) {
            color = mix(muzzle_tone(base,mask,light), base, max(hood,mask.g));
        }
        color += tint_delta(base, Body, textured ? hood : 1.0, light * 1.45);
        color += tint_delta(base, Stem, stem, light * 2.4);
        color += tint_delta(base, Leaves, mask.g - stem, light * 2.0);
        color += tint_delta(base, Iris, mask.b - glint, min(light * 5.0, 1.1));
        color += tint_delta(base, Blush, mask.a, light * 1.45);
        EMISSION = vec3(1.0, 0.94, 0.8) * glint * eye_light;
    } else {
        // Torso UVs hold belly, petals and pollen. Seam caps use vertex colors.
        float belly = textured ? mask.r : warm;
        float body = max(0.0, 1.0 - belly - mask.g - mask.b);
        color += tint_delta(base, Body, body, light * 1.65);
        color += tint_delta(base, Belly, belly, light * 1.4);
        color += tint_delta(base, Petals, mask.g, light * 1.15);
        color += tint_delta(base, Pollen, mask.b, light * 1.4);
        if (textured && embroidery < 1.0) {
            vec3 fleece = mix(vec3(0.39, 0.46, 0.13), Body.rgb * 0.67, Body.a);
            float fade = mask.a * (1.0 - embroidery);
            color = mix(color, fleece, fade);
            NORMAL_MAP = mix(texture(normal_map, UV).rgb, vec3(0.5, 0.5, 1.0), fade);
        }
    }
    ALBEDO = color;
    ALBEDO = mix(ALBEDO, vec3(1.,.94,.76), age_light);
    EMISSION += vec3(1.35,1.04,.62) * age_light;
    RIM = rim_strength;
    RIM_TINT = 0.45;
}
