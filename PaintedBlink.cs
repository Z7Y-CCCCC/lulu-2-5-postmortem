using System.Drawing.Imaging;

namespace LuluPet;

// A blink is a registration between the two original eye paintings. Match the upper and
// lower lash heights first, then mix their colours. Never cross-dissolve two full faces.
internal sealed class PaintedBlink : IDisposable
{
    private const int Steps=12;
    private readonly Rectangle area = new(177,97,44,21);
    private readonly Bitmap[] levels = new Bitmap[Steps];
    internal PaintedBlink(Bitmap open, Bitmap closed)
    {
        for(int level=1;level<=Steps;level++)
        {
            float q=level/(float)Steps;
            var patch=levels[level-1]=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppArgb);
            foreach(var (ox,oy,cx,cy) in new[]{(189.4f,107.3f,189.5f,110f),(209.7f,108.1f,208.3f,111f)})
            for(int j=0;j<area.Height;j++)
            for(int i=0;i<area.Width;i++)
            {
                int x=i+area.X,y=j+area.Y;
                float u=(x-ox)/8.6f, v=(y-oy)/7.1f;
                float opacity=Math.Clamp((1f-u*u-v*v)*4f,0f,1f);
                if(opacity<=0)continue;
                // Stable outer border; an increasingly narrow band carries the iris down to the lash.
                float arch=MathF.Max(.20f,1-u*u),top=-4.4f*arch, bottom=4.5f*arch;
                float line=1.45f+.5f*arch, upper=line-.72f*arch, lower=line+.68f*arch;
                float dt=top+(upper-top)*q,db=bottom+(lower-bottom)*q;
                float rel=y-oy;
                float Map(float a,float b)=>rel<dt
                    ? -7.3f+(rel+7.3f)*(a+7.3f)/(dt+7.3f)
                    : rel<db ? a+(rel-dt)*(b-a)/(db-dt)
                    : b+(rel-db)*(7.3f-b)/(7.3f-db);
                var a=Sample(open,x,oy+Map(top,bottom));
                var b=Sample(closed,x-ox+cx,cy+Map(upper,lower)-line);
                // Favour the artist's final lash only late in the sweep.
                float mix=q*q*(3-2*q);
                int L(int c,int d)=>(int)Math.Clamp(MathF.Round(c+(d-c)*mix),0,255);
                patch.SetPixel(i,j,Color.FromArgb((int)(255*opacity),L(a.R,b.R),L(a.G,b.G),L(a.B,b.B)));
            }
        }
    }
    private static Color Sample(Bitmap src,float x,float y)
    {
        var ix=(int)MathF.Floor(x);var iy=(int)MathF.Floor(y);float ax=x-ix,ay=y-iy;
        var a=src.GetPixel(ix,iy);var b=src.GetPixel(ix+1,iy);var c=src.GetPixel(ix,iy+1);var d=src.GetPixel(ix+1,iy+1);
        int L(int p,int q,int r,int s)=>(int)MathF.Round((p+(q-p)*ax)*(1-ay)+(r+(s-r)*ax)*ay);
        return Color.FromArgb(L(a.R,b.R,c.R,d.R),L(a.G,b.G,c.G,d.G),L(a.B,b.B,c.B,d.B));
    }
    internal void Draw(Graphics g,float closure)
    {
        int level=(int)MathF.Round(Math.Clamp(closure,0,1)*Steps);
        if(level>0)g.DrawImage(levels[level-1],area,new Rectangle(0,0,area.Width,area.Height),GraphicsUnit.Pixel);
    }
    public void Dispose(){foreach(var p in levels)p.Dispose();}
}
