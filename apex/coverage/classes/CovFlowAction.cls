public class CovFlowAction {
    public class Request {
        @InvocableVariable(label='Word' required=true)
        public String word;
        @InvocableVariable
        public Integer times;
    }
    public class Result {
        @InvocableVariable
        public String repeated;
    }
    @InvocableMethod(label='Repeat' description='Repeats a word')
    public static List<Result> run(List<Request> requests) {
        List<Result> results = new List<Result>();
        for (Request req : requests) {
            Result res = new Result();
            res.repeated = '';
            for (Integer i = 0; i < req.times; i++) {
                res.repeated += req.word;
            }
            results.add(res);
        }
        return results;
    }
}
