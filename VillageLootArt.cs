using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;

namespace VillageAct;

internal static partial class VillageSpellArt
{
    internal static void Loot(string art,Creature owner,Creature? target)
    {
        if(art=="torch" && target?.Monster is VillageBurnable) return;
        if(owner.GetCreatureNode() is not {} source) return;
        var start=source.VfxSpawnPosition;
        var end=target?.GetCreatureNode()?.VfxSpawnPosition??start;
        var c=art switch {
            "torch" or "tongs" or "hammer" or "fireball"=>Fire,
            "gland"=>new Color("b3f76a"),
            "tonic" or "wind_pearl"=>new Color("84f5d7"),
            "shield" or "ice" or "javelin"=>Ice,
            "dagger" or "scimitar" or "feather"=>new Color("d7ecff"),
            _=>new Color("ffd379")
        };
        Animate("Loot_"+art,end,.61f,(n,t)=>{
            var from=n.ToLocal(start);
            float opacity=Mathf.Sin(Mathf.Pi*t);
            if(art is "fireball" or "ice")
            {
                bool ice=art=="ice";
                if(t<.56f) Missile(n,from,ice,t/.56f,0);
                if(t>.53f) Burst(n,c,(t-.53f)/.47f,ice);
                return;
            }
            if(art is "shield" or "hat" or "wind_pearl" or "gland" or "tonic" or "reload")
            {
                bool guard=art is "shield" or "hat";
                for(int i=0;i<3;i++){
                    float angle=t*4+i*Mathf.Tau/3;
                    Vector2 Orbit(float u){
                        var p=Ray(angle-u*1.85f,65+47*opacity);
                        return guard?p:p*new Vector2(.89f,.35f)+Vector2.Up*(145*t-70+i*12);
                    }
                    Ribbon(n,Orbit,9*opacity,Tint(c,.75f*opacity));
                    Star(n,Orbit(0),angle,14*opacity,Tint(c,opacity));
                }
                return;
            }
            if(art is "lance" or "javelin" or "pistol" or "feather")
            {
                int count=art is "pistol" or "feather"?2:1;
                for(int i=0;i<count;i++){
                    float v=(t-i*.24f)/.48f;
                    if(v<=0 || v>=1) continue;
                    Vector2 Flight(float s){
                        float u=Mathf.Max(0,v-s*.22f);
                        return from*(1-u)+Vector2.Up*(Mathf.Sin(u*Mathf.Pi)*(art=="pistol"?12:59+i*44));
                    }
                    Ribbon(n,Flight,art=="pistol"?7:13,Tint(c,.87f));
                    Star(n,Flight(0),0,14,c);
                }
            }
            if(art is "dagger" or "scimitar" or "claw" or "hammer")
            {
                int count=art=="claw"?3:art=="dagger"?2:1;
                for(int i=0;i<count;i++){
                    float v=(t-.1f*i)/.78f;
                    if(v<=0 || v>=1) continue;
                    Vector2 Cut(float s){
                        float x=Mathf.Clamp(v*2-s,0,1)*2-1;
                        return new Vector2(art=="hammer"?0:x*(art=="dagger" && i==1?-98:98),
                            95*x+36*x*x-30+29*i);
                    }
                    Ribbon(n,Cut,art=="hammer"?39:18,Tint(c,Mathf.Sin(Mathf.Pi*v)));
                }
            }
            float k=(t-.4f)/.6f;
            if(k<=0) return;
            bool flame=art is "torch" or "tongs";
            Halo(n,Vector2.Zero,74,c,1-k);
            for(int i=0;i<12;i++){
                var p=Ray(i*2.4f,(38+i%5*18)*Mathf.Sqrt(k));
                if(flame) p.Y=-Mathf.Abs(p.Y)-56*k;
                n.DrawLine(p*.71f,p,Tint(c,1-k),3,true);
                Star(n,p,i+k,(1-k)*9,Tint(c,1-k));
            }
        });
    }
}
