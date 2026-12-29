using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Bone _lionArm,_lionWrist;
    private Bone _mandible,_lionHead,_tailBase,_tailTip;
    private Vector2[] _lionUv=[],_lionVertices=[];
    private int[] _lionIndices=[];
    private byte[] _lionPart=[];
    private static readonly Vector2 LionSize=new(322,280);

    // Duplicate the lip and tail seams. The two sides share bind coordinates,
    // but a swinging tail or an open jaw cannot drag the neighbouring skin.
    private void BuildLionMesh()
    {
        int[] xs=[0,10,14,20,26,32,35,42,50,60,70,80,90,100,110,120,130,140,150,160,170,180,190,200,210,220,230,240,250,258,267,278,290,301,313,322];
        int[] ys=[0,30,48,60,70,80,90,100,110,117,123,128,134,140,150,155,160,170,180,190,195,200,203,206,210,220,230,240,250,260,279];
        var uv=new List<Vector2>();
        var idx=new List<int>();
        var parts=new List<byte>();
        var cache=new Dictionary<(int,int,byte),int>();
        int Vertex(int x,int y,byte part)
        {
            if(cache.TryGetValue((x,y,part),out int n)) return n;
            float split=y switch {
                <=155=>257.5f,160=>258.5f,170=>260,180=>263,190=>266,
                195=>269,200=>273,203=>274.5f,206=>275.5f,210=>277,220=>280,_=>282
            };
            float u=x<250?x:x<=258?250+(x-250)*(split-250)/8:split+(x-258)*(322-split)/64;
            if(y>=195 && x>=80 && x<=110)
            {
                float seam=102-14*S(200,244,y);
                u=x<=100?80+(x-80)*(seam-80)/20:seam+(x-100)*(110-seam)/10;
            }
            float v=y==123?x switch {<=10=>124,14=>124,20=>124,26=>124,32=>121,35=>120,_=>123}:y;
            cache[(x,y,part)]=n=uv.Count;
            uv.Add(new Vector2(u,v)/LionSize);parts.Add(part);
            return n;
        }
        for(int j=0;j<ys.Length-1;j++)
        for(int i=0;i<xs.Length-1;i++)
        {
            int x=xs[i],y=ys[j];
            byte part=(byte)(y>=170 && x>=100 && x<160?3:x>=258 && y>=134?2:x<35 && y>=123 && y<140?1:0);
            int a=Vertex(x,y,part),b=Vertex(xs[i+1],y,part),
                c=Vertex(x,ys[j+1],part),d=Vertex(xs[i+1],ys[j+1],part);
            idx.AddRange([a,b,c,b,d,c]);
        }
        _lionUv=uv.ToArray();_lionVertices=new Vector2[uv.Count];
        _lionIndices=idx.ToArray();_lionPart=parts.ToArray();
    }

    private void RenderLion(Texture2D tex)
    {
        var rect=_body.GetRect();
        for(int i=0;i<_lionUv.Length;i++)
        {
            var uv=_lionUv[i];
            var p=uv*LionSize;
            var q=SampleSkin(uv.Min(new Vector2(.99999f,.99999f)));
            if(_lionPart[i]==3 && _motion=="VillageClaws")
            {
                Vector2 limb=(_lionArm.Map*p).Lerp(_lionWrist.Map*p,S(195,229,p.Y));
                q=q.Lerp(rect.Position+limb,S(170,196,p.Y));
            }
            else if(_lionPart[i]==2)
            {
                var tail=(_tailBase.Map*p).Lerp(_tailTip.Map*p,S(176,224,p.Y));
                q=q.Lerp(rect.Position+tail,S(134,156,p.Y)*(1-S(.08f,.64f,_fall)));
            }
            else if(p.X<60 && p.Y<158 && !_stopped)
            {
                var head=_lionHead.Map*p;
                if(_lionPart[i]==1) head=head.Lerp(_mandible.Map*p,1-S(29,35,p.X));
                q=q.Lerp(rect.Position+head,(1-S(35,60,p.X))*(1-S(134,158,p.Y)));
            }
            _lionVertices[i]=q;
        }
        DrawLionMesh(_skin,tex);
    }

    private void DrawLionMesh(Node2D node,Texture2D tex) =>
        RenderingServer.CanvasItemAddTriangleArray(node.GetCanvasItem(),_lionIndices,
            _lionVertices,_color,_lionUv,texture:tex.GetRid());
}
