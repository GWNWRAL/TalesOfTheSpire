using Godot;
namespace VillageAct;

// Pivots and UVs in pixels of the 309 x 324 king atlas.
internal sealed class VillageKingLayers
{
    private readonly Polygon2D _head, _blade, _cape, _mantle;
    private readonly Node2D _chest;
    private readonly VillageAir _wake;
    internal VillageKingLayers(Node2D skin, Sprite2D actor)
    {
        var origin = new Node2D { Name="KingLayers", Position=actor.GetRect().Position };
        skin.AddChild(origin);
        Polygon2D Part(Node2D parent,string name,Vector2 pivot,params Vector2[] points)
        {
            var layer=new Polygon2D { Name=name,Texture=actor.Texture,UV=points,
                Polygon=points.Select(p=>p-pivot).ToArray(),Position=pivot,Material=skin.Material };
            parent.AddChild(layer);
            return layer;
        }
        _chest=new Node2D{Name="Chest"};
        origin.AddChild(_chest);
        // Dark lining bridges the gap between the free edge of the cloak and the legs.
        origin.AddChild(new Polygon2D {Name="Lining",Color=new Color("3e2728"),
            Polygon=[new(146,99),new(208,109),new(254,281),new(201,273),new(117,200)]});
        origin.MoveChild(origin.GetNode("Lining"),0);
        _cape=Part(_chest,"TrailingCape",new(185,93),new(165,97),new(174,52),new(306,99),
            new(309,312),new(234,312),new(205,249),new(195,192),new(197,153));
        Part(origin,"BootsAndCoat",new(157,276),new(110,195),new(123,135),new(170,132),
            new(197,154),new(197,204),new(218,257),new(239,300),new(215,324),new(81,324));
        Part(_chest,"TunicAndGlove",new(142,120),new(112,119),new(135,65),new(174,73),
            new(195,142),new(195,192),new(169,198),new(161,149),new(118,149));
        _blade=Part(_chest,"SwordArm",new(119,122),new(0,174),new(85,162),new(104,125),
            new(121,100),new(128,126),new(111,181),new(110,211),new(100,208),new(0,305));
        _wake=new VillageAir(_blade,"BladeWake",1,new(238,112),true);
        _head=Part(_chest,"CrownAndMask",new(140,75),new(103,0),new(173,0),new(177,52),
            new(143,94),new(107,115));
        _mantle=Part(_chest,"FurAndClasp",new(143,94),new(107,121),new(117,86),
            new(172,44),new(225,49),new(239,123),new(284,168),new(269,192),
            new(232,183),new(196,161),new(144,99));
    }

    internal void Pose(float time,float breath,float drive,float lag,float? attack,float command,float hit,float recoil,float lagHit)
    {
        _chest.Position=new Vector2(-4*drive,-2.5f*breath+1.8f*drive);
        _head.Rotation=.031f*breath-.106f*drive;
        _blade.Rotation=attack??(.048f*Mathf.Sin(time-.4f)+.28f*drive+command*.76f);
        _chest.Position+=new Vector2(-5*command,-6*command);
        _cape.Rotation=-.045f-.042f*Mathf.Sin(time-.85f)-.085f*lag;
        _mantle.Rotation=-.018f*breath-.04f*lag-.1f*lagHit;
        var pivot=new Vector2(145,145);
        _chest.Rotation=.114f*hit;
        _chest.Position+=pivot-pivot.Rotated(_chest.Rotation);
        _head.Rotation+=.12f*recoil;
        _blade.Rotation-=.26f*lagHit;
        _wake.Set(new(-77,112),attack??0,attack.HasValue?Mathf.Clamp(Mathf.Abs(attack.Value)*1.6f,0,1):0,2.17f);
        _cape.Rotation+=.14f*lagHit;
    }
}
