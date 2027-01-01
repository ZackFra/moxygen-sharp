public class ProbeFutArgs {
    @future
    public static void run(Set<String> names) {
        for (String n : names) { insert new Account(Name = n); }
    }
}
