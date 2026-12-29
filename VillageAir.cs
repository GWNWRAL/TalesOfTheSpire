using Godot;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace VillageAct;

internal sealed class VillageAir
{
    private static readonly Shader Lens=new(){Code="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D scene : hint_screen_texture, repeat_disable, filter_linear;
        uniform float phase;
        uniform float strength;
        uniform int mode;
        void fragment(){
            vec2 p=UV*2.-1.;
            float d=length(p);
            vec2 n=p/max(.01,d);
            float a=1.-smoothstep(.53,1.,d);
            vec2 v=vec2(0.);
            if(mode==0){
                // Two diaphanous layers with different drape and wind speeds.
                float y=p.y;
                float x=p.x-.083*sin(4.*y-phase*1.6)-.035*sin(8.*y+phase);
                float width=.47+.21*y+.078*sin(y*3.+phase);
                float edge=abs(x)/max(.24,width);
                float veil=(1.-smoothstep(.82,1.28,edge))*smoothstep(-.98,-.52,y)*(1.-smoothstep(.66,.98,y));
                float fold=x*19.+y*2.7+1.6*sin(3.7*y-phase*1.8)+phase;
                float silk=.5+.5*cos(fold);
                float back=.5+.5*sin(13.*x-3.*y+phase*1.6+.82*sin(fold));
                float shine=.082+.16*pow(silk,4.)+.115*pow(back,6.);
                shine+=.16*exp(-100.*(edge-.94)*(edge-.94));
                vec2 flow=vec2(sin(fold)*3.5+2.*sin(6.*y+phase),cos(fold)*1.2);
                vec4 cloth=textureLod(scene,SCREEN_UV+flow*SCREEN_PIXEL_SIZE*strength,0.);
                vec3 sheen=mix(vec3(.45,.55,.92),vec3(.83,.93,1.),back);
                COLOR=vec4(mix(cloth.rgb,sheen,shine),veil*strength*cloth.a);
            }else if(mode==1){
                // Local coordinates rotate with the sword.
                float r=length(vec2(p.x+.92,p.y*.44));
                v=vec2(-6.,7.)*sin(10.*p.y+3.*r-phase*17.)+n*4.;
                a*=smoothstep(-.98,-.32,p.x);
            }else if(mode==2){
                v=vec2(5.*sin(p.y*13.-phase*24.+p.x*3.),-7.*cos(p.x*9.+phase*17.))+n*5.;
            }else if(mode==3){
                v=n*7.*sin(d*15.-phase*23.)+vec2(2.,-2.);
            }else if(mode==4){
                v=vec2(9.*sin(p.y*24.+phase*68.),3.*sin(p.x*19.+phase*45.));
            }else{
                v=n*11.*sin(d*11.-phase*15.);
            }
            if(mode!=0){
            vec2 offset=v*SCREEN_PIXEL_SIZE*strength*clamp(0.0008/SCREEN_PIXEL_SIZE.y,.55,2.);
            vec4 sampleColor=textureLod(scene,clamp(SCREEN_UV+offset,vec2(.001),vec2(.999)),0.);
            COLOR=vec4(sampleColor.rgb,a*min(strength*4.,1.)*sampleColor.a);
            }
        }
        """};
    private readonly ShaderMaterial _mat=new(){Shader=Lens};
    private readonly ColorRect _rect;
    private readonly BackBufferCopy? _copy;
    internal VillageAir(Node2D parent,string name,int mode,Vector2 size,bool behind=false)
    {
        _mat.SetShaderParameter("mode",mode);
        if(mode==0)
        {
            // Copy after the witch has drawn so her silhouette refracts as well.
            _copy=new BackBufferCopy { CopyMode=BackBufferCopy.CopyModeEnum.Viewport,Visible=false };
            parent.AddChild(_copy);
        }
        _rect=new ColorRect{Name=name,Size=size,Material=_mat,Visible=false,
            ShowBehindParent=behind,MouseFilter=Control.MouseFilterEnum.Ignore};
        parent.AddChild(_rect);
    }
    internal void Set(Vector2 center,float time,float gain,float angle=0)
    {
        bool on=gain>.002f;
        _rect.Visible=on;
        if(_copy!=null)_copy.Visible=on;
        if(!on)return;
        _rect.Rotation=angle;
        _rect.Position=center-(_rect.Size*.5f).Rotated(angle);

        _mat.SetShaderParameter("phase",time);
        _mat.SetShaderParameter("strength",gain);
    }
}

internal sealed partial class VillageRig
{
    private VillageAir? _veil;
    private float _veilAmount;
    private void PhaseAir(Rect2 rect,float dt)
    {
        _beast??=_body.GetParent().GetParent() as NCreature;
        bool phased=!_stopped && _beast?.Entity is {IsAlive:true} c && c.HasPower<IntangiblePower>();
        _veilAmount=Mathf.MoveToward(_veilAmount,phased?.53f:0,dt*7);
        if(_skin.Material is ShaderMaterial fabric)
        {
            fabric.SetShaderParameter("gauze",_veilAmount);
            if(_veilAmount>0)fabric.SetShaderParameter("drape_time",_clock*.61f);
        }
        _veil?.Set(rect.GetCenter(),_clock*.42f,_veilAmount*.28f);
    }
}
