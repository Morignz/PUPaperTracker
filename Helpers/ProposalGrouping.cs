using PUPaperTracker.Models;

namespace PUPaperTracker.Helpers;

// One place for the consolidated group identity used by the student and adviser workflows.
// Two proposals belong to the same group when:
//   A. they have exactly the same set of student members (order does not matter), or
//   B. they have the same submitting student (including solo proposals).
// Grouping never merges proposal records. Each proposal keeps its own status, history and results.
public static class ProposalGrouping
{
    public const int MaxGroupProposals = 3;
    public const int RequiredRejections = 3;

    public const string GroupLockedMessage =
        "Your group already has an approved proposal. Further editing and resubmission are no longer available.";

    public const string ApprovedProposalMessage =
        "Your proposal has been approved! Your group's proposal has been approved by the Faculty. The approved title is now final. Further editing and resubmission are disabled for this group.";

    public static IEnumerable<int> MemberIds(Proposal proposal) =>
        proposal.CoAuthors.Select(c => c.Id).Append(proposal.StudentId).Distinct();

    public static string MemberSignature(IEnumerable<int> memberIds) =>
        string.Join(",", memberIds.Distinct().OrderBy(id => id));

    public static string MemberSignature(IEnumerable<User> users) =>
        MemberSignature(users.Select(user => user.Id));

    public static string MemberSignature(Proposal proposal) =>
        MemberSignature(MemberIds(proposal));

    public static bool SameGroup(Proposal a, Proposal b) =>
        a.StudentId == b.StudentId
        || MemberSignature(a) == MemberSignature(b);

    // Groups a list of proposals using a union-find so the "same member set" and "same submitter"
    // rules can connect proposals without ever combining the underlying records.
    public static List<List<Proposal>> BuildGroups(IEnumerable<Proposal> proposals)
    {
        var list = proposals.ToList();
        if (list.Count == 0) return new List<List<Proposal>>();

        var parent = Enumerable.Range(0, list.Count).ToArray();

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int x, int y)
        {
            var rx = Find(x);
            var ry = Find(y);
            if (rx != ry) parent[ry] = rx;
        }

        // Condition A: exact same set of student members, order ignored.
        foreach (var sameMembers in list.Select((p, i) => (p, i)).GroupBy(x => MemberSignature(x.p)))
        {
            var first = sameMembers.First().i;
            foreach (var item in sameMembers.Skip(1)) Union(first, item.i);
        }

        // Condition B: same individual submitting student (also covers solo proposals).
        foreach (var sameSubmitter in list.Select((p, i) => (p, i)).GroupBy(x => x.p.StudentId))
        {
            var first = sameSubmitter.First().i;
            foreach (var item in sameSubmitter.Skip(1)) Union(first, item.i);
        }

        return list.Select((proposal, index) => (proposal, root: Find(index)))
            .GroupBy(x => x.root)
            .Select(group => group.Select(x => x.proposal).OrderByDescending(p => p.SubmittedAt).ToList())
            .ToList();
    }

    // The full group that a proposal with these members and this submitting student joins.
    public static List<Proposal> GroupForSubmission(IEnumerable<Proposal> all, IEnumerable<int> memberIds, int submitterId)
    {
        var list = all.ToList();
        var signature = MemberSignature(memberIds);
        var seedIds = list
            .Where(p => p.StudentId == submitterId || MemberSignature(p) == signature)
            .Select(p => p.Id)
            .ToHashSet();
        if (seedIds.Count == 0) return new List<Proposal>();

        return BuildGroups(list)
            .Where(group => group.Any(p => seedIds.Contains(p.Id)))
            .SelectMany(group => group)
            .ToList();
    }

    // The full group of one existing proposal.
    public static List<Proposal> GroupForProposal(IEnumerable<Proposal> all, Proposal target)
    {
        var groups = BuildGroups(all);
        return groups.FirstOrDefault(group => group.Any(p => p.Id == target.Id))
            ?? new List<Proposal> { target };
    }

    // Only an actual adviser rejection decision counts. Approved and revision-requested
    // proposals are separate workflow states and never count as rejections.
    public static bool IsAdviserRejection(Proposal proposal) =>
        proposal.AdviserStatus == RequestStatus.Rejected
        && proposal.Status is not (ProposalStatus.Approved or ProposalStatus.RevisionRequested);

    public static bool GroupHasApproved(IEnumerable<Proposal> group) =>
        group.Any(p => p.Status == ProposalStatus.Approved);

    public static GroupCapacityViewModel CapacityFor(IReadOnlyCollection<Proposal> group)
    {
        var hasApproved = GroupHasApproved(group);
        var rejectionCount = group.Count(IsAdviserRejection);
        return new GroupCapacityViewModel
        {
            Count = group.Count,
            RejectionCount = rejectionCount,
            HasApproved = hasApproved,
            AllRejected = !hasApproved
                && group.Count >= MaxGroupProposals
                && rejectionCount >= RequiredRejections
                && rejectionCount == group.Count
        };
    }
}
