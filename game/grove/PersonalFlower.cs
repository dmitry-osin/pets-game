using Godot;
using Pets.Rules;

namespace Pets;

internal static class PersonalFlower
{
    internal static string ColorFor(LeafColor color) => color switch
    {
        LeafColor.Spring=>"ffe265", LeafColor.Summer=>"55dfdb", _=>"ff9248"
    };

    internal static Node3D Model(Node3D parent,ToySets t,int item,LeafColor color=LeafColor.Spring)
    {
        var root=new Node3D();
        parent.AddChild(root);
        void Bead(string tint,float x,float y,float z,float size) =>
            t.Orb(root,tint,new(x,y,z),Vector3.One*size);
        if (item==8)
        {
            t.Orb(root,"fff0bf",new(0,.23f,0),new(.33f,.49f,.31f));
            t.Orb(root,"eb5148",new(0,.47f,0),new(.76f,.45f,.73f));
            for(int i=0;i<7;i++)
                Bead("fff8ce",.29f*Mathf.Cos(i*.9f),.59f,.29f*Mathf.Sin(i*.9f),.109f);
            Bead("fff8ce",0,.68f,0,.135f);
        }
        else if(item==7)
        {
            t.Disc(root,"79425d",new(0,.085f,0),new(.49f,.15f,.49f));
            var bulb=t.Orb(root,"ffdf69",new(0,.36f,0),new(.44f,.56f,.44f));
            bulb.Name="Bulb";
            bulb.MaterialOverride=new StandardMaterial3D { AlbedoColor=new("ffcf53"),EmissionEnabled=true,
                Emission=new("ffb73a"),EmissionEnergyMultiplier=.15f };
            for(int i=0;i<4;i++)
                t.Orb(root,"995637",new(.205f*Mathf.Cos(.78f+i*1.57f),.36f,.205f*Mathf.Sin(.78f+i*1.57f)),
                    new(.055f,.53f,.055f));
            t.Orb(root,"27837a",new(0,.63f,0),new(.62f,.22f,.62f));
            Bead("ffa237",0,.78f,0,.17f);
        }
        else
        {
            t.Disc(root,"529346",new(0,.22f,0),new(.066f,.43f,.066f));
            var face=new Node3D { Name="Petals",Position=new(0,.52f,0),Rotation=new(-.65f,0,0) };
            root.AddChild(face);
            for(int side=-1;side<=1;side+=2)
                t.Orb(root,"78bb42",new(.13f*side,.17f,0),new(.38f,.135f,.21f)).Rotation=new(0,0,.56f*side);
            int petals=item==0 ? 5 : 8;
            for(int i=0;i<petals;i++)
            {
                float a=i*Mathf.Tau/petals;
                var dir=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var tint=item==0 ? ColorFor(color) : i%2==0 ? "ac5ddd" : "fb87ce";
                t.Orb(face,tint,dir*.198f,new(item==0?.255f:.16f,.34f,.126f)).Rotation=new(0,0,-a);
                if(item==0)
                {
                    t.Orb(face,"fff9de",dir*.209f+Vector3.Back*.06f,new(.038f,.22f,.026f)).Rotation=new(0,0,-a);
                    t.Orb(face,"fff9de",dir*.282f+Vector3.Back*.057f,Vector3.One*.065f);
                }
            }
            t.Orb(face,"fff4cc",Vector3.Back*.05f,Vector3.One*.267f);
            t.Orb(face,"ffad23",Vector3.Back*.11f,Vector3.One*.196f);
        }
        return root;
    }
}
