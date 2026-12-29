using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Sprite2D? _strawHat;
    private Texture2D? _uprightHat, _bowedHat;

    private void AttachStrawHat()
    {
        if(VillageArt.FindTexture(VillageArt.Root+"monsters/scarecrow_hat.png") is not {} hat) return;
        _uprightHat=hat;
        _bowedHat=VillageArt.FindTexture(VillageArt.Root+"monsters/scarecrow_hat_bow.png")??hat;
        _strawHat=new Sprite2D {
            Name="StrawHat", Texture=hat,
            SelfModulate=new Color(.96f,.96f,.96f)
        };
        _skin.AddChild(_strawHat);
    }

    private void PoseStrawHat(Texture2D pose)
    {
        bool strike=pose.ResourcePath.EndsWith("_attack.png",StringComparison.Ordinal);
        var center=strike?new Vector2(189,49):new Vector2(141,21);
        var p=center/pose.GetSize();
        var axis=new Vector2(.06f,0);
        var along=SampleSkin(p+axis)-SampleSkin(p-axis);
        var hat=_strawHat!;
        var texture=strike?_bowedHat!:_uprightHat!;
        if(hat.Texture!=texture) hat.Texture=texture;
        hat.Offset=Vector2.Zero;
        hat.Position=SampleSkin(p);
        hat.Rotation=along.Angle()*.74f+(strike?-.20f:-.22f)+.09f*(_headHit-_torsoHit);
        hat.Scale=new Vector2(1,strike?.86f:.81f)*(strike?176:126)/texture.GetWidth();
        hat.Modulate=_body.SelfModulate;
    }
}
