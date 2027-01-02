public abstract class CoverageImplicitBase {
    private abstract String a();
    private virtual String v() { return 'base'; }
    public String run() { return a() + '/' + v(); }
}
