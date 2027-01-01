public class CovFlowSimpleAction {
    @InvocableMethod
    public static List<Integer> run(List<String> inputs) {
        List<Integer> results = new List<Integer>();
        for (String input : inputs) {
            results.add(input.length());
        }
        return results;
    }
}
