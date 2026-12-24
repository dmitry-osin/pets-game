using Godot;
using Pets.Rules;
using System;

namespace Pets;

// Small garden silhouettes for the placement view. Neither wings nor flowers own input.
internal sealed class GardenGuests
{
    private readonly Node3D[] _guests;
    private readonly Node3D[] _wings;
    private readonly long[] _owners;
    private readonly Vector3 _tree;
    private readonly ToySets _toys;
    private long _temporary;

    internal GardenGuests(Node3D root,Vector3 tree,LifeState life)
    {
        _tree=tree;
        _toys=new(root);
        int count=(int)Math.Min(8,life.Story.Generation-1);
        _guests=new Node3D[count];
        _owners=new long[count];
        _wings=new Node3D[2*count];
        for(int i=0;i<count;i++)
        {
            var actor=new Node3D { Name="GardenGuest"+i,Visible=false };
            root.AddChild(actor);
            _guests[i]=actor;
            _toys.Orb(actor,"ffe3a2",Vector3.Zero,new(.108f,.34f,.13f));
            _toys.Orb(actor,"fff0a8",new(0,.15f,0),Vector3.One*.2f);
            for(int j=0;j<2;j++)
            {
                float side=j==0 ? -1 : 1;
                _toys.Orb(actor,"532b34",new(side*.045f,.16f,.086f),Vector3.One*.042f);
                _toys.Orb(actor,"88ba44",new(side*.07f,.27f,0),new(.114f,.07f,.065f));
                var wing=new Node3D();
                _wings[2*i+j]=wing;
                actor.AddChild(wing);
                for(int l=0;l<2;l++)
                {
                    float y=l==0 ? .119f : -.104f;
                    _toys.Orb(wing,"fff3cc",new(side*.19f,y,0),new(.44f,.24f,.078f)).Rotation=new(0,0,side*(l==0?.58f:-.44f));
                    _toys.Orb(wing,"fff8e4",new(side*.24f,y*1.14f,.041f),Vector3.One*.075f);
                }
            }
            Paint(i,i+1,life.Rewards!);
        }
    }

    private void Paint(int i,long owner,RewardLedger book)
    {
        _owners[i]=owner;
        var tint=new Color(PersonalFlower.ColorFor(book.Grants[owner-1].Color));
        var mat=new StandardMaterial3D { AlbedoColor=tint };
        for(int j=0;j<2;j++)
            for(int k=0;k<4;k+=2) _wings[i*2+j].GetChild<MeshInstance3D>(k).MaterialOverride=mat;
    }

    internal void Update(bool show,float t,LifeState life,long visitor,Vector3 destination,float approach)
    {
        if(visitor>_guests.Length && visitor!=life.Story.Generation && visitor!=_temporary)
        {
            _temporary=visitor;
            Paint(0,visitor,life.Rewards!);
        }
        else if(_temporary!=0 && visitor!=_temporary)
        {
            Paint(0,1,life.Rewards!);
            _temporary=0;
        }
        for(int i=0;i<_guests.Length;i++)
        {
            var a=_guests[i];
            a.Visible=show;
            if(!show) continue;
            float age=t*(1+i*.074f)+i;
            var at=_tree+new Vector3((i-3.5f)*1.32f+.4f*Mathf.Cos(age),1.08f+.32f*Mathf.Sin(age),.79f+.46f*Mathf.Cos(age*1.2f));
            a.Position=visitor==_owners[i] ? at.Lerp(destination,approach) : at;
            a.Rotation=new(-.38f,0,.2f*Mathf.Sin(age));
            float swing=.88f*Mathf.Sin(10*age);
            _wings[i*2].Rotation=new(0,swing,0);
            _wings[i*2+1].Rotation=new(0,-swing,0);
        }
    }
}
