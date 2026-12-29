using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Node2D? _flame;
    private ShaderMaterial? _firePaint;
    private static readonly Shader FireShader = new() { Code = """
        shader_type canvas_item;
        render_mode blend_add;
        uniform float phase;
        uniform float thrust;
        varying vec2 local;
        void vertex(){ local=VERTEX; }
        void fragment(){
            float t=TIME+phase;
            float flicker=.88+.09*sin(t*13.)+.06*sin(t*23.4);
            vec2 p=local/60.;
            float lean=mix(.25,1.05,thrust);
            float h=-p.y;
            float height=(1.+.13*sin(10.*t)+.09*sin(17.3*t))*(1.-.14*thrust);
            float y=h/height;
            float wind=.14*sin(7.*y-10.*t)+.063*sin(13.*y-19.*t);
            float x=p.x-h*(lean+wind);
            float rim=1.-smoothstep(.01,.27,abs(x)+.215*y);
            float tongue=1.-smoothstep(.01,.19,abs(x+.17-.12*sin(6.*y-12.*t))+.21*y);
            float fire=(rim+.64*tongue)*smoothstep(-.09,.1,y)*(1.-smoothstep(.69,1.19,y));
            vec2 d=p-vec2(.29*lean,-.30);
            float glow=exp(-2.5*dot(d,d))+.28*exp(-.65*dot(d,d));
            vec3 light=(vec3(.31,.107,.017)*glow+vec3(.89,.45,.09)*fire)*flicker;
            for(int i=0;i<6;i++){
                float seed=float(i);
                float age=fract(t*(.81+.06*seed)+.618*seed);
                vec2 drift=vec2(.24*lean+age*(.48+.17*thrust)+.20*sin(seed*4.+age*7.),-.31-age*(1.1+.15*seed));
                vec2 q=(p-drift)*vec2(1.,.62);
                float spark=(1.-smoothstep(.008,.048,length(q)))*sin(3.14159*age);
                light+=vec3(1.,.56,.13)*spark;
            }
            COLOR=vec4(light,1.);
        }
        """ };

    private void AttachFire(float phase)
    {
        _firePaint=new ShaderMaterial { Shader=FireShader };
        _firePaint.SetShaderParameter("phase",phase);
        var fire=new Node2D { Name="TorchFlame", Material=_firePaint, Visible=false };
        _skin.AddChild(fire);
        fire.Draw+=()=>fire.DrawRect(new Rect2(-136,-164,300,288),Colors.White);
        _flame=fire;
    }

    private void Burn(Texture2D pose,float time)
    {
        if (_flame==null) return;
        bool thrust=pose.ResourcePath.EndsWith("/poacher_torch.png",StringComparison.Ordinal);
        bool held=thrust || pose.ResourcePath.EndsWith("/poacher.png",StringComparison.Ordinal);
        _flame.Visible=held && !_stopped;
        if (!_flame.Visible) return;

        // Sample the actual animated triangle at the lip of each torch.
        Vector2 wick=thrust ? new(21,141) : new(173,108);
        var size=pose.GetSize();
        var grid=wick/size*Cells;
        int i=(int)grid.Y*Side+(int)grid.X;
        float u=grid.X%1,v=grid.Y%1;
        _flame.Position=u+v<=1
            ? _points[i]*(1-u-v)+_points[i+1]*u+_points[i+Side]*v
            : _points[i+Side+1]*(u+v-1)+_points[i+Side]*(1-u)+_points[i+1]*(1-v);
        _firePaint!.SetShaderParameter("thrust",thrust?1f:0f);

        // The original painted tip bends with the rising air. Leave the grip fixed.
        for(int j=0;j<UV.Length;j++)
        {
            var offset=UV[j]*size-wick;
            float rise=-offset.Y;
            if(rise<=3 || offset.X < -35 || offset.X > (thrust?115:62)) continue;
            float h=Mathf.SmoothStep(3,61,rise);
            float wave=Mathf.Sin(time*5.2f-rise*.079f)+.5f*Mathf.Sin(time*8.7f-rise*.14f);
            _points[j]+=new Vector2(9*wave,7*Mathf.Sin(time*5.85f+offset.X*.06f))*h;
        }
    }
}
