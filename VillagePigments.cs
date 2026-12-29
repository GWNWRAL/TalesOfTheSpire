using Godot;

namespace VillageAct;

// One material per monster, shared across all of its existing combat poses.
// Work in sprite space so highlights follow a weapon, not the screen.
internal static class VillagePigments
{
    private static readonly Dictionary<string, ShaderMaterial> Materials = new();
    private static readonly Shader Paint = new() { Code = """
        shader_type canvas_item;
        uniform vec3 shade;
        uniform vec3 body_color;
        uniform vec3 sun;
        uniform float weight;
        uniform bool separate_club=false;
        uniform bool separate_staff=false;
        uniform float gauze=0.;
        uniform float drape_time=0.;
        uniform sampler2D lower_body : source_color, filter_linear, repeat_disable;
        varying vec4 tint;
        void vertex() { tint = COLOR; }

        float lightness(vec3 c) {return dot(c,vec3(.26,.63,.11));}
        vec4 neighbor(sampler2D tex, vec2 uv, vec4 center) {
            vec4 s = texture(tex,uv);
            float difference = abs(lightness(s.rgb)-lightness(center.rgb));
            // Smooth speckling within a plane, keep the edge of a plate or feather.
            return vec4(mix(center.rgb,s.rgb,s.a*(1.0-smoothstep(.045,.19,difference))),s.a);
        }
        void fragment(){
            vec4 src=texture(TEXTURE,UV);
            vec2 d=TEXTURE_PIXEL_SIZE*1.6;
            vec4 l=neighbor(TEXTURE,UV-vec2(d.x,0.),src);
            vec4 r=neighbor(TEXTURE,UV+vec2(d.x,0.),src);
            vec4 t=neighbor(TEXTURE,UV-vec2(0.,d.y),src);
            vec4 b=neighbor(TEXTURE,UV+vec2(0.,d.y),src);
            if(separate_club){
                // The raised pose exposes the uninterrupted coat and both legs.
                // Join at the belt, keeping the planted staff and eye in original space.
                vec2 p=UV*vec2(522.,504.);
                float seam=201.+32.*(1.-smoothstep(113.,184.,p.x));
                float w=smoothstep(seam,seam+12.,p.y)*smoothstep(103.,119.,p.x);
                vec2 q=(p-vec2(6.,-8.))/vec2(523.,520.);
                vec4 coat=texture(lower_body,q);
                src=mix(src,coat,w);
                l=mix(l,texture(lower_body,q-vec2(d.x,0.)),w);
                r=mix(r,texture(lower_body,q+vec2(d.x,0.)),w);
                t=mix(t,texture(lower_body,q-vec2(0.,d.y)),w);
                b=mix(b,texture(lower_body,q+vec2(0.,d.y)),w);
            }
            if(separate_staff){
                vec2 p=UV*vec2(666.,1024.);
                float left=p.y<260.?180.+.50*(p.y-193.):(p.y<370.?218.:246.);
                if(p.y<459. && p.x<left)discard;
                float shaft=167.+.086*(p.y-365.);
                if(p.y>=459. && p.y<973. && abs(p.x-shaft)<16.){
                    if(p.y<628. || p.y>816.)discard;
                    src=texture(TEXTURE,UV+vec2(.042,0.));
                    l=src;r=src;t=src;b=src;
                }
            }
            vec3 c=(src.rgb*2.+l.rgb+r.rgb+t.rgb+b.rgb)/6.;
            float y=lightness(c);
            float steps = floor(y*7.)+smoothstep(.27,.73,fract(y*7.));
            float value=mix(y,steps/7.,.46);
            vec3 dark=mix(shade,body_color,clamp((value-.065)/.37,0.,1.));
            vec3 ramp=mix(dark,sun,clamp((value-.435)/.43,0.,1.));
            // Strong local colours such as the torch and the king's cape survive the wash.
            float chroma=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));
            float wash=weight*(1.-.72*smoothstep(.1,.35,chroma));
            vec3 base=mix(vec3(value),c,1.11);
            vec3 paint=mix(base,ramp,wash)+vec3(.032,.035,.042);
            float edge=1.-min(min(l.a,r.a),min(t.a,b.a));
            paint=mix(paint,shade*.6,edge*.5);
            paint+=vec3(.98,.77,.48)*.145*(1.-min(t.a,l.a))*smoothstep(.17,.48,y);
            if(gauze>.001 && separate_staff){
                // Bind the folds to the neckline and fan them out below the belt.
                vec2 q=UV;
                float hem=smoothstep(.42,.81,q.y);
                float spread=.122+.22*hem+.06*smoothstep(.22,.31,q.y);
                float u=(q.x-.53-.027*hem)/spread;
                float clock=drape_time;
                float drift=.13*sin(9.*q.y-2.*clock)+.05*cos(16.*q.y-1.3*clock);
                float strand=u+drift*(.35+hem);
                float garment=smoothstep(.24,.31,q.y)*(1.-smoothstep(.76,.854,q.y+.026*sin(7.*strand)));
                float book=1.-smoothstep(.89,1.1,length((q-vec2(.669,.416))/vec2(.151,.089)));
                garment*=1.-book;
                float waves=12.*strand+1.6*sin(strand*3.-clock+q.y*7.)+clock*.46;
                float folds=.5+.5*cos(waves);
                float fine=.5+.5*sin(27.*strand+.75*sin(waves)+clock);
                float border=exp(-135.*pow(abs(abs(strand)-.91),2.));
                float embroidery=pow(fine,8.)*pow(folds,3.);
                float light=.105+.18*folds+.16*pow(folds,9.)+.095*embroidery+.24*border;
                vec3 silver=mix(vec3(.48,.52,.82),vec3(.86,.94,1.),folds);
                paint=mix(paint,silver,light*garment*gauze);
            }
            COLOR=vec4(paint,src.a)*tint;
        }
        """ };

    internal static ShaderMaterial For(string name)
    {
        if (Materials.TryGetValue(name, out var material)) return material;
        var (dark, mid, high, weight) = name switch
        {
            "crow" => ("141325", "596487", "bbc5dd", .88f),
            "thief" => ("121625", "44667b", "b7c7c3", .89f),
            "poacher" => ("17222c", "61794e", "ecc486", .77f),
            "scarecrow" => ("281b31", "b17442", "ffe4a2", .7f),
            "bandit" => ("25172c", "955446", "efb684", .8f),
            "bandit_king" => ("25132d", "a0444b", "ffd798", .68f),
            "mercenary" => ("11172b", "3c7880", "ded9bb", .78f),
            "blacksmith" => ("1b192b", "995640", "ffd699", .63f),
            "knight" => ("131d30", "667c94", "f1e7ce", .85f),
            "horse" => ("26172a", "99583e", "f4d29d", .62f),
            "snail" => ("172035", "568570", "f5d18b", .75f),
            "giant" => ("261830", "987056", "ffdda6", .58f),
            "lion" => ("351d31", "bc7136", "ffdf97", .68f),
            "windmill" => ("191929", "80665b", "fddba4", .58f),
            "bag" => ("2c1b25", "ab7944", "f4da91", .62f),
            _ => ("20192a", "86685a", "ffe6ba", .09f)
        };
        material = new ShaderMaterial { Shader = Paint };
        static Vector3 Rgb(string hex)
        {
            var color = new Color(hex);
            return new Vector3(color.R, color.G, color.B);
        }
        material.SetShaderParameter("shade", Rgb(dark));
        material.SetShaderParameter("body_color", Rgb(mid));
        material.SetShaderParameter("sun", Rgb(high));
        material.SetShaderParameter("weight", weight);
        Materials[name] = material;
        return material;
    }
}
