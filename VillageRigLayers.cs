using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    // Assign every triangle to one layer only. At seams the two pieces read
    // the same posed vertex, including during a change of attack texture.
    private sealed class Part
    {
        private readonly Node2D _node;
        private readonly int[] _source, _triangles;
        private readonly Vector2[] _uv, _posed;
        private readonly Color[] _tint = [Colors.White];
        private Rid _texture;
        internal Part(Node2D parent,string name,List<int> triangles)
        {
            _source=triangles.Distinct().ToArray();
            var map=new int[UV.Length];
            for(int i=0;i<_source.Length;i++) map[_source[i]]=i;
            _triangles=triangles.Select(i=>map[i]).ToArray();
            _uv=_source.Select(i=>UV[i]).ToArray();
            _posed=new Vector2[_source.Length];
            _node=new Node2D{Name=name,UseParentMaterial=true};
            parent.AddChild(_node);
            _node.Draw+=()=>RenderingServer.CanvasItemAddTriangleArray(
                _node.GetCanvasItem(),_triangles,_posed,_tint,_uv,texture:_texture);
        }

        internal void Render(Texture2D texture,Vector2[] points,Color[] color)
        {
            for(int i=0;i<_source.Length;i++) _posed[i]=points[_source[i]];
            _texture=texture.GetRid();
            _tint[0]=color[0];
            _node.QueueRedraw();
        }
    }

    private readonly List<Part> _layers=[];
    private readonly List<Joint> _joints=[];
    private sealed class Joint(Vector2 pivot,float[] weights,float rate,float amplitude,float kick,float phase)
    {
        internal readonly Vector2 Pivot=pivot;
        internal readonly float[] Weights=weights;
        internal readonly float Rate=rate,Amplitude=amplitude,Kick=kick,Phase=phase;
        internal float Angle,Velocity;
    }

    private void BuildLayers()
    {
        var names=new List<string>{"Body"};
        void Limb(string name,float x,float y,float speed,float amplitude,float kick,Func<float,float,float> weight)
        {
            names.Add(name);
            _joints.Add(new Joint(new(x,y),UV.Select(p=>weight(p.X,p.Y)).ToArray(),speed,amplitude,kick,names.Count*1.32f));
        }
        static float Up(float a,float b,float x)=>Mathf.SmoothStep(a,b,x);
        static float Down(float a,float b,float x)=>1-Up(a,b,x);
        switch(_kind)
        {
            case "goblin":
                Limb("BombArm",.73f,.45f,.80f,.106f,.24f,(x,y)=>Up(.68f,.82f,x)*Up(.4f,.54f,y));
                Limb("DaggerWrist",.34f,.59f,1.52f,.105f,-.22f,(x,y)=>Down(.26f,.39f,x)*Up(.32f,.46f,y)*Down(.64f,.74f,y));
                break;
            case "spearman":
                Limb("Scarf",.64f,.36f,1.76f,.17f,-.26f,(x,y)=>Up(.63f,.81f,x)*Down(.39f,.51f,y));
                Limb("SpearGrip",.4f,.43f,.66f,.084f,-.18f,(x,y)=>Down(.36f,.5f,x)*Up(.25f,.34f,y)*Down(.47f,.61f,y));
                break;
            case "witch":
                Limb("HatTip",.56f,.098f,1.37f,.145f,-.19f,(x,y)=>Up(.54f,.71f,x)*Down(.11f,.17f,y));
                Limb("Skirt",.61f,.48f,1.12f,.072f,.145f,(x,y)=>Up(.56f,.81f,x)*Up(.39f,.6f,y));
                Limb("Spellbook",.63f,.38f,.8f,.045f,-.1f,(x,y)=>Up(.46f,.61f,x)*Up(.27f,.34f,y)*Down(.46f,.54f,y));
                break;
            case "thief": case "bandit": case "knight":
                Limb("CapeHem",.68f,.41f,1.14f,.102f,.18f,(x,y)=>Up(.62f,.84f,x)*Down(.65f,.78f,y));
                Limb("Weapon",.44f,.47f,.81f,.067f,-.18f,(x,y)=>Down(.29f,.43f,x)*Down(.50f,.63f,y));
                break;
            case "mercenary":
                Limb("Shield",.70f,.40f,.79f,.065f,.19f,(x,y)=>Up(.64f,.75f,x)*Down(.55f,.72f,y));
                Limb("Scimitar",.39f,.59f,1.04f,.064f,.19f,(x,y)=>Down(.30f,.43f,x)*Up(.49f,.61f,y));
                break;
            case "poacher":
                Limb("TorchHand",.29f,.37f,1.24f,.095f,-.18f,(x,y)=>Down(.28f,.43f,x)*Down(.41f,.55f,y));
                Limb("Quiver",.63f,.27f,.98f,.059f,.12f,(x,y)=>Up(.59f,.68f,x)*Down(.25f,.4f,y));
                break;
            case "scarecrow":
                foreach(int dir in new[]{-1,1})
                    Limb(dir<0?"LeftStraw":"RightStraw",.5f+dir*.22f,.31f,1.24f,.14f,.23f,
                        (x,y)=>Up(.19f,.36f,(x-.5f)*dir)*Down(.4f,.53f,y));
                Limb("Rags",.5f,.51f,1.7f,.105f,-.18f,(x,y)=>Up(.48f,.69f,y)*Down(.78f,.91f,y));
                break;
            case "giant":
                Limb("Wrist",.75f,.43f,.86f,.056f,-.13f,(x,y)=>Up(.61f,.73f,x)*Up(.42f,.60f,y)*Down(.68f,.78f,y));
                Limb("Fur",.64f,.21f,1.36f,.045f,.075f,(x,y)=>Up(.72f,.87f,x)*Down(.41f,.65f,y));
                break;
            case "horse": case "boar": case "bull": case "lion":
                Limb("Tail",.82f,.39f,1.49f,.13f,.21f,(x,y)=>Up(.82f,.925f,x)*Up(.23f,.40f,y));
                Limb("Ear",.2f,.34f,2.3f,.073f,.15f,(x,y)=>Down(.24f,.35f,x)*Down(.21f,.38f,y));
                break;
            case "snake":
                Limb("Jaw",.30f,.22f,1.43f,.089f,.25f,(x,y)=>Down(.21f,.37f,x)*Up(.13f,.23f,y)*Down(.35f,.47f,y));
                Limb("Coil",.54f,.76f,.59f,.054f,-.12f,(x,y)=>Up(.49f,.68f,x)*Up(.46f,.59f,y)*Down(.77f,.91f,y));
                break;
            case "snail":
                Limb("Feelers",.18f,.52f,1.29f,.124f,.32f,(x,y)=>Down(.17f,.29f,x)*Down(.4f,.57f,y));
                break;
            case "crow":
                Limb("WingTips",.61f,.41f,1,.15f,.18f,(x,y)=>Up(.51f,.86f,x)*Down(.37f,.57f,y));
                Limb("Talons",.45f,.67f,.5f,.12f,-.16f,(x,y)=>Down(.47f,.58f,x)*Up(.69f,.89f,y));
                break;
            case "bag":
                Limb("Knot",.49f,.4f,1.16f,.053f,-.21f,(x,y)=>Down(.24f,.47f,y));break;
            case "haystack": case "large_haystack":
                Limb("LooseStraw",.45f,.46f,1.8f,.045f,.16f,(x,y)=>Down(.14f,.52f,y));break;
            case "blacksmith":
                Limb("Hammer",.56f,.54f,.63f,.031f,.058f,(x,y)=>Up(.39f,.5f,y)*Down(.61f,.72f,y));break;
        }
        // Keep the silhouette responsive while the feet and equipment grips stay planted.
        switch(_kind)
        {
            case "goblin": case "spearman": case "thief": case "bandit": case "poacher":
            case "knight": case "blacksmith": case "mercenary": case "witch": case "scarecrow":
                var neck=_bones.Neck;
                Limb("HeadAndCollar",neck.X,neck.Y,.67f,.038f,-.096f,(x,y)=>
                    Down(.095f,.22f,Mathf.Abs(x-neck.X))*Down(neck.Y-.046f,neck.Y+.075f,y));
                Limb("Waist",.51f,.69f,1.22f,.036f,.114f,(x,y)=>
                    Down(.07f,.24f,Mathf.Abs(x-.51f))*Up(.32f,.49f,y)*Down(.61f,.76f,y));
                break;
            case "boar": case "bull": case "horse": case "lion":
                Limb("Brisket",.48f,.55f,1.18f,.034f,-.104f,(x,y)=>
                    Down(.07f,.225f,Mathf.Abs(x-.44f))*Up(.22f,.37f,y)*Down(.54f,.69f,y));
                Limb("Haunch",.76f,.54f,.82f,.049f,.13f,(x,y)=>
                    Up(.55f,.71f,x)*Down(.78f,.91f,x)*Up(.16f,.32f,y)*Down(.5f,.71f,y));
                break;
            case "snail":
                Limb("ShellRim",.62f,.67f,.64f,.025f,-.092f,(x,y)=>Up(.34f,.55f,x)*Down(.58f,.76f,y));
                break;
        }
        var groups=names.Select(_=>new List<int>()).ToArray();
        for(int k=0;k<Indices.Length;k+=3)
        {
            int a=Indices[k],b=Indices[k+1],c=Indices[k+2];
            int id=0;float strongest=.34f;
            for(int j=0;j<_joints.Count;j++)
            {
                var w=_joints[j].Weights;
                float weight=w[a]+w[b]+w[c];
                if(weight>strongest){strongest=weight;id=j+1;}
            }
            groups[id].Add(a);groups[id].Add(b);groups[id].Add(c);
        }
        for(int i=0;i<names.Count;i++)
            if(groups[i].Count>0)_layers.Add(new Part(_skin,names[i],groups[i]));
    }

    private void PoseLayers(Texture2D tex,Vector2 size,float time,float pace,float dt,float glance)
    {
        // Damped angular springs allow loose cloth to overshoot, then settle.
        bool idle=tex.ResourcePath.EndsWith("/"+_kind+".png",StringComparison.Ordinal);
        foreach(var joint in _joints)
        {
            float cycle=time*joint.Rate-joint.Phase;
            float wave=.72f*Mathf.Sin(cycle)+.28f*Mathf.Sin(1.89f*cycle)+.45f*glance;
            float target=(wave*joint.Amplitude*pace+joint.Kick*(_swing-.38f*_impulse+_emphasis+.34f*_torsoHit-.9f*_handHit))*(idle?1:.22f);
            float frequency=_kind=="crow"?28:13+joint.Rate*3;
            for(float left=dt;left>0;left-=.008f)
            {
                float step=Mathf.Min(left,.008f);
                joint.Velocity+=step*frequency*((target-joint.Angle)*frequency-1.34f*joint.Velocity);
                joint.Angle+=step*joint.Velocity;
            }
            if(_stopped || Mathf.Abs(joint.Angle)<.00015f)continue;
            float sin=Mathf.Sin(joint.Angle),cos=Mathf.Cos(joint.Angle)-1;
            for(int i=0;i<UV.Length;i++)
            {
                float w=joint.Weights[i];
                if(w==0)continue;
                var p=(UV[i]-joint.Pivot)*size;
                _points[i]+=new Vector2(p.X*cos-p.Y*sin,p.X*sin+p.Y*cos)*w;
            }
        }
    }
}
