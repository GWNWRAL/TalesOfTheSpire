using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace VillageAct;

internal static class VillageEquipmentArt
{
    private static Shader? _flow;
    private const string Flow = """
        shader_type canvas_item;
        uniform int form;
        uniform float beat;
        uniform float clock;
        varying vec4 tint;
        void vertex(){ tint=COLOR; }
        void fragment(){
            vec2 p=UV;
            float ripple=sin(clock*3.2+p.x*9.0-p.y*5.0);
            float fade=1.0;
            {
                float mane=(1.0-smoothstep(.17,.62,p.x))*smoothstep(.05,.28,p.y);
                p.y+=mane*(.019+.024*beat)*ripple;
                p.x+=mane*.014*sin(clock*2.2+p.y*12.0);
                if(form==1){
                    float jaw=smoothstep(.46,.61,p.y)*smoothstep(.61,.84,p.x);
                    p.y-=jaw*beat*.051;
                }else{
                    p.x+=smoothstep(.6,.93,1.0-p.y)*.024*sin(clock*4.0);
                }
                fade=smoothstep(0.0,.16,p.x)*(1.0-smoothstep(.65,.99,p.y));
            }
            vec4 c=texture(TEXTURE,p)*tint;
            c.a*=fade;
            COLOR=c;
        }
        """;

    internal static void Pulse(VillageEquipmentPower power)
    {
        var actor=power.Owner;
        if(!actor.IsAlive || actor.GetCreatureNode()?.Visuals is not { } v || !v.IsInsideTree()) return;
        if(power is VillageHatPower) return;
        int form=power is VillageMantlePower?1:2;
        string key=form==1?"lion":"horse";
        string name="VillageSpirit_"+key;
        if(v.GetNodeOrNull<Sprite2D>(name) is {} old && !old.IsQueuedForDeletion())
        {
            old.SetMeta("pulse",true);
            return;
        }
        if(VillageArt.FindTexture(VillageArt.Root+"monsters/spirit_"+key+".png") is not {} tex) return;
        var mat=new ShaderMaterial { Shader=_flow??=new Shader { Code=Flow } };
        mat.SetShaderParameter("form",form);
        var image=new Sprite2D { Name=name,Texture=tex,Material=mat,Visible=false };
        v.AddChild(image);
        if(form!=0) v.MoveChild(image,0);
        bool party=actor.CombatState?.PlayerCreatures.Count()>1;
        float age=0,elapsed=0,dual=0;
        image.CreateTween().SetLoops().TweenMethod(Callable.From<float>(_=>{
            if(!actor.IsAlive || !actor.Powers.Contains(power)) { image.QueueFree();return; }
            if(image.HasMeta("pulse")){elapsed=0;image.RemoveMeta("pulse");}
            float dt=Mathf.Min(.06f,(float)image.GetProcessDeltaTime());
            age+=dt;elapsed+=dt*VillageImpact.Speed;
            float pulse=Mathf.Sin(Mathf.Pi*Mathf.Min(1,elapsed/.65f));
            float appear=Mathf.SmoothStep(0,.36f,age);
            float t=age+form*2.4f;
            image.Visible=true;
            mat.SetShaderParameter("clock",t);
            mat.SetShaderParameter("beat",pulse);
            bool lion=form==1;
            dual=Mathf.MoveToward(dual,actor.HasPower<VillageMantlePower>() && actor.HasPower<VillageSaddlePower>() ? 1:0,dt*3);
            float size=(party?165:296)*(1-.18f*dual);
            float wave=Mathf.Sin(2.1f*t);
            image.Position=new Vector2((party?-49:-140)+(lion?52:-75)*dual+5*wave+12*pulse,
                (party?-238:-263)+(lion?-66:86)*dual+8*Mathf.Sin(t*1.6f)-19*pulse+66*(1-appear));
            image.Scale=Vector2.One*size/tex.GetWidth()*(.94f+.06f*appear+.055f*pulse);
            image.Rotation=.038f*wave-(lion?.104f:.19f)*pulse;
            image.Modulate=new Color(1+.26f*pulse,1+.21f*pulse,1+.14f*pulse,appear*((party?.47f:.68f)+.22f*pulse));
        }),0f,1f,60);
    }
}
