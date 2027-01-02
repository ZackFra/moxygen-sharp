namespace Apex.System;

public partial class Exception : global::System.Exception
{
    private string _apexMessage;

    public Exception() { ExceptionOrigin.Capture(this); }
    public Exception(string message) : base(message) { _apexMessage = message; ExceptionOrigin.Capture(this); }
    public Exception(global::System.Exception inner) : base(inner?.Message, inner) { _apexMessage = inner?.Message; ExceptionOrigin.Capture(this); }
    public Exception(string message, global::System.Exception inner) : base(message, inner) { _apexMessage = message; ExceptionOrigin.Capture(this); }

    public override string Message => _apexMessage ?? base.Message;
    public virtual string getMessage() => _apexMessage == null && InnerException == null && base.Message.StartsWith("Exception of type '", StringComparison.Ordinal) ? "Script-thrown exception" : Message;
    public void setMessage(string message) { _apexMessage = message; }
    public virtual List<SObjectField> getDmlFields(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual int getNumDml() => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual string getDmlMessage(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual string getDmlType(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual string getDmlStatusCode(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual List<string> getDmlFieldNames(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual int getDmlIndex(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
    public virtual string getDmlId(int i) => throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
}

public partial class DmlException : Exception
{
    public DmlException() { }
    public DmlException(string message) : base(message) { }
    public DmlException(global::System.Exception inner) : base(inner) { }
    public DmlException(string message, global::System.Exception inner) : base(message, inner) { }

    private readonly List<(int Index, string Id, Database.Error Error)> dmlErrors = new();

    internal void AddDmlError(int index, string id, Database.Error error) => dmlErrors.add((index, id, error));

    private (int Index, string Id, Database.Error Error) DmlError(int i)
    {
        if (i < 0 || i >= getNumDml())
        {
            throw new ListException("List index out of bounds: " + i);
        }

        return dmlErrors.Count > 0 ? dmlErrors[i] : (0, null, new Database.Error { message = getMessage() });
    }

    public override int getNumDml() => dmlErrors.Count > 0 ? dmlErrors.Count : 1;
    public override string getDmlMessage(int i) => DmlError(i).Error.message;
    public override string getDmlType(int i) => DmlError(i).Error.statusCode;
    public override string getDmlStatusCode(int i) => DmlError(i).Error.statusCode;
    public override List<string> getDmlFieldNames(int i) => DmlError(i).Error.getFields();
    public override int getDmlIndex(int i) => DmlError(i).Index;
    public override string getDmlId(int i) => DmlError(i).Id;
}

// Status codes are plain strings in this runtime.
public static partial class StatusCode
{
    public const string ALREADY_IN_PROCESS = "ALREADY_IN_PROCESS";
    public const string NO_APPLICABLE_PROCESS = "NO_APPLICABLE_PROCESS";
    public const string INVALID_CROSS_REFERENCE_KEY = "INVALID_CROSS_REFERENCE_KEY";
    public const string MANAGER_NOT_DEFINED = "MANAGER_NOT_DEFINED";
    public const string INVALID_OPERATION = "INVALID_OPERATION";
    public const string INVALID_ARGUMENT_TYPE = "INVALID_ARGUMENT_TYPE";
    public const string ENTITY_IS_DELETED = "ENTITY_IS_DELETED";
    public const string FIELD_CUSTOM_VALIDATION_EXCEPTION = "FIELD_CUSTOM_VALIDATION_EXCEPTION";
    public const string REQUIRED_FIELD_MISSING = "REQUIRED_FIELD_MISSING";
    public const string STRING_TOO_LONG = "STRING_TOO_LONG";
    public const string DELETE_FAILED = "DELETE_FAILED";
    public const string CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY = "CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY";
    public const string DUPLICATE_VALUE = "DUPLICATE_VALUE";
    public const string INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST = "INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST";
}

public partial class QueryException : Exception
{
    public QueryException() { }
    public QueryException(string message) : base(message) { }
    public QueryException(global::System.Exception inner) : base(inner) { }
    public QueryException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class SObjectException : Exception
{
    public SObjectException() { }
    public SObjectException(string message) : base(message) { }
    public SObjectException(global::System.Exception inner) : base(inner) { }
    public SObjectException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class NullPointerException : Exception
{
    public NullPointerException() { }
    public NullPointerException(string message) : base(message) { }
    public NullPointerException(global::System.Exception inner) : base(inner) { }
    public NullPointerException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class IllegalArgumentException : Exception
{
    public IllegalArgumentException() { }
    public IllegalArgumentException(string message) : base(message) { }
    public IllegalArgumentException(global::System.Exception inner) : base(inner) { }
    public IllegalArgumentException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class NoAccessException : Exception
{
    public NoAccessException() { }
    public NoAccessException(string message) : base(message) { }
    public NoAccessException(global::System.Exception inner) : base(inner) { }
    public NoAccessException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class TypeException : Exception
{
    public TypeException() { }
    public TypeException(string message) : base(message) { }
    public TypeException(global::System.Exception inner) : base(inner) { }
    public TypeException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class JSONException : Exception
{
    public JSONException() { }
    public JSONException(string message) : base(message) { }
    public JSONException(global::System.Exception inner) : base(inner) { }
    public JSONException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class StringException : Exception
{
    public StringException() { }
    public StringException(string message) : base(message) { }
    public StringException(global::System.Exception inner) : base(inner) { }
    public StringException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class MathException : Exception
{
    public MathException() { }
    public MathException(string message) : base(message) { }
    public MathException(global::System.Exception inner) : base(inner) { }
    public MathException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class ListException : Exception
{
    public ListException() { }
    public ListException(string message) : base(message) { }
    public ListException(global::System.Exception inner) : base(inner) { }
    public ListException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class AssertException : Exception
{
    public AssertException() { }
    public AssertException(string message) : base(message) { }
    public AssertException(global::System.Exception inner) : base(inner) { }
    public AssertException(string message, global::System.Exception inner) : base(message, inner) { }

    // Keeps the compared values for test reports when a custom message hides them.
    internal static AssertException Mismatch(string message, object expected, object actual)
    {
        var error = new AssertException(message ?? $"Expected {expected} but was {actual}");
        if (message != null) error.Data["detail"] = $"Expected {Show(expected)} but was {Show(actual)}";
        return error;
    }

    private static string Show(object value)
    {
        try
        {
            var text = ApexText.ValueOf(value) ?? "null";
            return text.Length > 300 ? text[..300] + "..." : text;
        }
        catch (global::System.Exception) { return value?.GetType().Name ?? "null"; }
    }
}

public class InvalidParameterValueException : Exception
{
    public InvalidParameterValueException() { }
    public InvalidParameterValueException(string message) : base(message) { }
    public InvalidParameterValueException(global::System.Exception inner) : base(inner) { }
    public InvalidParameterValueException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class LimitException : Exception
{
    public LimitException() { }
    public LimitException(string message) : base(message) { }
    public LimitException(global::System.Exception inner) : base(inner) { }
    public LimitException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class SecurityException : Exception
{
    public SecurityException() { }
    public SecurityException(string message) : base(message) { }
    public SecurityException(global::System.Exception inner) : base(inner) { }
    public SecurityException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class SerializationException : Exception
{
    public SerializationException() { }
    public SerializationException(string message) : base(message) { }
    public SerializationException(global::System.Exception inner) : base(inner) { }
    public SerializationException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class CalloutException : Exception
{
    public CalloutException() { }
    public CalloutException(string message) : base(message) { }
    public CalloutException(global::System.Exception inner) : base(inner) { }
    public CalloutException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class VisualforceException : Exception
{
    public VisualforceException() { }
    public VisualforceException(string message) : base(message) { }
    public VisualforceException(global::System.Exception inner) : base(inner) { }
    public VisualforceException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class HandledException : Exception
{
    public HandledException() { }
    public HandledException(string message) : base(message) { }
    public HandledException(global::System.Exception inner) : base(inner) { }
    public HandledException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class FinalException : Exception
{
    public FinalException() { }
    public FinalException(string message) : base(message) { }
    public FinalException(global::System.Exception inner) : base(inner) { }
    public FinalException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class NoSuchElementException : Exception
{
    public NoSuchElementException() { }
    public NoSuchElementException(string message) : base(message) { }
    public NoSuchElementException(global::System.Exception inner) : base(inner) { }
    public NoSuchElementException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class EmailException : Exception
{
    public EmailException() { }
    public EmailException(string message) : base(message) { }
    public EmailException(global::System.Exception inner) : base(inner) { }
    public EmailException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class AsyncException : Exception
{
    public AsyncException() { }
    public AsyncException(string message) : base(message) { }
    public AsyncException(global::System.Exception inner) : base(inner) { }
    public AsyncException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class InvalidReadOnlyUserDmlException : Exception
{
    public InvalidReadOnlyUserDmlException() { }
    public InvalidReadOnlyUserDmlException(string message) : base(message) { }
    public InvalidReadOnlyUserDmlException(global::System.Exception inner) : base(inner) { }
    public InvalidReadOnlyUserDmlException(string message, global::System.Exception inner) : base(message, inner) { }
}
