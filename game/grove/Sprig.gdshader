shader_type spatial;

uniform sampler2D paint : source_color, filter_linear_mipmap_anisotropic;
uniform vec4 light_tint : source_color;
uniform float glow;
uniform bool gold;
uniform bool trim;

void vertex() {
    // Round the cut ends of the two twigs where they meet the larger bough.
    if (trim) {
        float tip = smoothstep(.62,.85,-VERTEX.y);
        VERTEX.xz *= 1.-.55*tip;
        VERTEX.y += .10*tip;
    }
}

void fragment() {
    vec3 base = texture(paint,UV).rgb;
    float leaf = smoothstep(.96,1.3,base.g/max(.002,base.r));
    float wood = (1.-leaf)*(1.-smoothstep(.056,.2,base.b));
    vec3 bark = vec3(.34,.112,.036)*(.85+base.r*.65);
    vec3 color = gold ? base*vec3(1.,.61,.14) : base;
    ALBEDO = mix(color,bark,wood);
    EMISSION = glow*(1.-wood)*(1.-leaf)*light_tint.rgb;
    ROUGHNESS = .65;
}
