public class CovW8Action {
    public static Integer calls = 0;
    public String name() { return 'action'; }
    @InvocableMethod
    public static List<String> run(List<String> inputs) {
        calls++;
        List<String> results = new List<String>();
        for (String input : inputs) results.add(input + ':' + inputs.size());
        return results;
    }
}
