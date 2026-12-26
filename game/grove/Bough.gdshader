shader_type spatial;

uniform vec3 bend;

void vertex() {
    float u = VERTEX.y+.5;
    VERTEX.xz *= 1.2-.42*u;
    VERTEX += bend*(4.*u*(1.-u));
}

void fragment() {
    ALBEDO = vec3(.35,.113,.038);
    ROUGHNESS = .82;
}
