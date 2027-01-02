public class WideLangOuter {
    public enum Mode { UP, DOWN }
    public abstract class Op {
        public abstract Integer apply(Mode m);
    }
    public static String WideLangOuter(String s) { return 'x' + s; }
    public virtual class Database {
        public virtual Database.SaveResult save(Account a) { return System.Database.insert(a); }
    }
    public static String twice(String s) { return WideLangOuter(WideLangOuter(s)); }
}
