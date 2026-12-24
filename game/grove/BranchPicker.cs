using Godot;
using Pets.Rules;

namespace Pets;

// Use the actual tips for both the pointer targets and the close-up camera.
internal sealed class BranchPicker(WonderTree tree)
{
    private readonly Node3D[] _tips = [tree.GetNode<Node3D>("Blossom"),tree.GetNode<Node3D>("Dew"),tree.GetNode<Node3D>("Star")];

    internal Vector3 Tip(BranchChoice branch) => _tips[(int)branch-1].GlobalPosition;

    internal int Hit(Camera3D camera, Vector2 cursor, float radius)
    {
        if (!tree.Lit) return 0;
        for (int i=0; i<_tips.Length; i++)
            if (_tips[i].IsVisibleInTree() && camera.UnprojectPosition(_tips[i].GlobalPosition).DistanceTo(cursor)<radius)
                return i+1;
        return 0;
    }

    internal static void Sprinkle(Control c, BranchChoice branch, Vector2 center, float radius, float age, float unit, float reveal=0)
    {
        float burst=Mathf.SmoothStep(2,5,reveal)*(1-Mathf.SmoothStep(7,9,reveal));
        if (branch==BranchChoice.Star && burst>0)
        {
            float sweep=Mathf.SmoothStep(2,8,reveal);
            for (int j=0;j<28;j++)
            {
                float t=1-j/28f;
                var arc=Vector2.Left.Rotated(Mathf.Pi*(sweep-(1-t)*.41f));
                var p=center+arc*radius*(.89f+.06f*Mathf.Sin(j*2.7f));
                c.DrawCircle(p,(2+9*t)*unit*burst,new Color(1,.83f,.21f,t),true,-1,true);
            }
        }
        for (int i=0;i<12;i++)
        {
            float a = i*Mathf.Tau/12 + age*.54f;
            float t = .5f+.5f*Mathf.Sin(3*age+i*4.7f);
            var p = center + Vector2.Up.Rotated(a)*radius*(.89f+.21f*t);
            float r = unit*(3+6*t);
            if (branch==BranchChoice.Blossom)
            {
                r*=1+burst*1.62f;
                p+=Vector2.Down*(28*unit*burst*Mathf.Sin(i+age*2));
            }
            if (branch==BranchChoice.Blossom)
            {
                for (int j=0;j<5;j++)
                    c.DrawCircle(p+Vector2.Up.Rotated(j*Mathf.Tau/5+a)*r*.61f,r*.52f,new("ff9ebf"),true,-1,true);
                c.DrawCircle(p,r*.45f,new("ffdf68"),true,-1,true);
            }
            else if (branch==BranchChoice.Dew)
            {
                var leaf=Vector2.Up.Rotated(a+.42f*Mathf.Sin(age*2+i));
                c.DrawLine(p-leaf*r*1.2f,p+leaf*r*1.2f,new("97d33e"),r,true);
                p+=Vector2.Down*r*(1+4*burst);
                if (burst>0)
                {
                    c.DrawLine(p-Vector2.Up*r*2,p+Vector2.Up*r*2,Colors.White,unit*3*burst,true);
                    c.DrawLine(p-Vector2.Left*r*2,p+Vector2.Left*r*2,Colors.White,unit*3*burst,true);
                }
                c.DrawCircle(p,r,new("87ecfd"),true,-1,true);
                c.DrawCircle(p+new Vector2(-.28f,-.3f)*r,r*.41f,Colors.White,true,-1,true);
            }
            else
            {
                c.DrawLine(p-Vector2.Up*r*1.6f,p+Vector2.Up*r*1.6f,new("ffdf64"),r*.6f,true);
                c.DrawLine(p-Vector2.Left*r,p+Vector2.Left*r,new("fff8ae"),r*.46f,true);
                c.DrawCircle(p,r*.45f,Colors.White,true,-1,true);
            }
        }
    }
}
