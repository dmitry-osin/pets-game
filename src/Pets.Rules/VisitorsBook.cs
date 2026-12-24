using System;
using System.Linq;

namespace Pets.Rules;

public enum VisitKind { None, New, Invited }

// Generation is the local key within this profile. A branch number of zero means the wide view.
public sealed record VisitorsBook(long[] Hearts, long Guest = 0, VisitKind Reason = VisitKind.None,
    bool Garden = false, int Branch = 0, long Focus = 0, long Reading = 0)
{
    public bool Equals(VisitorsBook? other) => ReferenceEquals(this,other) || other != null &&
        Hearts.AsSpan().SequenceEqual(other.Hearts) && Guest == other.Guest && Reason == other.Reason &&
        Garden == other.Garden && Branch == other.Branch && Focus == other.Focus && Reading == other.Reading;

    public override int GetHashCode() => HashCode.Combine(Guest,Reason,Garden,Branch,Focus,Reading);

    public static VisitorsBook For(LifeState life) => life.Visitors ??
        new(Enumerable.Range(1,(int)Math.Min(8,life.Story.Generation-1)).Select(i=>(long)i).ToArray());

    public static int BranchOf(long owner) => checked((int)((owner-1)/8+1));

    internal bool Valid(LifeState life)
    {
        long count = life.Story.Generation-1;
        bool Owner(long id) => id>0 && id<=count;
        return Hearts is { Length:<=8 } && Hearts.All(Owner) && Hearts.Distinct().Count()==Hearts.Length &&
            Enum.IsDefined(Reason) && (Reason==VisitKind.None ? Guest==0 : Owner(Guest) && !Hearts.Contains(Guest)) &&
            (Reason!=VisitKind.New || Guest==count && life.Egg!=null) &&
            (!Garden || life.Phase==LifePhase.Nest && count>0) &&
            (Branch==0 || Branch>0 && (Branch-1L)*8<count) &&
            (Focus==0 || Owner(Focus) && (Branch==0 || BranchOf(Focus)==Branch)) &&
            (Reading==0 || Owner(Reading) && Reading==Focus) &&
            (life.Phase==LifePhase.Living || Garden || Branch==0 && Focus==0 && Reading==0);
    }

    public VisitorsBook Completed(long owner)
    {
        var next = Leave() with { Guest=0, Reason=VisitKind.None };
        return owner<=8 ? next with { Hearts=[..Hearts,owner] } :
            next with { Guest=owner, Reason=VisitKind.New };
    }

    public VisitorsBook Invite(long owner)
    {
        var focus = this with { Focus=owner, Reading=0 };
        if (Hearts.Contains(owner)) return focus with { Guest=0, Reason=VisitKind.None };
        return Guest==owner ? focus : focus with { Guest=owner, Reason=VisitKind.Invited };
    }

    public VisitorsBook Heart(long owner, long replace=0)
    {
        if (Hearts.Contains(owner))
        {
            var nextBook=this with { Hearts=Hearts.Where(x=>x!=owner).ToArray() };
            return Reading==owner ? nextBook.Invite(owner) with { Reading=owner } : nextBook;
        }
        if (Hearts.Length==8 && !Hearts.Contains(replace)) return this;
        var next = Hearts.Length==8 ? Hearts.Select(x=>x==replace ? owner : x).ToArray() : [..Hearts,owner];
        return this with { Hearts=next, Guest=Guest==owner ? 0 : Guest,
            Reason=Guest==owner ? VisitKind.None : Reason };
    }

    public VisitorsBook CloseView() => this with { Garden=false, Focus=0, Reading=0, Branch=0 };

    public VisitorsBook Leave(bool birth=false)
    {
        bool clear = Reason==(birth ? VisitKind.New : VisitKind.Invited);
        return clear ? CloseView() with { Guest=0, Reason=VisitKind.None } : CloseView();
    }
}
