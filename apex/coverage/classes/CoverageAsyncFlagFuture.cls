public class CoverageAsyncFlagFuture {
    @future
    public static void record(String label) {
        CoverageAsyncFlagStore.record(label);
    }
}
