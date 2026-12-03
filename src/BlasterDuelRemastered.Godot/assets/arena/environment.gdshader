shader_type canvas_item;
render_mode unshaded;

uniform sampler2D stars : source_color, filter_linear, repeat_disable;
uniform sampler2D moon : source_color, filter_linear, repeat_disable;
uniform sampler2D top_rock : source_color, filter_linear, repeat_disable;
uniform sampler2D bottom_rock : source_color, filter_linear, repeat_disable;
uniform vec2 arena_size;
uniform float ceiling_depth;
uniform float lower_surface_y;
uniform float terrain_width;
uniform float top_crop;
uniform float bottom_crop;
uniform float bottom_curve;
uniform vec4 moon_pose;
uniform vec4 comet_pose;
uniform vec2 comet_direction = vec2(1.0, 0.0);

vec3 composite_rock(vec3 space, vec3 rock) {
    float brightness = max(rock.r, max(rock.g, rock.b));
    return mix(space, rock * vec3(0.68, 0.74, 0.85), smoothstep(0.008, 0.085, brightness));
}

void fragment() {
    vec2 p = UV * arena_size;
    float aspect = arena_size.x / arena_size.y;
    const float star_aspect = 1672.0 / 941.0;
    vec2 cover = min(vec2(aspect / star_aspect, star_aspect / aspect), vec2(1.0));
    vec3 sky = texture(stars, (UV - 0.5) * cover + 0.5).rgb * 0.56;

    if (comet_pose.w > 0.0 && comet_pose.z > 0.0) {
        vec2 offset = p - comet_pose.xy;
        float trail = -dot(offset, comet_direction);
        float cross_track = abs(dot(offset, vec2(-comet_direction.y, comet_direction.x)));
        float tail = step(0.0, trail) * (1.0 - smoothstep(0.0, comet_pose.z, trail));
        tail *= 1.0 - smoothstep(0.0, 2.4, cross_track);
        float head = 1.0 - smoothstep(0.0, 2.2, length(offset));
        sky += vec3(0.40, 0.55, 0.70) * (tail * 0.12 + head * 0.28) * comet_pose.w;
    }

    if (moon_pose.w > 0.0) {
        // The supplied image has no alpha; mask the full disc, including its shadow.
        vec2 uv = (p - moon_pose.xy * arena_size) / moon_pose.z + vec2(0.490, 0.495);
        float radius = length((uv - vec2(0.490, 0.495)) / vec2(0.407, 0.413));
        if (radius < 1.0) {
            float coverage = 1.0 - smoothstep(0.988, 1.0, radius);
            sky = mix(sky, texture(moon, uv).rgb * 0.35, coverage);
        }
    }

    float terrain_u = (UV.x - 0.5) * min(1.0, arena_size.x / terrain_width) + 0.5;
    if (p.y < ceiling_depth) {
        float top_v = p.y / ceiling_depth * top_crop;
        sky = composite_rock(sky, texture(top_rock, vec2(terrain_u, top_v)).rgb);
    } else if (p.y >= lower_surface_y) {
        float depth = (p.y - lower_surface_y) / (arena_size.y - lower_surface_y);
        float bottom_v = mix(bottom_crop, 1.0, pow(depth, bottom_curve));
        sky = composite_rock(sky, texture(bottom_rock, vec2(terrain_u, bottom_v)).rgb);
    }
    COLOR = vec4(sky, 1.0);
}
