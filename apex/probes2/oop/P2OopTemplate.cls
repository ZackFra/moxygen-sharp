@IsTest
private class P2OopTemplate {
    @IsTest
    static void check() {
        Assert.areEqual('k!', new K().run(), '\'k!\' ;; new K().run()');
    }

    abstract class B { abstract String step(); String run() { return step() + '!'; } }
    class K extends B { override String step() { return 'k'; } }
}
