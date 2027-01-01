@IsTest
private class ProbeClsInterface {
    @IsTest
    static void check() {
        Greeter g = new Hello();
        Assert.areEqual('hi', g.greet(), 'areEqual(\'hi\', g.greet())');
    }

    interface Greeter { String greet(); }
    class Hello implements Greeter { public String greet() { return 'hi'; } }
}
