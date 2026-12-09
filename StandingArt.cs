using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace LuluPet;

// The published source intentionally contains no private artwork. Build the standing layers
// from the calibrated, local Rose/Mist cels without modifying or exporting their originals.
internal sealed class StandingArt : IDisposable
{
    internal readonly Bitmap Reference, Body, Collar;
    internal readonly MeshTexture Upper;
    internal readonly StandingSleeve Left, Right;
    internal readonly PaintedBlink Eyes;
    internal readonly Vector2 ShoulderL, ShoulderR;
    internal const int Divide = 266;
    private static Point[] Poly(params int[] xy)
    {
        var p=new Point[xy.Length/2];for(int i=0;i<p.Length;i++) p[i]=new(xy[i*2],xy[i*2+1]);return p;
    }

    internal static StandingArt? TryCreate(IReadOnlyDictionary<string,Bitmap>? art,bool mist)
    {
        if(art==null || !new[]{"idle-0","idle-2","brake-1","rest-6"}.All(k=>art.TryGetValue(k,out var im)&&im.Size==new Size(384,384)))return null;
        return new StandingArt(art,mist);
    }
    private StandingArt(IReadOnlyDictionary<string,Bitmap> art,bool mist)
    {
        Reference=art["idle-0"]; var donor=art["brake-1"];
        Body=RepairBody(Reference,donor,art["rest-6"],mist);
        using(var up=Body.Clone(new Rectangle(108,46,174,Divide-46+1),PixelFormat.Format32bppPArgb))
            Upper=new MeshTexture(up,new(108,46));
        Collar=new Bitmap(384,384,PixelFormat.Format32bppPArgb);
        // Occlude the sleeve attachment by the actual lace/sailor collar, not a drawn joint.
        using(var g=Graphics.FromImage(Collar))
        using(var mask=new GraphicsPath())
        {
            mask.AddPolygon(mist?Poly(170,132,183,126,202,126,216,132,214,139,203,151,196,147,176,137):
                Poly(169,137,176,131,187,127,205,130,217,133,216,142,209,148,189,149,181,144));
            g.SetClip(mask);g.DrawImageUnscaled(Reference,0,0);
        }
        Eyes=new PaintedBlink(Reference,art["idle-2"]);
        var crop=new Rectangle(107,134,84,82);
        var contour=mist?
            Poly(173,143,180,145,185,152,187,159,186,166,178,170,172,177,168,183,158,193,148,201,141,205,137,209,130,210,128,208,119,209,115,206,111,204,112,198,119,194,129,193,138,194,145,188,153,180,157,172,155,165,156,159,163,150):
            Poly(166,141,172,141,180,148,183,155,179,163,175,171,172,180,169,187,163,195,157,201,150,203,145,201,140,204,133,208,128,208,127,205,122,206,116,207,112,204,110,200,112,196,119,192,130,190,137,189,138,184,145,179,153,175,157,166,160,157,161,148);
        using var shape=Mask(contour);
        using var sleeve=new Bitmap(crop.Width,crop.Height,PixelFormat.Format32bppArgb);
        var selected=new bool[crop.Width,crop.Height];
        for(int y=0;y<crop.Height;y++)for(int x=0;x<crop.Width;x++)
        {
            int sx=crop.X+x,sy=crop.Y+y;var c=donor.GetPixel(sx,sy);
            if(shape.GetPixel(sx,sy).A<30||c.A<15)continue;
            bool fingers=sx<139 && sy>185;
            selected[x,y]=fingers ? c.R>122 && c.R-c.G>10 && c.G>c.B :
                mist ? (c.R>118 && c.G>93 || sy>=163 && sy<=175 && sx>=153 && c.B>64 && c.B>=c.R) :
                 (c.R>83 && c.R-c.G>20 && c.R-c.B>8);
        }
        // Recover the artist's thin ink outline around the selected fabric and fingers, not the
        // adjacent dark twin-tail (which overlaps the fingertips in the source painting).
        for(int y=0;y<crop.Height;y++)for(int x=0;x<crop.Width;x++)
        {
            int sx=crop.X+x,sy=crop.Y+y;float m=shape.GetPixel(sx,sy).A/255f;
            if(m<=0)continue;
            int nearest=100;
            for(int v=-2;v<=2;v++)for(int u=-2;u<=2;u++)
            {
                int px=x+u,py=y+v;
                if(px>=0 && py>=0 && px<crop.Width && py<crop.Height && selected[px,py])nearest=Math.Min(nearest,u*u+v*v);
            }
            float ink=nearest switch{0 or 1=>1,2=>.90f,4=>.42f,_=>0};
            var c=donor.GetPixel(sx,sy);
            if(ink*m>0)sleeve.SetPixel(x,y,Color.FromArgb((int)(c.A*m*ink),c));
        }
        Vector2 root=mist?new(174,147):new(169,145),joint=mist?new(162,176):new(161,174),
            wrist=mist?new(138,199):new(138,196),tip=mist?new(119,203):new(118,200);
        ShoulderL=mist?new(174,139):new(174,141);ShoulderR=mist?new(216,139):new(216,141);
        Left=new StandingSleeve(new MeshTexture(sleeve,crop.Location),root,joint,wrist,tip);
        sleeve.RotateFlip(RotateFlipType.RotateNoneFlipX);
        Vector2 Mirror(Vector2 v)=>new(383-v.X,v.Y);
        Right=new StandingSleeve(new MeshTexture(sleeve,new Point(384-crop.Right,crop.Top)),Mirror(root),Mirror(joint),Mirror(wrist),Mirror(tip));
    }
    private static Bitmap Mask(params Point[][] shapes)
    {
        var im=new Bitmap(384,384,PixelFormat.Format32bppArgb);
        using var g=Graphics.FromImage(im);g.SmoothingMode=SmoothingMode.AntiAlias;
        foreach(var pts in shapes)g.FillPolygon(Brushes.White,pts);
        return im;
    }
    private readonly record struct Row(int Y,float L,float R,float SY,float SL,float SR);
    // The visible body of idle-0 stays where the artist put it. Only the fabric formerly
    // hidden under the clasped arms is borrowed, mapped by collar, waistband and pleat lines.
    private static Bitmap RepairBody(Bitmap original,Bitmap shirt,Bitmap skirt,bool mist)
    {
        var result=original.Clone(new Rectangle(0,0,384,384),PixelFormat.Format32bppArgb);
        var l=mist?Poly(170,134,177,136,187,145,192,157,193,164,187,168,194,185,201,195,209,202,212,210,208,217,197,217,194,205,184,190,177,175,172,167,166,156,165,148):
            Poly(168,137,177,139,185,149,191,161,198,178,202,191,203,200,210,205,212,210,207,217,197,218,193,205,189,198,180,194,175,187,170,164,166,146);
        var r=mist?Poly(213,134,220,136,226,150,226,160,222,167,222,179,220,190,216,200,213,213,209,217,199,217,197,207,204,196,208,183,211,168,211,157):
            Poly(213,137,220,140,224,151,222,165,224,177,225,187,223,194,217,197,215,206,210,216,198,218,196,206,203,196,202,186,205,174,208,161,211,149);
        using var mask=Mask(l,r);
        Row[] torso=mist?
          [new(133,174,216,144,174,213),new(147,177,216,157,176,214),new(162,180,214,173,175,212),new(174,181,212,186,173,211),new(179,180,212,191,173,210)]:
          [new(136,173,216,146,170,213),new(149,177,214,157,177,213),new(162,181,212,173,176,212),new(169,182,212,180,176,211),new(180,179,214,191,172,208)];
        Row[] bottom=mist?
          [new(178,180,212,179,181,212),new(185,175,216,186,177,214),new(199,168,222,200,169,220),new(212,163,227,213,163,226),new(219,159,230,219,160,230)]:
          [new(169,182,212,168,184,212),new(179,178,214,178,180,213),new(191,171,219,191,172,216),new(203,165,224,203,166,221),new(216,161,228,216,162,227),new(220,159,230,220,160,230)];
        for(int y=132;y<222;y++)for(int x=162;x<230;x++)
        {
            float m=mask.GetPixel(x,y).A/255f;if(m<=0)continue;
            bool onSkirt=y>=(mist?178:169);
            var rows=onSkirt?bottom:torso;
            int j=1;while(j<rows.Length-1 && y>rows[j].Y)j++;
            var a=rows[j-1];var b=rows[j];float q=Math.Clamp((float)(y-a.Y)/(b.Y-a.Y),0,1);
            float Mix(float s,float t)=>s+(t-s)*q;
            float left=Mix(a.L,b.L),right=Mix(a.R,b.R);
            float alpha=Math.Clamp(Math.Min(x-left+.55f,right-x+.55f),0,1);
            Color next=Color.Transparent;
            if(alpha>0)
            {
                float u=Math.Clamp((x-left)/(right-left),0,1);
                int sx=(int)MathF.Round(Mix(a.SL,b.SL)*(1-u)+Mix(a.SR,b.SR)*u);
                var c=(onSkirt?skirt:shirt).GetPixel(sx,(int)MathF.Round(Mix(a.SY,b.SY)));
                next=Color.FromArgb((int)(c.A*alpha),c);
            }
            var old=original.GetPixel(x,y);
            var ao=old.A*(1-m);var an=next.A*m;var sum=ao+an;
            int Ch(int a0,int b0)=>(int)Math.Clamp((a0*ao+b0*an)/Math.Max(1,sum),0,255);
            result.SetPixel(x,y,sum<1?Color.Transparent:Color.FromArgb((int)sum,Ch(old.R,next.R),Ch(old.G,next.G),Ch(old.B,next.B)));
        }
        return result;
    }
    public void Dispose(){Eyes.Dispose();Collar.Dispose();Body.Dispose();}
}
