namespace Apex.System;

public static partial class TriggerDispatcher
{
    private const string DepthExceeded = ": maximum trigger depth exceeded";

    // Lists every active frame, outermost first, by object name and event.
    private static string DepthMessage(string trigger)
    {
        var text = new StringBuilder(trigger).Append(DepthExceeded);
        foreach (var frame in Frames.Reverse())
        {
            var name = (frame.NewRecords ?? frame.OldRecords)?.FirstOrDefault()?.ApiName ?? "";
            if (name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 3);
            var op = frame.IsInsert ? "Insert" : frame.IsUpdate ? "Update" : frame.IsDelete ? "Delete" : "Undelete";
            text.Append('\n').Append(name).Append(" trigger event ").Append(frame.IsBefore ? "Before" : "After").Append(op);
        }
        return text.ToString();
    }

    private static bool IsOtherTrigger(string line)
    {
        var end = line.IndexOf('.', 6);
        return end > 6 && IsRegisteredTrigger(line.Substring(6, end - 6));
    }

    // The depth failure passes through the enclosing frames and is reported once, by the outermost trigger.
    private static bool PassesThrough(global::System.Exception error) =>
        Frames.Count > 1 && error is DmlException { HasDmlErrors: true } dml
        && dml.DmlErrors.First().Error is { statusCode: StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, message: { } message }
        && message.Split('\n')[0].EndsWith(DepthExceeded, StringComparison.Ordinal);
}
