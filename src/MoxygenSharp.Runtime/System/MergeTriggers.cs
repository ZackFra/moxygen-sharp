namespace Apex.SObjects
{
    public partial class Account { public Apex.System.ID MasterRecordId => Apex.System.DataCompatRuntime.AsId(get("MasterRecordId")); }
    public partial class Contact { public Apex.System.ID MasterRecordId => Apex.System.DataCompatRuntime.AsId(get("MasterRecordId")); }
    public partial class Lead { public Apex.System.ID MasterRecordId => Apex.System.DataCompatRuntime.AsId(get("MasterRecordId")); }
}

namespace Apex.System
{
    // MasterRecordId is visible only to after-delete triggers during a merge.
    internal static partial class MergeTriggers
    {
        private static (ID Loser, ID Winner)? pending;

        internal static void DeleteLoser(SObject master, SObject duplicate)
        {
            var previous = pending;
            pending = (duplicate.Id, master.Id);
            try { Database.delete(duplicate); }
            finally { pending = previous; }
        }

        internal static SObject AfterDelete(SObject old)
        {
            if (pending is not { } merge || old?.Id == null || !old.Id.Equals(merge.Loser)) return old;
            var copy = old.CopyRecord();
            copy.PutInternal("MasterRecordId", merge.Winner);
            return copy;
        }
    }
}
