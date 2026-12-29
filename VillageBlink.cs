using Godot;

namespace VillageAct;

internal static class VillageBlink
{
    // The living eye is a separate target. Keep the shut lid on the socket
    // after that target and its health bar have left the combat room.
    private static readonly Shader Lid = new() { Code = """
        shader_type canvas_item;
        uniform bool shut = false;
        varying vec4 tint;
        void vertex() {
            tint = COLOR;
            // Contract around the lid centre, preserving the bottom-anchored socket.
            if (shut) VERTEX -= (UV-vec2(.5))*vec2(.10,.24)/TEXTURE_PIXEL_SIZE;
        }
        void fragment() {
            float phase = mod(TIME, 8.7);
            float t = min(abs(phase-2.7),abs(phase-6.5));
            float blink = shut ? 1. : 1.-smoothstep(.018,.14,t);
            vec4 src = texture(TEXTURE,UV);
            float x = UV.x*2.-1.;
            float y = UV.y+.042*x;
            float arch = max(0.,1.-x*x);
            float seam = .5+.092*arch;
            float top = mix(.49-.20*arch,seam,blink);
            float bottom = mix(.51+.26*arch,seam,blink);
            float fold = min(y-top,bottom-y);
            float mask = max(smoothstep(-.01,.01,-fold),smoothstep(.90,1.,blink));
            vec3 skin = texture(TEXTURE,vec2(UV.x,.12+UV.y*.35)).rgb;
            skin = mix(skin,vec3(.47,.29,.21),.78)*(.68+.4*arch);
            skin *= .77+.39*smoothstep(.28,.55,y);
            skin *= 1.-.23*smoothstep(.0,.09,y-seam);
            skin = mix(skin,vec3(.15,.073,.053),1.-smoothstep(.003,.042,abs(fold)));
            float region = 1.-smoothstep(.205*arch,.205*arch+.065,abs(y-.52));
            src.rgb = mix(src.rgb,skin,mask*region*smoothstep(0.,.17,blink));
            COLOR = src*tint;
        }
        """ };

    internal static void Bind(Sprite2D eye, Marker2D socket)
    {
        eye.Material = new ShaderMaterial { Shader = Lid };
        var closed = new ShaderMaterial { Shader = Lid };
        closed.SetShaderParameter("shut", true);
        var scale = eye.GlobalScale / socket.GlobalScale;
        socket.AddChild(new Sprite2D {
            Name = "ClosedLid", Texture = eye.Texture, Material = closed,
            Scale = scale, Offset = eye.Offset, Visible = false
        });
    }
}
