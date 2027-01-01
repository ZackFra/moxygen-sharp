namespace Apex.System;

public class AuraHandledException : Exception
{
    // Apex hides the constructor message; only setMessage changes it.
    private const string Hidden = "Script-thrown exception";
    public AuraHandledException() : base(Hidden) { }
    public AuraHandledException(string message) : base(Hidden) { }
    public AuraHandledException(global::System.Exception inner) : base(Hidden, inner) { }
    public AuraHandledException(string message, global::System.Exception inner) : base(Hidden, inner) { }
}

public class UnsupportedOperationException : Exception
{
    public UnsupportedOperationException() { }
    public UnsupportedOperationException(string message) : base(message) { }
    public UnsupportedOperationException(global::System.Exception inner) : base(inner) { }
    public UnsupportedOperationException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class FatalCursorException : Exception
{
    public FatalCursorException() { }
    public FatalCursorException(string message) : base(message) { }
    public FatalCursorException(global::System.Exception inner) : base(inner) { }
    public FatalCursorException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class TransientCursorException : Exception
{
    public TransientCursorException() { }
    public TransientCursorException(string message) : base(message) { }
    public TransientCursorException(global::System.Exception inner) : base(inner) { }
    public TransientCursorException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class FormulaValidationException : Exception
{
    public FormulaValidationException() { }
    public FormulaValidationException(string message) : base(message) { }
    public FormulaValidationException(global::System.Exception inner) : base(inner) { }
    public FormulaValidationException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class FormulaEvaluationException : Exception
{
    public FormulaEvaluationException() { }
    public FormulaEvaluationException(string message) : base(message) { }
    public FormulaEvaluationException(global::System.Exception inner) : base(inner) { }
    public FormulaEvaluationException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class NoDataFoundException : Exception
{
    public NoDataFoundException() { }
    public NoDataFoundException(string message) : base(message) { }
    public NoDataFoundException(global::System.Exception inner) : base(inner) { }
    public NoDataFoundException(string message, global::System.Exception inner) : base(message, inner) { }
}
