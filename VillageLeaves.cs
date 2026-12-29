using Godot;

namespace VillageAct;

// One draw node per landscape, using visual-only phases independent of combat RNG.
internal sealed class VillageLeaves
{
    internal readonly Node2D Node = new() { Name="AutumnLeaves" };
    private static readonly Vector2[] Blade = [new(-10,0),new(-4,-4),new(3,-3),new(10,0),new(3,4),new(-4,3)];
    private static readonly Vector2[] Fold = [new(-10,0),new(10,0),new(3,4),new(-4,3)];
    private static readonly Color[] Tones = [new("c0793c"),new("cca34e"),new("99603b"),new("b3532d")];
    private readonly record struct Leaf(Vector2 Center,float Spin,Vector2 Scale,float Fade);
    private readonly Leaf[] _leaves;
    internal VillageLeaves(Node parent,int count)
    {
        _leaves=new Leaf[count];
        Node.Draw += Draw;
        parent.AddChild(Node);
    }

    internal void Fall(float time,Vector2 size)
    {
        for(int i=0;i<_leaves.Length;i++)
        {
            float age=(time*(10+i%7)/120+i*.618034f)%1;
            float wave=age*15+i*5.3f;
            float x=.08f+(i*.38197f%1)*.76f+age*.14f+.035f*Mathf.Sin(wave);
            float y=.035f+age*(.51f+.032f*(i%5))+.013f*Mathf.Cos(wave);
            Set(i,size*new Vector2(x,y),wave,age,.57f+.19f*(i%4));
        }
        Node.QueueRedraw();
    }

    internal void Drift(float time,Vector2 focus,float height,Func<Vector2,Vector2> project,Func<Vector2,float> depth)
    {
        for(int i=0;i<_leaves.Length;i++)
        {
            float age=(time*(12+i%8)/120+i*.743f)%1;
            float wave=age*14+i*2.22f;
            float y=(i*.618034f%1)*2540+age*380;
            y-=2540*Mathf.Floor((y-focus.Y+1270)/2540);
            var pos=new Vector2(focus.X+(i*.42407f%1-.5f)*1930+age*172+36*Mathf.Sin(wave),y);
            float d=depth(pos);
            if(Mathf.Abs(y-focus.Y)>height){_leaves[i]=default;continue;}
            Set(i,project(pos)-new Vector2(0,d*(1-age)*132),wave,age,d*(.46f+.14f*(i%4)));
        }
        Node.QueueRedraw();
    }

    private void Set(int i,Vector2 pos,float wave,float age,float scale)
    {
        float opacity=.83f*Mathf.SmoothStep(0,.14f,Mathf.Min(age,1-age));
        _leaves[i]=new(pos,Mathf.Sin(wave)*1.22f+.35f,
            new Vector2(scale,scale*(.18f+.82f*Mathf.Abs(Mathf.Cos(1.56f*wave)))),opacity);
    }
    private void Draw()
    {
        for(int i=0;i<_leaves.Length;i++)
        {
            var leaf=_leaves[i];
            if(leaf.Fade<.01f)continue;
            Node.DrawSetTransform(leaf.Center,leaf.Spin,leaf.Scale);
            var color=new Color(Tones[i%Tones.Length],leaf.Fade);
            Node.DrawColoredPolygon(Blade,color);
            Node.DrawColoredPolygon(Fold,color.Darkened(.32f));
        }
    }
}