using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace LuluPet;

// Render every supported standing interaction through the very same original outfit.
// No gesture has a scale channel. Only the upper body yields; the feet remain original pixels.
internal sealed class StandingDoll : IDisposable
{
    private static readonly Vector2 Neck=new(193,123);
    private readonly StandingArt art;
    private readonly MeshDeformer raster=new();
    private readonly Patch upper,collar;

    private sealed class Patch(MeshTexture texture,int cols,int rows)
    {
        internal readonly MeshTexture Texture=texture;
        internal readonly int Cols=cols,Rows=rows;
        internal readonly Vector2[,] Grid=new Vector2[cols+1,rows+1];
        internal void Draw(Graphics g, MeshDeformer painter, Warp warp)
        {
            for(int y=0;y<=Rows;y++)for(int x=0;x<=Cols;x++)
            {
                var pt=new Vector2(Texture.Origin.X+x*(Texture.Width-1f)/Cols, Texture.Origin.Y+y*(Texture.Height-1f)/Rows);
                Grid[x,y]=warp.At(pt);
            }
            painter.DrawQuadGrid(g,Texture,Grid,Cols,Rows);
        }
    }
    private readonly struct Warp
    {
        internal readonly float Angle;
        internal readonly Vector2 Offset;
        private readonly float hip,bodyDip,hair,headSin,headCos,shrugL,shrugR;
        internal Warp(RigPose p)
        {
            float lift=StandingSleeve.Ease((Math.Max(Math.Abs(p.LeftArm),Math.Abs(p.RightArm))-60f)/84f);
            Angle=Math.Clamp(p.Tilt*.65f+p.Lean*.14f,-12,12);
            float rad=Angle*MathF.PI/180;headSin=MathF.Sin(rad);headCos=MathF.Cos(rad);
            hip=Math.Clamp(p.HipX-2,-16,16);
            shrugL=8f*StandingSleeve.Ease((-p.LeftArm-85f)/69f);
            shrugR=8f*StandingSleeve.Ease((p.RightArm-85f)/69f);
            bodyDip=Math.Clamp(p.Dip*.30f,-2f,3.2f);
            Offset=new(p.Look*1.65f+hip*.28f-p.Lean*.36f,
                63*p.TorsoFold+bodyDip-2.5f*lift);
            hair=Math.Clamp(p.Hair*.36f-p.Lean*.18f,-5,5);
        }
        internal Vector2 At(Vector2 pt)
        {
            float head=StandingSleeve.Ease((153f-pt.Y)/29f);
            float upper=StandingSleeve.Ease((198f-pt.Y)/65f);
            Vector2 v=pt-Neck;
            var rot=new Vector2(v.X*headCos-v.Y*headSin-v.X,v.X*headSin+v.Y*headCos-v.Y);
            float waist=StandingSleeve.Ease((249-pt.Y)/58f)*(1-upper);
            float locks=StandingSleeve.Ease((Math.Abs(pt.X-195)-24)/24)*StandingSleeve.Ease((pt.Y-128)/72);
            // Lift the clavicle *with* its collar and sleeve, while keeping the face and waist untouched.
            float clavicle=StandingSleeve.Ease((pt.Y-122)/16f)*StandingSleeve.Ease((178-pt.Y)/27f);
            float lift=shrugL*StandingSleeve.Ease(1-Math.Abs(pt.X-174)/21f)+shrugR*StandingSleeve.Ease(1-Math.Abs(pt.X-216)/21f);
            return pt+head*rot+upper*Offset+new Vector2(hip*.24f*waist+hair*locks,bodyDip*.3f*waist-clavicle*lift);
        }
    }
    internal static bool Supports(string frame)=>frame is "idle" or "shift" or "wave" or "stretch" or "nod" or "bow" or "pet";
    internal static StandingDoll? Create(IReadOnlyDictionary<string,Bitmap>? frames,bool mist)=>
        StandingArt.TryCreate(frames,mist) is {} art ? new StandingDoll(art) : null;
    private StandingDoll(StandingArt artwork)
    {
        art=artwork;upper=new(art.Upper,16,28);
        var box=new Rectangle(163,121,59,34);
        using var trimmed=art.Collar.Clone(box,PixelFormat.Format32bppPArgb);
        collar=new(new MeshTexture(trimmed,box.Location),10,7);
    }
    internal SpriteFramePlacement Draw(Graphics g,Pose frame,float factor)
    {
        var p=frame.Rig; var warp=new Warp(p);
        var state=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.ScaleTransform(factor,factor);
            // Legacy built-in neutral art is placed 2 logical pixels right of its 195px anchor.
            g.TranslateTransform(2,0);
            var feet=new Rectangle(0,StandingArt.Divide,384,384-StandingArt.Divide);
            g.DrawImage(art.Body,feet,feet,GraphicsUnit.Pixel);
            upper.Draw(g,raster,warp);
            art.Left.Draw(g,raster,warp.At(art.ShoulderL),p.LeftArm-p.Lean*.32f,p.LeftBend,p.WristL);
            art.Right.Draw(g,raster,warp.At(art.ShoulderR),p.RightArm-p.Lean*.32f,p.RightBend,p.WristR);
            collar.Draw(g,raster,warp);
            g.TranslateTransform(Neck.X+warp.Offset.X,Neck.Y+warp.Offset.Y);
            g.RotateTransform(warp.Angle);g.TranslateTransform(-Neck.X,-Neck.Y);
            art.Eyes.Draw(g,p.Blink);
        }
        finally{g.Restore(state);}
        return new SpriteFramePlacement(art.Reference,Neck.X,Neck.Y,Neck.X+warp.Offset.X+2,Neck.Y+warp.Offset.Y,
            false,1,warp.Angle,true,0,"idle-0",art.Eyes);
    }
    public void Dispose(){raster.Dispose();art.Dispose();}
}
