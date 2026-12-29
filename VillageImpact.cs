using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace VillageAct;

internal static class VillageImpact
{
    internal static float Speed=>SaveManager.Instance.PrefsSave.FastMode switch {
        FastModeType.Fast=>2, FastModeType.Instant=>12, _=>1
    };

    internal static async Task Shot(Creature shooter,IReadOnlyList<Creature> targets,int round)
    {
        if(Speed>2 || shooter.GetCreatureNode() is not { } gun ||
           NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        await VillageMonsterArt.Fire(shooter);
        var origin=gun.VfxSpawnPosition+new Vector2(-117,-71);
        foreach(var target in targets)
        {
            if(!target.IsAlive || target.GetCreatureNode() is not { } actor) continue;
            var fx=new Node2D { Name="LeadStrike" };
            layer.AddChild(fx);
            fx.GlobalPosition=actor.VfxSpawnPosition+new Vector2(round==0?24:-14,round==0?-25:22);
            var start=fx.ToLocal(origin);
            float time=0;
            fx.Draw+=()=>{
                if(time<.085f)
                {
                    float u=time/.085f;
                    var p=start*(1-u);
                    var q=start*(1-Mathf.Max(0,u-.27f));
                    fx.DrawLine(p,q,new Color("ffba595a"),9,true);
                    fx.DrawLine(p,q,new Color("fff1c4"),2,true);
                    return;
                }
                float t=(time-.085f)/.33f;
                float a=1-t;
                for(int i=0;i<7;i++)
                {
                    var p=Vector2.FromAngle(i*2.4f)*43*t+Vector2.Up*59*t;
                    fx.DrawCircle(p,12+21*t,new Color(.42f,.35f,.32f,.22f*a));
                }
                fx.DrawArc(Vector2.Zero,8+64*Mathf.Sqrt(t),0,Mathf.Tau,42,new Color(1,.8f,.49f,a*a),4,true);
                for(int i=0;i<17;i++)
                {
                    var d=Vector2.FromAngle(i*2.4f+round);
                    var p=d*(14+(i%6*17+28)*Mathf.Sqrt(t))+Vector2.Down*64*t*t;
                    fx.DrawLine(p,p+d*(8+37*a),new Color(1,.54f+i%3*.2f,.29f,a),2+i%4,true);
                }
                if(t<.38f) fx.DrawCircle(Vector2.Zero,31*(1-t/.38f),new Color(1,.95f,.74f,a));
            };
            var tween=fx.CreateTween().SetSpeedScale(Speed);
            tween.TweenMethod(Callable.From<float>(s=>{time=s;fx.QueueRedraw();}),0f,.415f,.415);
            tween.TweenCallback(Callable.From(fx.QueueFree));
        }
        await Cmd.CustomScaledWait(.043f,.085f);
    }
}
