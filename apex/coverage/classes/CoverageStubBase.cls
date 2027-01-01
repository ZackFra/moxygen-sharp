public virtual class CoverageStubBase {
    public String inherited(String prefix) {
        return 'real ' + prefix;
    }

    public virtual String overridden() {
        return 'base';
    }

    protected String guarded() {
        return 'real guarded';
    }

    public String callGuarded() {
        return guarded();
    }
}
