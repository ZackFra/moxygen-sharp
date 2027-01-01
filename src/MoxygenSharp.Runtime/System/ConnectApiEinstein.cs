namespace ConnectApi;

public class WrappedValue { public object value { get; set; } }

public class EinsteinLlmAdditionalConfigInput
{
    public string applicationName { get; set; }
    public bool enablePiiMasking { get; set; }
    public decimal frequencyPenalty { get; set; }
    public int maxTokens { get; set; }
    public string model { get; set; }
    public int numGenerations { get; set; }
    public decimal presencePenalty { get; set; }
    public Apex.System.List<string> stopSequences { get; set; }
    public decimal temperature { get; set; }
}

public class EinsteinPromptTemplateGenerationsInput
{
    public EinsteinLlmAdditionalConfigInput additionalConfig { get; set; }
    public string citationMode { get; set; }
    public Apex.System.Map<string, WrappedValue> inputParams { get; set; }
    public bool isPreview { get; set; }
    public string outputLanguage { get; set; }
    public string provider { get; set; }
    public string tags { get; set; }
}

public class EinsteinLLMGenerationItemOutput
{
    public string parameters { get; set; }
    public string responseId { get; set; }
    public string text { get; set; }
}

public class EinsteinPromptTemplateGenerationsRepresentation
{
    public Apex.System.List<EinsteinLLMGenerationItemOutput> generations { get; set; }
    public bool isSummarized { get; set; }
    public string parameters { get; set; }
    public string prompt { get; set; }
    public string promptTemplateDevName { get; set; }
    public string requestId { get; set; }
}

public static class EinsteinLLM
{
    public static EinsteinPromptTemplateGenerationsRepresentation generateMessagesForPromptTemplate(string promptTemplateDevName, EinsteinPromptTemplateGenerationsInput input) =>
        throw new ConnectApiException("Einstein generative AI is not available for prompt template " + promptTemplateDevName);
}
