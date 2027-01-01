@NamespaceAccessible
public virtual class CoverageNameHost {
    public enum Shade { LIGHT, DARK }

    public class Builder {
        public String label;
        public Builder(String label) { this.label = label; }
    }

    public class Config {
        public Integer size = 3;
        public Id Id;
    }

    public class Database {
        public String who() { return 'inner'; }
    }

    @InvocableVariable(required=true label='Count' description='A count')
    public Integer itemCount = 2;

    @AuraEnabled
    public final String title { get { return 'host'; } }

    public Config Config = new Config();

    @TestVisible
    protected virtual String secret() { return 'secret'; }

    @TestVisible
    protected static Integer shared = 7;

    public static Builder Builder(String label) { return new Builder(label); }


    public static String greet(String who) { return 'hi ' + who; }

    public static Integer countRows() { return System.Database.countQuery('SELECT COUNT() FROM Account'); }

    public static String inner() { return new Database().who(); }
}
