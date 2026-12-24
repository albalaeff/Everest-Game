shader_type spatial;
render_mode blend_premul_alpha, cull_disabled, diffuse_burley, specular_schlick_ggx;

#define WINDSCREEN
#include "res://shaders/car_pane.gdshaderinc"
