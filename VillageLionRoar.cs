using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private ColorRect? _roarAir;
    private Texture2D? _mouthPaint;
    private static readonly Shader RoarRefraction=new(){Code="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D scene : hint_screen_texture, repeat_disable, filter_linear;
        uniform float age;
        void fragment(){
            vec2 p=(UV-vec2(1.,.5))*vec2(1.,1.3);
            float d=length(p);
            vec2 dir=p/max(.001,d);
            float mask=smoothstep(.035,.14,d)*(1.-smoothstep(.68,.99,d))
                *smoothstep(.72,.95,-dir.x)*smoothstep(0.,.09,age)*(1.-smoothstep(.49,.78,age));
            float wave=0.;
            for(int i=0;i<3;i++){
                float r=1.72*(age-float(i)*.126);
                float a=(d-r)*15.;
                wave+=a*exp(-a*a*.65);
            }
            vec2 shift=vec2(dir.x,dir.y*.74)*wave*mask*.009;
            shift.y+=mask*.0028*sin(d*40.-age*30.+p.y*12.);
            COLOR=vec4(texture(scene,SCREEN_UV+shift).rgb,mask);
        }
        """};

    private void BindRoarAir()
    {
        _mouthPaint=VillageArt.FindTexture(VillageArt.Root+"monsters/lion_roar.png");
        _roarAir=new ColorRect {Name="LionBreath",Size=new Vector2(278,361),
            MouseFilter=Control.MouseFilterEnum.Ignore, Visible=false,
            Material=new ShaderMaterial {Shader=RoarRefraction}};
        _body.AddChild(_roarAir);
    }

    private void UpdateRoarAir()
    {
        float age=_lionTime-.275f;
        var air=_roarAir!;
        air.Visible=_motion=="VillageRoar" && age>0 && age<.78f && !_stopped;
        if(!air.Visible)return;
        air.Position=_muzzle*new Vector2(11,132)-air.Size*new Vector2(1,.5f);
        ((ShaderMaterial)air.Material).SetShaderParameter("age",age);
    }

    // Map the painted lips, teeth and tongue onto a curved strip between the
    // upper lip and moving mandible. No full-pose sprite is drawn.
    private static readonly Vector2[] UpperLip=[new(3,65),new(8,64),new(15,65),new(23,68),new(31,72),new(39,78),new(46,86),new(50,97)];
    private static readonly Vector2[] LowerLip=[new(8,145),new(13,146),new(19,146),new(26,145),new(35,142),new(43,135),new(49,124),new(51,111)];
    private readonly Vector2[] _lipPoints=new Vector2[16],_lipUvs=new Vector2[16];
    private static readonly int[] LipIndices=Enumerable.Range(0,7).SelectMany(i=>new[]{2*i,2*i+1,2*i+2,2*i+2,2*i+1,2*i+3}).ToArray();
    private static readonly Color[] LipTint=[Colors.White];

    private void DrawMouth(Node2D face)
    {
        if(_mouthPaint==null)return;
        var lower=_lionHead.Map.AffineInverse()*_mandible.Map;
        var size=_mouthPaint.GetSize();
        for(int i=0;i<8;i++)
        {
            float u=i/7f;
            float arc=4*u*(1-u);
            var upper=new Vector2(10+26*u,120+3.2f*arc-u);
            var bottom=new Vector2(13+23*u,125+1.6f*arc-3*u);
            _lipPoints[i*2]=upper;
            _lipPoints[i*2+1]=(lower*bottom).Lerp(bottom,S(.65f,1,u));
            _lipUvs[i*2]=UpperLip[i]/size;
            _lipUvs[i*2+1]=LowerLip[i]/size;
        }
        RenderingServer.CanvasItemAddTriangleArray(face.GetCanvasItem(),LipIndices,_lipPoints,LipTint,_lipUvs,texture:_mouthPaint.GetRid());
    }
}
