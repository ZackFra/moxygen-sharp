public class Wide2Outer {
    @future public static void later(Map<String, String> a, Map<String, String> b) { CoverageAsyncFlagStore.record(a.get('k') + b.get('k')); }
    public enum Type { NUM, STR }
    public Type type;
    public Wide2Outer(Wide2Outer.type type) { this.type = type; }
    public class Base { public List<String> fields = new List<String>{'a'}; }
    public class Child extends Base {
        public Child fields(List<String> f) { return this; }
        public String build() { return String.join(this.fields, ','); }
    }
}
