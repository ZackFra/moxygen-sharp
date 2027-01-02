namespace Apex.System;

// Legacy flow plug-in API (Process.Plugin and friends).
public static class ProcessPluginApi
{
    public interface Plugin
    {
        PluginDescribeResult describe();
        PluginResult invoke(PluginRequest request);
    }

    public class PluginRequest
    {
        public Map<string, object> inputParameters { get; set; }
        public PluginRequest(Map<string, object> parameters) => inputParameters = parameters;
    }

    public class PluginResult
    {
        public Map<string, object> outputParameters { get; set; }
        public PluginResult(Map<string, object> parameters) => outputParameters = parameters;
        public PluginResult(string fieldName, object value)
        {
            outputParameters = new Map<string, object>();
            outputParameters.put(fieldName, value);
        }
    }

    public class PluginDescribeResult
    {
        public string name { get; set; }
        public string description { get; set; }
        public string tag { get; set; }
        public List<InputParameter> inputParameters { get; set; }
        public List<OutputParameter> outputParameters { get; set; }

        public enum ParameterType { BOOLEAN, DATE, DATETIME, DOUBLE, FLOAT, ID, INTEGER, LONG, STRING }

        public class InputParameter
        {
            public string name { get; set; }
            public string description { get; set; }
            public ParameterType parameterType { get; set; }
            public bool required { get; set; }
            public InputParameter(string name, ParameterType type, bool required) : this(name, null, type, required) { }
            public InputParameter(string name, string description, ParameterType type, bool required)
            {
                this.name = name; this.description = description; parameterType = type; this.required = required;
            }
        }

        public class OutputParameter
        {
            public string name { get; set; }
            public string description { get; set; }
            public ParameterType parameterType { get; set; }
            public OutputParameter(string name, ParameterType type) : this(name, null, type) { }
            public OutputParameter(string name, string description, ParameterType type)
            {
                this.name = name; this.description = description; parameterType = type;
            }
        }
    }
}
