using Godot;
namespace VillageAct;

// Each patch is a separately drawn grid. The UVs never move on the paint.
// Coordinates use a 680 x 340 reference frame, independent of viewport scale.
internal static class VillageWindLayers
{
    internal static void Field(TextureRect stage)
    {
        if (stage.Material is not ShaderMaterial weather) return;
        ShaderMaterial Paint(int id)
        {
            var material=new ShaderMaterial{ Shader=weather.Shader };
            material.SetShaderParameter("wheat",true);
            material.SetShaderParameter("field_layer",id);
            return material;
        }
        var grain=Paint(1);
        var leaves=Paint(2);
        var rows=Paint(3);
        Patch(stage,rows,"SouthPlot",new(182,180,133,26),1.1f,3);
        Patch(stage,rows,"HillPlot",new(273,171,120,16),3.8f,3);
        Patch(stage,rows,"EastPlot",new(401,186,76,16),5.1f,3);
        Patch(stage,rows,"FarPlot",new(357,155,80,12),.3f,3);
        Patch(stage,rows,"NorthPlot",new(533,169,54,19),2.2f,3);
        Patch(stage,leaves,"HedgeWest",new(4,173,160,41),1.5f,2);
        Patch(stage,leaves,"HedgeEast",new(520,174,156,41),4.3f,2);
        Patch(stage,grain,"WestWheat",new(0,108,92,59),.4f,1);
        Patch(stage,grain,"EastWheat",new(588,104,92,71),2.9f,1);
    }

    private static void Patch(TextureRect stage,ShaderMaterial paint,string name,Rect2 region,float phase,int kind)
    {
        const int nx=16, ny=9, stride=nx+1;
        var node=new Node2D{Name=name,Material=paint};
        stage.AddChild(node);
        var texture=stage.Texture.GetRid();
        var uv=new Vector2[stride*(ny+1)];
        var points=new Vector2[uv.Length];
        var colors=new Color[uv.Length];
        var indices=new int[nx*ny*6];
        int k=0;
        for(int y=0;y<=ny;y++)
        for(int x=0;x<=nx;x++)
        {
            int i=y*stride+x;
            float u=(float)x/nx,v=(float)y/ny;
            uv[i]=(region.Position+region.Size*new Vector2(u,v))/new Vector2(680,340);
            float feather=Mathf.Clamp(7*Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v)),0,1);
            colors[i]=new Color(1,1,1,feather);
            if(x==nx||y==ny) continue;
            indices[k++]=i; indices[k++]=i+1; indices[k++]=i+stride;
            indices[k++]=i+1; indices[k++]=i+stride+1; indices[k++]=i+stride;
        }
        float t=0;
        node.Draw+=()=>RenderingServer.CanvasItemAddTriangleArray(node.GetCanvasItem(),indices,points,colors,uv,texture:texture);
        node.CreateTween().SetLoops().TweenMethod(Callable.From<float>(time=>
        {
            t=time+phase;
            for(int y=0;y<=ny;y++)
            for(int x=0;x<=nx;x++)
            {
                int i=y*stride+x;
                float u=(float)x/nx,v=(float)y/ny;
                float wave=Mathf.Sin(t*2-4*u+phase)+.33f*Mathf.Sin(4*t-9*u-4*v);
                Vector2 shift=kind switch
                {
                    1 => new Vector2(3.1f*wave,.96f*wave)*(1-v),
                    2 => new Vector2(1.3f,-.64f)*Mathf.Sin(1.5f*t-13*u+2*v)*(1-v),
                    _ => new Vector2(1.35f,.51f)*(1-v)*Mathf.Sin(2.5f*t-11*u+2*v+phase)
                };
                shift*=colors[i].A;
                points[i]=(uv[i]+shift/new Vector2(680,340))*stage.Size;
            }
            node.QueueRedraw();
        }),0f,Mathf.Tau*10,Mathf.Tau*10);
    }
}
