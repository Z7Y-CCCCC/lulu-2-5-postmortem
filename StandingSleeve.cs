using System.Numerics;

namespace LuluPet;

// One painted sleeve, cuff and hand. A short blend zone bends the original fabric;
// everywhere else the upper arm, forearm and fingers undergo only rigid rotations.
internal sealed class StandingSleeve
{
    private readonly MeshTexture art;
    private readonly Vector2 shoulder, elbow, wrist;
    private readonly float sourceUpper, sourceFore, sourceHand;
    private readonly Vector2[,] nodes, grid;
    private readonly float[,] elbowWeights, wristWeights;
    private readonly int cols, rows;

    internal StandingSleeve(MeshTexture texture, Vector2 root, Vector2 joint, Vector2 cuff, Vector2 finger)
    {
        art = texture; shoulder = root; elbow = joint; wrist = cuff;
        sourceUpper = Angle(elbow - shoulder); sourceFore = Angle(wrist - elbow); sourceHand = Angle(finger - wrist);
        var middleAxis = Vector2.Normalize(Vector2.Normalize(elbow - shoulder) + Vector2.Normalize(wrist - elbow));
        var cuffAxis = Vector2.Normalize(Vector2.Normalize(wrist - elbow) + Vector2.Normalize(finger - wrist));
        cols = Math.Max(4, (art.Width + 3) / 4); rows = Math.Max(4, (art.Height + 3) / 4);
        nodes = new Vector2[cols + 1, rows + 1]; grid = new Vector2[cols + 1, rows + 1];
        elbowWeights = new float[cols + 1, rows + 1]; wristWeights = new float[cols + 1, rows + 1];
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= cols; x++)
        {
            var v = nodes[x,y] = new(art.Origin.X + x*(art.Width-1f)/cols, art.Origin.Y + y*(art.Height-1f)/rows);
            elbowWeights[x,y] = Ease((Vector2.Dot(v-elbow,middleAxis)+5f)/10f);
            wristWeights[x,y] = Ease((Vector2.Dot(v-wrist,cuffAxis)+2.8f)/5.6f);
        }
    }

    private static float Angle(Vector2 v) => MathF.Atan2(v.Y,v.X)*180f/MathF.PI;
    private static float Relative(float degrees) => MathF.IEEERemainder(degrees,360f);
    internal static float Ease(float q) { q=Math.Clamp(q,0,1); return q*q*(3-2*q); }
    private static Vector2 Turn(Vector2 point, Vector2 origin, float degrees) => origin+RigBones.Rotate(point-origin,degrees);

    internal void Draw(Graphics g, MeshDeformer raster, Vector2 at, float upper, float bend, float handBend)
    {
        // Rig convention is angle from down, positive to the viewer's right.
        float turnUpper = Relative(90f-upper-sourceUpper);
        float turnElbow = Relative(-bend-(sourceFore-sourceUpper));
        float turnWrist = Relative(-handBend-(sourceHand-sourceFore));
        float rad = turnUpper*MathF.PI/180f, c=MathF.Cos(rad), s=MathF.Sin(rad);
        for(int y=0;y<=rows;y++)
        for(int x=0;x<=cols;x++)
        {
            var v=nodes[x,y]; float w=wristWeights[x,y], e=elbowWeights[x,y];
            if(w>0) v=Turn(v,wrist,turnWrist*w);
            if(e>0) v=Turn(v,elbow,turnElbow*e);
            v -= shoulder;
            grid[x,y] = at+new Vector2(v.X*c-v.Y*s,v.X*s+v.Y*c);
        }
        raster.DrawQuadGrid(g,art,grid,cols,rows);
    }
}
