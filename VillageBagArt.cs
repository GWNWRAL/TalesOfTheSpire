using Godot;
using MegaCrit.Sts2.Core.Models.Powers;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private VillageKingBag? _bag;
    private Node2D? _thorns;
    private float _rock,_velocity;

    internal void BindBag(VillageKingBag bag)
    {
        _bag=bag;
        _thorns=new Node2D { Name="BagThorns",Visible=false };
        _skin.AddChild(_thorns);
        _thorns.Draw+=DrawThorns;
    }

    private void UpdateThorns()
    {
        var actor=_bag?.Creature;
        _thorns!.Visible=!_stopped && actor is {IsAlive:true} && actor.GetPower<ThornsPower>() is { Amount:>0 };
        if(_thorns.Visible)
        {
            _thorns.Modulate=_body.SelfModulate;
            _thorns.QueueRedraw();
        }
    }

    private void PoseBag(Rect2 rect,float breath,float dt)
    {
        if(_stopped) _rock=_velocity=0;
        for(float left=dt*VillageImpact.Speed;left>0;left-=.008f)
        {
            float step=Mathf.Min(.008f,left);
            _velocity-=step*(196*_rock+7.3f*_velocity);
            _rock=Mathf.Clamp(_rock+step*_velocity,-.26f,.32f);
        }
        float tilt=_rock+.009f*breath;
        float lag=_stopped?0:Mathf.Clamp(-.031f*_velocity+.12f*(_handHit-_torsoHit),-.2f,.2f);
        var basePoint=rect.Position+rect.Size*new Vector2(.48f,.95f);
        var knot=rect.Position+rect.Size*new Vector2(.46f,.40f);
        for(int i=0;i<UV.Length;i++)
        {
            var p=rect.Position+UV[i]*rect.Size;
            float y=UV[i].Y;
            p=p.Lerp(knot+(p-knot).Rotated(lag),1-S(.29f,.48f,y));
            var q=(p-basePoint).Rotated(tilt);
            q.Y*=1-.27f*Mathf.Abs(_rock)-.012f*breath;
            _points[i]=p.Lerp(basePoint+q,1-S(.67f,.938f,y));
        }
    }

    // Sample the same triangles as the cloth so painted vines stay sewn to it.
    private Vector2 Surface(float x,float y)
    {
        return SampleSkin(new Vector2(x/320,y/317));
    }

    private static readonly Vector2[][] Vines=[
        [new(32,270),new(51,243),new(54,208),new(79,189),new(86,166),new(122,141)],
        [new(46,278),new(96,284),new(143,266),new(171,234),new(184,202),new(217,185),new(231,162)],
        [new(184,139),new(223,157),new(234,179),new(254,193),new(251,221),new(268,245),new(261,276)],
        [new(126,273),new(170,281),new(206,272),new(241,267),new(267,245)]
    ];
    private readonly Vector2[] _facet=new Vector2[3];

    private void Facet(Vector2 a,Vector2 b,Vector2 c,Color pigment)
    {
        _facet[0]=a; _facet[1]=b; _facet[2]=c;
        _thorns!.DrawColoredPolygon(_facet,pigment);
    }

    private void DrawThorns()
    {
        // Irregular woody planes lit from the upper left, with no contour stroke.
        Color bark=new("684735"), umber=new("52372c"), amber=new("996843"),
            straw=new("c49968"), honey=new("ae7e52");
        for(int j=0;j<Vines.Length;j++)
        {
            var path=Vines[j];
            var a=Surface(path[0].X,path[0].Y);
            for(int i=1;i<path.Length;i++)
            {
                var b=Surface(path[i].X,path[i].Y);
                var d=(b-a).Normalized();
                var side=d.Orthogonal();
                var light=side.Dot(new Vector2(-.6f,-1))>0?side:-side;
                float width=9+(i+j)%4;
                var mid=a.Lerp(b,.39f+.06f*((i+j)%3));
                _thorns!.DrawLine(a-d*1.5f,b+d*1.5f,(i+j)%2==0?bark:umber,width,true);
                Facet(a+light*width*.47f,b+light*width*.47f,mid-light*1.5f,amber);
                Facet(a+light*width*.4f,mid+light*width*.46f,mid-d*4,honey);
                if(j is 0 or 3 || (j==1 && i%2==1)) side=-side;
                var point=mid+side*(20+(i*7+j)%10)+d*(6+i%3*3);
                var bend=mid+side*10+d*2;
                var left=mid-d*10;
                var right=mid+d*9;
                Facet(left,right,bend,bark);
                Facet(left,bend,point,light==side?honey:amber);
                Facet(bend,right,point,umber);
                Facet(left,mid+side*6,point,light==side?straw:honey);
                a=b;
            }
        }
    }
}
