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

void fragment() {
    vec3 base = COLOR.rgb;
    vec4 mask = vec4(0.0);
    if (textured) {
        base *= texture(albedo_map, UV).rgb;
        NORMAL_MAP = texture(normal_map, UV).rgb;
        vec3 packed = texture(orm, UV).rgb;
        ROUGHNESS = packed.g;
        METALLIC = packed.b;
        mask = texture(weights, UV);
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
        color += tint_delta(base, Body, textured ? mask.r - stem : 1.0, light * 1.45);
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
    RIM = rim_strength;
    RIM_TINT = 0.45;
}
