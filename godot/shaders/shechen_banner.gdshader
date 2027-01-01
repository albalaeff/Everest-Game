shader_type spatial;
render_mode cull_disabled, diffuse_burley;
#include "res://shaders/city_weather.gdshaderinc"
#include "res://shaders/cloth_scan.gdshaderinc"

// The full pole edge is tied. Wind reaches the hem after it reaches the sleeve.
vec3 fold(vec2 p, float time, vec2 airflow, float wet) {
    float free_edge = clamp(p.x/.72+.5,0.,1.);
    float gust = sin(1.35*time+.71*p.y-3.4*free_edge);
    float ripple = sin(2.43*time+2.66*p.y-9.4*free_edge+.57*gust);
    float strength = min(1.,length(airflow)*.19);
    float load = (1.-.39*wet)*(.25+.75*strength);
    float angle = clamp(.12*airflow.y,-.69,.69) + load*(.24*gust+.086*ripple);
    float drop = free_edge*(.12+.044*wet-.047*load*gust);
    return vec3(-.36+.72*free_edge*cos(angle),p.y-drop,
        .72*free_edge*sin(angle)+.021*sin(15.7*free_edge)*sin(1.7*p.y+.3*time));
}

void vertex(){
    vec2 breeze = city_weather.zw;
    vec2 flow = vec2(dot(MODEL_MATRIX[0].xz,breeze),dot(MODEL_MATRIX[2].xz,breeze));
    vec2 p = VERTEX.xy;
    float t = TIME+.33*MODEL_MATRIX[3].x;
    VERTEX = fold(p,t,flow,Wetness);
    vec3 right = fold(p+vec2(.002,0.),t,flow,Wetness)-fold(p-vec2(.002,0.),t,flow,Wetness);
    vec3 rise = fold(p+vec2(0.,.002),t,flow,Wetness)-VERTEX;
    NORMAL = normalize(cross(right,rise));
    TANGENT = normalize(right);
    BINORMAL = -normalize(rise);
}

void fragment(){
    vec2 p = UV*vec2(.72,9.6);
    vec3 yarn = scanned_fabric(p,0);
    vec2 inset = min(UV,1.-UV)*vec2(.72,9.6);
    float seam = min(inset.x,inset.y);
    float edge = 1.-smoothstep(.026,.029+fwidth(seam),seam);
    float line = 1.-smoothstep(.0006,.0018+fwidth(seam),abs(seam-.019));
    vec3 dye = mix(vec3(.46,.041,.019),vec3(.287,.018,.013),edge);
    ALBEDO = dye*(1.+yarn.z*.43+.21*line)*(1.-.24*Wetness);
    ROUGHNESS = .81-.19*Wetness;
    NORMAL_MAP = vec3(.5+.31*yarn.xy,1.);
    BACKLIGHT = ALBEDO*.16;
}
