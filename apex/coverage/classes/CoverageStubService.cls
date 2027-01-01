public class CoverageStubService extends CoverageStubBase implements CoverageStub {
    public static Integer constructed = 0;
    public String label;

    public CoverageStubService(String label) {
        constructed++;
        this.label = label;
    }

    public override String overridden() {
        return 'child';
    }

    public String ping(String name) {
        return 'real ' + name;
    }

    public String describe(String text) {
        return 'real text';
    }

    public String describe(Integer count, Boolean flag) {
        return 'real count';
    }

    public String describe(Integer count) {
        return 'real one';
    }

    public void record(String entry) {
        label = entry;
    }

    public Integer count() { return 1; }
    public Integer optional() { return null; }
    public Long big() { return 1; }
    public Decimal amount() { return 1.5; }
    public Boolean enabled() { return false; }
    public Date day() { return Date.newInstance(2020, 1, 1); }
    public Id recordId() { return null; }
    public List<String> names() { return new List<String>(); }
    public Set<Integer> numbers() { return new Set<Integer>(); }
    public Map<String, Integer> scores() { return new Map<String, Integer>(); }
    public Account account() { return new Account(Name = 'Real'); }
    public List<Account> accounts() { return new List<Account>(); }
    public CoverageStubBase self() { return this; }

    public static String shared() { return 'static'; }

    @TestVisible
    private String hidden() { return 'private'; }
}
